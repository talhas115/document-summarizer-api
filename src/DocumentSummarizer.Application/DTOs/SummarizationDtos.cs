namespace DocumentSummarizer.Application.DTOs;

/// <summary>Request DTO entering the Application use-case boundary.</summary>
public sealed record SummarizeDocumentRequest
{
    /// <summary>Raw text to summarize. Mutually exclusive with <see cref="FileContent"/>.</summary>
    public string? RawText { get; init; }

    /// <summary>
    /// File content as a UTF-8 string (callers decode the byte[] before reaching this layer).
    /// Mutually exclusive with <see cref="RawText"/>.
    /// </summary>
    public string? FileContent { get; init; }

    /// <summary>Caller-requested maximum output length (optional, overrides config default).</summary>
    public int? MaxSummaryLength { get; init; }
}

/// <summary>Response DTO returned from the Application use-case boundary.</summary>
public sealed record SummarizeDocumentResponse
{
    public Guid DocumentId { get; init; }
    public Guid SummaryId { get; init; }
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// True when the LLM call failed and the system returned a graceful-degradation message.
    /// </summary>
    public bool IsGracefulFallback { get; init; }

    public double ConfidenceScore { get; init; }

    public DateTime GeneratedAtUtc { get; init; }
}
