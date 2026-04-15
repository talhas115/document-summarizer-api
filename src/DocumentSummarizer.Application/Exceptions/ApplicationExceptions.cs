namespace DocumentSummarizer.Application.Exceptions;

/// <summary>
/// Wraps any LLM provider failure so the Application layer can handle it
/// without knowing infrastructure specifics.
/// </summary>
public sealed class LlmProviderException : Exception
{
    public LlmProviderException(string message) : base(message) { }
    public LlmProviderException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Raised when the provider returns a response that fails
/// output validation (empty, too short, structurally corrupt).
/// </summary>
public sealed class InvalidSummaryResponseException : Exception
{
    public InvalidSummaryResponseException(string message) : base(message) { }
}
