namespace Forma.Framework.Composer.Documents;

/// <summary>Compares documents by value: their format, their content and their attachments, the attachments item by item.</summary>
/// <remarks><see cref="ComposerDocument"/>'s own equality compares its attachments by reference, so a copy of a document holding the same
/// attachments in a list of its own, as a host binding back the document the composer raised holds, differs from it there and equals it
/// here.</remarks>
internal sealed class ComposerDocumentComparer : IEqualityComparer<ComposerDocument>
{
    private ComposerDocumentComparer()
    {
    }

    /// <summary>The comparer.</summary>
    public static ComposerDocumentComparer Instance { get; } = new();

    /// <inheritdoc />
    public bool Equals(ComposerDocument? x, ComposerDocument? y)
        => ReferenceEquals(x, y)
            || (x is not null && y is not null && x.Format == y.Format
                && string.Equals(x.Content, y.Content, StringComparison.Ordinal)
                && x.Attachments.SequenceEqual(y.Attachments));

    /// <inheritdoc />
    public int GetHashCode(ComposerDocument obj)
    {
        ArgumentNullException.ThrowIfNull(obj);

        var hash = new HashCode();
        hash.Add(obj.Format);
        hash.Add(obj.Content, StringComparer.Ordinal);

        foreach (var attachment in obj.Attachments)
        {
            hash.Add(attachment);
        }

        return hash.ToHashCode();
    }
}
