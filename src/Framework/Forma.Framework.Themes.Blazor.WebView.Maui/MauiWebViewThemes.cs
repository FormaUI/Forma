namespace Forma.Framework.Themes.Blazor.WebView.Maui;

using System.Runtime.CompilerServices;

using Forma.Framework.Themes.WebView;

using Microsoft.AspNetCore.Components.WebView.Maui;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Hosting;

/// <summary>Attaches every MAUI web view to the application's theme choice as it starts, before its first navigation.</summary>
/// <remarks>
/// MAUI starts a web view, and navigates it to its first page, from its handler's host page and root components mappings, so the attachment
/// runs ahead of both, where the platform's web view exists and hasn't navigated yet: an Android web view attaches there, and a Windows one
/// as its WebView2 initializes, which MAUI reports before the first navigation. Starting the application resolves the web views' themes,
/// which reads the application's store.
/// </remarks>
internal sealed class MauiWebViewThemes : IMauiInitializeService
{
    private static readonly ConditionalWeakTable<object, object> Attached = [];
    private static int _isHooked;

    /// <inheritdoc />
    public void Initialize(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.GetRequiredService<WebViewThemes>();

        if (Interlocked.Exchange(ref _isHooked, 1) == 0)
        {
            BlazorWebViewHandler.BlazorWebViewMapper.PrependToMapping(nameof(IBlazorWebView.HostPage), Attach);
            BlazorWebViewHandler.BlazorWebViewMapper.PrependToMapping(nameof(IBlazorWebView.RootComponents), Attach);
        }
    }

    // Each platform web view attaches once, whichever mapping reaches it first.
    private static void Attach(BlazorWebViewHandler handler, IBlazorWebView view)
    {
        if (handler.MauiContext?.Services.GetService<WebViewThemes>() is not { } themes)
        {
            return;
        }

#if ANDROID
        if (handler.PlatformView is { } webView && Attached.TryAdd(webView, webView))
        {
            themes.Attach(new AndroidWebViewDocuments(webView));
        }
#elif WINDOWS
        if (view is BlazorWebView blazorWebView && Attached.TryAdd(blazorWebView, blazorWebView))
        {
            blazorWebView.BlazorWebViewInitialized += (_, args) => themes.Attach(new WinUIWebView2Documents(args.WebView.CoreWebView2));
        }
#endif
    }
}
