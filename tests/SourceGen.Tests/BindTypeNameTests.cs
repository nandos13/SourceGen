using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

using ErrorKind = JakePerry.SourceGen.TypeNameError.Kind;

namespace JakePerry.SourceGen.Tests
{
    /// <summary>
    /// <see cref="SourceGenUtil.BindTypeName(SemanticModel, int, string, out RefKind, out TypeNameError, TypeNameBindFlags)"/>
    /// and its overload. Type names are bound inside <c>Foo&lt;T&gt;</c>'s body unless a test says otherwise.
    /// </summary>
    internal sealed class BindTypeNameTests
    {
        private const string Source = """
            namespace Other1 { public class Dup { } }
            namespace Other2 { public class Dup { } }

            namespace Ns
            {
                using System.Collections.Generic;
                using Other1;
                using Other2;

                public class Attr : System.Attribute
                {
                    public Attr(string s) { }
                }

                public class Hidden
                {
                    private class Secret { }
                }

                [Attr("x")]
                public partial class Foo<T>
                {
                    public class Nested { }
                }
            }
            """;

        private SemanticModel m_model = null!;
        private int m_body;
        private int m_attribute;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            CSharpCompilation compilation = TestCompilation.Compile(Source);
            SyntaxTree tree = compilation.SyntaxTrees.Single();
            ClassDeclarationSyntax foo = tree.GetRoot()
                .DescendantNodes()
                .OfType<ClassDeclarationSyntax>()
                .Single(declaration => declaration.Identifier.Text == "Foo");

            m_model = compilation.GetSemanticModel(tree);
            m_body = foo.OpenBraceToken.Span.End;
            m_attribute = foo.AttributeLists[0].Attributes[0].SpanStart;
        }

        private ITypeSymbol? Bind(
            string typeName,
            out RefKind refKind,
            out TypeNameError error,
            TypeNameBindFlags flags = TypeNameBindFlags.All)
        {
            return SourceGenUtil.BindTypeName(m_model, m_body, typeName, out refKind, out error, flags);
        }

        [TestCase("int", "int")]
        [TestCase("List<int>", "System.Collections.Generic.List<int>")]
        [TestCase("System.Text.StringBuilder", "System.Text.StringBuilder")]
        [TestCase("global::System.Int32", "int")]
        [TestCase("T", "T")]
        [TestCase("Nested", "Ns.Foo<T>.Nested")]
        [TestCase("int?", "int?")]
        [TestCase("int[]", "int[]")]
        [TestCase("(int, string)", "(int, string)")]
        [TestCase("int*", "int*")]
        [TestCase("delegate*<void>", "delegate*<void>")]
        public void BindTypeName_BindsType(string typeName, string expected)
        {
            ITypeSymbol? type = Bind(typeName, out RefKind refKind, out TypeNameError error);

            Assert.That(type?.ToDisplayString(), Is.EqualTo(expected));
            Assert.That(refKind, Is.EqualTo(RefKind.None));
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
            Assert.That(error.Candidates, Is.Empty);
        }

        [TestCase("List<>")]
        [TestCase("Dictionary<,>")]
        public void BindTypeName_OpenGenericBindsToAUsableType(string typeName)
        {
            // Outside 'typeof', Roslyn recovers from 'List<>' by constructing 'List<T>' with error types
            // as its type arguments. Either the generic definition or the unbound generic type would do.
            ITypeSymbol? type = Bind(typeName, out _, out TypeNameError error);

            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
            Assert.That(type, Is.InstanceOf<INamedTypeSymbol>());

            INamedTypeSymbol named = (INamedTypeSymbol)type!;
            bool isDefinition = SymbolEqualityComparer.Default.Equals(named, named.OriginalDefinition);

            Assert.That(isDefinition || named.IsUnboundGenericType, Is.True,
                $"Type arguments: {string.Join(", ", named.TypeArguments.Select(arg => arg.TypeKind))}");
        }

        [Test]
        public void BindTypeName_KeepsNullableAnnotationOnReferenceType()
        {
            ITypeSymbol? type = Bind("string?", out _, out _);

            Assert.That(type?.SpecialType, Is.EqualTo(SpecialType.System_String));
            Assert.That(type?.NullableAnnotation, Is.EqualTo(NullableAnnotation.Annotated));
        }

