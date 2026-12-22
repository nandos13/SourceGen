using Microsoft.CodeAnalysis.Text;
using System;
using System.Text;

namespace JakePerry.SourceGen
{
    internal static class Extensions
    {
        // Don't have access to this overload in the current version required for Unity code generators
        public static unsafe StringBuilder Append(this StringBuilder sb, ReadOnlySpan<char> span)
        {
            fixed (char* ptr = span)
            {
                sb.Append(ptr, span.Length);
            }
            return sb;
        }

        public static string Substring(this string s, TextSpan span)
            => s.Substring(span.Start, span.Length);
    }
}
