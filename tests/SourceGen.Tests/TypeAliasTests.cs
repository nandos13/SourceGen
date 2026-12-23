namespace JakePerry.SourceGen.Tests
{
    internal sealed class TypeAliasTests
    {
        private static readonly string[] s_names =
        {
            "bool", "byte", "sbyte", "char", "decimal", "double", "float", "int", "uint",
            "nint", "nuint", "long", "ulong", "short", "ushort", "object", "string",
        };

        [Test]
        public void All_ListsEveryAliasInOrder()
        {
            Assert.That(TypeAlias.All.Select(alias => alias.Name), Is.EqualTo(s_names));
        }

        [TestCaseSource(nameof(s_names))]
        public void Match_FindsTheAlias(string name)
        {
            Assert.That(TypeAlias.Match(name, out TypeAlias alias), Is.True);
            Assert.That(alias.Name, Is.EqualTo(name));
            Assert.That(alias.IsValid, Is.True);
        }

        [TestCase("Int32")]
        [TestCase("INT")]
        [TestCase("int ")]
        [TestCase("")]
        [TestCase("void")]
        [TestCase("var")]
        [TestCase("dynamic")]
        public void Match_IsFalseForAnythingElse(string name)
        {
            Assert.That(TypeAlias.Match(name, out TypeAlias alias), Is.False);
            Assert.That(alias.IsValid, Is.False);
        }

        [Test]
        public void Default_IsNotValid()
        {
            TypeAlias alias = default;

            Assert.That(alias.IsValid, Is.False);
        }

        [Test]
        public void AsSpan_IsTheName()
        {
            Assert.That(TypeAlias.Ulong.AsSpan().ToString(), Is.EqualTo("ulong"));
        }
    }
}
