using Microsoft.CodeAnalysis.Text;
using System;

namespace JakePerry.SourceGen
{
    // TODO: Move this out to a common package, it will be useful for future projects
    public static class CodeAnalysisExtensions
    {
        public static ReadOnlySpan<char> AsSpan(this string str, TextSpan textSpan)
        {
            _ = str ?? throw new ArgumentNullException(nameof(str));

            if (textSpan.Length == 0) return string.Empty.AsSpan();
            return str.AsSpan(textSpan.Start, textSpan.Length);
        }
    }
}
