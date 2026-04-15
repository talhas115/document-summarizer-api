using DocumentSummarizer.Domain.Entities;

namespace DocumentSummarizer.Application.Interfaces;

/// <summary>
/// Cache abstraction for idempotent summarization requests.
/// Prevents re-calling the LLM for identical inputs within a TTL window.
/// </summary>
public interface ISummaryCache
{
    /// <summary>Returns a cached result, or null if not found / expired.</summary>
    Task<SummaryResult?> GetAsync(string cacheKey, CancellationToken cancellationToken = default);

    /// <summary>Stores a result. Implementations control TTL.</summary>
    Task SetAsync(string cacheKey, SummaryResult result, CancellationToken cancellationToken = default);
}
