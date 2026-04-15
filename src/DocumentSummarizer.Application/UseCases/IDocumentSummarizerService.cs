using DocumentSummarizer.Application.DTOs;

namespace DocumentSummarizer.Application.UseCases;

/// <summary>
/// Primary port (Application service interface) consumed by the Presentation layer.
/// Decouples the controller from any use-case implementation detail.
/// </summary>
public interface IDocumentSummarizerService
{
    /// <summary>
    /// Validates input, orchestrates LLM summarization, validates output,
    /// handles errors and returns a summary or graceful fallback.
    /// </summary>
    Task<SummarizeDocumentResponse> SummarizeAsync(
        SummarizeDocumentRequest request,
        CancellationToken cancellationToken = default);
}
