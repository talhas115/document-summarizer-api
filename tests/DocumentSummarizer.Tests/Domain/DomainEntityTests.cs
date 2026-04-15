using DocumentSummarizer.Domain.Entities;
using DocumentSummarizer.Domain.Exceptions;
using FluentAssertions;

namespace DocumentSummarizer.Tests.Domain;

public sealed class DocumentEntityTests
{
    [Fact]
    public void Create_WithValidContent_AssignsNewGuidAndTimestamp()
    {
        var before = DateTime.UtcNow;
        var doc = Document.Create("Some valid text");
        var after = DateTime.UtcNow;

        doc.Id.Should().NotBe(Guid.Empty);
        doc.RawContent.Should().Be("Some valid text");
        doc.CreatedAtUtc.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithNullOrEmptyContent_ThrowsDomainException(string? input)
    {
        var act = () => Document.Create(input!);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_CalledTwice_ProducesDifferentIds()
    {
        var doc1 = Document.Create("text one");
        var doc2 = Document.Create("text two");

        doc1.Id.Should().NotBe(doc2.Id);
    }
}

public sealed class SummaryResultTests
{
    [Fact]
    public void CreateSuccess_SetsIsGracefulFallbackFalse()
    {
        var docId = Guid.NewGuid();
        var result = SummaryResult.CreateSuccess(docId, "A good summary.");

        result.DocumentId.Should().Be(docId);
        result.SummaryText.Should().Be("A good summary.");
        result.IsGracefulFallback.Should().BeFalse();
        result.Id.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void CreateFallback_SetsIsGracefulFallbackTrue()
    {
        var docId = Guid.NewGuid();
        var result = SummaryResult.CreateFallback(docId, "Service unavailable.");

        result.IsGracefulFallback.Should().BeTrue();
        result.SummaryText.Should().Be("Service unavailable.");
    }

    [Fact]
    public void GeneratedAtUtc_IsSetCloseToNow()
    {
        var before = DateTime.UtcNow;
        var result = SummaryResult.CreateSuccess(Guid.NewGuid(), "text");
        var after = DateTime.UtcNow;

        result.GeneratedAtUtc.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }
}
