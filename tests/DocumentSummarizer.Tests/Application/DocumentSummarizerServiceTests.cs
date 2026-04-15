using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.DTOs;
using DocumentSummarizer.Application.Exceptions;
using DocumentSummarizer.Application.Interfaces;
using DocumentSummarizer.Application.UseCases;
using DocumentSummarizer.Domain.Entities;
using DocumentSummarizer.Domain.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace DocumentSummarizer.Tests.Application;

/// <summary>
/// Tests for <see cref="DocumentSummarizerService"/> – the core use-case class.
/// All external dependencies (ILlmProvider, ISummaryCache) are mocked with Moq.
/// </summary>
public sealed class DocumentSummarizerServiceTests
{
    // ── Shared test infrastructure ───────────────────────────────────────────

    private readonly Mock<ILlmProvider> _providerMock = new(MockBehavior.Strict);
    private readonly Mock<ISummaryCache> _cacheMock = new(MockBehavior.Strict);

    private IDocumentSummarizerService BuildService(
        SummarizerOptions? opts = null)
    {
        var options = Options.Create(opts ?? new SummarizerOptions
        {
            MaxSummaryLength = 500,
            MaxInputLength = 50_000,
            MinAbsoluteSummaryLength = 20,
            MinSummaryRatio = 0.01,
            TimeoutSeconds = 30,
            CacheTtlMinutes = 60
        });

        return new DocumentSummarizerService(
            _providerMock.Object,
            _cacheMock.Object,
            NullLogger<DocumentSummarizerService>.Instance,
            options);
    }

