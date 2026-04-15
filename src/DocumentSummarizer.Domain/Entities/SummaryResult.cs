namespace DocumentSummarizer.Domain.Entities;

/// <summary>
/// Stores the result of a summarization operation alongside its source document id.
/// Carries validation state so callers can distinguish a valid summary from a
/// graceful-degradation fallback.
/// </summary>
public sealed class SummaryResult
{
    public Guid Id { get; private init; }
    public Guid DocumentId { get; private init; }
    public string SummaryText { get; private init; }
    public bool IsGracefulFallback { get; private init; }
    public DateTime GeneratedAtUtc { get; private init; }

    private SummaryResult() { SummaryText = string.Empty; } // EF / serialization ctor

    private SummaryResult(Guid id, Guid documentId, string summaryText, bool isGracefulFallback)
    {
        Id = id;
        DocumentId = documentId;
        SummaryText = summaryText;
        IsGracefulFallback = isGracefulFallback;
        GeneratedAtUtc = DateTime.UtcNow;
    }

    public static SummaryResult CreateSuccess(Guid documentId, string summaryText) =>
        new(Guid.NewGuid(), documentId, summaryText, false);

    public static SummaryResult CreateFallback(Guid documentId, string fallbackMessage) =>
        new(Guid.NewGuid(), documentId, fallbackMessage, true);
}
