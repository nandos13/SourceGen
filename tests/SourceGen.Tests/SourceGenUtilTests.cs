using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JakePerry.SourceGen.Tests
{
    /// <summary>
    /// <see cref="SourceGenUtil"/>, apart from <c>BindTypeName</c> (see <see cref="BindTypeNameTests"/>).
    /// </summary>
    internal sealed class SourceGenUtilTests
    {
        private const string AttributeSource = """
            namespace N
            {
                public class MyAttribute : System.Attribute { }
                public class OtherAttribute : System.Attribute { }
                public class Outer { public class MyAttribute : System.Attribute { } }

                [Other]
                [My]
                public class SeparateLists { }

                [Other, My]
                public class OneList { }

                [Other]
                public class Without { }

                public class Members
                {
                    [Other, My] public void Method() { }
                    [My] public int Property { get; set; }
                }

                [My] public enum E { }
                [My] public delegate void D();
            }
            """;

        private const string ArgumentSource = """
            namespace N
            {
                public class AAttribute : System.Attribute
                {
                    public AAttribute(int a, int b = 5) { }
                    public AAttribute(string s) { }
                    public int P { get; set; }
                }

                [A(1, 2)] public class Positional { }
                [A(b: 2, a: 1)] public class Named { }
                [A(a: 1, 2)] public class InPosition { }
                [A(1)] public class Omitted { }
                [A(1, P = 3)] public class WithProperty { }
                [A("x")] public class OtherConstructor { }
            }
            """;

        private const string BadArgumentSource = """
            namespace N
            {
                public class AAttribute : System.Attribute
                {
                    public AAttribute(int a, int b = 5) { }
                }

                [A(Nope)] public class Unbound { }
                [A] public class Missing { }
                [A("x")] public class WrongType { }
                [A(1, 2, 3)] public class TooMany { }
            }
            """;

        private const string NamespaceSource = """
            namespace A.B.C { public class T { } }
            namespace A.X { public class U { } }
            namespace AB { public class V { } }
            namespace System.Shared { public class W { } }
            """;

        private static CSharpCompilation? s_arguments;

        private static AttributeData GetAttribute(Compilation compilation, string className)
            => TestCompilation.GetNamedType(compilation, "N." + className).GetAttributes().Single();

        private static AttributeData GetArgumentAttribute(string className)
        {
            s_arguments ??= TestCompilation.Compile(ArgumentSource);
            return GetAttribute(s_arguments, className);
        }

        [TestCase(Accessibility.Private, "private")]
        [TestCase(Accessibility.ProtectedAndInternal, "private protected")]
        [TestCase(Accessibility.Protected, "protected")]
        [TestCase(Accessibility.Internal, "internal")]
        [TestCase(Accessibility.ProtectedOrInternal, "protected internal")]
        [TestCase(Accessibility.Public, "public")]
        [TestCase(Accessibility.NotApplicable, null)]
        public void GetAccessibilityString_WritesTheModifiers(Accessibility accessibility, string? expected)
        {
            Assert.That(SourceGenUtil.GetAccessibilityString(accessibility), Is.EqualTo(expected));
        }

        [TestCase("void", true)]
        [TestCase("int", false)]
        [TestCase("System.Void", false)]
        [TestCase("void*", false)]
        public void IsVoidType_IsTrueOnlyForTheKeyword(string typeName, bool expected)
        {
            Assert.That(SourceGenUtil.IsVoidType(SyntaxFactory.ParseTypeName(typeName)), Is.EqualTo(expected));
        }

        [TestCase("a", true)]
        [TestCase("_", true)]
        [TestCase("_a1", true)]
        [TestCase("é", true)]
        [TestCase("class", true)]
        [TestCase("", false)]
        [TestCase("1a", false)]
        [TestCase("a-b", false)]
        [TestCase("@a", false)]
        [TestCase("a b", false)]
        public void IsValidIdentifier_ChecksEachCharacter(string name, bool expected)
        {
            Assert.That(SourceGenUtil.IsValidIdentifier(name), Is.EqualTo(expected));
        }

        // "" is the global namespace.
        [TestCase("A.B.C", "A.B.C", true)]
        [TestCase("A.B.C", "A.B", true)]
        [TestCase("A.B.C", "A", true)]
        [TestCase("A.B.C", "", true)]
        [TestCase("", "", true)]
        [TestCase("A.B", "A.B.C", false)]
        [TestCase("A.B.C", "A.X", false)]
        [TestCase("AB", "A", false)]
        [TestCase("", "A", false)]
        // 'System' is also declared in corlib, so the lookup gives the compilation's merged
        // namespace, not the one 'System.Shared' is contained by. It's still the same namespace.
        [TestCase("System.Shared", "System", true)]
        public void IsNamespaceWithinOther_IsTrueForTheSameOrAnOuterNamespace(string ns, string other, bool expected)
        {
            CSharpCompilation compilation = TestCompilation.Compile(NamespaceSource);

            bool within = SourceGenUtil.IsNamespaceWithinOther(
                TestCompilation.GetNamespace(compilation, ns),
                TestCompilation.GetNamespace(compilation, other));

            Assert.That(within, Is.EqualTo(expected));
        }

        [TestCase("SeparateLists")]
        [TestCase("OneList")]
        public void FindNamedAttributeSyntax_FindsTheAttribute(string className)
        {
            AttributeSyntax? syntax = FindAttribute(className, new TypeFullName("N", "MyAttribute"));

            Assert.That(syntax?.ToString(), Is.EqualTo("My"));
        }

        [Test]
        public void FindNamedAttributeSyntax_IsNullWhenAbsent()
        {
            Assert.That(FindAttribute("Without", new TypeFullName("N", "MyAttribute")), Is.Null);
            Assert.That(FindAttribute("SeparateLists", new TypeFullName("N", "Outer", "MyAttribute")), Is.Null);
        }

        private static AttributeSyntax? FindAttribute(string className, TypeFullName name)
        {
            CSharpCompilation compilation = TestCompilation.Compile(AttributeSource);
            SyntaxTree tree = compilation.SyntaxTrees.Single();
            ClassDeclarationSyntax declaration = tree.GetRoot()
                .DescendantNodes()
                .OfType<ClassDeclarationSyntax>()
                .Single(c => c.Identifier.Text == className);

            return SourceGenUtil.FindNamedAttributeSyntax(
                compilation.GetSemanticModel(tree), declaration.AttributeLists, name);
        }

        [TestCase("OneList")]
        [TestCase("Method")]
        [TestCase("Property")]
        [TestCase("E")]
        [TestCase("D")]
        public void FindNamedAttributeSyntax_OnMember_FindsTheAttribute(string memberName)
        {
            AttributeSyntax? syntax = FindMemberAttribute(memberName, new TypeFullName("N", "MyAttribute"));

            Assert.That(syntax?.ToString(), Is.EqualTo("My"));
        }

        [TestCase("Without")]
        [TestCase("Members")]
        public void FindNamedAttributeSyntax_OnMember_IsNullWhenAbsent(string memberName)
        {
            Assert.That(FindMemberAttribute(memberName, new TypeFullName("N", "MyAttribute")), Is.Null);
        }

        private static AttributeSyntax? FindMemberAttribute(string memberName, TypeFullName name)
        {
            CSharpCompilation compilation = TestCompilation.Compile(AttributeSource);
            SyntaxTree tree = compilation.SyntaxTrees.Single();
            MemberDeclarationSyntax member = tree.GetRoot()
                .DescendantNodes()
                .OfType<MemberDeclarationSyntax>()
                .Single(m => NameOf(m) == memberName);

            return SourceGenUtil.FindNamedAttributeSyntax(compilation.GetSemanticModel(tree), member, name);

            static string? NameOf(MemberDeclarationSyntax member) => member switch
            {
                BaseTypeDeclarationSyntax type => type.Identifier.Text,
                DelegateDeclarationSyntax @delegate => @delegate.Identifier.Text,
                MethodDeclarationSyntax method => method.Identifier.Text,
                PropertyDeclarationSyntax property => property.Identifier.Text,
                _ => null,
            };
        }

        [TestCase("Positional", "a", 1, "1")]
        [TestCase("Positional", "b", 2, "2")]
        [TestCase("Named", "a", 1, "a: 1")]
        [TestCase("Named", "b", 2, "b: 2")]
        [TestCase("InPosition", "a", 1, "a: 1")]
        [TestCase("InPosition", "b", 2, "2")]
        [TestCase("Omitted", "a", 1, "1")]
        [TestCase("Omitted", "b", 5, null)]
        [TestCase("WithProperty", "a", 1, "1")]
        [TestCase("WithProperty", "b", 5, null)]
        public void TryGetConstructorArgument_FindsValueAndSyntax(
            string className, string paramName, int value, string? syntax)
        {
            AttributeData attribute = GetArgumentAttribute(className);
            IParameterSymbol parameter = attribute.AttributeConstructor!.Parameters.Single(p => p.Name == paramName);

            bool byName = SourceGenUtil.TryGetConstructorArgument(
                attribute, paramName, out TypedConstant nameValue, out AttributeArgumentSyntax? nameSyntax);
            bool bySymbol = SourceGenUtil.TryGetConstructorArgument(
                attribute, parameter, out TypedConstant symbolValue, out AttributeArgumentSyntax? symbolSyntax);

            Assert.That(byName, Is.True);
            Assert.That(nameValue.Value, Is.EqualTo(value));
            Assert.That(nameSyntax?.ToString(), Is.EqualTo(syntax));

            Assert.That(bySymbol, Is.True);
            Assert.That(symbolValue.Value, Is.EqualTo(value));
            Assert.That(symbolSyntax?.ToString(), Is.EqualTo(syntax));
        }

        [TestCase("Positional", "c")]
        [TestCase("Positional", "s")]
        [TestCase("Positional", "P")]
        [TestCase("OtherConstructor", "a")]
        public void TryGetConstructorArgument_IsFalseForUnknownName(string className, string paramName)
        {
            bool found = SourceGenUtil.TryGetConstructorArgument(
                GetArgumentAttribute(className), paramName, out TypedConstant value, out AttributeArgumentSyntax? syntax);

            Assert.That(found, Is.False);
            Assert.That(value.IsNull, Is.True);
            Assert.That(syntax, Is.Null);
        }

        [Test]
        public void TryGetConstructorArgument_IsFalseForOtherConstructorsParameter()
        {
            IParameterSymbol s = GetArgumentAttribute("OtherConstructor").AttributeConstructor!.Parameters.Single();

            bool found = SourceGenUtil.TryGetConstructorArgument(
                GetArgumentAttribute("Positional"), s, out _, out AttributeArgumentSyntax? syntax);

            Assert.That(found, Is.False);
            Assert.That(syntax, Is.Null);
        }

        [TestCase("Unbound")]
        [TestCase("Missing")]
        [TestCase("WrongType")]
        [TestCase("TooMany")]
        public void TryGetConstructorArgument_IsFalseWhenArgumentsHaveErrors(string className)
        {
            CSharpCompilation compilation = TestCompilation.Compile(BadArgumentSource, allowErrors: true);

            bool found = SourceGenUtil.TryGetConstructorArgument(
                GetAttribute(compilation, className), "a", out _, out AttributeArgumentSyntax? syntax);

            Assert.That(found, Is.False);
            Assert.That(syntax, Is.Null);
        }
    }
}
