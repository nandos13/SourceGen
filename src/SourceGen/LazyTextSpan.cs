#nullable enable

using Microsoft.CodeAnalysis.Text;
using System;

namespace JakePerry.SourceGen
{
    /// <summary>
    /// Pairs a string of text &amp; a <see cref="Microsoft.CodeAnalysis.Text.TextSpan"/>.
    /// </summary>
    internal readonly struct LazyTextSpan
    {
        public string Text { get; }

        public TextSpan TextSpan { get; }

        public static LazyTextSpan Empty => new(string.Empty, default);

        public readonly ReadOnlySpan<char> AsSpan() => Text.AsSpan(TextSpan);

        public readonly LazyTextSpan Trim() => TrimStart().TrimEnd();

        public readonly LazyTextSpan TrimStart()
        {
            int start = TextSpan.Start;
            int end = TextSpan.End;

            while (start < end && char.IsWhiteSpace(Text[start]))
            {
                start++;
            }

            return new(TextSpan.FromBounds(start, end), Text);
        }

        public readonly LazyTextSpan TrimEnd()
        {
            int start = TextSpan.Start;
            int end = TextSpan.End;

            while (end > start && char.IsWhiteSpace(Text[end - 1]))
            {
                end--;
            }

            return new(TextSpan.FromBounds(start, end), Text);
        }

        private LazyTextSpan(TextSpan textSpan, string text)
        {
            Text = text;
            TextSpan = textSpan;
        }

        public LazyTextSpan(string text, TextSpan textSpan)
        {
            _ = text ?? throw new ArgumentNullException(nameof(text));

            if (textSpan.Start > text.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(textSpan), "Start out of range");
            }

            if (textSpan.Start + textSpan.Length > text.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(textSpan), "Length out of range");
            }

            Text = text;
            TextSpan = textSpan;
        }

        public LazyTextSpan(string text)
        {
            _ = text ?? throw new ArgumentNullException(nameof(text));

            TextSpan textSpan = new(0, text.Length);
            this = new(text, textSpan);
        }

        public override string ToString() => this.AsSpan().ToString();
    }
}
