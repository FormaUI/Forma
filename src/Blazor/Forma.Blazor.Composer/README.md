# Forma.Blazor.Composer

`FormaComposer`, a rich text authoring surface for Blazor: an editor with the toolbar, dialogs,
views and attachments an article or a page body needs, assembled from plugins the host picks. It is
a Forma input bound to a `ComposerDocument`, the content together with the format it is written
in, and it holds every HTML document to the library's sanitizer on the way in and on the way out.

**.NET 11 · Blazor components.**

## Install

```pwsh
dotnet add package formaui-net.Blazor.Composer --prerelease
```

The package depends on [`formaui-net.Blazor`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/README.md),
the library it is built on, and on
[`formaui-net.Framework.Composer.Extensibility`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Composer.Extensibility/README.md),
the contracts a plugin is written against.

## Register

```csharp
using Forma.Blazor;
using Forma.Blazor.Components.Composer;

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.AddFormaServerIntegration();
builder.Services.AddFormaComposer(composer => composer
    .AddRichTextEditor(editor => editor.TryAddDefaultFeatures())
    .TryAddDefaultPlugins());
```

`AddFormaServerIntegration()` registers what the composer needs from the library, the HTML sanitizer among it.
`AddFormaComposer` describes, once, the plugins every composer in the application is built from.

## Use

```razor
@using Forma.Blazor.Components.Composer
@using Forma.Framework.Composer.Documents

<FormaComposer @bind-Value="_body" />

@code {
    private ComposerDocument _body = new(ComposerDocumentFormat.Html, "<p>Draft.</p>");
}
```

`FormaComposer` binds with `@bind-Value`, inside an `EditForm` or on its own. The HTML the host
reads back is what the sanitizer allowed; a host persisting it still sanitizes on the server,
because the endpoint receiving the document cannot trust what the browser sent.

Two presets carry a fixed set of plugins of their own and need no `AddFormaComposer`:

```razor
@using Forma.Blazor.Components.Composer.RichTextEditor

<FormaStandardRichTextEditor @bind-Value="_body" />
<FormaCompactRichTextEditor @bind-Value="_summary" />
```

| Component | What it is |
| --- | --- |
| `FormaComposer` | The composer: the editors it is given, each with its own toolbar, a switcher between editors and views, the attachments list and the status strip. |
| `FormaStandardRichTextEditor` | Rich text with paragraph formats, typography, basic formatting, lists, alignment and direction, links, images, tables and horizontal rules. |
| `FormaCompactRichTextEditor` | Rich text with typography, basic formatting, alignment and direction, and links, for a blurb or a summary. |

All three take `Disabled`, `ReadOnly` and `Options`, and a read-only composer shows no toolbar.
`FormaComposer` also takes `Plugins`, a `ComposerDefinition` of its own in place of the
application's, `ActiveEditorId` with `ActiveEditorIdChanged` to bind the active editor, and
`History` for an undo stack the host holds; `SwitchEditorAsync` switches the editor from code.

`ComposerOptions` sets `ShowToolbar`, `ShowEditorSwitcher`, `DefaultEditorId` for the editor that
opens where more than one can show the document, `IsResizable` for the grip that drags
the composer taller, `HistoryCapacity` for the undo stack, `PlainTextUpdateOn` for when text
typed into the plain text editor reaches the composer: as each character is typed, or, set to
`TextUpdate.Change`, as the editor commits its edit, as it loses the focus or before a shortcut runs,
and `MaxLength` for the most characters a reader can bring the document to in an editor's canvas,
`DefaultMaxLength`, the 16 Mi characters a transfer between the browser and .NET carries, unless it says otherwise.

An editor shows a document of its own format, and a plain text editor shows any document as its
source text. A document no registered editor can show opens in a plain text editor, so a
`FormaStandardRichTextEditor` bound to a plain text or a Markdown document shows its text in a
text area, never as markup.

## Choosing the plugins

Every editor and every capability is a plugin, and where a plugin is registered is where it
applies: on the composer it reaches every editor and view, under an editor that editor's surface,
under a view that view's bar. A plugin with an options record is configured where it is
registered.

```csharp
using Forma.Blazor.Components.Composer;
using Forma.Blazor.Components.Composer.Plugins;
using Forma.Blazor.Components.Composer.RichTextEditor.Plugins;
using Forma.Blazor.Components.Composer.RichTextEditor.Views;

builder.Services.AddFormaComposer(composer => composer
    .AddRichTextEditor(editor => editor
        .AddFeaturePlugin<ParagraphFormatPlugin>()
        .AddFeaturePlugin<BasicFormattingPlugin>()
        .AddFeaturePlugin<ListPlugin>()
        .AddFeaturePlugin<LinkPlugin>()
        .AddFeaturePlugin<ImagePlugin>()
        .AddFeaturePlugin<TablePlugin, TablePluginOptions>(options => options.MaxRowCount = 12)
        .AddFeaturePlugin<FileUploadPlugin>()
        .AddViewPlugin<RichTextPreviewViewPlugin>())
    .AddFeaturePlugin<MaximizePlugin>());
```

