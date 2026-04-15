using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.Interfaces;
using DocumentSummarizer.Domain.Entities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Infrastructure.Caching;

/// <summary>
/// In-memory LRU-style summary cache backed by standard <see cref="IMemoryCache"/>.
/// Suitable for single-node deployments. Swap for a distributed cache implementation
/// in horizontally-scaled environments without changing any Application code.
/// </summary>
internal sealed class InMemorySummaryCache : ISummaryCache
{
    private readonly IMemoryCache _cache;
    private readonly TimeSpan _ttl;

    public InMemorySummaryCache(IMemoryCache cache, IOptions<SummarizerOptions> options)
    {
        _cache = cache;
        _ttl = TimeSpan.FromMinutes(options.Value.CacheTtlMinutes);
    }

    /// <inheritdoc />
    public Task<SummaryResult?> GetAsync(string cacheKey, CancellationToken cancellationToken = default)
    {
        _cache.TryGetValue(cacheKey, out SummaryResult? entry);
        return Task.FromResult(entry);
    }

    /// <inheritdoc />
    public Task SetAsync(string cacheKey, SummaryResult result, CancellationToken cancellationToken = default)
    {
        if (_ttl <= TimeSpan.Zero)
            return Task.CompletedTask;

        _cache.Set(cacheKey, result, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = _ttl,
            Size = 1 // Basic size unit tracking if limits are activated
        });
        
        return Task.CompletedTask;
    }
}