        [Test]
        public void BindTypeName_NullableValueTypeIsNullableOfT()
        {
            ITypeSymbol? type = Bind("int?", out _, out _);

            Assert.That(type?.OriginalDefinition.SpecialType, Is.EqualTo(SpecialType.System_Nullable_T));
        }

        [TestCase("Nope", ErrorKind.NotFound, 0, 4)]
        [TestCase("List<Nope>", ErrorKind.NotFound, 5, 4)]
        [TestCase("Nope?", ErrorKind.NotFound, 0, 4)]
        [TestCase("Nope[]", ErrorKind.NotFound, 0, 4)]
        [TestCase("List", ErrorKind.WrongArity, 0, 4)]
        [TestCase("List<int, int>", ErrorKind.WrongArity, 0, 14)]
        [TestCase("Dup", ErrorKind.Ambiguous, 0, 3)]
        [TestCase("Hidden.Secret", ErrorKind.Inaccessible, 0, 13)]
        [TestCase("List<int", ErrorKind.InvalidSyntax, 0, 8)]
        [TestCase("int int", ErrorKind.InvalidSyntax, 0, 7)]
        [TestCase("", ErrorKind.InvalidSyntax, 0, 0)]
        [TestCase("List<ref int>", ErrorKind.InvalidSyntax, 5, 7)]
        public void BindTypeName_ReportsErrorKindAndSpan(string typeName, ErrorKind kind, int start, int length)
        {
            ITypeSymbol? type = Bind(typeName, out RefKind refKind, out TypeNameError error);

            Assert.That(type, Is.Null);
            Assert.That(refKind, Is.EqualTo(RefKind.None));
            Assert.That(error.ErrorKind, Is.EqualTo(kind));
            Assert.That(error.Span, Is.EqualTo(new TextSpan(start, length)));
        }

        [Test]
        public void BindTypeName_WrongArityListsTheGenericType()
        {
            _ = Bind("List", out _, out TypeNameError error);

            Assert.That(
                error.Candidates.Select(candidate => candidate.ToDisplayString()),
                Is.EqualTo(new[] { "System.Collections.Generic.List<T>" }));
        }

        [Test]
        public void BindTypeName_AmbiguousListsEachMatch()
        {
            _ = Bind("Dup", out _, out TypeNameError error);

            Assert.That(
                error.Candidates.Select(candidate => candidate.ToDisplayString()).Order(StringComparer.Ordinal),
                Is.EqualTo(new[] { "Other1.Dup", "Other2.Dup" }));
        }

        [Test]
        public void BindTypeName_InaccessibleListsTheType()
        {
            _ = Bind("Hidden.Secret", out _, out TypeNameError error);

            Assert.That(
                error.Candidates.Select(candidate => candidate.ToDisplayString()),
                Is.EqualTo(new[] { "Ns.Hidden.Secret" }));
        }

        [TestCase("ref int", "int", RefKind.Ref)]
        [TestCase("ref readonly int", "int", RefKind.RefReadOnly)]
        [TestCase("ref List<int>", "System.Collections.Generic.List<int>", RefKind.Ref)]
        public void BindTypeName_ReadsRefKind(string typeName, string expected, RefKind expectedRefKind)
        {
            ITypeSymbol? type = Bind(typeName, out RefKind refKind, out TypeNameError error);

            Assert.That(type?.ToDisplayString(), Is.EqualTo(expected));
            Assert.That(refKind, Is.EqualTo(expectedRefKind));
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
        }

