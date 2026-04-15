using DocumentSummarizer.Domain.Exceptions;
using DocumentSummarizer.Domain.ValueObjects;
using FluentAssertions;

namespace DocumentSummarizer.Tests.Domain;

public sealed class DocumentContentTests
{
    // ── From() – happy path ──────────────────────────────────────────────────

    [Fact]
    public void From_WhenGivenNormalText_ReturnsTrimmedValue()
    {
        var content = DocumentContent.From("  Hello World  ");

        content.Value.Should().Be("Hello World");
        content.WasTruncated.Should().BeFalse();
    }

    [Fact]
    public void From_NormalizesWindowsLineEndings()
    {
        var content = DocumentContent.From("Line1\r\nLine2\rLine3");

        content.Value.Should().Be("Line1\nLine2\nLine3");
        content.WasTruncated.Should().BeFalse();
    }

    [Fact]
    public void From_RemovesNullBytes()
    {
        var content = DocumentContent.From("Hello\0World");

        content.Value.Should().Be("HelloWorld");
    }

    // ── Truncation ───────────────────────────────────────────────────────────

    [Fact]
    public void From_WhenInputExceedsMaxLength_TruncatesAtWordBoundary()
    {
        // Build a string that is 50 chars with a space at position 29
        // "AAAAAAAAAAAAAAAAAAAAAAAAAAAA BBBBBBBBBBBBBBBBBBBBB" (29 + 1 + 20 = 50)
        var longText = new string('A', 29) + " " + new string('B', 20);
        var content = DocumentContent.From(longText, maxLength: 35);

        content.WasTruncated.Should().BeTrue();
        // Should cut at the word boundary before position 35 (i.e. at the space = 29)
        content.Value.Length.Should().BeLessOrEqualTo(35);
        content.Value.Should().NotContain("B"); // Bs are beyond the word boundary
    }

    [Fact]
    public void From_WhenInputEqualsMaxLength_DoesNotTruncate()
    {
        var text = new string('x', 100);
        var content = DocumentContent.From(text, maxLength: 100);

        content.WasTruncated.Should().BeFalse();
        content.Value.Length.Should().Be(100);
    }

    // ── Null / empty guards ──────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void From_WhenInputIsNullOrWhitespace_ThrowsDomainException(string? input)
    {
        var act = () => DocumentContent.From(input!);

        act.Should().Throw<DomainException>()
           .WithMessage("*cannot be null or whitespace*");
    }

    // ── Equality ─────────────────────────────────────────────────────────────

    [Fact]
    public void TwoContentsWithSameValue_AreEqual()
    {
        var a = DocumentContent.From("The quick brown fox");
        var b = DocumentContent.From("The quick brown fox");

        a.Should().Be(b);
        a.GetHashCode().Should().Be(b.GetHashCode());
    }

    [Fact]
    public void TwoContentsWithDifferentValues_AreNotEqual()
    {
        var a = DocumentContent.From("Fox");
        var b = DocumentContent.From("Dog");

        a.Should().NotBe(b);
    }

    [Fact]
    public void ToString_ReturnsValue()
    {
        var content = DocumentContent.From("Hello");

        content.ToString().Should().Be("Hello");
    }
}