    // ── Happy path ───────────────────────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_WithValidRawText_ReturnsSuccessSummary()
    {
        // Arrange
        const string input = "The quick brown fox jumps over the lazy dog. This is a test document.";
        const string expectedSummary = "A concise summary of the fox document.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        _providerMock.Setup(p => p.SummarizeAsync(input, 500, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse(expectedSummary, 1.0, 10));

        _cacheMock.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<SummaryResult>(), It.IsAny<CancellationToken>()))
                  .Returns(Task.CompletedTask);

        var svc = BuildService();

        // Act
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        // Assert
        result.Summary.Should().Be(expectedSummary);
        result.IsGracefulFallback.Should().BeFalse();
        result.DocumentId.Should().NotBe(Guid.Empty);
        result.SummaryId.Should().NotBe(Guid.Empty);
        result.GeneratedAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task SummarizeAsync_WithFileContent_UsesFileContentWhenRawTextAbsent()
    {
        const string fileText = "File content sentence one. File content sentence two.";
        const string summary = "Summary from file content from mock provider.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);
        _providerMock.Setup(p => p.SummarizeAsync(fileText, 500, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse(summary, 1.0, 10));
        _cacheMock.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<SummaryResult>(), It.IsAny<CancellationToken>()))
                  .Returns(Task.CompletedTask);

        var svc = BuildService();

        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { FileContent = fileText });

        result.Summary.Should().Be(summary);
        result.IsGracefulFallback.Should().BeFalse();
    }

    [Fact]
    public async Task SummarizeAsync_RawTextTakesPrecedenceOverFileContent()
    {
        const string rawText = "Raw text content that is authoritative.";
        const string summary = "Summary of raw text content is authoritative.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        // Provider must be called with rawText, NOT fileContent
        _providerMock.Setup(p => p.SummarizeAsync(rawText, 500, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse(summary, 1.0, 10));
        _cacheMock.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<SummaryResult>(), It.IsAny<CancellationToken>()))
                  .Returns(Task.CompletedTask);

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest
        {
            RawText = rawText,
            FileContent = "This should be ignored."
        });

        result.Summary.Should().Be(summary);
        _providerMock.Verify(p => p.SummarizeAsync(rawText, 500, It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Cache ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_WhenCacheHit_DoesNotCallProvider()
    {
        const string input = "Cached document text that already exists in cache.";
        var cachedResult = SummaryResult.CreateSuccess(Guid.NewGuid(), "Cached summary text here.");

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(cachedResult);

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.Summary.Should().Be("Cached summary text here.");
        result.IsGracefulFallback.Should().BeFalse();

        // Provider must never be invoked
        _providerMock.Verify(
            p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SummarizeAsync_WhenFallback_DoesNotWriteToCache()
    {
        const string input = "Valid input text that will cause provider failure on this call.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        _providerMock.Setup(p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                     .ThrowsAsync(new LlmProviderException("Provider down"));

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.IsGracefulFallback.Should().BeTrue();

        // Fallback results must NOT be cached
        _cacheMock.Verify(
            c => c.SetAsync(It.IsAny<string>(), It.IsAny<SummaryResult>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Validation: empty / null input ───────────────────────────────────────

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", "   ")]
    public async Task SummarizeAsync_WhenBothInputsNullOrEmpty_ThrowsDomainException(
        string? raw, string? file)
    {
        var svc = BuildService();

        var act = async () => await svc.SummarizeAsync(new SummarizeDocumentRequest
        {
            RawText = raw,
            FileContent = file
        });

        await act.Should().ThrowAsync<DomainException>();
    }

    // ── Large input truncation ───────────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_WhenInputExceedsMaxLength_TruncatesBeforeCallingProvider()
    {
        // Build a 60 000 char text, but max is configured to 50 000
        var largeInput = new string('A', 40_000) + " " + new string('B', 20_000);
        const string summary = "Truncated content was summarized by provider correctly today.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        // Provider receives text that is ≤ 50 000 chars
        _providerMock.Setup(p => p.SummarizeAsync(
                It.Is<string>(s => s.Length <= 50_000),
                500,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LlmResponse(summary, 1.0, 10));

        _cacheMock.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<SummaryResult>(), It.IsAny<CancellationToken>()))
                  .Returns(Task.CompletedTask);

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = largeInput });

        result.IsGracefulFallback.Should().BeFalse();
    }

    // ── Error handling: LLM failure ──────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_WhenProviderThrowsLlmException_ReturnsGracefulFallback()
    {
        const string input = "Document that triggers a provider failure scenario here.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        _providerMock.Setup(p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                     .ThrowsAsync(new LlmProviderException("502 Bad Gateway"));

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.IsGracefulFallback.Should().BeTrue();
        result.Summary.Should().NotBeNullOrWhiteSpace();
    }

    // ── Error handling: timeout ───────────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_WhenProviderTimesOut_ReturnsGracefulFallback()
    {
        const string input = "This document causes the LLM to hang past the timeout value.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        // Simulate a cancellation (timeout) from the internal CTS
        _providerMock.Setup(p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                     .ThrowsAsync(new OperationCanceledException());

        // Use very short timeout so the test doesn't hang
        var opts = new SummarizerOptions
        {
            MaxSummaryLength = 500,
            MaxInputLength = 50_000,
            MinAbsoluteSummaryLength = 20,
            TimeoutSeconds = 1
        };

        var svc = BuildService(opts);
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.IsGracefulFallback.Should().BeTrue();
    }

    // ── Error handling: invalid LLM response ─────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_WhenProviderReturnsEmptyString_ReturnsGracefulFallback()
    {
        const string input = "Text that causes the provider to return an empty response.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        _providerMock.Setup(p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse(string.Empty, 1.0, 10)); // invalid – triggers output validation

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.IsGracefulFallback.Should().BeTrue();
    }

    [Fact]
    public async Task SummarizeAsync_WhenProviderReturnsTooShortSummary_ReturnsGracefulFallback()
    {
        const string input = "A moderately long document that should produce a reasonable summary length.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        // Return a 3-char summary that is below MinAbsoluteSummaryLength (20)
        _providerMock.Setup(p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse("Hi.", 1.0, 10));

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.IsGracefulFallback.Should().BeTrue();
    }

    [Fact]
    public async Task SummarizeAsync_WhenProviderReturnsCorruptResponse_ReturnsGracefulFallback()
    {
        const string input = "Document that will elicit a binary-corrupt response from the provider.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        // >5% non-printable characters = corrupt
        var corrupt = new string('\x01', 50) + "valid text";
        _providerMock.Setup(p => p.SummarizeAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse(corrupt, 1.0, 10));

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest { RawText = input });

        result.IsGracefulFallback.Should().BeTrue();
    }

    // ── MaxSummaryLength override ─────────────────────────────────────────────

    [Fact]
    public async Task SummarizeAsync_CallerOverridesMaxLength_ClampedToConfiguredMax()
    {
        const string input = "Text that will be summarized with a caller-supplied max length test.";
        const string summary = "This is a correctly sized summary for the clamped length value.";

        _cacheMock.Setup(c => c.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync((SummaryResult?)null);

        // Caller requests 9999 but config max is 500 → clamped to 500
        _providerMock.Setup(p => p.SummarizeAsync(input, 500, It.IsAny<CancellationToken>()))
                     .ReturnsAsync(new LlmResponse(summary, 1.0, 10));

        _cacheMock.Setup(c => c.SetAsync(It.IsAny<string>(), It.IsAny<SummaryResult>(), It.IsAny<CancellationToken>()))
                  .Returns(Task.CompletedTask);

        var svc = BuildService();
        var result = await svc.SummarizeAsync(new SummarizeDocumentRequest
        {
            RawText = input,
            MaxSummaryLength = 9999
        });

        result.IsGracefulFallback.Should().BeFalse();
        _providerMock.Verify(p => p.SummarizeAsync(input, 500, It.IsAny<CancellationToken>()), Times.Once);
    }
}
