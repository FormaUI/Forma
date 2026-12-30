# Forma.Framework.Themes.WebView

One theme choice for a whole application, across every web view in every native window. The application reads its store
once as it starts, keeps each choice there as it changes, and every document a web view creates draws the choice in
force from its first paint, as
[the theme design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/theme-design.md#a-blazor-hybrid-web-view) sets out. It
works with any web view that implements `IWebViewDocuments`: one that installs a script to run as each document is
created, and runs a script in the document it shows.

## Install

The package comes with `formaui-net.Blazor.WebView`, and `AddFormaWebViewIntegration()` registers it through
`AddFormaThemeWebViewIntegration()`. Each web view takes part through its platform's package:

| Platform | Package |
| --- | --- |
| WPF and Windows Forms | [`formaui-net.Framework.Themes.WebView2`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView2/README.md) |
| MAUI on Android and Windows | [`formaui-net.Framework.Themes.Blazor.WebView.Maui`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Blazor.WebView.Maui/README.md) |

## What it registers

| Service | Registered as |
| --- | --- |
| `IThemeState` | Forma's own state, a singleton: one choice for the application. |
| `IThemeSwitch` | The application's switch, a singleton, which a component in any web view, a picker among them, and the host's native code switch through. |
| `WebViewThemes` | The application's choice in each web view's documents, which each platform's web view attaches to. |

Each is added with `TryAdd`, so a host's own registration made first is the one used, and the themes a host registers
with `AddFormaThemes`, before or after, are the ones every web view offers.

## The theme picker

A `FormaThemePicker` in a web view needs the registration each web view's scope keeps with its page, which
`AddFormaThemeCoordination()` of `formaui-net.Framework.Themes.Browser.Interop` registers. `AddFormaWebViewIntegration()`
registers it right after `AddFormaThemeWebViewIntegration()`, and since it adds its switch with `TryAdd`, the
application's switch stays the one every switch goes through. A host registering this package alone, without the
aggregate, calls it after this package's registrar to offer the picker:

```csharp
services.AddFormaThemeWebViewIntegration();
services.AddFormaThemeCoordination();
```

## Switching

A switch is accepted at once and applied to the state, and every web view follows it on its own UI thread, in the order
the switches were accepted:

- the script each web view runs as a document is created is replaced, so a reload or a web view opened after the switch
  draws the switched choice from its first paint;
- the document each web view shows draws it in place, keeping the reader's work.

A switch's task completes once the state's subscribers have heard of it and the store holds it or a newer choice. A
theme that isn't registered fails at once with `InvalidOperationException`, changing nothing. A store's write that fails
fails the switch with the store's exception, the choice staying accepted; the next switch writes the store again.

## The application's store

A host that keeps the choice registers `IThemePreferenceStore` once for the application, as a singleton. The store is
read once, as the first web view attaches, and its choice is applied before that web view's first navigation where the
read completes as it's asked, as a native application's settings do; a store that answers later switches every web view
once it does, unless a switch came first. The store is written in the order the choices were accepted, one write at a
time, each one revision past the latest the application knows of, and a newer choice takes the place of a write that
hasn't started.

## The host page

The application's `wwwroot/index.html` links each registered theme's stylesheet, naming its theme, as a standalone app's
page does, and loads no bootstrap, since the application draws its choice in each document itself:

```html
<link rel="stylesheet" href="_content/Forma.Blazor/forma-tokens.css" data-forma-theme-stylesheet="forma" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-high-contrast.css" data-forma-theme-stylesheet="forma-high-contrast" />
<link rel="stylesheet" href="css/harbor-theme.css" data-forma-theme-stylesheet="harbor" />
```

A picker in a web view offers the themes whose stylesheets its page loaded.

## A platform of its own

A platform's web view attaches through `WebViewThemes.Attach(IWebViewDocuments)`, on its UI thread before its first
navigation. `IWebViewDocuments` is the web view as its platform reaches it: a script added to those it runs as each
document is created, removed by disposing what the call returns, and a script run in the document it shows. A web view
whose platform runs no script as documents are created draws the host page's default until the application's next
switch.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
