namespace DocumentSummarizer.Domain.Entities;

/// <summary>
/// Aggregate root representing a document submitted for summarization.
/// Encapsulates identity and the raw content without any infrastructure concerns.
/// </summary>
public sealed class Document
{
    public Guid Id { get; private init; }
    public string RawContent { get; private init; }
    public DateTime CreatedAtUtc { get; private init; }

    private Document() { RawContent = string.Empty; } // EF / serialization ctor

    private Document(Guid id, string rawContent, DateTime createdAtUtc)
    {
        Id = id;
        RawContent = rawContent;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>
    /// Factory method – enforces invariants before creating the entity.
    /// </summary>
    public static Document Create(string rawContent)
    {
        if (string.IsNullOrWhiteSpace(rawContent))
            throw new Domain.Exceptions.DomainException("Document content cannot be null or empty.");

        return new Document(Guid.NewGuid(), rawContent, DateTime.UtcNow);
    }
}
