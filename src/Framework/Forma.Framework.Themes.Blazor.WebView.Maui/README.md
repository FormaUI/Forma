# Forma.Framework.Themes.Blazor.WebView.Maui

The application's theme choice in MAUI's web view, on Android and on Windows. Every document a web view creates draws
the choice in force from its first paint, before the host page's own content, and the document it shows follows each
choice the application accepts, as
[`Forma.Framework.Themes.Blazor.WebView`](https://github.com/FormaUI/Forma/blob/main/src/Framework/Forma.Framework.Themes.Blazor.WebView/README.md)
sets out. Each web view attaches itself as it starts, so the application writes no code for one.

## Install

```pwsh
dotnet add package formaui-net.Framework.Themes.Blazor.WebView.Maui --prerelease
```

It brings `formaui-net.Framework.Themes.Blazor.WebView`, which `AddFormaWebViewIntegration()` registers, and targets
`net11.0-android` and `net11.0-windows10.0.19041.0`; an application referencing it for its other platforms does so
under a condition on its target.

## Register

Beside the platform's and Forma's registrars, on the application's builder:

```csharp
using Forma.Framework.Themes.Blazor.WebView.Maui;

builder.Services.AddMauiBlazorWebView();
builder.Services.AddFormaWebViewIntegration();
builder.Services.AddFormaThemeMauiIntegration();
```

`AddFormaThemeMauiIntegration()` reads the application's store as the application starts, and attaches each
`BlazorWebView` as its handler starts it, before its first navigation: an Android web view through the system web view's
document-start scripts, and a Windows one through its WebView2 as it initializes. An Android system web view without
document-start scripts draws the host page's default until the application's next switch.

The host page links each registered theme's stylesheet, as
[the host page](https://github.com/FormaUI/Forma/blob/main/src/Framework/Forma.Framework.Themes.Blazor.WebView/README.md#the-host-page)
sets out.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/main/LICENSE).
