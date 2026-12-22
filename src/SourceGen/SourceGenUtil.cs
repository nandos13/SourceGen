using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Collections.Generic;
using System.Threading;

namespace JakePerry.SourceGen
{
    // TODO: Move this out to a common package, it will be useful for future projects
    public static class SourceGenUtil
    {
        public static AttributeSyntax? FindNamedAttributeSyntax(
            SemanticModel semantics,
            SyntaxList<AttributeListSyntax> attributeLists,
            TypeFullName name)
        {
            foreach (AttributeListSyntax list in attributeLists)
            {
                foreach (AttributeSyntax attrSyntax in list.Attributes)
                {
                    INamedTypeSymbol? s = semantics.GetSymbolInfo(attrSyntax).Symbol?.ContainingType;

                    if (s is not null && name.Match(s))
                    {
                        return attrSyntax;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Binds C# type syntax as if it were written at <paramref name="position"/> in the syntax tree
        /// of <paramref name="semantics"/>.
        /// Using statements, generic type parameters, nested types, etc. in scope at that position apply.
        /// </summary>
        /// <param name="typeName">
        /// The C# type name, as a string.
        /// </param>
        /// <param name="refKind">
        /// When this method successfully binds the type and returns a non-<see langword="null"/> value,
        /// contains <see cref="RefKind.Ref"/> for <c>ref T</c>,
        /// or <see cref="RefKind.RefReadOnly"/> for <c>ref readonly T</c>;
        /// Otherwise contains <see cref="RefKind.None"/>.
        /// </param>
        /// <param name="error">
        /// When this method returns <see langword="null"/>, describes why;
        /// Otherwise, <see langword="default"/>.
        /// </param>
        /// <param name="bindFlags">
        /// An enumeration of flags that specifies which special types do or do not bind.
        /// <para/>
        /// Defaults to <see cref="TypeNameBindFlags.All"/>. When a type is found that is not allowed
        /// by the bind flags, the method returns <see langword="null"/> &amp; assigns
        /// a <see cref="TypeNameError.Kind.Disallowed"/> error to <paramref name="error"/>.
        /// </param>
        /// <returns>
        /// The bound type, or <see langword="null"/> if it could not be bound.
        /// </returns>
        public static ITypeSymbol? BindTypeName(
            SemanticModel semantics,
            int position,
            string typeName,
            out RefKind refKind,
            out TypeNameError error,
            TypeNameBindFlags bindFlags = TypeNameBindFlags.All)
        {
            refKind = RefKind.None;

            TextSpan wholeSpan = new(start: 0, length: typeName.Length);

            TypeSyntax typeSyntax = SyntaxFactory.ParseTypeName(
                typeName, offset: 0, semantics.SyntaxTree.Options, consumeFullText: true);

            // Contains diagnostics = syntax error
            if (typeSyntax.ContainsDiagnostics)
            {
                error = new(TypeNameError.Kind.InvalidSyntax, wholeSpan);
                return null;
            }

            // The 'ref' keyword only means something at the top level (eg. 'ref int').
            // Anywhere else in the type name (eg. 'List<ref int>') will parse without error, but binds
            // as if it weren't there. Treat this as invalid syntax.
            foreach (SyntaxNode node in typeSyntax.DescendantNodes())
                if (node is RefTypeSyntax)
                {
                    error = new(TypeNameError.Kind.InvalidSyntax, node.Span);
                    return null;
                }

            // See method docs above
            if (bindFlags != TypeNameBindFlags.All &&
                !CheckBindFlags(typeSyntax, bindFlags, out SyntaxNode? disallowedNode))
            {
                error = new(TypeNameError.Kind.Disallowed, disallowedNode!.Span);
                return null;
            }

            // A bug was found where binding a 'ref' type speculatively at a position inside
            // an attribute made Roslyn loop forever. It also can't give the type of a 'ref' type anyway.
            // So, only the referenced type is bound, after parsing its text again on its own.
            RefKind boundRefKind = RefKind.None;
            int offset = 0;

            if (typeSyntax is RefTypeSyntax refType)
            {
                boundRefKind = refType.ReadOnlyKeyword.IsKind(SyntaxKind.ReadOnlyKeyword)
                    ? RefKind.RefReadOnly
                    : RefKind.Ref;

                offset = refType.Type.SpanStart;
                typeSyntax = SyntaxFactory.ParseTypeName(
                    typeName.Substring(offset), offset: 0, semantics.SyntaxTree.Options, consumeFullText: true);
            }

            // The SyntaxFactory.ParseTypeName call above gives us a standalone syntax node with a
            // tiny tree of its own. The speculative semantic model binds as if it were written
            // at the position in the original file compilation
            if (!semantics.TryGetSpeculativeSemanticModel(
                position, typeSyntax, out SemanticModel? speculative, SpeculativeBindingOption.BindAsTypeOrNamespace))
            {
                error = new(TypeNameError.Kind.NotFound, wholeSpan);
                return null;
            }

            // Enumerate the node & its descendants. For a generic type, its type args appear
            // as descendants. This means we can bind a type as a whole, even if a type inside
            // of it doesn't bind, which gives better diagnostics.
            // Example for 'List<Foo>', yields:
            //   GenericNameSyntax         "List<Foo>" (self)
            //   TypeArgumentListSyntax    "<Foo>"
            //   IdentifierNameSyntax      "Foo"
            foreach (SyntaxNode node in typeSyntax.DescendantNodesAndSelf())
            {
                // Ignore syntax that isn't a type (ie. TypeArgumentListSyntax)
                if (node is not (NameSyntax or PredefinedTypeSyntax))
                {
                    continue;
                }

                // Dotted names (eg. 'System.Text.StringBuilder') bind as a whole first,
                // so we don't need to check its parts separately.
                if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax)
                {
                    continue;
                }

                SymbolInfo info = speculative.GetSymbolInfo(node);
                if (info.Symbol is ITypeSymbol and not IErrorTypeSymbol) continue;

                TypeNameError.Kind kind = info.CandidateReason switch
                {
                    CandidateReason.Ambiguous => TypeNameError.Kind.Ambiguous,
                    CandidateReason.WrongArity => TypeNameError.Kind.WrongArity,
                    CandidateReason.Inaccessible => TypeNameError.Kind.Inaccessible,
                    _ => TypeNameError.Kind.NotFound,
                };

                error = new(kind, new TextSpan(node.SpanStart + offset, node.Span.Length), info.CandidateSymbols);
                return null;
            }

            ITypeSymbol? type = speculative.GetTypeInfo(typeSyntax).Type;
            if (type is null or IErrorTypeSymbol)
            {
                error = new(TypeNameError.Kind.NotFound, wholeSpan);
                return null;
            }

            // The GetTypeInfo call above drops the '?' on a nullable-annotated reference
            // type (eg. "string?"). This check fixes it so it's not silently dropped.
            if (typeSyntax is NullableTypeSyntax &&
                type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T)
            {
                type = type.WithNullableAnnotation(NullableAnnotation.Annotated);
            }

            refKind = boundRefKind;
            error = default;
            return type;

            // See method docs above
            static bool CheckBindFlags(TypeSyntax syntax, TypeNameBindFlags flags, out SyntaxNode? n)
            {
                foreach (SyntaxNode node in syntax.DescendantNodesAndSelf())
                {
                    n = node;

                    if (!HasFlag(flags, TypeNameBindFlags.BindByRefTypes) &&
                        node is RefTypeSyntax)
                    {
                        return false;
                    }

                    if (!HasFlag(flags, TypeNameBindFlags.BindOpenGenericTypes) &&
                        node is OmittedTypeArgumentSyntax)
                    {
                        // The omitted node in 'List<>' gives an empty span, so report its parent instead
                        n = node.Parent;
                        return false;
                    }

                    if (!HasFlag(flags, TypeNameBindFlags.BindPointerTypes) &&
                        node is PointerTypeSyntax or FunctionPointerTypeSyntax)
                    {
                        return false;
                    }
                }

                n = null;
                return true;

                static bool HasFlag(TypeNameBindFlags flags, TypeNameBindFlags f)
                    => (flags & f) != 0;
            }
        }

        /// <inheritdoc cref="BindTypeName(SemanticModel, int, string, out RefKind, out TypeNameError, TypeNameBindFlags)"/>
        /// <remarks>
        /// This overload does not provide the bound type's <see cref="RefKind"/>.
        /// If <paramref name="typeName"/> specifies a by-ref type (eg. <c>ref int</c>),
        /// this overload returns <see langword="null"/> &amp; assigns
        /// a <see cref="TypeNameError.Kind.Disallowed"/> error to <paramref name="error"/>.
        /// </remarks>
        public static ITypeSymbol? BindTypeName(
            SemanticModel semantics,
            int position,
            string typeName,
            out TypeNameError error,
            TypeNameBindFlags bindFlags = TypeNameBindFlags.All)
        {
            bindFlags &= ~TypeNameBindFlags.BindByRefTypes;
            return BindTypeName(semantics, position, typeName, out _, out error, bindFlags);
        }

        public static string? GetAccessibilityString(Accessibility accessibility)
        {
            return accessibility switch
            {
                Accessibility.Private => "private",
                Accessibility.ProtectedAndInternal => "private protected",
                Accessibility.Protected => "protected",
                Accessibility.Internal => "internal",
                Accessibility.ProtectedOrInternal => "protected internal",
                Accessibility.Public => "public",
                Accessibility.NotApplicable => null,
                _ => null
            };
        }

        /// <summary>
        /// Check if <paramref name="type"/> is the <see cref="System.Void"/> keyword type.
        /// </summary>
        public static bool IsVoidType(TypeSyntax type)
            => type is PredefinedTypeSyntax p && p.Keyword.IsKind(SyntaxKind.VoidKeyword);

        /// <summary>
        /// Determines whether <paramref name="name"/> is a lexically valid C# member name
        /// (ie. whether generated code can emit it directly as an identifier).
        /// An empty span is never valid.
        /// </summary>
        /// <remarks>
        /// <b>Note:</b>
        /// This does not reject for reserved keywords (<c>class</c>, etc). If this matters
        /// at the call site, test separately with <see cref="SyntaxFacts.GetKeywordKind(string)"/>.
        /// </remarks>
        /// <param name="name">The candidate member name.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="name"/> is a valid C# identifier;
        /// Otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsValidIdentifier(ReadOnlySpan<char> name)
        {
            if (name.IsEmpty) return false;

            if (!SyntaxFacts.IsIdentifierStartCharacter(name[0])) return false;

            for (int i = 1; i < name.Length; ++i)
            {
                if (!SyntaxFacts.IsIdentifierPartCharacter(name[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static AttributeSyntax? GetAttributeSyntax(
            AttributeData attribute,
            CancellationToken cancellationToken)
        {
            return attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken) as AttributeSyntax;
        }

        /// <summary>
        /// Get the value passed to the attribute's constructor.
        /// Supports arguments written by name, ie. <c>[MyAttribute(arg: 0)]</c>.
        /// </summary>
        /// <param name="value">
        /// When this method returns <see langword="true"/>, contains the value assigned to the
        /// given parameter, if one was found; Otherwise, contains the parameter's
        /// <see langword="default"/> value.
        /// When this method returns <see langword="false"/>, contains <c>default(TypedConstant)</c>.
        /// </param>
        /// <param name="syntax">
        /// When this method returns, contains the syntax for the value passed into the constructor,
        /// or <see langword="null"/> if the argument was omitted.
        /// </param>
        /// <returns>
        /// <see langword="false"/> if the attribute's syntax has errors, or has no such
        /// parameter.
        /// </returns>
        public static bool TryGetConstructorArgument(
            AttributeData attribute,
            IParameterSymbol parameter,
            out TypedConstant value,
            out AttributeArgumentSyntax? syntax,
            CancellationToken cancellationToken = default)
        {
            (value, syntax) = (default, null);

            IMethodSymbol? constructor = attribute.AttributeConstructor;
            if (constructor is null) return false;

            // The 'parameter.Ordinal' usage below is only meaningful if the parameter actually
            // belongs to the constructor we're looking at, so check that first.
            // Note: Using OriginalDefinition here lets this work for generic attributes (C# 11).
            if (!SymbolEqualityComparer.Default.Equals(
                parameter.ContainingSymbol?.OriginalDefinition, constructor.OriginalDefinition))
            {
                return false;
            }

            // Next, avoid targeting the wrong arg when a compile error occurs.
            if (attribute.ConstructorArguments.Length != constructor.Parameters.Length)
            {
                return false;
            }

            foreach (TypedConstant arg in attribute.ConstructorArguments)
                if (arg.Kind == TypedConstantKind.Error)
                {
                    return false;
                }

            value = attribute.ConstructorArguments[parameter.Ordinal];
            syntax = FindConstructorArgumentSyntax(attribute, parameter, cancellationToken);
            return true;

            static AttributeArgumentSyntax? FindConstructorArgumentSyntax(
                AttributeData a,
                IParameterSymbol p,
                CancellationToken c)
            {
                if (GetAttributeSyntax(a, c)?.ArgumentList is not AttributeArgumentListSyntax argList)
                {
                    return null;
                }

                SeparatedSyntaxList<AttributeArgumentSyntax> arguments = argList.Arguments;
                foreach (AttributeArgumentSyntax arg in arguments)
                    if (arg.NameColon is NameColonSyntax nameColon &&
                        string.Equals(nameColon.Name.Identifier.ValueText, p.Name, StringComparison.Ordinal))
                    {
                        return arg;
                    }

                // C# allows in-position named arguments before positional ones ([A(a: 0, 1)]),
                // so we must index by syntactic position, since filtering shifts the indices.
                if (p.Ordinal < arguments.Count)
                {
                    AttributeArgumentSyntax arg = arguments[p.Ordinal];

                    if (arg is { NameColon: null, NameEquals: null })
                    {
                        return arg;
                    }
                }

                return null;
            }
        }

        /// <inheritdoc cref="TryGetConstructorArgument(AttributeData, IParameterSymbol, out TypedConstant, out AttributeArgumentSyntax, CancellationToken)"/>
        public static bool TryGetConstructorArgument(
            AttributeData attribute,
            string paramName,
            out TypedConstant value,
            out AttributeArgumentSyntax? syntax,
            CancellationToken cancellationToken = default)
        {
            IMethodSymbol? constructor = attribute.AttributeConstructor;

            if (constructor is not null)
                foreach (IParameterSymbol parameter in constructor.Parameters)
                    if (string.Equals(parameter.Name, paramName, StringComparison.Ordinal))
                    {
                        return TryGetConstructorArgument(attribute, parameter, out value, out syntax, cancellationToken);
                    }

            (value, syntax) = (default, null);
            return false;
        }
    }
}
