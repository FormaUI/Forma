# Forma.AddOns.Resources.Markdown

A resource provider that converts a Markdown document into sanitized HTML, so `FormaFileViewer`
renders a `.md` or `.markdown` file as a page. The conversion is built on
[Markdig](https://github.com/xoofx/markdig) with its advanced extensions but the attributes a document
writes for an element in braces, so pipe tables, task lists, footnotes and the rest of that set render.

## Install and register

```pwsh
dotnet add package formaui-net.AddOns.Resources.Markdown --prerelease
```

```csharp
using Forma.Framework.Resources;
using Forma.Framework.Resources.Markdown;

var uploads = Path.Combine(builder.Environment.ContentRootPath, "uploads");

builder.Services.AddScoped<IResourceContentReader>(_ => new UploadFolderReader(uploads));
builder.Services.AddScoped<IResourceProvider, MarkdownResourceProvider>();
```

`MarkdownResourceProvider` reads the document through the host's `IResourceContentReader`;
[`Forma.Framework.Resources`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Resources/README.md)
shows a reader over an upload folder. A viewer pointed at a Markdown file then renders the page:

```razor
<FormaFileViewer Source="/uploads/notes.md" />
```

## What it produces

The provider claims an address by its extension, in any case, and returns a `MarkupResourceInfo`
whose `Html` is the page and whose `Size` is the document's byte count. The document is read as
UTF-8, honoring a byte order mark.

The provider converts a document of at most `MaxContentBytes`, `DefaultMaxContentBytes` or 1 MiB unless the host
sets it, and returns null for a longer one, as for an address it doesn't claim, reading it no further than one buffer
past the bound. A mebibyte holds about five hundred pages of prose, more than a reader reads as one page,
while it bounds the memory and the time one conversion of a file a reader uploaded can take. A
host sets it where it registers the provider:

```csharp
builder.Services.AddScoped<IResourceProvider>(services =>
    new MarkdownResourceProvider(services.GetRequiredService<IResourceContentReader>()) { MaxContentBytes = 4 * 1024 * 1024 });
```

The HTML is safe to render as trusted: raw HTML in the document renders as text, an attribute list
in braces renders as text too, the one style kept is a table column's alignment, and links keep
`http:`, `https:`, `mailto:`, `tel:`, relative and anchor addresses.

## Using it directly

A host can convert a document outside a viewer:

```csharp
var provider = new MarkdownResourceProvider(reader);

if (await provider.GetResourceAsync("/uploads/notes.md", cancellationToken) is MarkupResourceInfo page)
{
    Console.WriteLine(page.Html);
}
```

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
