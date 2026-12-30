# Forma.Framework.Themes.WebView2

The application's theme choice in a WebView2, the web view of WPF and Windows Forms, attached through
`Attach(CoreWebView2)` to the initialized control the host supplies. Every document a WebView2 creates draws the choice
in force from its first paint, before the host page's own content, and the document it shows follows each choice the
application accepts, as
[`Forma.Framework.Themes.WebView`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView/README.md)
sets out.

## Install

```pwsh
dotnet add package formaui-net.Framework.Themes.WebView2 --prerelease
```

It brings `formaui-net.Framework.Themes.WebView`, which `AddFormaWebViewIntegration()` registers.

## Use it

Each web view attaches as it initializes, before its first navigation, in the handler of its `BlazorWebViewInitialized`
event, the same for WPF's `BlazorWebView` and Windows Forms':

```csharp
using Forma.Framework.Themes.WebView;
using Forma.Framework.Themes.WebView2;

webView.BlazorWebViewInitialized += (_, e) => services.GetRequiredService<WebViewThemes>().Attach(e.WebView.CoreWebView2);
```

The handler is added before the web view starts, as the native window that holds it is created. The host page links each
registered theme's stylesheet, as
[the host page](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Themes.WebView/README.md#the-host-page)
sets out.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
