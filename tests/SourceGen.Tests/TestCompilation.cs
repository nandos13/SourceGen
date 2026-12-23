using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JakePerry.SourceGen.Tests
{
    /// <summary>
    /// Builds small Roslyn compilations for tests that need symbols or a semantic model.
    /// </summary>
    internal static class TestCompilation
    {
        private static readonly MetadataReference s_corlib =
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location);

        // C# 10 for 'record struct'. Consumers' own code may be any version.
        public static CSharpParseOptions ParseOptions { get; } = new(LanguageVersion.CSharp10);

        public static CSharpCompilation Compile(string source, bool allowErrors = false)
            => Compile(new[] { source }, allowErrors);

        /// <summary>
        /// Compiles <paramref name="sources"/> against the runtime's core library only.
        /// Unless <paramref name="allowErrors"/> is set, fails the test if the compilation has errors.
        /// </summary>
        public static CSharpCompilation Compile(string[] sources, bool allowErrors = false)
        {
            SyntaxTree[] trees = sources
                .Select(source => CSharpSyntaxTree.ParseText(source, ParseOptions))
                .ToArray();

            CSharpCompilationOptions options = new(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                allowUnsafe: true);

            CSharpCompilation compilation = CSharpCompilation.Create(
                "TestAssembly", trees, new[] { s_corlib }, options);

            if (!allowErrors)
            {
                Diagnostic[] errors = compilation.GetDiagnostics()
                    .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    .ToArray();

                Assert.That(errors, Is.Empty, "The test source doesn't compile");
            }

            return compilation;
        }

        public static INamedTypeSymbol GetNamedType(Compilation compilation, string metadataName)
        {
            INamedTypeSymbol? type = compilation.GetTypeByMetadataName(metadataName);
            Assert.That(type, Is.Not.Null, metadataName);
            return type!;
        }
    }
}