Each composer builds its own instance of every plugin from the description. A composer with no
editor registered uses the plain text editor.

`TryAddDefaultFeatures()` on the rich text editor registers every rich text plugin, attaching,
the selection bar and both views; on the plain text editor it registers attaching.
`TryAddDefaultPlugins()` on the composer registers maximizing and the shortcuts reference. Each
adds only what that scope has not registered itself, so a host changes one plugin's options by
registering it with them beside the defaults.

### Editors

| Plugin | Format | What it authors |
| --- | --- | --- |
| `RichTextEditorPlugin` | `Html` | A visual canvas, hosting the rich text plugins, the selection bar and the two views. |
| `PlainTextEditorPlugin` | `PlainText` | A text area. |

Switching editor is an undoable step.

### Rich text plugins

In `Forma.Blazor.Components.Composer.RichTextEditor.Plugins`, each registered under the rich text
editor.

| Plugin | Contributes | Options |
| --- | --- | --- |
| `BasicFormattingPlugin` | Bold, italic, underline, strikethrough, inline code, clear formatting, and subscript and superscript where its options include them | `BasicFormattingPluginOptions`: `IncludeSubscriptAndSuperscript` |
| `ParagraphFormatPlugin` | Paragraph, headings 1 to 6, blockquote, lead paragraph | |
| `TypographyPlugin` | Font family, font size, line height, text color, highlight color | `TypographyPluginOptions`: the choices offered, each color a `TypographyColor` with the English name readers know it by, and `FontSizeUnit`, `Rem` or `Points` |
| `ListPlugin` | Bulleted and numbered lists, indent, outdent | |
| `AlignmentBidiPlugin` | Alignment and paragraph direction | |
| `LinkPlugin` | Links and anchors | |
| `ImagePlugin` | An image by address, with alt text and caption | |
| `VideoPlugin` | A video placeholder carrying the address, title and autoplay | |
| `TablePlugin` | Tables, their rows, columns and header row | `TablePluginOptions`: default and maximum rows and columns, and `IncludeHeader` |
| `HorizontalRulePlugin` | A thematic break | |
| `EmojiPlugin` | An emoji picker | `EmojiPluginOptions`: the picker's `EmojiPickerOptions` |
| `SpecialCharacterPlugin` | A palette of typographic and mathematical symbols | `SpecialCharacterPluginOptions`: the `Characters` offered |
| `ClipboardPlugin` | Paste as plain text, paste from Word, select all | |
| `TemplatePlugin` | Document templates, inserted at the caret or replacing the document | `TemplatePluginOptions`: the `ComposerTemplate` list, and `ReplaceContent` |
| `EmbedPlugin` | An embed placeholder the host resolves | |

Double-clicking a link, image, video or embed reopens its dialog. The markup a paste or a drop brings
passes through the sanitizer before the canvas shows it, so the canvas holds what the document will.
Typed content passes through it too, and so do a template, markup a plugin writes into the canvas, a
document a converter produces and a document the host's `History` holds. A stored file a plugin
inserts at an address its element doesn't allow goes in as its name alone.

The link and image dialogs refuse an address the sanitizer wouldn't keep on their element: a link
takes a web, mail or telephone address or a path within the site, and an image a web address, a
path within the site or an inline picture.

### Plugins for any editor

In `Forma.Blazor.Components.Composer.Plugins`.

| Plugin | Contributes |
| --- | --- |
| `FileUploadPlugin` | Attaching files from the author's device to `ComposerDocument.Attachments`, listed beneath the canvas; `FileUploadPluginOptions.Picker` sets the files accepted, a file larger than its `MaxFileSize`, or than 10 MiB where it sets none, refused as it is picked. |
| `MaximizePlugin` | A toggle filling the viewport with the composer. |
| `SelectionBarPlugin` | A toggle for the formatting bar that follows a selection. |
| `ShortcutsPlugin` | A reference of every shortcut the surface answers, opened from the toolbar or with Ctrl+/. |

