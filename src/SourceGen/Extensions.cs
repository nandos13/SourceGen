#nullable enable

using Microsoft.CodeAnalysis.Text;
using System;
using System.Text;

namespace JakePerry.SourceGen
{
    internal static class Extensions
    {
        public static StringBuilder Append(this StringBuilder sb, LazyTextSpan span)
        {
            TextSpan ts = span.TextSpan;
            sb.Append(span.Text, ts.Start, ts.Length);

            return sb;
        }

        public static string Substring(this string s, TextSpan span)
            => s.Substring(span.Start, span.Length);
    }
}
