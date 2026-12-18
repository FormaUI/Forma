namespace Forma.Framework.Resources.Office;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Localization;
using Forma.Framework.Resources;
using Forma.Framework.Resources.Office.Converters;

using Ganss.Xss;

/// <summary>Converts a Word, Excel or PowerPoint document into sanitized markup a viewer can render.</summary>
[SuppressMessage("Design", "CA1054:URI parameters should not be strings")]
public sealed class OfficeResourceProvider : IResourceProvider
{
    /// <summary>The most bytes of a document the provider converts unless it is told otherwise, 16 MiB.</summary>
    public const long DefaultMaxContentBytes = 16 * 1024 * 1024;

    private readonly Dictionary<string, IOfficeConverter> _convertersByExtension;
    private readonly IResourceContentReader _reader;
    private readonly HtmlSanitizer _sanitizer = CreateSanitizer();
    private readonly long _maxContentBytes = DefaultMaxContentBytes;

    /// <summary>Creates the provider over the reader supplying document content.</summary>
    public OfficeResourceProvider(IResourceContentReader reader, IStringLocale<OfficeResourceProvider> locale)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(locale);

        _reader = reader;

        _convertersByExtension = new IOfficeConverter[]
        {
            new WordConverter(),
            new WorkbookConverter(locale),
            new PresentationConverter(locale),
        }.ToDictionary(converter => converter.Extension, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The extensions this provider claims, including the dot.</summary>
    public IEnumerable<string> ClaimedExtensions => _convertersByExtension.Keys;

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

        if (!_convertersByExtension.TryGetValue(resource.Extension, out var converter))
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
            if (content.CanSeek && content.Length - content.Position > _maxContentBytes)
            {
                return null;
            }

            // Open XML reads the package by seeking.
            var bufferedStream = content.CanSeek ? null : await ReadAtMostAsync(content, _maxContentBytes, cancellationToken).ConfigureAwait(false);

            if (!content.CanSeek && bufferedStream is null)
            {
                return null;
            }

            var seekableStream = bufferedStream ?? content;

            try
            {
                var html = await converter.ConvertAsync(seekableStream, cancellationToken).ConfigureAwait(false);

                return new MarkupResourceInfo(source, _sanitizer.Sanitize(html))
                {
                    Size = seekableStream.Length,
                };
            }
            finally
            {
                if (bufferedStream is not null)
                {
                    await bufferedStream.DisposeAsync().ConfigureAwait(false);
                }
            }
        }
    }

    // The content, buffered, where it holds at most the bytes given, and null where it holds more, read no further than one
    // buffer past them.
    private static async ValueTask<MemoryStream?> ReadAtMostAsync(Stream content, long maxBytes, CancellationToken cancellationToken)
    {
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

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();

        sanitizer.AllowedSchemes.Add("data");

        // mailto and tel carry no script.
        sanitizer.AllowedSchemes.Add("mailto");
        sanitizer.AllowedSchemes.Add("tel");

        sanitizer.FilterUrl += RejectDataUrlOutsideAnImage;

        return sanitizer;
    }

    // A data URL is legitimate only as a converted image.
    private static void RejectDataUrlOutsideAnImage(object? sender, FilterUrlEventArgs args)
    {
        if (args.SanitizedUrl is not { } url || !url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var isImageSource = string.Equals(args.Tag?.TagName, "IMG", StringComparison.OrdinalIgnoreCase)
            && url.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase);

        if (!isImageSource)
        {
            args.SanitizedUrl = null;
        }
    }
}
