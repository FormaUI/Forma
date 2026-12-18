namespace Forma.Framework.Resources.Markdown;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Resources;

using Ganss.Xss;

using Markdig;
using Markdig.Extensions.GenericAttributes;

/// <summary>Converts a Markdown document into sanitized markup a viewer can render.</summary>
[SuppressMessage("Design", "CA1054:URI parameters should not be strings")]
public sealed class MarkdownResourceProvider : IResourceProvider
{
    /// <summary>The most bytes of a document the provider converts unless it is told otherwise, 1 MiB.</summary>
    public const long DefaultMaxContentBytes = 1024 * 1024;

    private static readonly string[] Extensions = [".md", ".markdown"];

    private static readonly MarkdownPipeline Pipeline = CreatePipeline();

    private readonly IResourceContentReader _reader;
    private readonly HtmlSanitizer _sanitizer = CreateSanitizer();
    private readonly long _maxContentBytes = DefaultMaxContentBytes;

    /// <summary>Creates the provider over the reader supplying document content.</summary>
    public MarkdownResourceProvider(IResourceContentReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);

        _reader = reader;
    }

    /// <summary>The extensions this provider claims, including the dot.</summary>
    public static IEnumerable<string> ClaimedExtensions
        => Extensions;

    /// <summary>The most bytes of a document the provider converts, <see cref="DefaultMaxContentBytes"/> unless it is set; a longer document is refused, as one the provider doesn't claim.</summary>
    public long MaxContentBytes
    {
        get => _maxContentBytes;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxContentBytes = value;
        }
    }

    /// <inheritdoc />
    public async ValueTask<ResourceInfo?> GetResourceAsync(string source, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        var resource = new FileResourceInfo(source);

        if (!Claims(resource.Extension))
        {
            return null;
        }

        var content = await _reader.OpenAsync(source, cancellationToken).ConfigureAwait(false);

        if (content is null)
        {
            return null;
        }

        await using (content.ConfigureAwait(false))
        {
            using var buffer = await ReadAtMostAsync(content, _maxContentBytes, cancellationToken).ConfigureAwait(false);

            if (buffer is null)
            {
                return null;
            }

            using var reader = new StreamReader(buffer, detectEncodingFromByteOrderMarks: true);

            var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

            return new MarkupResourceInfo(source, _sanitizer.Sanitize(Markdown.ToHtml(text, Pipeline)))
            {
                Size = buffer.Length,
            };
        }
    }

    // The content, buffered, where it holds at most the bytes given, and null where it holds more, read no further than one
    // buffer past them.
    private static async ValueTask<MemoryStream?> ReadAtMostAsync(Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        if (content.CanSeek && content.Length - content.Position > maxBytes)
        {
            return null;
        }

        var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int readCount;

        while ((readCount = await content.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + readCount > maxBytes)
            {
                await buffer.DisposeAsync().ConfigureAwait(false);

                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, readCount), cancellationToken).ConfigureAwait(false);
        }

        buffer.Position = 0;

        return buffer;
    }

    private static bool Claims(string extension)
        => Array.Exists(Extensions, claimed => string.Equals(extension, claimed, StringComparison.OrdinalIgnoreCase));

    // Raw HTML is dropped at the parser as well as at the sanitizer, and a document gives its elements no attribute of its own.
    private static MarkdownPipeline CreatePipeline()
    {
        var pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .DisableHtml();

        pipeline.Extensions.RemoveAll(extension => extension is GenericAttributesExtension);

        return pipeline.Build();
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();

        // The one style the conversion writes is a table column's alignment.
        sanitizer.AllowedCssProperties.Clear();
        sanitizer.AllowedCssProperties.Add("text-align");

        // mailto and tel carry no script.
        sanitizer.AllowedSchemes.Add("mailto");
        sanitizer.AllowedSchemes.Add("tel");

        return sanitizer;
    }
}
