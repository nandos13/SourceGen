using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JakePerry.SourceGen.Tests
{
    internal sealed class TypeDeclarationKindTests
    {
        private const string Source = """
            namespace N
            {
                public class C { }
                public static class SC { }
                public struct S { }
                public readonly ref struct RRS { }
                public record R;
                public record class RC;
                public record struct RS;
                public interface I { }
                public enum E { }
                public delegate void D();
            }
            """;

        private static CSharpCompilation? s_compilation;

        private static INamedTypeSymbol GetSymbol(string metadataName)
        {
            s_compilation ??= TestCompilation.Compile(Source);
            return TestCompilation.GetNamedType(s_compilation, metadataName);
        }

        private static IEnumerable<TestCaseData> StaticValues()
        {
            yield return Value(TypeDeclarationKind.Unknown, TypeKind.Unknown, false, false, "", "Unknown");
            yield return Value(TypeDeclarationKind.Class, TypeKind.Class, false, true, "class", "Class");
            yield return Value(TypeDeclarationKind.Struct, TypeKind.Struct, false, true, "struct", "Struct");
            yield return Value(TypeDeclarationKind.Record, TypeKind.Class, true, true, "record", "Record");
            yield return Value(TypeDeclarationKind.RecordStruct, TypeKind.Struct, true, true, "record struct", "RecordStruct");
            yield return Value(TypeDeclarationKind.Interface, TypeKind.Interface, false, true, "interface", "Interface");

            static TestCaseData Value(
                TypeDeclarationKind kind, TypeKind typeKind, bool isRecord, bool isKnown, string keyword, string label)
            {
                return new TestCaseData(kind, typeKind, isRecord, isKnown, keyword).SetArgDisplayNames(label);
            }
        }

        [TestCaseSource(nameof(StaticValues))]
        public void StaticValue_DescribesItsKind(
            TypeDeclarationKind kind, TypeKind typeKind, bool isRecord, bool isKnown, string keyword)
        {
            Assert.That(kind.Kind, Is.EqualTo(typeKind));
            Assert.That(kind.IsRecordType, Is.EqualTo(isRecord));
            Assert.That(kind.IsKnown, Is.EqualTo(isKnown));
            Assert.That(kind.DeclarationKeyword, Is.EqualTo(keyword));
        }

        [TestCase("N.C", "class")]
        [TestCase("N.SC", "class")]
        [TestCase("N.S", "struct")]
        [TestCase("N.RRS", "struct")]
        [TestCase("N.R", "record")]
        [TestCase("N.RC", "record")]
        [TestCase("N.RS", "record struct")]
        [TestCase("N.I", "interface")]
        [TestCase("N.E", "")]
        [TestCase("N.D", "")]
        public void GetTypeDeclarationKind_ReadsTheSymbol(string metadataName, string keyword)
        {
            INamedTypeSymbol type = GetSymbol(metadataName);

            TypeDeclarationKind kind = TypeDeclarationKind.GetTypeDeclarationKind(type);
            bool found = TypeDeclarationKind.TryGetTypeDeclarationKind(type, out TypeDeclarationKind tryKind);

            Assert.That(kind.DeclarationKeyword, Is.EqualTo(keyword));
            Assert.That(found, Is.EqualTo(keyword.Length > 0));
            Assert.That(tryKind, Is.EqualTo(kind));
        }

        [Test]
        public void GetTypeDeclarationKind_NullIsUnknown()
        {
            Assert.That(TypeDeclarationKind.GetTypeDeclarationKind(null), Is.EqualTo(TypeDeclarationKind.Unknown));
            Assert.That(TypeDeclarationKind.TryGetTypeDeclarationKind(null, out _), Is.False);
        }

        [Test]
        public void Default_IsUnknown()
        {
            TypeDeclarationKind kind = default;

            Assert.That(kind == TypeDeclarationKind.Unknown, Is.True);
            Assert.That(kind.IsKnown, Is.False);
        }

        [Test]
        public void Equality_ComparesKindAndRecord()
        {
            Assert.That(TypeDeclarationKind.Class == TypeDeclarationKind.Class, Is.True);
            Assert.That(TypeDeclarationKind.Record != TypeDeclarationKind.Class, Is.True);
            Assert.That(TypeDeclarationKind.RecordStruct != TypeDeclarationKind.Struct, Is.True);
            Assert.That(TypeDeclarationKind.Class.Equals((object)TypeDeclarationKind.Class), Is.True);
            Assert.That(TypeDeclarationKind.Class.Equals("class"), Is.False);
        }

        [Test]
        public void GetHashCode_IsEqualForEqualValues()
        {
            TypeDeclarationKind fromSymbol = TypeDeclarationKind.GetTypeDeclarationKind(GetSymbol("N.RS"));

            Assert.That(fromSymbol.GetHashCode(), Is.EqualTo(TypeDeclarationKind.RecordStruct.GetHashCode()));
        }
    }
}
