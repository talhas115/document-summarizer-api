using System.Collections.Concurrent;
using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.Interfaces;
using DocumentSummarizer.Domain.Entities;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Infrastructure.Caching;

/// <summary>
/// In-memory LRU-style summary cache backed by <see cref="ConcurrentDictionary"/>.
/// Suitable for single-node deployments. Swap for a Redis implementation in
/// horizontally-scaled environments without changing any Application code.
/// </summary>
internal sealed class InMemorySummaryCache : ISummaryCache
{
    private sealed record CacheEntry(SummaryResult Result, DateTime ExpiresAtUtc);

    private readonly ConcurrentDictionary<string, CacheEntry> _store = new();
    private readonly TimeSpan _ttl;

    public InMemorySummaryCache(IOptions<SummarizerOptions> options)
    {
        _ttl = TimeSpan.FromMinutes(options.Value.CacheTtlMinutes);
    }

    /// <inheritdoc />
    public Task<SummaryResult?> GetAsync(string cacheKey, CancellationToken cancellationToken = default)
    {
        if (_store.TryGetValue(cacheKey, out var entry) && entry.ExpiresAtUtc > DateTime.UtcNow)
            return Task.FromResult<SummaryResult?>(entry.Result);

        // Evict stale entry lazily
        _store.TryRemove(cacheKey, out _);
        return Task.FromResult<SummaryResult?>(null);
    }

    /// <inheritdoc />
    public Task SetAsync(string cacheKey, SummaryResult result, CancellationToken cancellationToken = default)
    {
        var entry = new CacheEntry(result, DateTime.UtcNow + _ttl);
        _store[cacheKey] = entry;
        return Task.CompletedTask;
    }
}
