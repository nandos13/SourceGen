#nullable enable

using Microsoft.CodeAnalysis;
using System;
using System.Text;

namespace JakePerry.SourceGen
{
    /// <summary>
    /// Represents the full name of a type, in a similar format to
    /// <see cref="Type.FullName"/>, <b>not</b> C# syntax.
    /// <para/>
    /// For example:
    /// <para/>
    /// <code lang="csharp">
    /// namespace Ns.SubNs;
    /// public class Outer
    /// {
    ///     public class Inner&lt;T&gt; { }
    /// }
    /// </code>
    /// Is expressed as <c>Ns.SubNs.Outer+Inner`1</c> rather than <c>Ns.SubNs.Outer.Inner&lt;T&gt;</c>.
    /// </summary>
    internal readonly struct TypeFullName : IEquatable<TypeFullName>
    {
        private readonly string? m_containingTypes;
        private readonly string? m_namespace;
        private readonly string? m_name;

        /// <summary>
        /// The type or types this type is nested within, or an empty string if the type
        /// is not nested within another type.
        /// </summary>
        public readonly string ContainingTypes => m_containingTypes ?? string.Empty;

        /// <summary>
        /// The type's namespace, or an empty string if the type is a part of
        /// the global namespace.
        /// </summary>
        public readonly string Namespace => m_namespace ?? string.Empty;

        /// <summary>
        /// The type's own name. Generic types contain their arity suffix (eg. <c>List`1</c>).
        /// </summary>
        public readonly string Name => m_name ?? string.Empty;

        public readonly bool HasContainingTypes => (m_containingTypes?.Length ?? 0) > 0;

        public readonly bool HasNamespace => Namespace.Length > 0;

        public TypeFullName(string? @namespace, string? containingTypes, string name)
        {
            m_containingTypes = containingTypes;
            m_namespace = @namespace;
            m_name = name;
        }

        public TypeFullName(string? @namespace, string name)
            : this(@namespace, null, name)
        { }

        public TypeFullName(INamedTypeSymbol symbol)
        {
            StringBuilder? sb = null;
            string? @namespace = JoinNamespace(ref sb, symbol.ContainingNamespace)?.ToString();

            sb?.Clear();
            string? containingTypes = JoinContainingTypes(ref sb, symbol.ContainingType)?.ToString();

            this = new(@namespace, containingTypes, symbol.MetadataName);

            static StringBuilder? JoinNamespace(ref StringBuilder? sb, INamespaceSymbol? n)
            {
                if (n?.IsGlobalNamespace ?? true) return sb;

                INamespaceSymbol? parent = n.ContainingNamespace;
                if (parent is { IsGlobalNamespace: false }) JoinNamespace(ref sb, parent)!.Append('.');

                sb ??= new();
                return sb.Append(n.MetadataName);
            }

            static StringBuilder? JoinContainingTypes(ref StringBuilder? sb, INamedTypeSymbol? t)
            {
                if (t is null) return sb;

                INamedTypeSymbol? outer = t.ContainingType;
                if (outer is not null) JoinContainingTypes(ref sb, outer)!.Append('+');

                sb ??= new();
                return sb.Append(t.MetadataName);
            }
        }

        public readonly bool Equals(TypeFullName other)
        {
            return StringComparer.Ordinal.Equals(ContainingTypes, other.ContainingTypes)
                && StringComparer.Ordinal.Equals(Namespace, other.Namespace)
                && StringComparer.Ordinal.Equals(Name, other.Name);
        }

        public override bool Equals(object? obj)
        {
            return obj is TypeFullName other && this.Equals(other);
        }

        public override int GetHashCode()
        {
            int h = HashOne(Name);
            h = (HashOne(Namespace) * 397) ^ h;
            h = (HashOne(ContainingTypes) * 397) ^ h;

            return h;

            static int HashOne(string s) => StringComparer.Ordinal.GetHashCode(s);
        }

        /// <summary>
        /// Check whether this type describes <paramref name="symbol"/>.
        /// <para/>
        /// Functionally equivalent to writing <c>type == new TypeFullName(symbol)</c>,
        /// but with zero allocation.
        /// </summary>
        public bool Match(INamedTypeSymbol symbol)
        {
            if (!Name.AsSpan().Equals(symbol.MetadataName.AsSpan(), StringComparison.Ordinal))
            {
                return false;
            }

            ReadOnlySpan<char> span = ContainingTypes.AsSpan();
            for (INamedTypeSymbol? t = symbol.ContainingType;
                t is not null;
                t = t.ContainingType)
            {
                if (!TryTrimLast(ref span, t.MetadataName, '+')) return false;
            }

            if (!span.IsEmpty) return false;

            span = Namespace.AsSpan();
            for (INamespaceSymbol? ns = symbol.ContainingNamespace;
                ns is { IsGlobalNamespace: false };
                ns = ns.ContainingNamespace)
            {
                if (!TryTrimLast(ref span, ns.MetadataName, '.')) return false;
            }

            return span.IsEmpty;

            static bool TryTrimLast(ref ReadOnlySpan<char> span, string segment, char sep)
            {
                if (!span.EndsWith(segment.AsSpan(), StringComparison.Ordinal))
                {
                    return false;
                }

                span = span.Slice(0, span.Length - segment.Length);

                if (span.IsEmpty) return true;
                if (span.Length < 2 || span[span.Length - 1] != sep) return false;
                span = span.Slice(0, span.Length - 1);
                return true;
            }
        }

        public override string ToString()
        {
            if (HasNamespace)
            {
                return HasContainingTypes
                    ? $"{Namespace}.{ContainingTypes}+{Name}"
                    : $"{Namespace}.{Name}";
            }

            return HasContainingTypes ? $"{ContainingTypes}+{Name}" : Name;
        }

        public static bool operator ==(TypeFullName a, TypeFullName b) =>
            a.Equals(b);

        public static bool operator !=(TypeFullName a, TypeFullName b) =>
            !(a == b);
    }
}
