using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JakePerry.SourceGen.Tests
{
    internal sealed class NamespaceEqualityComparerTests
    {
        private const string Source = """
            namespace A.B { public class T { } }
            namespace AB { public class U { } }
            namespace B { public class V { } }
            namespace System.Shared { public class W { } }
            """;

        private static CSharpCompilation? s_compilation;

        private static NamespaceEqualityComparer Comparer => NamespaceEqualityComparer.Instance;

        private static CSharpCompilation Compilation()
            => s_compilation ??= TestCompilation.Compile(Source);

        private static INamespaceSymbol GetNamespace(string name)
            => TestCompilation.GetNamespace(Compilation(), name);

        // 'System' as the source type's assembly declares it, as the compilation merges it with
        // corlib's, and as corlib declares it. Three different symbols for one namespace.
        private static INamespaceSymbol SystemFromSource()
            => TestCompilation.GetNamedType(Compilation(), "System.Shared.W").ContainingNamespace.ContainingNamespace;

        private static INamespaceSymbol SystemMerged() => GetNamespace("System");

        private static INamespaceSymbol SystemFromCorlib()
            => Compilation().GetSpecialType(SpecialType.System_Object).ContainingNamespace;

        // "" is the global namespace.
        [TestCase("A.B", "A.B", true)]
        [TestCase("A", "A", true)]
        [TestCase("", "", true)]
        [TestCase("A.B", "AB", false)]
        [TestCase("A.B", "B", false)]
        [TestCase("A.B", "A", false)]
        [TestCase("A", "", false)]
        public void Equals_ComparesEachPartOfTheName(string x, string y, bool expected)
        {
            INamespaceSymbol a = GetNamespace(x);
            INamespaceSymbol b = GetNamespace(y);

            Assert.That(Comparer.Equals(a, b), Is.EqualTo(expected));
            Assert.That(Comparer.Equals(b, a), Is.EqualTo(expected));
        }

        [Test]
        public void Equals_IsTrueForTheSameNamespaceFromDifferentAssemblies()
        {
            INamespaceSymbol fromSource = SystemFromSource();
            INamespaceSymbol merged = SystemMerged();
            INamespaceSymbol fromCorlib = SystemFromCorlib();

            // Why the comparer exists: the default comparer sees different namespaces.
            Assert.That(SymbolEqualityComparer.Default.Equals(fromSource, merged), Is.False);
            Assert.That(SymbolEqualityComparer.Default.Equals(fromSource, fromCorlib), Is.False);

            Assert.That(Comparer.Equals(fromSource, merged), Is.True);
            Assert.That(Comparer.Equals(fromSource, fromCorlib), Is.True);
            Assert.That(Comparer.Equals(merged, fromCorlib), Is.True);
        }

        [Test]
        public void GetHashCode_IsEqualForTheSameNamespaceFromDifferentAssemblies()
        {
            int hash = Comparer.GetHashCode(SystemFromSource());

            Assert.That(Comparer.GetHashCode(SystemMerged()), Is.EqualTo(hash));
            Assert.That(Comparer.GetHashCode(SystemFromCorlib()), Is.EqualTo(hash));
        }

        [Test]
        public void GetHashCode_IsEqualForGlobalNamespaces()
        {
            INamespaceSymbol merged = Compilation().GlobalNamespace;
            INamespaceSymbol fromSource = TestCompilation.GetNamedType(Compilation(), "B.V").ContainingNamespace.ContainingNamespace;
            INamespaceSymbol fromCorlib = SystemFromCorlib().ContainingNamespace;

            Assert.That(Comparer.Equals(merged, fromSource), Is.True);
            Assert.That(Comparer.Equals(merged, fromCorlib), Is.True);
            Assert.That(Comparer.GetHashCode(fromSource), Is.EqualTo(Comparer.GetHashCode(merged)));
            Assert.That(Comparer.GetHashCode(fromCorlib), Is.EqualTo(Comparer.GetHashCode(merged)));
        }

        [Test]
        public void Equals_HandlesNull()
        {
            INamespaceSymbol a = GetNamespace("A");

            Assert.That(Comparer.Equals(null, null), Is.True);
            Assert.That(Comparer.Equals(a, null), Is.False);
            Assert.That(Comparer.Equals(null, a), Is.False);
            Assert.That(() => Comparer.GetHashCode(null), Throws.Nothing);
        }

        [Test]
        public void HashSet_FindsTheSameNamespaceFromAnotherAssembly()
        {
            // RS1024 wants SymbolEqualityComparer for any collection of symbols. Comparing by name
            // instead is the point here.
#pragma warning disable RS1024
            HashSet<INamespaceSymbol> set = new(Comparer) { SystemMerged() };
#pragma warning restore RS1024

            Assert.That(set.Contains(SystemFromSource()), Is.True);
            Assert.That(set.Contains(SystemFromCorlib()), Is.True);
            Assert.That(set.Contains(GetNamespace("System.Shared")), Is.False);
        }
    }
}
