#nullable enable

using Microsoft.CodeAnalysis.Text;
using System;

namespace JakePerry.SourceGen
{
    internal static class CodeAnalysisExtensions
    {
        public static ReadOnlySpan<char> AsSpan(this string str, TextSpan textSpan)
        {
            _ = str ?? throw new ArgumentNullException(nameof(str));

            if (textSpan.Length == 0) return string.Empty.AsSpan();
            return str.AsSpan(textSpan.Start, textSpan.Length);
        }
    }
}