An attachment opens in a new tab from its name in the list. One whose address a link doesn't allow,
`javascript:` among them, is listed by its name alone, as
[`Forma.Framework.Sanitization`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Sanitization/README.md#addresses)
sets out.

### Views

In `Forma.Blazor.Components.Composer.RichTextEditor.Views`, each registered under the rich text
editor and reached from the switcher.

| Plugin | Shows |
| --- | --- |
| `RichTextPreviewViewPlugin` | The document as a reader sees it, at the width on offer, on a paper size or at a device width, turned to landscape or zoomed; printed, or exported as an HTML file. |
| `RichTextSourceViewPlugin` | The document's HTML one block per numbered line; copied, or downloaded. |

## Suggestions at the caret

**A feature plugin that is also an `ISuggestionProvider` offers its suggestions as the author types one of its
triggers,** such as `@`, in the rich text editor and the plain text editor alike. A plugin registered at the
composer's root is in play in every editor, and one registered under an editor in that editor alone.
[`Forma.Framework.Suggestions`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Suggestions/README.md)
sets out writing a provider:

```csharp
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Suggestions;

public sealed class MemberSuggestionsPlugin(MemberDirectory directory) : IComposerFeaturePlugin, ISuggestionProvider
{
    public string Id => "members";

    public IReadOnlyList<string> Triggers { get; } = ["@"];

    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    public Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
        => directory.FindAsync(search.Text, cancellationToken);
}
```

```csharp
builder.Services.AddFormaComposer(composer => composer
    .AddRichTextEditor(editor => editor.TryAddDefaultFeatures())
    .TryAddDefaultPlugins()
    .AddFeaturePlugin<MemberSuggestionsPlugin>());
```

The list opens, narrows and writes a suggestion as a text field's does, as
[the library's README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/README.md#suggestions-at-the-caret) sets out.

- **The plugins in play on the active editor offer their suggestions together,** merged in the order they're
  registered, as `CompositeSuggestionProvider` merges them.
- **An accepted suggestion is an undo step of its own.** The editor commits what the author typed before it, then the
  suggestion, so Undo takes the suggestion back alone, the caret where it began, and Redo writes it again, the caret
  after it.
- **The rich text editor reads what follows a trigger across its formatting,** so `@a<b>na</b>` searches for `ana`.
  What the author typed lies within one block: a block's boundary, a line break and content other than text, such as
  a picture, end it.
- **A suggestion that would take the document past `ComposerOptions.MaxLength` is shown unavailable,** and choosing
  it writes nothing. The rich text editor's limit counts its markup, so near it a suggestion holding `&`, `<` or `>`
  can pass it once written, and the composer refuses it as it refuses typing past the limit.
- **A disabled or read-only composer opens no list,** and a composer rendered statically offers nothing.

## Labeled text

**A feature plugin that is also an `IComposerTextLabelPlugin` shows each stretch of the rich text editor's text that
its pattern matches by a label it gives,** while the document keeps the text. A mention stored as `@ana.levi` reads
Ana Levi in the canvas and the Preview, and the Source view, the document and what a host saves hold `@ana.levi`. A
plugin is in play where a suggestions plugin would be, and one plugin can both suggest a mention and label it:

```csharp
using Forma.Framework.Composer.Plugins;

public sealed class MemberLabelsPlugin(MemberDirectory directory) : IComposerFeaturePlugin, IComposerTextLabelPlugin
{
    public string Id => "member-labels";

    public string TextLabelPattern => @"@[\p{L}.]+";

    public event Action? TextLabelsChanged;

    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    public async ValueTask<IReadOnlyList<ComposerTextLabel>> GetTextLabelsAsync(IReadOnlyCollection<string> texts, CancellationToken cancellationToken = default)
    {
        var members = await directory.FindByHandlesAsync(texts, cancellationToken);

        return [.. members.Select(member => new ComposerTextLabel(member.Handle, member.Name))];
    }

    // A member renamed, so the editor asks for its labels again.
    public void OnMemberRenamed()
        => TextLabelsChanged?.Invoke();
}
```

- **The pattern is the source of an ECMAScript regular expression,** which the browser matches with the flags `g` and
  `u`, so `\p{L}` matches a letter of any script. A pattern the browser won't compile fails the component with an
  `ArgumentException` naming the plugin and the pattern.
- **A match lies within one text of one block,** and a match of no length labels nothing. Plugins match in the order
  they're registered, and where two matches overlap, the earlier plugin's wins.
- **The editor asks a plugin for the labels of the texts it holds none for,** as an edit commits and as it loads a
  document, and draws each label once the plugin answers. A text the plugin leaves out stays as typed. An accepted
  suggestion and an inserted text are labeled before they're written, so a mention never shows its handle first. The
  paragraph an input method composes in is labeled once the composition commits.
- **Raising `TextLabelsChanged` asks the plugin again for every text it labels.** The text and the caret stay where
  they are, and the refresh is no undo step.
- **A label behaves as one character.** The caret steps over it and a deletion removes it whole. Copy, cut and drag
  carry the text it stands for, and so do the Preview's copy and drag, and the link dialog's text. Undo and redo
  restore the text, and its label is drawn again.
- **A label is text, never markup,** and a screen reader reads the label.

## What a host supplies

Each registration is optional and enables one thing.

| Registration | What it enables |
| --- | --- |
| `IFileStore` (`Forma.Framework.Resources`) | Uploading attachments through `FileUploadPlugin`, into the store. |
| `IComposerDocumentConverter` (`Forma.Framework.Composer.Documents`) | Switching between editors whose formats differ, for the pair of formats it converts. |
| `IHtmlSanitizer` or `IMarkupPolicy` (`Forma.Framework.Sanitization`) | A sanitizer of the host's own, or the library's with rules of the host's own, registered before `AddFormaServerIntegration()`, and in a WebAssembly client before `AddFormaWebAssemblyIntegration()`. |

```csharp
using Forma.Framework.Resources;

builder.Services.AddScoped<IFileStore, UploadFolderStore>();
```

[`Forma.Framework.Resources`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Resources/README.md)
documents the store, and
[`Forma.Framework.Sanitization`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Sanitization/README.md)
the sanitizer and its policy.

## Saving what authors write

The sanitizer's policy decides what markup a document may hold, not the plugins chosen. A composer
without `TypographyPlugin` or `ImagePlugin` offers no button for a font or a picture, yet pasted or
submitted HTML still carries whatever the policy allows; a host that must refuse a construct
narrows the policy.

The composer sanitizes as the author writes, and the endpoint saving the document sanitizes again,
because it cannot trust what the browser sent. Both apply one policy when the host registers it,
as an `IMarkupPolicy` or an `IHtmlSanitizer`, ahead of Forma's registrars on the server and in a
WebAssembly client alike, and resolves `IHtmlSanitizer` where it saves:

```csharp
using Forma.Framework.Sanitization;

builder.Services.AddSingleton<IMarkupPolicy, ArticleMarkupPolicy>();

app.MapPost("/articles/{id}", async (string id, ArticleBody body, IHtmlSanitizer sanitizer, ArticleStore store) =>
    await store.SaveAsync(id, sanitizer.Sanitize(body.Html)));
```

What the composer kept passes that second pass unchanged, so a document saved and loaded again
opens as the author left it.

## Rendering the document to readers

The library's `forma-prose.css`, which `FormaPageHead` links, styles an authored document:
headings, quotes, code, lists, tables, figures and links. A host renders a document inside an
element carrying the `forma-prose` class, so readers see it as the canvas and the preview showed
it. That element takes `contain: layout paint`, as the canvas and the preview do, so an element the
document positions, through a class the host's stylesheet positions or a style its policy keeps,
draws inside it rather than over the host's page.

The video and embed plugins write placeholders, which a host replaces with the player, form or
widget each stands for:

```html
<div class="forma-composer-video" data-video-url="…" data-video-title="…" data-autoplay="true">…</div>
<div class="forma-composer-embed" data-embed-type="…" data-embed-id="…" data-settings="…">…</div>
```

A placeholder is a `div` its class names, whose attributes carry what it stands for, so a website
and a native application render one stored document alike. A renderer replaces the whole `div`,
reading its attributes rather than its content:

| Placeholder | Attribute | Holds |
| --- | --- | --- |
| `forma-composer-video` | `data-video-url` | The video's address, always present |
| | `data-video-title` | Its title, where the author gave one |
| | `data-autoplay` | `true` where it plays as it is shown, and absent otherwise |
| `forma-composer-embed` | `data-embed-type` | The kind of thing the host embeds |
| | `data-embed-id` | Which one of that kind |
| | `data-settings` | The settings the author gave it, where there are any |

The video placeholder holds a paragraph linking to its address, named by its title or by the
address, so it reads as a link where it is left as is; the embed placeholder holds `[Embed: …]`
with its type, or its id where it has no type.

## Localization

The composer's strings localize through the library's localization, with `AddFormaLocalization()` from
`formaui-net.Framework.Localization.Runtime`.
Each language is a locale pack the application references, such as
`formaui-net.Blazor.Locales.Hebrew` or `formaui-net.Blazor.Locales.Spanish`.

## Extending

A class implementing `IComposerFeaturePlugin` adds a capability, one implementing
`IComposerEditorPlugin` an editor with a canvas of its own, and one implementing
`IComposerViewPlugin` a view; each is registered like the package's own. A format is a value a host
makes with `new ComposerDocumentFormat("…")`, and an `IComposerDocumentConverter` carries a document
between two formats.
[`Forma.Framework.Composer.Extensibility`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Composer.Extensibility/README.md)
documents the contracts, with an example plugin.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
