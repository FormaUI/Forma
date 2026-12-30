# Forma.Blazor.WebView

The WebView half of Forma's component library: the registration a Blazor Hybrid application makes, in
WPF, Windows Forms or MAUI on Windows, or MAUI on Android, iOS or Mac Catalyst, which registers what the
components need in a web view, the culture its web views keep, one for the whole application by default,
or one for each web view, and the theme every web view draws, the application's.

## Install

```pwsh
dotnet add package formaui-net.Blazor.WebView --prerelease
```

It brings `formaui-net.Blazor` and the Framework packages the components build on.

## Register

Beside the platform's own registrar, `AddWpfBlazorWebView()`, `AddWindowsFormsBlazorWebView()` or
`AddMauiBlazorWebView()`, in either order:

```csharp
using Forma.Blazor;

services.AddWpfBlazorWebView();
services.AddFormaWebViewIntegration();
```

`AddFormaWebViewIntegration()` registers what `AddFormaUIServices()` registers for every render mode, each only where
nothing is registered for it yet, and the culture's WebView half,
[`Forma.Framework.Culture.Blazor.WebView`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Blazor.WebView/README.md):
by default, one culture state and one switch for the application, which every web view follows. It registers the
theme's WebView half too,
[`Forma.Framework.Themes.WebView`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView/README.md):
one theme choice and one switch for the application, read from and kept in the application's store where it registers
one, and then the theme picker's registration in each web view's scope, `AddFormaThemeCoordination()`, which leaves
the application's switch in place. `WebViewIntegrationOptions.InputRouting` sets the application's input policy:

```csharp
services.AddFormaWebViewIntegration(options => options.InputRouting = new InputRouterOptions { ... });
```

`WebViewIntegrationOptions.CultureArrangement` gives each web view a culture of its own in place of the application's
one, each web view switching alone:

```csharp
services.AddFormaWebViewIntegration(options => options.CultureArrangement = CultureArrangement.Independent);
```

## The page

The application's `wwwroot/index.html` links Forma's stylesheets, in the order and from the place the
[library's README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/README.md#styling-and-theming) sets out, then
its own scoped styles and `_framework/blazor.webview.js`, as a standalone WebAssembly app's page does:

```html
<link rel="stylesheet" href="_content/Forma.Blazor/forma-tokens.css" data-forma-theme-stylesheet="forma" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-high-contrast.css" data-forma-theme-stylesheet="forma-high-contrast" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-reset.css" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-base.css" />
<link rel="stylesheet" href="_content/Forma.Blazor/forma-input.css" />
<link rel="stylesheet" href="MyApp.styles.css" />
```

Each theme's stylesheet names its theme, Forma's own theme the token stylesheet, as
[the theme's WebView half](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView/README.md#the-host-page)
sets out, and a WPF or Windows Forms application attaches each web view to the application's theme as it initializes,
through [`formaui-net.Framework.Themes.WebView2`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView2/README.md),
so every document it creates draws the choice in force from its first paint; a MAUI application on Android or Windows
registers [`formaui-net.Framework.Themes.Blazor.WebView.Maui`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.Blazor.WebView.Maui/README.md),
whose web views attach themselves.

A MAUI application's page loads the script with `autostart="false"`, leaving Blazor's start to MAUI, which
starts it once the web view's channel to the application is in place.

Each web view's document takes its culture, the application's by default, from its first Forma component,
so the page carries no culture marker of its own.

## Limits

A web view has no hub between its page and the application, so SignalR's message limit doesn't apply. Forma holds
what the page sends to limits of its own, as on a server: `JSTransferOptions.MaximumLength`, 16 MiB, for a value
with no maximum of its own, `FileUploaderOptions.MaxFileSize`, 10 MiB, for an uploaded file, and a text field's
`MaxLength`. The [library's README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/README.md#limits) sets each out.

## The application

Every web view resolves from the application's one service provider, so by default they share its culture,
and a WPF application disposes a web view as its native window closes, since WPF disposes no control on its
own. The [library's README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/README.md#blazor-hybrid) sets each host
up in full, its native user interface and the culture it keeps from one run to the next among it.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
