# Forma.Framework.Resources

The contracts that connect `Forma.Blazor`'s file components to wherever an application keeps its
files. A stored file is described as a `ResourceInfo`, and the host implements how a file is
stored (`IFileStore`), how an address resolves to a resource (`IResourceProvider`) and how the
bytes behind an address are opened (`IResourceContentReader`). The package depends only on .NET,
so the implementations can live in any class library.

## Install

```pwsh
dotnet add package formaui-net.Framework.Resources --prerelease
```

## Resources

`ResourceInfo` names a resource by its `Source`, a URL or a path, and carries its `Name`, the last
segment of the address unless set, and an optional `Size`, `CreatedAt` and `ModifiedAt`. A derived
record says what kind of resource it is:

| Record | Adds |
| --- | --- |
| `FolderResourceInfo` | `Parent`, the folder it sits in, and `Count`, the resources it holds. |
| `FileResourceInfo` | `ContentType` and `Extension`. |
| `ImageResourceInfo` | `Width` and `Height`. |
| `VideoResourceInfo` | `Width`, `Height` and `Duration`. |
| `AudioResourceInfo` | `Duration`. |
| `DocumentResourceInfo` | `Count`, its pages. |
| `MarkupResourceInfo` | `Html`, a document converted to sanitized markup. |
| `ArchiveResourceInfo` | `Count`, the resources it holds. |

`IVisualResource` exposes `Width` and `Height`, and `ITimedResource` exposes `Duration`, across
the records that have them. Every optional property is set in an object initializer:

```csharp
using Forma.Framework.Resources;

var cover = new ImageResourceInfo("/media/cover.jpg")
{
    ContentType = "image/jpeg",
    Size = 184_320,
    Width = 1600,
    Height = 900,
};
```

## Contracts

| Member | What it does |
| --- | --- |
| `IFileStore.SaveAsync(content, cancellationToken)` | Stores a `FileContent` and returns a `FileSaveResult`, the `ResourceInfo` it became or the store's `FileRefusal` of it. `FormaFileUploader` saves each file through it. |
| `IFileStore.DeleteAsync(resource, cancellationToken)` | Removes a resource the store saved, and returns whether it did. |
| `IResourceProvider.GetResourceAsync(source, cancellationToken)` | The resource an address names, or `null` for an address another provider handles. |
| `IResourceContentReader.OpenAsync(source, cancellationToken)` | A stream over the bytes behind an address, which the caller disposes, or `null` when the reader has no such address. |

`FileContent` carries a file's `Name`, `ContentType`, `Size` and open `Stream`; the caller owns the
stream and disposes it after `SaveAsync` returns.

A store answers `FileSaveResult.Saved(resource)` for a file it kept and
`FileSaveResult.Refused(refusal)` for one it turns away for a reason the reader can act on, and
throws only for a failure. A `FileRefusal` carries its `Reason` and the `Limit` the file went past:

| `FileRefusalReason` | The file | `Limit` |
| --- | --- | --- |
| `DisallowedType` | Is of a type the store doesn't take. | None. |
| `TooLarge` | Holds more bytes than the store takes in one file. | The most bytes. |
| `TooWide` | Is an image wider than the store takes. | The most pixels across. |
| `TooTall` | Is an image taller than the store takes. | The most pixels down. |
| `Other` | Is refused for a reason of the store's own. | None. |

`FormaFileUploader` shows a refused file as refused, beneath it a sentence in the reader's language
that names the limit, and a failed file as failed. A store enforces its own limits, whatever a
picker checked before it.

A refusal's `Message` is the store's own words for it, a `LocalizableText` the uploader shows in place
of its own sentence, localized in the reader's language as it's shown. A store refusing for a reason
of its own, such as the reader's access to a folder taken away while they chose the files, answers
with `Other` and its words for it:

```csharp
return FileSaveResult.Refused(new FileRefusal(FileRefusalReason.Other)
{
    Message = LocalizableText.For<UploadFolderStore>("You can no longer add files to this folder."),
});
```

`FormaFileViewer` asks each registered `IResourceProvider` in registration order, and the first
resource returned decides how the address is shown. `BrowserResourceProvider`, which recognizes
the images, audio, video, PDF and text a browser renders itself, answers last without being
registered. A provider that returns a `MarkupResourceInfo` sanitizes its `Html`, since the viewer
renders it as markup.

A `DocumentResourceInfo`'s `ContentType` is what its provider declared, which an extension or an
uploader may have chosen and which the server answering for the document needn't honor. So the
viewer previews a document only on a surface that is safe whatever the document holds:

| Document | Surface |
| --- | --- |
| Plain text and source code: `text/*` but HTML and XML, JSON, JavaScript, YAML and the like | Its text, escaped, read through the host's `IResourceContentReader`; a sandboxed frame where no reader is registered or the text is longer than 1,048,576 characters |
| SVG, HTML, XHTML and XML | A frame sandboxed with neither scripts nor an origin of its own |
| A PDF its provider sets `IsTrusted` on | An `<object>`, with a download link as its fallback content |
| Any other PDF, and any other type | A download, or `UnsupportedTemplate` where the host gives one |

