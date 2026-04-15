using System.ComponentModel.DataAnnotations;

namespace DocumentSummarizer.Api.Models;

/// <summary>
/// HTTP request model for the summarization endpoint.
/// Supports both raw text and base64-encoded file content.
/// </summary>
public sealed class SummarizeRequest
{
    /// <summary>Raw text to summarize (up to 50 000 chars before truncation).</summary>
    [StringLength(200_000, ErrorMessage = "Input exceeds the maximum allowed length of 200 000 characters.")]
    public string? RawText { get; init; }

    /// <summary>
    /// UTF-8 file content provided as a plain string (e.g., contents of a .txt upload).
    /// At least one of RawText or FileContent must be provided.
    /// </summary>
    [StringLength(200_000, ErrorMessage = "File content exceeds the maximum allowed length.")]
    public string? FileContent { get; init; }

    /// <summary>
    /// Optional caller-specified maximum summary length.
    /// Clamped to the configured upper bound.
    /// </summary>
    [Range(10, 5000, ErrorMessage = "MaxSummaryLength must be between 10 and 5000.")]
    public int? MaxSummaryLength { get; init; }
}

/// <summary>HTTP response model returned to the caller.</summary>
public sealed record SummarizeResponse(
    Guid DocumentId,
    Guid SummaryId,
    string Summary,
    bool IsGracefulFallback,
    DateTime GeneratedAtUtc);
