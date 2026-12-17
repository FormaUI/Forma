namespace Forma.Blazor.Components.Files;

using System.Text;

using Forma.Framework.Resources;

/// <summary>Chooses the surface <see cref="FormaFileViewer"/> previews a document on, and reads the text an escaped preview shows.</summary>
/// <remarks>
/// A document's content type is what a provider declared, which an extension or a user may have supplied and which the server answering
/// for the document needn't honor. So it chooses only among surfaces that are safe whatever the document holds: its text, escaped; a
/// frame sandboxed with neither scripts nor an origin of its own; or a download. The one document it embeds is a PDF its provider
/// vouches for, since a browser doesn't show a PDF in a frame sandboxed so.
/// </remarks>
internal static class DocumentPreview
{
    /// <summary>The most characters an escaped preview shows; a longer text previews in a sandboxed frame.</summary>
    public const int MaximumTextLength = 1 << 20;

    private const int ReadLength = 8192;

    // Source code and data written as text, beside every text/* type but markup.
    private static readonly HashSet<string> TextTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "application/json", "application/javascript", "application/x-javascript", "application/ecmascript", "application/typescript",
        "application/x-sh", "application/sql", "application/yaml", "application/x-yaml", "application/toml"
    ];

    // Markup, and the image written as markup, which a browser renders in a frame.
    private static readonly HashSet<string> FramedTypes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "text/html", "text/xml", "application/xml", "application/xhtml+xml", "image/svg+xml"
    ];

    /// <summary>Gets the surface a document of <paramref name="contentType"/> previews on, given whether its provider vouches for it and whether its text was read.</summary>
    public static DocumentSurface GetSurface(string contentType, bool isTrusted, bool hasText)
    {
        var mediaType = MediaTypeOf(contentType);

        if (isTrusted && mediaType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
        {
            return DocumentSurface.EmbeddedPdf;
        }

        if (IsText(mediaType))
        {
            return hasText ? DocumentSurface.Text : DocumentSurface.SandboxedFrame;
        }

        return FramedTypes.Contains(mediaType) || mediaType.EndsWith("+xml", StringComparison.OrdinalIgnoreCase)
            ? DocumentSurface.SandboxedFrame
            : DocumentSurface.Download;
    }

    /// <summary>Reads the text of a text document, or null where it isn't one, the reader opens nothing or the text is longer than an escaped preview shows.</summary>
    public static async Task<string?> ReadTextAsync(IResourceContentReader? reader, ResourceInfo resource, CancellationToken cancellationToken)
    {
        if (reader is null || resource is MarkupResourceInfo || resource is not DocumentResourceInfo { ContentType: { } contentType } || !IsText(MediaTypeOf(contentType)))
        {
            return null;
        }

        var stream = await reader.OpenAsync(resource.Source, cancellationToken).ConfigureAwait(false);

        if (stream is null)
        {
            return null;
        }

        await using (stream.ConfigureAwait(false))
        {
            using var textReader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var text = new StringBuilder();
            var buffer = new char[ReadLength];
            int read;

            while ((read = await textReader.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                text.Append(buffer, 0, read);

                if (text.Length > MaximumTextLength)
                {
                    return null;
                }
            }

            return text.ToString();
        }
    }

    private static bool IsText(string mediaType)
        => TextTypes.Contains(mediaType)
        || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
        || (mediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase) && !FramedTypes.Contains(mediaType));

    // The type and subtype, without the parameters after them.
    private static string MediaTypeOf(string contentType)
    {
        var separator = contentType.IndexOf(';', StringComparison.Ordinal);

        return (separator < 0 ? contentType : contentType[..separator]).Trim();
    }
}
