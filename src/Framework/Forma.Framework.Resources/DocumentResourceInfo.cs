namespace Forma.Framework.Resources;

using System.Diagnostics.CodeAnalysis;

/// <summary>A file resource read as a document.</summary>
[SuppressMessage("Design", "CA1054:URI parameters should not be strings")]
public record DocumentResourceInfo : FileResourceInfo
{
    /// <summary>Creates a document resource for the source address.</summary>
    public DocumentResourceInfo(string source)
        : base(source)
    {
    }

    /// <summary>How many pages the document holds.</summary>
    public int? Count { get; init; }

    /// <summary>Whether the provider vouches that the document's address serves what its <see cref="FileResourceInfo.ContentType"/> declares, and nothing that runs in the application's origin.</summary>
    /// <remarks>
    /// A viewer embeds a trusted PDF rather than offer it as a download. A provider sets it only where its server answers the address
    /// with the declared type and <c>X-Content-Type-Options: nosniff</c>, or serves it from an origin of its own; false by default.
    /// </remarks>
    public bool IsTrusted { get; init; }
}
