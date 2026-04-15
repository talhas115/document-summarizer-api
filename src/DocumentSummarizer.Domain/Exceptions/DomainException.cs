namespace DocumentSummarizer.Domain.Exceptions;

/// <summary>
/// Represents domain-rule violations. Never wraps infrastructure exceptions;
/// use <see cref="ApplicationException"/> for those cross-cutting concerns.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
    public DomainException(string message, Exception innerException) : base(message, innerException) { }
}
