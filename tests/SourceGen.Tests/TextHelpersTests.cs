using Microsoft.CodeAnalysis.Text;
using System.Text;

namespace JakePerry.SourceGen.Tests
{
    /// <summary>
    /// <see cref="LazyTextSpan"/>, <see cref="CodeAnalysisExtensions"/> and <see cref="Extensions"/>.
    /// </summary>
    internal sealed class TextHelpersTests
    {
        [Test]
        public void LazyTextSpan_CoversTheWholeText()
        {
            LazyTextSpan span = new("abc");

            Assert.That(span.TextSpan, Is.EqualTo(new TextSpan(0, 3)));
            Assert.That(span.ToString(), Is.EqualTo("abc"));
        }

        [Test]
        public void LazyTextSpan_CoversTheGivenSpan()
        {
            LazyTextSpan span = new("abcdef", new TextSpan(1, 3));

            Assert.That(span.Text, Is.EqualTo("abcdef"));
            Assert.That(span.AsSpan().ToString(), Is.EqualTo("bcd"));
            Assert.That(span.ToString(), Is.EqualTo("bcd"));
        }

        [Test]
        public void LazyTextSpan_AcceptsEmptySpanAtTheEnd()
        {
            LazyTextSpan span = new("abc", new TextSpan(3, 0));

            Assert.That(span.ToString(), Is.Empty);
        }

        [Test]
        public void LazyTextSpan_ThrowsForNullText()
        {
            Assert.That(() => new LazyTextSpan(null!), Throws.ArgumentNullException);
            Assert.That(() => new LazyTextSpan(null!, default), Throws.ArgumentNullException);
        }

        [TestCase(4, 0)]
        [TestCase(2, 2)]
        public void LazyTextSpan_ThrowsForSpanPastTheEnd(int start, int length)
        {
            Assert.That(
                () => new LazyTextSpan("abc", new TextSpan(start, length)),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Trim_NarrowsTheSpanAndKeepsTheText()
        {
            LazyTextSpan span = new("  ab  ");

            LazyTextSpan trimmed = span.Trim();

            Assert.That(trimmed.ToString(), Is.EqualTo("ab"));
            Assert.That(trimmed.TextSpan, Is.EqualTo(new TextSpan(2, 2)));
            Assert.That(trimmed.Text, Is.SameAs(span.Text));
        }

        [Test]
        public void TrimStart_TrimsOnlyTheStart()
        {
            LazyTextSpan trimmed = new LazyTextSpan("  ab  ").TrimStart();

            Assert.That(trimmed.ToString(), Is.EqualTo("ab  "));
            Assert.That(trimmed.TextSpan, Is.EqualTo(new TextSpan(2, 4)));
        }

        [Test]
        public void TrimEnd_TrimsOnlyTheEnd()
        {
            LazyTextSpan trimmed = new LazyTextSpan("  ab  ").TrimEnd();

            Assert.That(trimmed.ToString(), Is.EqualTo("  ab"));
            Assert.That(trimmed.TextSpan, Is.EqualTo(new TextSpan(0, 4)));
        }

        [Test]
        public void Trim_StaysInsideTheSpan()
        {
            LazyTextSpan trimmed = new LazyTextSpan("x  ab  y", new TextSpan(1, 6)).Trim();

            Assert.That(trimmed.ToString(), Is.EqualTo("ab"));
            Assert.That(trimmed.TextSpan, Is.EqualTo(new TextSpan(3, 2)));
        }

        [Test]
        public void Trim_AllWhitespaceIsEmpty()
        {
            LazyTextSpan trimmed = new LazyTextSpan(" \t\n ").Trim();

            Assert.That(trimmed.ToString(), Is.Empty);
            Assert.That(trimmed.TextSpan.IsEmpty, Is.True);
        }

        [Test]
        public void Empty_IsEmpty()
        {
            Assert.That(LazyTextSpan.Empty.Text, Is.Empty);
            Assert.That(LazyTextSpan.Empty.ToString(), Is.Empty);
            Assert.That(LazyTextSpan.Empty.Trim().ToString(), Is.Empty);
        }

        [Test]
        public void AsSpan_SlicesTheText()
        {
            Assert.That("abcdef".AsSpan(new TextSpan(1, 3)).ToString(), Is.EqualTo("bcd"));
        }

        [Test]
        public void AsSpan_ZeroLengthSpanPastTheEndIsEmpty()
        {
            Assert.That("abc".AsSpan(new TextSpan(10, 0)).IsEmpty, Is.True);
        }

        [Test]
        public void AsSpan_ThrowsForNullText()
        {
            Assert.That(
                () => CodeAnalysisExtensions.AsSpan(null!, new TextSpan(0, 1)).ToString(),
                Throws.ArgumentNullException);
        }

        [Test]
        public void AsSpan_ThrowsForSpanPastTheEnd()
        {
            Assert.That(
                () => "abc".AsSpan(new TextSpan(2, 5)).ToString(),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        // On net10.0 'sb.Append(span)' binds to StringBuilder's own method, so the netstandard2.0
        // shim is called by name here.
        [Test]
        public void Append_AppendsTheSpan()
        {
            StringBuilder sb = new("x");

            StringBuilder result = Extensions.Append(sb, "abc".AsSpan());

            Assert.That(sb.ToString(), Is.EqualTo("xabc"));
            Assert.That(result, Is.SameAs(sb));
        }

        [Test]
        public void Append_EmptySpanAddsNothing()
        {
            StringBuilder sb = new("x");

            Extensions.Append(sb, ReadOnlySpan<char>.Empty);

            Assert.That(sb.ToString(), Is.EqualTo("x"));
        }

        [Test]
        public void Substring_TakesTheTextSpan()
        {
            Assert.That(Extensions.Substring("abcdef", new TextSpan(2, 3)), Is.EqualTo("cde"));
        }
    }
}
