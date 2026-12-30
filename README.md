# Forma.Blazor

A Blazor component library for .NET 11: form inputs and pickers, dialogs, popovers and toasts, toolbars and menus,
tabs and layout, file pickers, uploaders and viewers, icons, emoji and windows. Every component is localized, lays
itself out in either reading direction, and draws from one set of design tokens a host can retheme.

In this README:

1. [First use](#first-use): [install](#install) and [set up a server host](#set-up-a-server-host)
2. [Example](#example)
3. [Upgrade](#upgrade)
4. [Use the components](#use-the-components)
5. [Styling and theming](#styling-and-theming)
6. [Localization](#localization)
7. [Switching the culture](#switching-the-culture)
8. [WebAssembly components](#webassembly-components)
9. [Blazor Hybrid](#blazor-hybrid)
10. [What the registration does](#what-the-registration-does)
11. [Limits](#limits)
12. [More packages](#more-packages)
13. [Project](#project)

## First use

**Requirements.** .NET 11, and a host that renders Blazor components:

- a Web App under Interactive Server, WebAssembly or Auto;
- a standalone WebAssembly app;
- a Blazor Hybrid application: WPF, Windows Forms or MAUI on Windows, or MAUI on Android, iOS or Mac Catalyst.

**Availability.** Forma's packages are release candidates on nuget.org, so every install asks for a pre-release with
`--prerelease`. Until `1.0.0`, a release can change the contract wherever a better design calls for it, and
[the changelog](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/CHANGELOG.md) says how to migrate from each change that
breaks what the release before it allowed. From `1.0.0`, Forma follows Semantic Versioning.

### Install

```pwsh
dotnet add package formaui-net.Blazor.Server --prerelease
dotnet add package formaui-net.Framework.Localization.Runtime --prerelease
dotnet add package formaui-net.Framework.Localization.Json --prerelease
```

- `formaui-net.Blazor.Server` is the library's server half. It brings the library and the Framework packages it
  builds on.
- `formaui-net.Framework.Localization.Runtime` is the localization runtime the components read their strings
  through, in every locale file format the application's build records.
- `formaui-net.Framework.Localization.Json` is the JSON locale file format, which the locale packs and the
  application's own files are written in.

The library's strings are English. Each other language is a locale pack of its own:

```pwsh
dotnet add package formaui-net.Blazor.Locales.Hebrew --prerelease
dotnet add package formaui-net.Blazor.Locales.Spanish --prerelease
```

### Set up a server host

These steps set up a Web App whose components render under Interactive Server. A Web App that renders components
under WebAssembly or Auto continues with [WebAssembly components](#webassembly-components), and a desktop or mobile
application follows [Blazor Hybrid](#blazor-hybrid) instead.

**1. Register the services** in `Program.cs`:

```csharp
using Forma.Blazor;
using Forma.Framework.Localization.Runtime;

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddFormaLocalization();
builder.AddFormaServerIntegration();
```

`AddFormaServerIntegration()` registers every service the components use, and what an interactive server circuit needs. A
host can replace any of them, and these calls can come in any order; [what the registration
does](#what-the-registration-does) sets out what is registered and how to configure it.

**2. Render the document head** in `App.razor`:

```razor
@using System.Globalization
@using Forma.Blazor.Components.Page

<!DOCTYPE html>
<html lang="@CultureInfo.CurrentUICulture.Name"
      dir="@(CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? "rtl" : "ltr")">
<head>
    <FormaPageHead Title="My App" IconHref="@Assets["favicon.svg"]">
        <link rel="stylesheet" href="@Assets["app.css"]" />
        <link rel="stylesheet" href="@Assets["MyApp.styles.css"]" />
    </FormaPageHead>
</head>
<body>
    <Routes />
    <FormaReconnectNotice />
    <script src="@Assets["_framework/blazor.web.js"]"></script>
</body>
</html>
```

`FormaPageHead`, from the server half, writes the document head and links Forma's stylesheets. Your stylesheets go
in its child content, which renders after Forma's, so your styles win. Setting `dir` from the culture lays every
component out right to left in a right-to-left language.

`FormaReconnectNotice`, from the server half too, tells the reader in Forma's look and their language that the
page's circuit is down and while Blazor reconnects it, in place of .NET's own notice, as the
[server half's README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Server/README.md#the-reconnect-notice)
sets out.

`Title` is the document's title wherever a page sets none of its own with `PageTitle`. Where `Routes` takes a render
mode, give `FormaPageHead` the same one, so a page's title follows the page once it's interactive:

```razor
<FormaPageHead Title="My App" PageRenderMode="InteractiveServer" />
...
<Routes @rendermode="InteractiveServer" />
```

**3. Map the components** with the Interactive Server render mode:

```csharp
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Forma.Blazor._Imports).Assembly);
```

[The Showcase](https://github.com/FormaUI/Forma/tree/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Showcase) is a complete host that
renders every component in every state.

## Example

```razor
<FormaTextBox @bind-Value="Model.Name" Label="Name" />
<FormaButton Variant="ButtonVariant.Primary" OnClick="SaveAsync">Save</FormaButton>
```

It draws a text field labeled Name, bound to `Model.Name`, and a primary Save button that calls `SaveAsync` when
pressed.

## Upgrade

[The changelog](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/CHANGELOG.md) lists each release's changes, newest
first, each carried by the packages that release published. Each of Forma's packages is at the version of the release
that last changed it, so one release holds packages at several versions. Each GitHub release attaches its release
manifest, which lists every package's version in that release. A host moves to a release with Dev-Workflows' upgrade command, which sets each of the host's references to
Forma's packages, direct or through another package, to the version that release lists, and restores:

```pwsh
Update-ProductRelease -Repository FormaUI/Forma -Version <version>
```

The command, and `Test-PackageResolution`, which checks what a restore resolved against a release, are in
[Dev-Workflows' tooling](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md#individual-package-versions).

## Use the components

Components live in `Forma.Blazor.Components.{Category}` namespaces, such as `Forma.Blazor.Components.Buttons` and
`Forma.Blazor.Components.Feedback`. The services and values they take live in `Forma.Framework.*` namespaces, such as
`Forma.Framework.Feedback` and `Forma.Framework.Icons`. Add the ones you use to `_Imports.razor`.
[The component catalog](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/component-catalog.md) lists every
component, one line each.

### Lay out fields

A field brings no space around itself; the layout that holds it does. A form whose fields stand one above another
gives its container a gap. A row of fields lines up with flex or grid, where every field, and a `FormaSearchBox`
given a `Label`, stands at one height while its label fits one line; a longer label wraps, and its field grows to
hold it:

```razor
<div style="display: flex; flex-direction: column; gap: var(--space-4)">
    <FormaTextBox @bind-Value="Model.Name" Label="Name" />
    <div style="display: flex; flex-wrap: wrap; align-items: flex-start; gap: var(--space-2)">
        <FormaSearchBox Label="Search" @bind-Value="Query" />
        <FormaSelect TValue="int?" @bind-Value="Model.Status" Options="Statuses" Label="Status" />
    </div>
</div>
```

Aligning a row at its top edge keeps the boxes level when a validation message shows under one of them, or a label
wraps in one.

### Forms and long text

**Forma stays within Blazor Server's default message limit, 32 KB**, so a host has no need to raise
`MaximumReceiveMessageSize` for Forma, as [Limits](#limits) sets out:

- A Forma text field sends the server what the reader changes as they type, rather than its whole text, so a long
  text never outgrows a message.
- Every other value a reader can make large in a Forma component travels in pieces past a message's size: a
  composer's document, a selection across a long list, a page composed for printing.

**A form's submit waits for the form's fields.** A submit `FormaButton`, and a `FormaButton` or `FormaInputScope` set
to `ReadsForm`, as an action previewing the whole form is, waits before it acts until every Forma field in the form
holds what the reader typed, a `FormaComposer` among them. It acts on the text as the reader left it when they pressed
it, so it doesn't act where the reader edits a field while it waits, and pressing it again acts on the newer text. It
doesn't act where a field's text didn't arrive either, and that field says why: a text longer than the field accepts
waits for the reader to shorten it, and a text lost on its way is asked for once more as the action is pressed again.
Any other action in the form acts at once, so a step, a Cancel or a composer's command stays usable beside a field
whose text didn't arrive.

**A form of the host's own waits the same way, with nothing added.** Its submit, by Enter or a plain submit button,
waits for its Forma fields before it validates. A field whose text didn't arrive, or that the reader edits while the
submit waits, fails the validation, so `OnValidSubmit` sees what the reader submitted or isn't called:

```razor
<EditForm Model="Model" OnValidSubmit="SaveAsync">
    <FormaTextArea @bind-Value="Model.Notes" Label="Notes" />
    <button type="submit">Save</button>
</EditForm>
```

`ValidateAsync` waits the same way. `SettleEditsAsync` waits alone, for an action of the host's own that reads the
form without validating it.

### Suggestions at the caret

**`FormaTextBox` and `FormaTextArea` offer suggestions as the reader types a trigger,** such as `@`, where
`Suggestions` names a provider. A provider is an `ISuggestionProvider`, and
[`Forma.Framework.Suggestions`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Suggestions/README.md)
sets out writing one and merging several:

```razor
@using Forma.Framework.Suggestions

<FormaTextBox @bind-Value="Model.Subject" Label="Subject" Suggestions="_suggestions" />
<FormaTextArea @bind-Value="Model.Message" Label="Message" Suggestions="_suggestions" />

@code {
    private ISuggestionProvider _suggestions = default!;

    protected override void OnInitialized()
        => _suggestions = new CompositeSuggestionProvider(new MemberSuggestions(Directory), new TagSuggestions());
}
```

The list opens once the reader pauses after a trigger that starts a word, and narrows as they type on. ArrowDown and
ArrowUp choose an option, and Enter or a click writes its text in place of the trigger and what followed it, the caret
after it. Escape closes the list, and typing on after it opens none until a trigger starts another word.

- **Pass the same provider on each render,** held in a field as above. A field given another provider closes its open
  list, so a provider made in the markup, as `Suggestions="new TagSuggestions()"`, closes it on each render.
- **An accepted suggestion is an edit like typing.** The value, `ValueChanged`, validation and the character count
  each hear it once, a field that updates on change commits it with the rest of its text, and a form's submit waits
  for it as it waits for typing.
- **An undo takes no accepted suggestion back.** In Chromium and in WebKit, Safari's engine, an undo right after an
  acceptance leaves the text as the acceptance wrote it.
- **A suggestion longer than the field has room for is shown unavailable,** measured against the field's
  `MaxLength`, and choosing it writes nothing.
- **A disabled or read-only field opens no list,** a field in a disabled `fieldset` among them, and turning on a
  field's `Disabled` or `ReadOnly` closes its list.
- **A field rendered statically offers nothing.** It renders as a field without a provider does, and offers
  suggestions once it renders interactively.
- **A text box of `TextInputType.Email` refuses a provider,** throwing `InvalidOperationException`, since the browser
  gives an email input no selection to write a suggestion through.

### Markup and addresses from data

**Markup a component renders from data has passed a sanitizer first.** `FormaComposer` holds every document it shows
to the registered `IHtmlSanitizer`, as [its README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Composer/README.md#saving-what-authors-write)
sets out. `FormaFileViewer` renders a page as the provider that converted it sanitized it, as
[`Forma.Framework.Resources`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Resources/README.md)
sets out, and `FormaVideoPlayer` renders a service's markup as its provider builds it, every part of the address
encoded.

**A component writes an address only where its kind allows it**, whatever the host or a reader gave it:

- A link takes a relative address or an `http`, `https`, `mailto` or `tel` one: `FormaButton`'s `Href`,
  `FormaDropDownMenuItem`'s, `FormaBreadcrumb`'s, `FormaLinkTabs`' and `FormaStepper`'s, `FormaShareMenu`'s networks
  and `FormaVideoPlayer`'s link to a service's own page.
- A link that downloads, one carrying `download` such as `FormaShareMenu`'s and `FormaFileViewer`'s Download, may also
  take a `blob:` or `data:` address, which the download saves rather than opens.
- A source takes a relative address or an `http`, `https` or `blob:` one, or a `data:` address of its element's own
  kind: an image for `FormaFileViewer`'s picture, `FormaEmoji`'s image or sheet and `FormaVideoPlayer`'s placeholder,
  a video for `FormaVideoPlayer`'s file, an audio for `FormaFileViewer`'s, and a WebVTT file for a caption track. A
  frame's or an object's source, `FormaFileViewer`'s document and `FormaVideoPlayer`'s embedded player, takes no
  `data:` address.

**An address its kind doesn't allow is written inert.** The element keeps its text and takes no address, so a
`javascript:` link reads as text that goes nowhere, and the component's log records the refusal at `Debug`, naming the
address's scheme but never the address. Where a component has a state for having no source, it shows that state:
`FormaEmoji` draws the emoji in the reader's font, and `FormaVideoPlayer` says the video is unavailable. [`Forma.Framework.Sanitization`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Sanitization/README.md#addresses)
sets out each kind's schemes. A component of the host's own, built on `FormaComponentBase`, holds an address to the
same rule through `Context.GetAllowedAddress(address, kind)`.

### Why a control is disabled

Every control that takes `Disabled`, a button, an input, a menu or a toolbar, also takes `DisabledReason`, and so do a
toolbar's items, a select's options and a share menu's actions beside their `IsDisabled`. A control disabled with a
reason stays in the tab order and the pointer's reach, does nothing when pressed, and shows the reason as its tooltip
on hover, focus and tap; screen readers hear it as the control's description. An input disabled with a reason keeps
its value, posted as a read-only one's is. One disabled without a reason leaves the tab order, as the browser disables
it:

```razor
<FormaButton Disabled="!HasTitle" DisabledReason="Give the draft a title before you publish it." OnClick="PublishAsync">
    Publish
</FormaButton>
```

`FormaTooltip` gives any control a tooltip of its own: the control names it in its `aria-describedby`.

```razor
<FormaButton aria-describedby="save-tip">Save Draft</FormaButton>
<FormaTooltip Id="save-tip" Text="Saved drafts are kept for thirty days." />
```

### Toasts and confirmation dialogs

Toasts and confirmation dialogs are raised through a service and drawn by a component. Place the component once
where it renders interactively: in a layout under global interactivity, or on the page itself:

```razor
@page "/articles"
@rendermode InteractiveServer
@inject IConfirmDialogService Confirm
@inject IToastService Toasts

<FormaButton Variant="ButtonVariant.Danger" OnClick="DeleteAsync">Delete</FormaButton>

<FormaConfirmDialog />
<FormaToastContainer />

@code {
    private async Task DeleteAsync()
    {
        if (await Confirm.ConfirmAsync("Delete this article?", "Delete", "Cancel"))
        {
            await Toasts.ShowAsync("Article deleted.");
        }
    }
}
```

### Status badges

`FormaStatusBadge` draws a status the application defines, so the host registers its statuses as an
`IStatusBadgeCatalog`:

```csharp
using Forma.Framework.Css;
using Forma.Framework.Feedback;
using Forma.Framework.Icons;

builder.Services.AddSingleton<IStatusBadgeCatalog>(new StatusBadgeCatalog(
[
    new("draft", CssColor.FromRgba(98, 105, 118, 0.12), CssColor.FromHex(0x2c384a)) { Marker = Glyph.Pen },
    new("published", CssColor.FromRgba(40, 167, 69, 0.14), CssColor.FromHex(0x1c7430)) { Marker = Glyph.CircleCheck }
]));
```

```razor
<FormaStatusBadge Text="Published" Status="published" />
```

### Icons

`FormaIcon` draws an `Icon`, which is one of:

- a `Glyph`, named for what it means;
- a `Brand` mark;
- a single `Rune`, set in the symbol font.

Each converts to an icon. `Icon.FromGlyph` picks a glyph's `GlyphVariant`, the outline or the solid shape in the
library's own set:

```razor
<FormaIcon Icon="Glyph.Save" />
<FormaIcon Icon="Brand.GitHub" />
<FormaIcon Icon="Icon.FromGlyph(Glyph.Save, GlyphVariant.Alternate)" />
```

An icon is decorative, hidden from assistive technology, so the control or the text beside it names what it shows.
An icon standing alone, as a mark linking to its brand, is named by its `Label`:

```razor
<a href="https://github.com/FormaUI/Forma"><FormaIcon Icon="Brand.GitHub" Label="Forma on GitHub" /></a>
```

The artwork ships inside the library. A host that wants another set registers its own `IIconProvider`. A subtree or
a single icon names a provider through a cascading value or the `Provider` parameter, and the library's artwork
draws whatever that provider declines.

A part that shows one icon in each of many items, a check beside each selected row, draws it as markup rather than an
icon in each item: `FormaIcon.RenderIcon` reads the artwork once, from the provider the part names and then the
registered one, as an icon does, and returns the element an icon draws, which every item writes:

```csharp
_check = FormaIcon.RenderIcon(Glyph.Check, IconSize.Small, cascadingProvider, registeredProvider);
```

### Emoji

`FormaEmoji` draws an emoji through `IEmojiProvider`, in the reader's platform font by default. `FormaEmojiPicker`
browses the set an `IEmojiCatalog` describes.

The [Twemoji artwork pack](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Emojis.Twemoji/README.md)
supplies both. Register it on each side, the server and a client, beside the product's registrar there, in either
order:

```pwsh
dotnet add package formaui-net.AddOns.Emojis.Twemoji --prerelease
```

```csharp
builder.Services.AddFormaTwemojiPack();
builder.AddFormaServerIntegration();
```

## Styling and theming

`FormaPageHead` links these stylesheets in this order. A host that links them itself takes the ones it needs:

| Stylesheet | Contents | Take it when |
|------------|----------|--------------|
| `forma-tokens.css` | Custom properties only | Always; every component reads them |
| `forma-reset.css` | Box sizing, form-element font inheritance, reduced motion | Your app has no reset of its own |
| `forma-base.css` | Body typography and link colors | You want Forma's look for the page |
| `forma-input.css` | The input box every field draws: border, radius, colors, focus ring | You use any Forma input |
| `forma-prose.css` | Headings, quotes, code, lists, tables, figures and links in a composed document | You render `FormaComposer` content |

Each lives under `_content/Forma.Blazor/`.

Forma's own theme draws a light scheme and a dark one, so a page naming `data-forma-scheme="dark"` or `system` on
`<html>`, as below, draws Forma dark with nothing more to link. Forma High Contrast is a theme of its own, for readers
who need more contrast than Forma's gives: every text past 7:1 and every border past 3:1, in both schemes. A host
links `forma-high-contrast.css` after the tokens and names `forma-high-contrast` where the reader chooses it.

A theme is a rule naming it, `[data-forma-theme="its-name"]`, in a stylesheet loaded after Forma's. It sets the base
tokens, the values nothing else derives:

- the gray scale, from the paper, `--gray-0`, to the ink, `--gray-800`;
- the six role solids, `--primary-color` to `--info-color`;
- the canvas, `--backdrop-canvas-bg-color`, the backdrop every other backdrop is laid on;
- the four chart series, `--chart-series-1-color` to `--chart-series-4-color`.

Every other token follows from them, hover, focus, links, backdrops, popovers and borders among them, and a theme may
set any of those too. A value that differs between the light and the dark scheme is a color, written once as
`light-dark(light, dark)`:

```css
[data-forma-theme="harbor"] {
    --gray-0: light-dark(#ffffff, #1e1f22);
    --gray-100: light-dark(#f3f4f6, #2b2d31);
    --gray-800: light-dark(#1f2937, #f2f3f5);
    --primary-color: light-dark(#6f42c1, #b794f4);
    --primary-fg-color: light-dark(#ffffff, #1a1033);
    --primary-ink-color: light-dark(var(--primary-emphasis-color), color-mix(in srgb, var(--primary-color) 70%, white));
    --backdrop-canvas-bg-color: light-dark(var(--gray-100), #141517);
    /* … the rest of the scale, the other solids and the four series */
}
```

An element draws the theme and the scheme it names, and so does everything inside it, so the page names them on
`<html>` and a part of the page can name others:

```html
<html lang="en" data-forma-theme="harbor" data-forma-scheme="system">
```

A part of a page names its own through `FormaThemeScope`, which writes the attributes it is given on an element laid
out as though it weren't there:

```razor
@using Forma.Blazor.Components.Themes
@using Forma.Framework.Themes

<FormaThemeScope Theme="harbor" Scheme="ColorSchemePreference.Dark">
    <SiteFooter />
</FormaThemeScope>
```

`data-forma-scheme` is `light`, `dark` or `system`, which draws the scheme the device prefers. An element naming only a
theme draws it in its surroundings' scheme, and one naming only a scheme draws its surroundings' theme in it. A page
naming neither draws Forma's own theme in its light scheme, with each token a stylesheet of its own sets on `:root` in
place of Forma's.

A host registers each theme it offers with `AddFormaThemes`, beside Forma's own two, as [the themes package's
README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes/README.md#registering-themes)
sets out. A server host draws the reader's choice from the first paint: its pipeline adds `UseFormaThemes()` and
`MapFormaThemes()`, and its `App` writes the choice on `<html>`, as [the server half's
README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Blazor.Server/README.md#setting-it-up)
shows. A component switches the theme in place, in any runtime, through `IThemeSwitch`, as [the coordinator's
README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Browser.Interop/README.md#switching)
shows.

`FormaThemePicker` gives the reader that choice: the registered themes and the System, Light and Dark preferences.
Interactive, it switches the page at each change; rendered statically, it is a form whose Apply button posts the choice
to `MapFormaThemes()`, so a reader with no script running still switches. For a menu, such as a header's, its `Layout`
of `ThemePickerLayout.Buttons` offers each theme and each scheme as a button that applies its choice as it's pressed,
statically too, the choice in force pressed. A statically rendered picker's forms carry an antiforgery token only where
the application validates tokens, so where it checks a post by where it comes from instead, a page carrying the picker
can be kept for every reader, as [the server half's
README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Blazor.Server/README.md#caching-pages)
sets out.

```razor
@using Forma.Blazor.Components.Themes

<FormaThemePicker />

<FormaThemePicker Layout="ThemePickerLayout.Buttons" />
```

A theme sets every base token, since a part of the page in the theme takes what the theme leaves unset from the theme
around it. The canvas stands below the paper in every scheme: a light scale holds it as `--gray-100`, and a dark one,
running from dark paper to light ink, has no step below its paper, so it sets the canvas apart. A popover, such as a
menu or a list, floats on `--popover-bg-color`, outlined by `--popover-border-color`: the raised backdrop in a light
scheme, and a step toward the ink in a dark one, where a shadow barely shows.

A role's color does two jobs on a page, and a dark scheme gives each its own shade. Its `-emphasis-color` is the fill
a hover or an active state is cut from, under the role's `-fg-color` text, and its `-ink-color` is the role's color
as text and marks on the paper or on its subtle tint, such as a link, a current tab, a selected option's check or a
field's error and its border. In a light scheme the ink is the emphasis, the solid mixed toward black, which reads well
both ways; warning's light solid takes an ink of its own, mixed much further toward black. On dark paper text wants a
lighter shade than a fill does, so a dark scheme sets the ink of each role it uses, and the fg of each solid it
lightens.

A chart's series colors are validated as a set against the paper, so a theme with a dark scheme writes the four
[the charts' README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Charts/README.md#colors-and-themes)
lists for a dark surface as each series' dark side.

The world map's shades derive from the first series, the paper and the ink, so a theme that sets those draws a map
too, and each shade is a token a theme can set, as
[the map's README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Maps/README.md#colors-and-themes)
lists.

A component's own hooks are named `--forma-{component}-{part}-{property}` and fall back to the theme's tokens, so a host
sets one where it differs. A page with a sticky header moves the toasts below it:

```css
:root {
    --forma-toast-container-inset-block-start: 4.5rem;
    --forma-toast-container-inset-inline-end: 1rem;
}
```

A page whose header grows taller on a narrow screen stands the toasts at the bottom there instead. A block-start inset of
`auto` moves them to the block-end, as far from it as `--forma-toast-container-inset-block-end` sets, the newest toast
nearest that edge:

```css
@media (max-width: 40rem) {
    :root {
        --forma-toast-container-inset-block-start: auto;
        --forma-toast-container-inset-block-end: 1rem;
    }
}
```

A phone's on-screen keyboard covers the bottom of the page in Chrome on Android and in Safari on iOS, so a toast raised
there while a field holds the focus stands behind the keyboard. In Chrome, a viewport tag setting
`interactive-widget=resizes-content` lays the page out above the keyboard.

## Localization

Components localize themselves in the culture in force. With a locale pack installed and `AddFormaLocalization()`
registered, a Hebrew request renders Hebrew. The application references the locale pack, and its build records the
pack, and the locale file formats it references, for `AddFormaLocalization()` to find.

### Your own strings

Inject `IStringLocale<T>` from `Forma.Framework.Localization` and look a string up by its text in the source
language, English by default, passing the values for its holes in order:

```razor
@inject IStringLocale<Orders> L

<p>@L["Save"]</p>
<p>@L["Stored {Stored} of {Total}.", stored, total]</p>
```

A key with no localization renders as written.

### Where locale files live

The application's own strings live beside the components they belong to, as a library's do: a `.locales` folder in
each folder, with a file per culture holding a section per type. One folder per culture at the root reads the same,
`.locales/he/Components/Pages.json`, and the localization library's README has every layout and which text wins.

The application's root `.locales` also holds a folder for each assembly whose strings it rewords, or adds a language
to that has no pack. The first folder is the assembly's name, and the folders below it are the namespace past that
assembly's root namespace:

```text
Components/Pages/.locales/he.json                { "Orders": { "Save": "שמירה" } }
.locales/Forma.Blazor/Components/Bars/he.json    { "FormaSelectionToolbar": { "Clear Selection": "ניקוי הבחירה" } }
.locales/Forma.Blazor/Components/Bars/fr.json    { "FormaSelectionToolbar": { "Clear Selection": "Effacer la sélection" } }
```

Each file opens with a `$localization` entry naming its culture:

```json
{
  "$localization": "SchemaVersion: 1.0.0; Culture: he;",
  "Orders": {
    "Save": "שמירה",
    "Stored {Stored} of {Total}.": "נשמרו {Stored} מתוך {Total}."
  }
}
```

The build embeds every file carrying that entry, so a project names none of them:

- The application's own strings go into its assembly, as a library's do.
- Its files for other assemblies are embedded apart from them, and every runtime reads them, a WebAssembly client's
  and a packaged Blazor Hybrid application's among them.
- A `.locales` folder beside the running application, which no build fills, is read last, so a string can change
  there without building again.

A host's file overrides the library's and the pack's for the keys it holds.
[`Forma.Framework.Localization`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization/README.md)
documents the lookup, the plural syntax and every place a file may sit, and
[`Forma.Framework.Localization.Json`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization.Json/README.md)
the JSON file format.

### The language notice

`FormaLanguageNotice.Text` is a notice an application may show where it states its terms, such as its terms of use or
its About page. It tells the reader that some texts use gender-specific forms, as each language's grammar asks, and
that such wording is meant for everyone. Forma's own texts prefer gender-neutral wording wherever it reads naturally,
and take a language's conventional gendered form where that reads clearer, shorter or more naturally.

The notice is a `LocalizableText`, written in English and localized by the Hebrew and Spanish packs, so it reads in
the culture in force where it is shown:

```razor
@using Forma.Blazor.Features.Localization
@using Forma.Framework.Culture
@using Forma.Framework.Localization
@inject IStringLocaleFactory Locales
@inject ICultureState CultureState

<p>@Locales.Localize(FormaLanguageNotice.Text, CultureState)</p>
```

Where the notice goes and how it looks are the application's. An application that words its texts its own way, or
reads in a language no pack carries, gives the notice its own text in its root `.locales` folder, as it rewords any of
Forma's strings: a section named `FormaLanguageNotice` in
`.locales/Forma.Blazor/Features/Localization/{culture}.json`, keyed by the notice's English text.

### Checking the files

The [Locali](https://github.com/FormaUI/Locali) linter checks locale files against the lookups that key them. A
component deriving from `FormaComponentBase` or `FormaInputBase<TValue>` looks its strings up through `L`, in the files
of the type `LocaleSourceType` names, and Locali checks those lookups through the hints `formaui-net.Blazor` ships,
which every run restoring the package reads.

Where an application's `LocalizationOptions` turn `Diagnostics` on, it checks every lookup it makes as it runs, a
key it computes included. Each key without an entry in the lookup's culture, or in a culture `Cultures` names, is
logged once as a warning:

```csharp
builder.Services.AddFormaLocalization(new LocalizationOptions
{
    Diagnostics = builder.Environment.IsDevelopment() ? new() { Cultures = ["he", "es"] } : null,
});
```

[`Forma.Framework.Localization.Runtime`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization.Runtime/README.md#finding-what-is-missing)
lists the events it logs.

## Switching the culture

### In place

A host that changes the culture without a new request requests it through the `ICultureSwitch` every user scope
resolves. The switch applies it to the scope's `ICultureState`, and every component renders again in it:

```razor
@using System.Globalization
@using Forma.Blazor.Components.Buttons
@using Forma.Framework.Culture
@inject ICultureSwitch CultureSwitch

<FormaButton OnClick="@(() => CultureSwitch.SwitchAsync(CultureInfo.GetCultureInfo("he")))">עברית</FormaButton>
```

Text typed into a number or time field and not yet committed keeps the culture it was typed in. `1,234` typed in
English still commits as a thousand and more after a switch to German.

A host's own components render again in the new culture by subscribing to the same `ICultureState`. They read their
strings through a locale bound to it, `factory.Create(typeof(Orders), cultureState)` from the injected
`IStringLocaleFactory`, rather than through `IStringLocale<T>`, which reads the ambient culture. A render can run in
a flow that still holds an earlier ambient culture, such as one that began before the switch. A locale bound to the
state looks its strings up in the state's cultures, whatever flow renders.

A culture of the same name with patterns of its own, a 12- or 24-hour clock, is a change like any other.

### Cultures with patterns of their own

An application whose cultures carry patterns of their own registers an `ICultureProvider`. Its `GetCulture(name)`
returns the application's culture for each name, carrying that name, and every culture Forma holds or applies is
the provider's:

- the culture state's;
- a switch's, coming back from the page by name;
- a request's, under culture routing.

On a server, a provider whose cultures differ by user is registered scoped. A WebAssembly client registers it as a
singleton, since its runtime is one user.

ASP.NET Core's request localization takes a request's cultures from lists fixed at startup. A host choosing them
that way runs each request in the provider's cultures with `UseFormaRequestCulture()` after it, as
[`Forma.Framework.Culture`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture/README.md)
and [`Forma.Framework.Culture.Blazor.Server`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Blazor.Server/README.md)
set out:

```csharp
using Forma.Framework.Culture;
using Forma.Framework.Culture.Blazor.Server;

builder.Services.AddScoped<ICultureProvider, ClockCultureProvider>();

app.UseRequestLocalization();
app.UseFormaRequestCulture();
```

### Culture in the URL

[`Forma.Framework.Culture.Router`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Router/README.md)
takes the page's culture pair from the first URL segment, `/he/orders`, and gives every page one address per route.
A server host adds the request side from
[`Forma.Framework.Culture.Router.AspNetCore`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Router.AspNetCore/README.md):

```pwsh
dotnet add package formaui-net.Framework.Culture.Router --prerelease
dotnet add package formaui-net.Framework.Culture.Router.AspNetCore --prerelease
```

```csharp
using Forma.Framework.Culture.Router;
using Forma.Framework.Culture.Router.AspNetCore;

builder.Services.AddFormaCultureRouting(new CultureRouterOptions
{
    Prefix = CulturePrefix.ExceptDefault,
    DefaultCulture = "en",
    Routes =
    [
        new() { Token = "en", UICulture = new("en") },
        new() { Token = "he", UICulture = new("he") },
        new() { Token = "es", UICulture = new("es-419"), Aliases = ["es-419"] }
    ]
});

app.UseFormaCultureRouting();
app.UseRouting();

// ...

app.MapRazorComponents<App>()
    .AddFormaCultureAddresses();
```

`UseFormaCultureRouting` removes the culture segment before routing, so routing, authentication and antiforgery see
the application's path base. `AddFormaCultureAddresses` renders each page at the address the reader asked for, its
culture segment included, so the page's forms post to that address and its links are current there. `FormaPageHead`
then writes the document's base in the page's route. A switch is a navigation to the pair's
address, which loads it as a new document by default; `Switch = CultureSwitchMode.InPlace` keeps the document and
the user's work instead, as the package's README sets out.

## WebAssembly components

A Web App that renders components under WebAssembly or Auto sets up its client beside its server. Both declare the
same culture arrangement: how the page treats the client's culture.

| Arrangement | A switch in a WebAssembly island changes |
|-------------|------------------------------------------|
| [Coordinated](#coordinated-the-default), the default | Every runtime on the page and the document |
| [Independent](#independent-client-culture) | That runtime alone |

Each arrangement is an [example host](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/examples/README.md) that the gate
builds from Forma's packages and drives in a browser. `MyApp` below stands for the example's name.

### Coordinated, the default

Every runtime on the page follows the page's culture coordinator. A switch made in a Server island or a WebAssembly
one reaches both and the document, and a prerendered client starts in the culture the server rendered it in.

**The server** adds the WebAssembly render mode and registers as a server host does:

<!-- example: examples/Forma.Examples.Coordinated/Program.cs -->
```csharp
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddFormaLocalization();
builder.AddFormaServerIntegration();
```

<!-- example: examples/Forma.Examples.Coordinated/Program.cs -->
```csharp
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(MyApp.Client._Imports).Assembly);
```

Two requirements hold for a coordinated page:

- **The framework's culture handoff stays on.** `AddFormaServerIntegration()` turns on `Components:UseCultureFromServer`,
  the framework's handoff of the server's culture to the client, wherever the configuration names no value. The
  host fails to start where its configuration sets it to `false`.
- **`FormaPageHead` is in the page's head.** It publishes the cultures the server rendered the page in, which the
  page's coordinator starts from.

**The client** installs, in its own project, the library's WebAssembly half, the localization runtime, the JSON locale
file format and the locale packs of the languages it shows:

```pwsh
dotnet add package formaui-net.Blazor.WebAssembly --prerelease
dotnet add package formaui-net.Framework.Localization.Runtime --prerelease
dotnet add package formaui-net.Framework.Localization.Json --prerelease
dotnet add package formaui-net.Blazor.Locales.Hebrew --prerelease
dotnet add package formaui-net.Blazor.Locales.Spanish --prerelease
```

It registers its half:

<!-- example: examples/Forma.Examples.Coordinated.Client/Program.cs -->
```csharp
var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddFormaLocalization();
builder.Services.AddFormaWebAssemblyIntegration();

await builder.Build().RunAsync();
```

**The client holds the strings** for both runtimes, and neither project names a locale file:

- The client keeps its own strings beside its components, and both runtimes read them from the client's assembly.
- Its root `.locales` holds a folder for each assembly whose strings the host rewords. The server reads those from
  the client too, since its build records the client it references.

The example rewords the library's pagination label in Hebrew:

<!-- example: examples/Forma.Examples.Coordinated.Client/.locales/Forma.Blazor/Components/Navigation/he.json -->
```json
{
  "$localization": "SchemaVersion: 1.0.0; Culture: he;",
  "FormaPagination": {
    "Pagination": "ניווט בין העמודים"
  }
}
```

**The client loads the globalization data of every culture**, since the default covers only the one it starts in:

<!-- example: examples/Forma.Examples.Coordinated.Client/Forma.Examples.Coordinated.Client.csproj -->
```xml
<PropertyGroup>
    <BlazorWebAssemblyLoadAllGlobalizationData>true</BlazorWebAssemblyLoadAllGlobalizationData>
</PropertyGroup>
```

### Independent client culture

The client's culture is its own. A switch in a WebAssembly island changes that runtime alone, never the document,
the coordinator, the address or the cookie, while the server's islands follow the page as before.

Both sides declare the arrangement, and the culture handoff may then be off:

<!-- example: examples/Forma.Examples.Independent/Program.cs -->
```csharp
builder.AddFormaServerIntegration(options => options.CultureArrangement = CultureArrangement.Independent);
```

<!-- example: examples/Forma.Examples.Independent.Client/Program.cs -->
```csharp
builder.Services.AddFormaWebAssemblyIntegration(options => options.CultureArrangement = CultureArrangement.Independent);
```

<!-- example: examples/Forma.Examples.Independent/appsettings.json -->
```json
{
  "Components": {
    "UseCultureFromServer": false
  }
}
```

### Standalone WebAssembly

A standalone WebAssembly app has no server. Its runtime starts the page's coordinator itself, from the culture it
starts in, as
[`Forma.Blazor.WebAssembly`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.WebAssembly/README.md)
sets out. Its host page draws the reader's theme from the first paint through the theme bootstrap, which it loads after
its themes' stylesheets, as [the coordinator's
README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Browser.Interop/README.md#a-standalone-app)
shows.

## Blazor Hybrid

A WPF, Windows Forms or MAUI application on Windows, or a MAUI application on Android, iOS or Mac Catalyst, renders
the components in a `BlazorWebView` in each of its native windows. Every web view shows the one culture the
application holds, unless each is given a culture of its own, as [a culture per web view](#a-culture-per-web-view)
sets out, and draws the one theme choice it holds.

Each host below is an [example host](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/examples/README.md) that the gate
builds from Forma's packages and drives through WebView2. `MyApp` stands for the example's name.

```pwsh
dotnet add package formaui-net.Blazor.WebView --prerelease
dotnet add package formaui-net.Framework.Localization.Runtime --prerelease
dotnet add package formaui-net.Framework.Localization.Json --prerelease
```

**A Windows application targets Windows 10.0.19041 or later**, whose SDK projection WebView2's controls load:

<!-- example: examples/Forma.Examples.Wpf/Forma.Examples.Wpf.csproj -->
```xml
<TargetFramework>net11.0-windows10.0.19041.0</TargetFramework>
```

**A MAUI project builds for each platform** from one `TargetFramework` per build, each needing its MAUI workload:
`net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst` or `net11.0-windows10.0.19041.0`. Apple's platforms build
on a Mac.

### 1. Register the services once, for the application

Register Forma beside the platform's registrar, in either order, and hand that one provider to every web view, so
they all read one culture state and switch it through one switch.

A WPF application builds the provider as it starts:

<!-- example: examples/Forma.Examples.Wpf/App.xaml.cs -->
```csharp
var services = new ServiceCollection();
services.AddWpfBlazorWebView();
services.AddFormaWebViewIntegration();
services.AddFormaLocalization();
```

A Windows Forms application builds it in its `Main`. `Main` runs on the single-threaded apartment WebView2 needs, so
it is a method marked `[STAThread]` rather than top-level statements:

<!-- example: examples/Forma.Examples.WinForms/Program.cs -->
```csharp
[STAThread]
private static void Main()
{
    ApplicationConfiguration.Initialize();
```

<!-- example: examples/Forma.Examples.WinForms/Program.cs -->
```csharp
var services = new ServiceCollection();
services.AddFormaWebViewIntegration();
services.AddFormaLocalization();
services.AddWindowsFormsBlazorWebView();
```

A MAUI application registers on its builder, whose one provider every native window already shares. It also adds
[`formaui-net.Framework.Browser.Maui`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Browser.Maui/README.md).
Through it, the platform's share sheet saves a file, takes a document to print and shares an address on Android, iOS
and Mac Catalyst, whose web views do none of the three:

<!-- example: examples/Forma.Examples.Maui/MauiProgram.cs -->
```csharp
builder.Services.AddMauiBlazorWebView();
builder.Services.AddFormaWebViewIntegration();
builder.Services.AddFormaBrowserMauiIntegration();
builder.Services.AddFormaLocalization();
```

`AddFormaWebViewIntegration()` registers what `AddFormaUIServices()` does, and the culture's half for an application's web views:
one culture state, one switch and one coordinator for the application. The coordinator applies a switch to the
state, to the process's default cultures and to the thread each web view runs its events on, and delivers it to
every web view's document.

- A component, or the application's own code, switches through `ICultureSwitch`.
- Application-wide shortcuts are passed as
  `AddFormaWebViewIntegration(options => options.InputRouting = new InputRouterOptions { ... })`.
- Culture routing registers as in a Web App, before or after, under `CultureSwitchMode.InPlace`, as
  [the culture design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/culture-design.md#blazor-hybrid) sets out.

It registers the theme's half too: one theme choice and one switch, `IThemeSwitch`, for the application, which every
web view draws, as [the theme design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/theme-design.md#blazor-hybrid)
sets out. An application that keeps the reader's choice registers its `IThemePreferenceStore` once, as a singleton,
and the choice is read from it as the first web view attaches.

### 2. Write the page

The page is the application's `wwwroot/index.html`, which the web view serves itself. It links Forma's stylesheets
and the application's scoped styles, and loads the web view's script:

<!-- example: examples/Forma.Examples.Wpf/wwwroot/index.html -->
```html
<link rel="stylesheet" href="_content/Forma.Blazor/forma-tokens.css" data-forma-theme-stylesheet="forma" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-high-contrast.css" data-forma-theme-stylesheet="forma-high-contrast" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-reset.css" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-base.css" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-input.css" />
<link rel="stylesheet" href="MyApp.styles.css" />
```

<!-- example: examples/Forma.Examples.Wpf/wwwroot/index.html -->
```html
<div id="app"></div>
<script src="_framework/blazor.webview.js"></script>
```

A MAUI application's page leaves Blazor's start to MAUI, which starts it once the web view's channel to the
application is in place:

<!-- example: examples/Forma.Examples.Maui/wwwroot/index.html -->
```html
<script src="_framework/blazor.webview.js" autostart="false"></script>
```

Each theme's stylesheet names its theme, Forma's own theme the token stylesheet, so a picker in the web view offers the
themes whose stylesheets loaded.

### 3. Attach each web view to the application's theme

A WPF or Windows Forms web view attaches as it initializes, before its first navigation, through
[`formaui-net.Framework.Themes.WebView2`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView2/README.md),
so every document it creates draws the application's choice from its first paint, and the document it shows follows
each switch:

```pwsh
dotnet add package formaui-net.Framework.Themes.WebView2 --prerelease
```

<!-- example: examples/Forma.Examples.Wpf/MainWindow.xaml.cs -->
```csharp
WebView.BlazorWebViewInitialized += (_, e) => services.GetRequiredService<WebViewThemes>().Attach(e.WebView.CoreWebView2);
```

A Windows Forms application attaches the web view it creates the same way, before adding it to its form:

<!-- example: examples/Forma.Examples.WinForms/MainForm.cs -->
```csharp
webView.BlazorWebViewInitialized += (_, e) => services.GetRequiredService<WebViewThemes>().Attach(e.WebView.CoreWebView2);
```

A MAUI application on Android or Windows registers
[`formaui-net.Framework.Themes.Blazor.WebView.Maui`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Blazor.WebView.Maui/README.md)
on its builder, referenced for those two platforms, and each web view attaches itself as it starts:

<!-- example: examples/Forma.Examples.Maui/MauiProgram.cs -->
```csharp
builder.Services.AddFormaThemeMauiIntegration();
```

### 4. Dispose a WPF web view as its native window closes

WPF disposes no control on its own, and disposing the web view releases its scope and every subscription its
components made. The WebView2 control's own disposal can throw an `InvalidCastException` moments after a keyboard
shortcut, once that scope was released:

<!-- example: examples/Forma.Examples.Wpf/MainWindow.xaml.cs -->
```csharp
private async void OnClosed(object? sender, EventArgs e)
{
    _cultureState.Unsubscribe(OnCultureChangedAsync);

    try
    {
        await WebView.DisposeAsync();
    }
    catch (InvalidCastException)
    {
    }
}
```

Windows Forms disposes a web view with its form, and MAUI with its native window.

### 5. Refresh what the application draws natively

Forma updates every component, every web view's document and the threads the web views run on. The application
refreshes its native user interface, a native window's title among it, as the culture state notifies, on the thread
that owns it:

<!-- example: examples/Forma.Examples.Wpf/MainWindow.xaml.cs -->
```csharp
_cultureState = services.GetRequiredService<ICultureState>();
_locale = services.GetRequiredService<IStringLocale<MainWindow>>();
ShowTitle();
_cultureState.Subscribe(OnCultureChangedAsync);
```

<!-- example: examples/Forma.Examples.Wpf/MainWindow.xaml.cs -->
```csharp
private Task OnCultureChangedAsync()
    => Dispatcher.InvokeAsync(ShowTitle).Task;

private void ShowTitle()
    => Title = _locale.WithCulture(_cultureState.Culture, _cultureState.UICulture)["Forma Example"];
```

A MAUI application on Windows keeps a native window's caption, which the taskbar shows, in the system's ANSI code
page. A character the code page lacks shows there as a question mark, while the title bar MAUI draws shows the title
whole.

### 6. Keep the reader's culture

Keep the culture in the application's settings. Apply it before the first web view opens, since the culture state
starts from the culture in force as it is first resolved:

<!-- example: examples/Forma.Examples.Wpf/CultureSettings.cs -->
```csharp
CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo(culture);
CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(uiCulture);
```

Save it each time the state notifies:

<!-- example: examples/Forma.Examples.Wpf/CultureSettings.cs -->
```csharp
var cultureState = services.GetRequiredService<ICultureState>();
cultureState.Subscribe(() =>
{
    Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
    File.WriteAllLines(SettingsFile, [cultureState.Culture.Name, cultureState.UICulture.Name]);
```

A MAUI application keeps it in `Preferences` instead. The switch persists nothing itself, and a cookie policy is
rejected, since no request reaches a server to read one.

### A culture per web view

An application whose native windows each show a culture of their own declares it as it registers:

```csharp
services.AddFormaWebViewIntegration(options => options.CultureArrangement = CultureArrangement.Independent);
```

Each web view then holds a culture state and a switch of its own. A switch in one web view, or under culture routing
a navigation to another culture's address, changes that web view's components, its document and its address alone.
Under culture routing, a native window opens a web view in a culture by its `StartPath`, `/he/orders`.

The process's and the threads' cultures are shared by every web view, so they stay the application's to set:

- A component of the application's own formats through its web view's `ICultureState`, and reads its strings
  through a locale bound to it, `factory.Create(typeof(Orders), cultureState)`.
- Native code switches one web view through that web view's services, `webView.TryDispatchAsync(services => ...)`.

### The application's own strings

The application's own strings sit beside its types: `.locales/he.json` beside `MainWindow`, and
`Components/.locales/he.json` beside its components. Its root `.locales` folder holds a folder for each assembly
whose strings it rewords. The build embeds them all in the application's assembly, so an application MAUI packages
reads them with no folder beside it.

## What the registration does

`AddFormaServerIntegration()` registers the services the components use, through `AddFormaUIServices()`:

- the toast and confirmation dialog services;
- the status badge catalog;
- the HTML sanitizer;
- the culture state;
- the input router that dispatches keyboard shortcuts.

Beside them it registers what an interactive server circuit needs, which keeps the culture and the document's
language in step with each circuit.

**A host replaces any service by registering its own first.** Each service is registered only where nothing is
registered for it yet.

**The calls can come in any order.** The registration adds no stand-in for what the platform or a package supplies:
logging, the JS runtime, the string locale factory `AddFormaLocalization()` registers, or an artwork pack's
providers.

**Options** are passed to `AddFormaServerIntegration(options => ...)`:

| Option | What it sets | Documented by |
|--------|--------------|---------------|
| `InputRouting` | Application-wide shortcuts, as `new InputRouterOptions { ... }` | [`Forma.Framework.Input`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Input/README.md) |
| `CultureSwitchPolicy` | Whether a culture switch also writes request localization's culture cookie | [`Forma.Blazor.Server`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Server/README.md) |
| `CultureArrangement` | How the page treats a WebAssembly client's culture | [WebAssembly components](#webassembly-components) |

**`FormaPageHead`** writes the character set, viewport, title, base address and icon, links Forma's stylesheets, and
renders the framework's `ResourcePreloader`, `ImportMap` and `HeadOutlet`:

- Its child content renders after Forma's stylesheets, so the host's styles win.
- The document has one title: the one a page sets with `PageTitle`, or `Title` where the page sets none.
- `PageRenderMode` is the render mode `Routes` takes. The `HeadOutlet` takes it too, so a page's title and
  `HeadContent` follow the page wherever it renders.
- `PreloadAssets="false"` leaves out the `ResourcePreloader`, which serves a WebAssembly render mode.

## Limits

**The framework's limits are the host's.** Forma runs on their defaults, which its own hosts and checks keep, and
needs none of them raised:

| Limit | Default | What Forma needs of it |
|-------|---------|------------------------|
| SignalR's `MaximumReceiveMessageSize`, the largest message a circuit takes from the browser | 32 KB | Its default or more. A value Forma sends inline measures at most 16 KB as the hub carries it, and leaves the rest to the call around it; a larger value, and every file a reader uploads, travels as a stream Blazor sends in pieces under the limit. |
| `CircuitOptions` and the hub's other options | The framework's | Nothing changed: a reconnecting circuit has its text fields and observations brought back in step by Forma itself. |

A host that raises `MaximumReceiveMessageSize` for its own code lets every client send messages that large, which
Forma doesn't need. A Blazor Hybrid application and a WebAssembly client have no hub, so no message limit applies
there.

Blazor's own `InputFile`, which `FormaFilePicker` draws, describes every file a reader chooses in one message, each
file's name, size and type, so a selection of very many files, or of files with very long names, can pass
`MaximumReceiveMessageSize` on the Server, which closes the circuit's connection, whatever the picker's `MaxFiles`, which
holds once the list has arrived. A host expecting such selections raises the limit.

**Forma's own limits hold what the browser sends**, whatever the framework allows, as
[the security design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/security-design.md#limits) sets out:

| Limit | Default | What it caps |
|-------|---------|--------------|
| `JSTransferOptions.MaximumLength` | 16 MiB | A value the browser sends a component with no maximum of its own, such as a composer's document or a page composed for printing. A host registers its own `JSTransferOptions` to change it. |
| `FileUploaderOptions.MaxFileSize` | 10 MiB | A file `FormaFileUploader` reads; a larger one is refused before any of it is read. `FormaExplorer` takes `CatalogConstraints.MaxFileBytes` in its place, and `FormaComposer` its picker's `MaxFileSize`. |
| A text field's `MaxLength` | Unset | The text `FormaTextBox` and `FormaTextArea` take, and `FormaColorPicker`'s hex value, held in .NET as in the browser, so a browser ignoring the attribute can't pass it. A field with none holds no more than `JSTransferOptions.MaximumLength`. |
| The `MaxLength` of a field read as it's typed | 256 | The text `FormaPasswordBox` and `FormaComboBox` take, and `FormaSearchBox` in `SearchBoxOptions.MaxLength`. `FormaNumberInput` and a time field take 64 characters, and `FormaCommandPalette`'s search 256, which a host can't change. |

## A Content Security Policy

Forma runs under a strict Content Security Policy: no inline script, no `eval`, and WebAssembly compiled only where
it runs. A server host sends the policy as a header with a nonce of each request's own, and gives `FormaPageHead` the
nonce, which the import map Blazor renders inline carries:

```csharp
using System.Security.Cryptography;

app.Use((context, next) =>
{
    var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
    context.Items["nonce"] = nonce;
    context.Response.Headers.ContentSecurityPolicy = string.Join("; ",
        "default-src 'self'", "base-uri 'self'", "object-src 'none'", "frame-ancestors 'self'", "form-action 'self'",
        $"script-src 'self' 'nonce-{nonce}' 'wasm-unsafe-eval'",
        "style-src 'self'", "style-src-attr 'unsafe-inline'",
        "img-src 'self' data: blob:", "media-src 'self' data: blob:", "font-src 'self'", "connect-src 'self'");

    return next(context);
});
```

```razor
<FormaPageHead Title="My App" Nonce="@(HttpContext?.Items["nonce"] as string)" />

@code {
    [CascadingParameter] private HttpContext? HttpContext { get; set; }
}
```

What Forma needs the policy to allow:

| Directive | What Forma needs |
|-----------|------------------|
| `script-src` | `'self'` for its scripts and Blazor's, the request's nonce for the import map, and `'wasm-unsafe-eval'` on a page that runs WebAssembly, under WebAssembly or Auto; a page rendered on the Server alone leaves it out. |
| `style-src` | `'self'` for its stylesheets. |
| `style-src-attr` | `'unsafe-inline'`: a component writes the sizes and places it measures, a window's, a frame's, a chart's bars, as a style attribute, even in a static render, and each from a typed value, so data can't add a declaration of its own. |
| `img-src`, `media-src` | `'self'`, `blob:` for a file a reader picks, previewed before it uploads, and `data:` for an image a document embeds. |
| `connect-src` | `'self'` for the circuit's connection and the scripts' requests. |

Add the origins your own content loads from: an image or a video at another site, or the players `FormaVideoPlayer`
embeds, whose frames and scripts come from their own sites. A Blazor Hybrid application writes the same policy, but
for the nonce and `'wasm-unsafe-eval'`, as a `<meta http-equiv="Content-Security-Policy">` first in its `index.html`'s
head.

Two things under such a policy are the host's:

- **Its reconnection display.** Blazor's own writes an inline style element, which `style-src` refuses, so a host
  rendering interactively on the Server renders a display of its own, an element of the id
  `components-reconnect-modal` styled from its stylesheet, as the .NET templates' `ReconnectModal` does.
- **A composer plugin's assets.** A plugin's module and stylesheet load from an address the policy allows, the page's
  own origin or one the host adds, never a `data:` address.

## More packages

Each package's README covers installing, registering and using it.

| Package | What it adds |
|---------|--------------|
| [`formaui-net.Blazor.DataView`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.DataView/README.md) | `FormaDataView`, the collection component, with grid, list, card and tree views |
| [`formaui-net.Blazor.Explorer`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Explorer/README.md) | `FormaExplorer`, a file manager over the files a site holds |
| [`formaui-net.Blazor.Composer`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Composer/README.md) | `FormaComposer`, a rich text editor assembled from plugins |
| [`formaui-net.Blazor.Charts`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Charts/README.md) | `FormaLineChart` and `FormaBarChart`, figures over time with a threshold, a band and a table for assistive technology |
| [`formaui-net.Blazor.Maps`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Maps/README.md) | `FormaWorldMap`, the world's countries shaded by a host's values, with a legend and a table for assistive technology |
| [`formaui-net.Blazor.Authorization`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Authorization/README.md) | `FormaAuthorizeRouteView`, the route view that keeps the page and its layout on screen while the next page is authorized |
| [`formaui-net.AddOns.Composer.Plugins.Explorer`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Composer.Plugins.Explorer/README.md) | Inserting a stored file into `FormaComposer` through `FormaExplorer` |
| [`formaui-net.AddOns.Emojis.Twemoji`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Emojis.Twemoji/README.md) | Twemoji artwork and catalog for `FormaEmoji` and `FormaEmojiPicker` |
| [`formaui-net.AddOns.Resources.Markdown`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Resources.Markdown/README.md) | Markdown documents rendered as pages in `FormaFileViewer` |
| [`formaui-net.AddOns.Resources.Office`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Resources.Office/README.md) | Word, Excel and PowerPoint documents rendered as pages in `FormaFileViewer` |
| [`formaui-net.AddOns.Share.Targets`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/AddOns/Forma.AddOns.Share.Targets/README.md) | Social networks, messengers and cloud drives for `FormaShareMenu` |
| [`formaui-net.Framework.Browser.Maui`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Browser.Maui/README.md) | Saving, printing and sharing through the platform's share sheet in a MAUI application on Android, iOS and Mac Catalyst |
| [`formaui-net.Framework.Browser.Testing`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Browser.Testing/README.md) | `TextFieldDriver`, which types into Forma's text fields in a host's bUnit tests and holds an edit on its way, as the browser does |
| [`formaui-net.Framework.Currencies`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Currencies/README.md) | Currency codes, their minor units, and the symbol each culture writes them with |
| [`formaui-net.Framework.Culture.Router`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Router/README.md) | The culture in the URL |
| [`formaui-net.Framework.Culture.Router.AspNetCore`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Router.AspNetCore/README.md) | The culture in the URL, on an ASP.NET Core server |
| [`formaui-net.Framework.Localization.StringLocalizerAdapter`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization.StringLocalizerAdapter/README.md) | Forma's localization behind Microsoft's `IStringLocalizer`, for code written against it |
| [`formaui-net.Framework.Suggestions`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Suggestions/README.md) | `ISuggestionProvider`, a host's source of the suggestions a field offers at the caret as a trigger is typed, and the provider that merges several providers' answers |

## Contributing

Forma is developed at [github.com/FormaUI/Forma](https://github.com/FormaUI/Forma).
[`CLAUDE.md`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/CLAUDE.md) sets out the working rules and the verification
gate a change passes, and
[`docs/repository-structure.md`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/repository-structure.md) the
solution's layout and its build commands.

## License

Forma is licensed under the [Apache License 2.0](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).

## Project

[Roadmap](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/roadmap.md) · [Changelog](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/CHANGELOG.md) · [Decisions](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/decisions.md) · [Requests](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/requests.md)
