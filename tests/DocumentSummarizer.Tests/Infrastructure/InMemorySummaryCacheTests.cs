using DocumentSummarizer.Application.Configuration;
using DocumentSummarizer.Application.Interfaces;
using DocumentSummarizer.Domain.Entities;
using DocumentSummarizer.Infrastructure.Caching;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace DocumentSummarizer.Tests.Infrastructure;

public sealed class InMemorySummaryCacheTests
{
    private static InMemorySummaryCache BuildCache(int ttlMinutes = 60)
    {
        var options = Options.Create(new SummarizerOptions { CacheTtlMinutes = ttlMinutes });
        var memoryCache = new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
        return new InMemorySummaryCache(memoryCache, options);
    }

    [Fact]
    public async Task GetAsync_WhenKeyNotFound_ReturnsNull()
    {
        var cache = BuildCache();
        var result = await cache.GetAsync("non-existent-key");

        result.Should().BeNull();
    }

    [Fact]
    public async Task SetAsync_ThenGetAsync_ReturnsSameResult()
    {
        var cache = BuildCache();
        var summary = SummaryResult.CreateSuccess(Guid.NewGuid(), "Cached summary text here.");
        const string key = "abc123";

        await cache.SetAsync(key, summary);
        var retrieved = await cache.GetAsync(key);

        retrieved.Should().NotBeNull();
        retrieved!.SummaryText.Should().Be("Cached summary text here.");
        retrieved.IsGracefulFallback.Should().BeFalse();
    }

    [Fact]
    public async Task GetAsync_WhenEntryExpired_ReturnsNull()
    {
        // TTL = 0 minutes means entries expire immediately
        var cache = BuildCache(ttlMinutes: 0);
        var summary = SummaryResult.CreateSuccess(Guid.NewGuid(), "Expired summary goes here.");

        await cache.SetAsync("key", summary);

        // Wait a tick so the TTL (DateTime.UtcNow + 0 minutes) is in the past
        await Task.Delay(10);

        var result = await cache.GetAsync("key");
        result.Should().BeNull();
    }

    [Fact]
    public async Task SetAsync_OverwritesExistingEntry()
    {
        var cache = BuildCache();
        var first = SummaryResult.CreateSuccess(Guid.NewGuid(), "First summary that appeared.");
        var second = SummaryResult.CreateSuccess(Guid.NewGuid(), "Second summary replaces old.");

        await cache.SetAsync("key", first);
        await cache.SetAsync("key", second);

        var result = await cache.GetAsync("key");
        result!.SummaryText.Should().Be("Second summary replaces old.");
    }

    [Fact]
    public async Task GetAsync_IsConcurrencySafe()
    {
        var cache = BuildCache();
        var summary = SummaryResult.CreateSuccess(Guid.NewGuid(), "Concurrent cache safe text.");
        await cache.SetAsync("shared-key", summary);

        // 100 concurrent reads should never throw
        var tasks = Enumerable.Range(0, 100)
            .Select(_ => cache.GetAsync("shared-key"));

        var results = await Task.WhenAll(tasks);

        results.Should().AllSatisfy(r => r!.SummaryText.Should().Be("Concurrent cache safe text."));
    }
}
