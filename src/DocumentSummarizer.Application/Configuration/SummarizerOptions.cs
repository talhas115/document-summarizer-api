namespace DocumentSummarizer.Application.Configuration;

/// <summary>
/// Config section bound from appsettings.json → "Summarizer".
/// All properties have safe defaults so the app starts without explicit config.
/// </summary>
public sealed class SummarizerOptions
{
    public const string SectionName = "Summarizer";

    /// <summary>Max output characters the LLM is asked to produce.</summary>
    public int MaxSummaryLength { get; set; } = 500;

    /// <summary>Input characters beyond this are truncated before being sent.</summary>
    public int MaxInputLength { get; set; } = 50_000;

    /// <summary>
    /// Minimum ratio of summary length to input length we accept as valid.
    /// E.g. 0.01 → summary must be at least 1% of input length (capped at MaxSummaryLength).
    /// </summary>
    public double MinSummaryRatio { get; set; } = 0.01;

    /// <summary>
    /// Absolute minimum character count for a summary to be considered non-trivial.
    /// </summary>
    public int MinAbsoluteSummaryLength { get; set; } = 20;

    /// <summary>Seconds before the LLM call is considered timed-out.</summary>
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Cache TTL for repeated identical requests (minutes).</summary>
    public int CacheTtlMinutes { get; set; } = 60;

    /// <summary>
    /// Which provider to activate: "Mock" (default) | "OpenAI" | "AzureOpenAI".
    /// </summary>
    public string ProviderName { get; set; } = "Mock";
}
