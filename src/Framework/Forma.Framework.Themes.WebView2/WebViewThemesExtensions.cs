namespace Forma.Framework.Themes.WebView2;

using Forma.Framework.Themes.WebView;

using Microsoft.Web.WebView2.Core;

/// <summary>Attaches a WebView2 to the application's theme choice.</summary>
public static class WebViewThemesExtensions
{
    /// <summary>Attaches <paramref name="webView"/>, called on its UI thread as the web view initializes, before its first navigation, as WPF's and Windows Forms' <c>BlazorWebViewInitialized</c> event runs.</summary>
    /// <param name="themes">The application's theme choice in its web views' documents.</param>
    /// <param name="webView">The web view's WebView2.</param>
    public static void Attach(this WebViewThemes themes, CoreWebView2 webView)
    {
        ArgumentNullException.ThrowIfNull(themes);
        ArgumentNullException.ThrowIfNull(webView);

        themes.Attach(new WebView2Documents(webView));
    }
}