        [TestCase("ref Nope", 4, 4)]
        [TestCase("ref readonly Nope", 13, 4)]
        [TestCase("ref List<Nope>", 9, 4)]
        public void BindTypeName_ShiftsErrorSpanPastRef(string typeName, int start, int length)
        {
            ITypeSymbol? type = Bind(typeName, out RefKind refKind, out TypeNameError error);

            Assert.That(type, Is.Null);
            Assert.That(refKind, Is.EqualTo(RefKind.None));
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.NotFound));
            Assert.That(error.Span, Is.EqualTo(new TextSpan(start, length)));
        }

        [Test]
        public void BindTypeName_OverloadWithoutRefKindDisallowsRef()
        {
            ITypeSymbol? type = SourceGenUtil.BindTypeName(m_model, m_body, "ref int", out TypeNameError error);

            Assert.That(type, Is.Null);
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.Disallowed));
            Assert.That(error.Span, Is.EqualTo(new TextSpan(0, 7)));
        }

        [Test]
        public void BindTypeName_OverloadWithoutRefKindBindsPlainType()
        {
            ITypeSymbol? type = SourceGenUtil.BindTypeName(m_model, m_body, "List<int>", out TypeNameError error);

            Assert.That(type?.ToDisplayString(), Is.EqualTo("System.Collections.Generic.List<int>"));
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
        }

        [TestCase("ref int", 0, 7)]
        [TestCase("List<>", 4, 2)]
        [TestCase("Dictionary<,>", 10, 3)]
        [TestCase("int*", 0, 4)]
        [TestCase("List<int*>", 5, 4)]
        [TestCase("delegate*<void>", 0, 15)]
        public void BindTypeName_NoFlagsDisallowsSpecialTypes(string typeName, int start, int length)
        {
            ITypeSymbol? type = Bind(typeName, out _, out TypeNameError error, TypeNameBindFlags.None);

            Assert.That(type, Is.Null);
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.Disallowed));
            Assert.That(error.Span, Is.EqualTo(new TextSpan(start, length)));
        }

        [Test]
        public void BindTypeName_NoFlagsStillBindsOrdinaryTypes()
        {
            ITypeSymbol? type = Bind("List<int[]>", out _, out TypeNameError error, TypeNameBindFlags.None);

            Assert.That(type?.ToDisplayString(), Is.EqualTo("System.Collections.Generic.List<int[]>"));
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
        }

        [Test]
        public void BindTypeName_EachFlagAllowsOnlyItsOwnKind()
        {
            ITypeSymbol? pointer = Bind("int*", out _, out _, TypeNameBindFlags.BindPointerTypes);
            ITypeSymbol? openGeneric = Bind("List<>", out _, out TypeNameError error, TypeNameBindFlags.BindPointerTypes);

            Assert.That(pointer?.ToDisplayString(), Is.EqualTo("int*"));
            Assert.That(openGeneric, Is.Null);
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.Disallowed));
        }

        [TestCase("int", "int")]
        [TestCase("T", "T")]
        [TestCase("Nested", "Ns.Foo<T>.Nested")]
        public void BindTypeName_AtAttributeSeesTheTypesScope(string typeName, string expected)
        {
            ITypeSymbol? type = SourceGenUtil.BindTypeName(m_model, m_attribute, typeName, out _, out TypeNameError error);

            Assert.That(type?.ToDisplayString(), Is.EqualTo(expected));
            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
        }

        [Test]
        public void BindTypeName_RefTypeAtAttributeFinishes()
        {
            // Roslyn 4.3 loops forever when a 'ref' type is bound speculatively at a position inside an
            // attribute. BindTypeName works around it. Run it on another thread, so that if the hang
            // comes back this test fails instead of hanging the run.
            Task<(string? Type, RefKind RefKind)> task = Task.Run(() =>
            {
                ITypeSymbol? type = SourceGenUtil.BindTypeName(m_model, m_attribute, "ref int", out RefKind refKind, out _);
                return (type?.ToDisplayString(), refKind);
            });

            Assert.That(task.Wait(TimeSpan.FromSeconds(30)), Is.True, "BindTypeName didn't finish");
            Assert.That(task.Result.Type, Is.EqualTo("int"));
            Assert.That(task.Result.RefKind, Is.EqualTo(RefKind.Ref));
        }

        [Test]
        public void DefaultError_HasNoCandidates()
        {
            TypeNameError error = default;

            Assert.That(error.ErrorKind, Is.EqualTo(ErrorKind.None));
            Assert.That(error.Candidates.IsDefault, Is.False);
            Assert.That(error.Candidates, Is.Empty);
        }
    }
}
