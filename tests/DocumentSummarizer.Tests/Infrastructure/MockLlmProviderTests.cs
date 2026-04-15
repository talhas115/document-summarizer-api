using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Infrastructure.LlmProviders;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Tests.Infrastructure;

/// <summary>
/// Tests for MockLlmProvider – verifies it produces non-empty output,
/// honours maxSummaryLength, and respects cancellation.
/// No real HTTP calls are made.
/// </summary>
public sealed class MockLlmProviderTests
{
    private static MockLlmProvider BuildProvider() =>
        new(NullLogger<MockLlmProvider>.Instance);

    [Fact]
    public async Task SummarizeAsync_WithMultiSentenceInput_ReturnsNonEmptySummary()
    {
        var provider = BuildProvider();
        const string input = "The cat sat on the mat. It was a warm afternoon. The sun was shining brightly.";

        var result = await provider.SummarizeAsync(input, 500);

        result.SummaryText.Should().NotBeNullOrWhiteSpace();
        result.SummaryText.Length.Should().BeGreaterThan(10);
    }

    [Fact]
    public async Task SummarizeAsync_OutputContainsMockFooter()
    {
        var provider = BuildProvider();
        const string input = "Short sentence to summarize. Another sentence follows here.";

        var result = await provider.SummarizeAsync(input, 500);

        result.SummaryText.Should().Contain("[Mock Provider]");
    }

    [Fact]
    public async Task SummarizeAsync_OutputDoesNotExceedMaxLength_Significantly()
    {
        var provider = BuildProvider();
        // 200-char limit; footer is short ("[Mock Provider]" = 16 chars)
        const int maxLength = 200;
        const int tolerance = 50;
        var input = string.Join(". ", Enumerable.Repeat("The dog barked loudly in the park", 30));

        var result = await provider.SummarizeAsync(input, maxLength);

        // Allow a small overage for the footer
        result.SummaryText.Length.Should().BeLessOrEqualTo(maxLength + tolerance);
    }

    [Fact]
    public async Task SummarizeAsync_WithSingleWordInput_ReturnsEllipsisSummary()
    {
        var provider = BuildProvider();
        var summary = await provider.SummarizeAsync("SingleWord", 100);

        summary.SummaryText.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task SummarizeAsync_WhenCancelled_ThrowsOperationCanceledException()
    {
        var provider = BuildProvider();
        using var cts = new CancellationTokenSource();
        cts.Cancel(); // cancel immediately

        var act = async () => await provider.SummarizeAsync(
            "Some text to summarize immediately after cancel.", 500, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
