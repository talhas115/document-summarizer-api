using System.Security.Cryptography;
using System.Text;
using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.DTOs;
using DocumentSummarizer.Application.Exceptions;
using DocumentSummarizer.Application.Interfaces;
using DocumentSummarizer.Domain.Entities;
using DocumentSummarizer.Domain.Exceptions;
using DocumentSummarizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Application.UseCases;

/// <summary>
/// Core application use-case: orchestrates input validation, LLM invocation,
/// output validation, caching, and error/fallback handling.
/// </summary>
internal sealed class DocumentSummarizerService : IDocumentSummarizerService
{
    private readonly ILlmProvider _llmProvider;
    private readonly ISummaryCache _cache;
    private readonly ILogger<DocumentSummarizerService> _logger;
    private readonly SummarizerOptions _options;

    private const string FallbackMessage =
        "Summary is temporarily unavailable. Please try again shortly.";

    public DocumentSummarizerService(
        ILlmProvider llmProvider,
        ISummaryCache cache,
        ILogger<DocumentSummarizerService> logger,
        IOptions<SummarizerOptions> options)
    {
        _llmProvider = llmProvider;
        _cache = cache;
        _logger = logger;
        _options = options.Value;
    }

    /// <inheritdoc />
    public async Task<SummarizeDocumentResponse> SummarizeAsync(
        SummarizeDocumentRequest request,
        CancellationToken cancellationToken = default)
    {
        // ── 1. Resolve raw input (RawText takes precedence over FileContent) ──
        var rawInput = request.RawText ?? request.FileContent;

        if (string.IsNullOrWhiteSpace(rawInput))
        {
            _logger.LogWarning("Summarization requested with null/empty input.");
            throw new DomainException("Input text cannot be null or empty.");
        }

        // ── 2. Build value object (sanitizes + truncates) ──
        DocumentContent content;
        try
        {
            content = DocumentContent.From(rawInput, _options.MaxInputLength);
        }
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain validation failed during content creation.");
            throw;
        }

        if (content.WasTruncated)
        {
            _logger.LogInformation(
                "Input text was truncated from {Original} to {Limit} characters.",
                rawInput.Length, _options.MaxInputLength);
        }

        // ── 3. Create domain entity for audit trail ──
        var document = Document.Create(content.Value);

        // ── 4. Deduplicate via cache (SHA-256 of sanitized content) ──
        var cacheKey = ComputeCacheKey(content.Value);
        var cached = await _cache.GetAsync(cacheKey, cancellationToken);
        if (cached is not null)
        {
            _logger.LogInformation(
                "Cache hit for DocumentId={DocumentId}. Returning cached summary.", document.Id);
            return MapToResponse(document, cached);
        }

        // ── 5. Determine effective max summary length ──
        var maxLength = request.MaxSummaryLength is > 0
            ? Math.Min(request.MaxSummaryLength.Value, _options.MaxSummaryLength)
            : _options.MaxSummaryLength;

        // ── 6. Invoke LLM provider with timeout guard ──
        SummaryResult summaryResult;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            _logger.LogInformation(
                "Calling LLM provider for DocumentId={DocumentId}, MaxLength={MaxLength}.",
                document.Id, maxLength);

            var llmResponse = await _llmProvider.SummarizeAsync(
                content.Value, maxLength, cts.Token);

            // ── 7. Validate LLM output ──
            ValidateSummaryOutput(llmResponse.SummaryText, content.Value);

            summaryResult = SummaryResult.CreateSuccess(document.Id, llmResponse.SummaryText, llmResponse.ConfidenceScore);
            _logger.LogInformation(
                "Summarization succeeded for DocumentId={DocumentId}.", document.Id);
        }
        catch (OperationCanceledException)
        {
            _logger.LogError(
                "LLM call timed out after {Seconds}s for DocumentId={DocumentId}.",
                _options.TimeoutSeconds, document.Id);
            summaryResult = SummaryResult.CreateFallback(document.Id, FallbackMessage, 0.0);
        }
        catch (LlmProviderException ex)
        {
            _logger.LogWarning(ex,
                "LLM provider failed for DocumentId={DocumentId}. Returning graceful fallback.",
                document.Id);

            summaryResult = SummaryResult.CreateFallback(
                document.Id, "Warning: Automatic summarization is currently degraded. Please try again later.", 0.0);
        }
        catch (InvalidSummaryResponseException ex)
        {
            _logger.LogError(ex,
                "LLM output failed validation for DocumentId={DocumentId}.", document.Id);
            summaryResult = SummaryResult.CreateFallback(document.Id, FallbackMessage, 0.0);
        }

        // ── 8. Cache valid results only (do not cache fallbacks) ──
        if (!summaryResult.IsGracefulFallback)
        {
            await _cache.SetAsync(cacheKey, summaryResult, cancellationToken);
        }

        return MapToResponse(document, summaryResult);
    }

    // ── Private helpers ─────────────────────────────────────────────────────

    /// <summary>
    /// Validates that the LLM output is structurally coherent:
    /// non-empty, meets minimum length ratio, and contains no corruption markers.
    /// </summary>
    private void ValidateSummaryOutput(string summary, string originalInput)
    {
        if (string.IsNullOrWhiteSpace(summary))
            throw new InvalidSummaryResponseException("LLM returned an empty summary.");

        var trimmed = summary.Trim();

        if (trimmed.Length < _options.MinAbsoluteSummaryLength)
            throw new InvalidSummaryResponseException(
                $"Summary is suspiciously short ({trimmed.Length} chars). Possible corruption.");

        // Null-byte or non-printable-heavy content indicates a malformed response
        var nonPrintableRatio = (double)trimmed.Count(c => c < 32 && c != '\n' && c != '\t') / trimmed.Length;
        if (nonPrintableRatio > 0.05)
            throw new InvalidSummaryResponseException(
                $"Summary contains excessive non-printable characters ({nonPrintableRatio:P1}).");

        // Minimum ratio check (soft heuristic – not a hard rejection for all models)
        var minExpected = Math.Max(
            _options.MinAbsoluteSummaryLength,
            (int)(originalInput.Length * _options.MinSummaryRatio));

        if (trimmed.Length < Math.Min(minExpected, _options.MaxSummaryLength))
        {
            _logger.LogWarning(
                "Summary length {Actual} is below expected minimum {Expected}. Accepting with warning.",
                trimmed.Length, minExpected);
        }
    }

    /// <summary>
    /// Computes a deterministic SHA-256 cache key from the sanitized content string.
    /// </summary>
    private static string ComputeCacheKey(string content)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(bytes);
    }

    private static SummarizeDocumentResponse MapToResponse(Document document, SummaryResult result) =>
        new()
        {
            DocumentId = document.Id,
            SummaryId = result.Id,
            Summary = result.SummaryText,
            IsGracefulFallback = result.IsGracefulFallback,
            ConfidenceScore = result.ConfidenceScore,
            GeneratedAtUtc = result.GeneratedAtUtc
        };
}
