namespace DocumentSummarizer.Application.Interfaces;

public record LlmResponse(string SummaryText, double ConfidenceScore, int CompletionTokens);

/// <summary>
/// Pluggable contract for any LLM provider (real or mock).
/// Infrastructure layer owns all concrete implementations;
/// Application layer depends only on this abstraction.
/// </summary>
public interface ILlmProvider
{
    /// <summary>
    /// Summarises <paramref name="text"/> using the underlying model.
    /// </summary>
    /// <param name="text">Pre-validated, sanitized input text.</param>
    /// <param name="maxSummaryLength">Upper bound on the returned summary character count.</param>
    /// <param name="cancellationToken">Caller-supplied cancellation, e.g., request timeout.</param>
    /// <returns>The generated summary string.</returns>
    /// <exception cref="Application.Exceptions.LlmProviderException">
    /// Thrown when the provider call fails for any reason (network, auth, quota).
    /// </exception>
    Task<LlmResponse> SummarizeAsync(
        string text,
        int maxSummaryLength,
        CancellationToken cancellationToken = default);
}