Chrome and Edge don't show a PDF in a frame sandboxed so, so a PDF downloads unless its provider
vouches for it. A document whose provider declares no `ContentType` downloads as well, and
`IsTrusted` embeds only a PDF.

A provider that sets `IsTrusted` answers for what the address serves: the viewer embeds it in an
`<object>`, which renders whatever the server answers, script included, in the server's origin.
So a host's provider sets it only where its server answers that address as `application/pdf` with
`X-Content-Type-Options: nosniff`, so the browser reads it as a PDF whatever its bytes hold, or
serves it from an origin of its own. Forma's own providers never set it.

The provider matches the path the browser requests, the address without its query or fragment,
against exactly the paths its server's rule answers. It refuses a dot segment, a separator or an
escape that the browser would resolve to another path, since an address that only ends in `.pdf`
can still reach a page the rule doesn't serve:

```csharp
public sealed class StoredPdfProvider : IResourceProvider
{
    private const string Folder = "/stored/";

    // The server answers a file in /stored/ named *.pdf as application/pdf with X-Content-Type-Options: nosniff.
    public ValueTask<ResourceInfo?> GetResourceAsync(string source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        // The path the browser asks for, without its query or fragment, naming one file in the folder: no dot segment,
        // separator or escape that the browser resolves to an address the rule doesn't answer.
        var path = source.Split('?', '#')[0];
        var name = path.StartsWith(Folder, StringComparison.Ordinal) ? path[Folder.Length..] : string.Empty;
        var isStoredPdf = name.EndsWith(".pdf", StringComparison.Ordinal) && name.IndexOfAny(['/', '\\', '%']) < 0;

        return ValueTask.FromResult<ResourceInfo?>(isStoredPdf
            ? new DocumentResourceInfo(source) { ContentType = "application/pdf", IsTrusted = true }
            : null);
    }
}
```

The host answers for what it serves:

- **Validating uploaded files**: their type, size and content, as its `IFileStore` does when a
  file arrives, since the viewer previews whatever an address serves.
- **Serving untrusted content from an origin of its own**, a domain apart from the application's,
  so a document opened outside the viewer, through its download link or its address, runs nothing
  in the application's origin.

## Register

The host implements the store and the reader over its own storage and registers them, with any
providers it adds:

```csharp
using Forma.Framework.Resources;
using Forma.Framework.Resources.Markdown;

var uploads = Path.Combine(builder.Environment.ContentRootPath, "uploads");

builder.Services.AddScoped<IFileStore>(_ => new UploadFolderStore(uploads));
builder.Services.AddScoped<IResourceContentReader>(_ => new UploadFolderReader(uploads));
builder.Services.AddScoped<IResourceProvider, MarkdownResourceProvider>();
```

[`formaui-net.AddOns.Resources.Markdown`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Resources.Markdown/README.md)
and [`formaui-net.AddOns.Resources.Office`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Resources.Office/README.md)
provide `MarkdownResourceProvider` and `OfficeResourceProvider`, which convert documents to a
`MarkupResourceInfo` through the host's `IResourceContentReader`.

A store and a reader over a folder whose files are served under `/uploads/`, the store taking
no file over 10 MB:

```csharp
using Forma.Framework.Resources;

public sealed class UploadFolderStore(string folder) : IFileStore
{
    private const long MaxFileBytes = 10 * 1024 * 1024;

    public async ValueTask<FileSaveResult> SaveAsync(FileContent content, CancellationToken cancellationToken)
    {
        if (content.Size > MaxFileBytes)
        {
            return FileSaveResult.Refused(new FileRefusal(FileRefusalReason.TooLarge, MaxFileBytes));
        }

        await using var destination = File.Create(Path.Combine(folder, content.Name));
        await content.Stream.CopyToAsync(destination, cancellationToken);

        return FileSaveResult.Saved(new FileResourceInfo($"/uploads/{content.Name}")
        {
            ContentType = content.ContentType,
            Size = content.Size,
        });
    }

    public ValueTask<bool> DeleteAsync(ResourceInfo resource, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, resource.Name);

        if (!File.Exists(path))
        {
            return ValueTask.FromResult(false);
        }

        File.Delete(path);

        return ValueTask.FromResult(true);
    }
}

public sealed class UploadFolderReader(string folder) : IResourceContentReader
{
    public ValueTask<Stream?> OpenAsync(string source, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, new ResourceInfo(source).Name);

        return ValueTask.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
    }
}
```

## Formatting measurements

`ResourceFormatter` writes measurements in the culture it is given: `FromByteCount` as `B`, `KB`,
`MB`, `GB` or `TB`, `FromDuration` as milliseconds, seconds, `m:ss` or `h:mm:ss`, and
`FromTransferRate` as a byte count per second, such as `1.5 MB/s` in English and `1,5 MB/s` in German.
The `FormatSize(culture)` extension method, in `Forma.Framework.Resources.Extensions`, writes a
resource's `Size` the same way, or `null` when the size is unknown.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
