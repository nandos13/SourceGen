using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JakePerry.SourceGen.Tests
{
    internal sealed class TypeFullNameTests
    {
        private const string Source = """
            public class Global { }

            namespace A.B
            {
                public class Outer
                {
                    public class Inner<T>
                    {
                        public class Deep { }
                    }
                }

                public struct Gen<T1, T2> { }
            }

            namespace X
            {
                namespace Y
                {
                    public class Z { }
                }
            }
            """;

        private static CSharpCompilation? s_compilation;

        private static INamedTypeSymbol GetSymbol(string metadataName)
        {
            s_compilation ??= TestCompilation.Compile(Source);
            return TestCompilation.GetNamedType(s_compilation, metadataName);
        }

        [TestCase("Global", "", "", "Global")]
        [TestCase("A.B.Outer", "A.B", "", "Outer")]
        [TestCase("A.B.Outer+Inner`1", "A.B", "Outer", "Inner`1")]
        [TestCase("A.B.Outer+Inner`1+Deep", "A.B", "Outer+Inner`1", "Deep")]
        [TestCase("A.B.Gen`2", "A.B", "", "Gen`2")]
        [TestCase("X.Y.Z", "X.Y", "", "Z")]
        public void Constructor_ReadsEachPartFromSymbol(
            string metadataName, string @namespace, string containingTypes, string name)
        {
            TypeFullName fullName = new(GetSymbol(metadataName));

            Assert.That(fullName.Namespace, Is.EqualTo(@namespace));
            Assert.That(fullName.ContainingTypes, Is.EqualTo(containingTypes));
            Assert.That(fullName.Name, Is.EqualTo(name));
            Assert.That(fullName.HasNamespace, Is.EqualTo(@namespace.Length > 0));
            Assert.That(fullName.HasContainingTypes, Is.EqualTo(containingTypes.Length > 0));
            Assert.That(fullName.ToString(), Is.EqualTo(metadataName));
        }

        [TestCase("Global", "", "", "Global")]
        [TestCase("A.B.Outer", "A.B", "", "Outer")]
        [TestCase("A.B.Outer+Inner`1", "A.B", "Outer", "Inner`1")]
        [TestCase("A.B.Outer+Inner`1+Deep", "A.B", "Outer+Inner`1", "Deep")]
        [TestCase("X.Y.Z", "X.Y", "", "Z")]
        public void Match_IsTrueForTheSameType(
            string metadataName, string @namespace, string containingTypes, string name)
        {
            INamedTypeSymbol symbol = GetSymbol(metadataName);
            TypeFullName fullName = new(@namespace, containingTypes, name);

            Assert.That(fullName.Match(symbol), Is.True);
            Assert.That(fullName == new TypeFullName(symbol), Is.True);
        }

        [TestCase("B", "Outer+Inner`1", "Deep")]
        [TestCase("XA.B", "Outer+Inner`1", "Deep")]
        [TestCase("A.B.C", "Outer+Inner`1", "Deep")]
        [TestCase("", "Outer+Inner`1", "Deep")]
        [TestCase("A+B", "Outer+Inner`1", "Deep")]
        [TestCase("A.B", "Inner`1", "Deep")]
        [TestCase("A.B", "XOuter+Inner`1", "Deep")]
        [TestCase("A.B", "Outer.Inner`1", "Deep")]
        [TestCase("A.B", "Outer+Inner`1+Deep", "Deep")]
        [TestCase("A.B", "Outer+Inner", "Deep")]
        [TestCase("A.B", null, "Deep")]
        [TestCase("A.B", "Outer+Inner`1", "Deep2")]
        [TestCase("A.B", "Outer+Inner`1", "deep")]
        public void Match_IsFalseForLookalike(string @namespace, string? containingTypes, string name)
        {
            INamedTypeSymbol symbol = GetSymbol("A.B.Outer+Inner`1+Deep");
            TypeFullName fullName = new(@namespace, containingTypes, name);

            Assert.That(fullName.Match(symbol), Is.False);
            Assert.That(fullName == new TypeFullName(symbol), Is.False);
        }

        [TestCase("A", null, "Global")]
        [TestCase("", "Outer", "Global")]
        public void Match_IsFalseForGlobalTypeLookalike(string @namespace, string? containingTypes, string name)
        {
            TypeFullName fullName = new(@namespace, containingTypes, name);

            Assert.That(fullName.Match(GetSymbol("Global")), Is.False);
        }

        [TestCase(typeof(int))]
        [TestCase(typeof(List<>))]
        [TestCase(typeof(Nullable<>))]
        [TestCase(typeof(KeyValuePair<,>))]
        [TestCase(typeof(Dictionary<,>.Enumerator))]
        [TestCase(typeof(Environment.SpecialFolder))]
        public void ToString_MatchesRuntimeFullName(Type type)
        {
            CSharpCompilation compilation = TestCompilation.Compile("");
            INamedTypeSymbol symbol = TestCompilation.GetNamedType(compilation, type.FullName!);

            TypeFullName fullName = new(symbol);

            Assert.That(fullName.ToString(), Is.EqualTo(type.FullName));
            Assert.That(fullName.Match(symbol), Is.True);
        }

        [TestCase("Ns", "A+B", "C", "Ns.A+B+C")]
        [TestCase("Ns", null, "C", "Ns.C")]
        [TestCase(null, "A", "C", "A+C")]
        [TestCase(null, null, "C", "C")]
        public void ToString_JoinsEachPart(string? @namespace, string? containingTypes, string name, string expected)
        {
            Assert.That(new TypeFullName(@namespace, containingTypes, name).ToString(), Is.EqualTo(expected));
        }

        [Test]
        public void Equals_TreatsNullAndEmptyAlike()
        {
            TypeFullName withNulls = new(null, null, "N");
            TypeFullName withEmpty = new("", "", "N");

            Assert.That(withNulls == withEmpty, Is.True);
            Assert.That(withNulls.GetHashCode(), Is.EqualTo(withEmpty.GetHashCode()));
        }

        [Test]
        public void Equals_ComparesEachPartOrdinally()
        {
            TypeFullName name = new("A", "X", "N");

            Assert.That(name == new TypeFullName("A", "X", "N"), Is.True);
            Assert.That(name != new TypeFullName("B", "X", "N"), Is.True);
            Assert.That(name != new TypeFullName("A", "Y", "N"), Is.True);
            Assert.That(name != new TypeFullName("A", "X", "M"), Is.True);
            Assert.That(name != new TypeFullName("a", "X", "N"), Is.True);
        }

        [Test]
        public void Equals_Object()
        {
            TypeFullName name = new("A", "N");

            Assert.That(name.Equals((object)new TypeFullName("A", "N")), Is.True);
            Assert.That(name.Equals("A.N"), Is.False);
            Assert.That(name.Equals(null), Is.False);
        }

        [Test]
        public void TwoPartConstructor_HasNoContainingTypes()
        {
            Assert.That(new TypeFullName("A", "N"), Is.EqualTo(new TypeFullName("A", null, "N")));
        }
    }
}
