namespace DocumentSummarizer.Domain.ValueObjects;

/// <summary>
/// Value object that wraps validated, trimmed, and optionally-truncated text.
/// Immutable by design – equality is structural, not referential.
/// </summary>
public sealed class DocumentContent : IEquatable<DocumentContent>
{
    /// <summary>Maximum characters accepted before truncation is applied.</summary>
    public const int MaxRawLength = 50_000;

    public string Value { get; }
    public bool WasTruncated { get; }

    private DocumentContent(string value, bool wasTruncated)
    {
        Value = value;
        WasTruncated = wasTruncated;
    }

    /// <summary>
    /// Creates a <see cref="DocumentContent"/> from raw text, applying sanitization
    /// and truncation. Returns null-object variant on empty input.
    /// </summary>
    public static DocumentContent From(string raw, int? maxLength = null)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new Exceptions.DomainException("Document content cannot be null or whitespace.");

        // Normalize line-endings and remove null-bytes (common in corrupted uploads)
        var sanitized = raw
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace("\0", string.Empty)
            .Trim();

        var limit = maxLength ?? MaxRawLength;
        if (sanitized.Length <= limit)
            return new DocumentContent(sanitized, false);

        // Truncate at word boundary to avoid mid-word cuts
        var truncated = TruncateAtWordBoundary(sanitized, limit);
        return new DocumentContent(truncated, true);
    }

    private static string TruncateAtWordBoundary(string text, int limit)
    {
        var lastSpace = text.LastIndexOf(' ', limit);
        return lastSpace > 0 ? text[..lastSpace] : text[..limit];
    }

    public bool Equals(DocumentContent? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is DocumentContent dc && Equals(dc);
    public override int GetHashCode() => HashCode.Combine(Value);
    public override string ToString() => Value;
}
