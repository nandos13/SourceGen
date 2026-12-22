#nullable enable

using Microsoft.CodeAnalysis.Text;
using System;
using System.Text;

namespace JakePerry.SourceGen
{
    internal static class Extensions
    {
        // Don't have access to this overload in netstandard2.0
        public static StringBuilder Append(this StringBuilder sb, ReadOnlySpan<char> span)
        {
            sb.EnsureCapacity(sb.Length + span.Length);
            foreach (char c in span)
            {
                sb.Append(c);
            }
            return sb;
        }

        public static string Substring(this string s, TextSpan span)
            => s.Substring(span.Start, span.Length);
    }
}
