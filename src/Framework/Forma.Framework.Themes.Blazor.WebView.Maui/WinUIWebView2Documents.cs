#if WINDOWS
namespace Forma.Framework.Themes.Blazor.WebView.Maui;

using System.Runtime.InteropServices;

using Forma.Framework.Themes.WebView;

using Microsoft.Web.WebView2.Core;

/// <summary>A WinUI WebView2's documents, as MAUI's web view on Windows holds one: the scripts it runs as each document is created, and the document it shows.</summary>
/// <remarks>WebView2 reports a web view it disposed or a browser process that failed as <see cref="COMException"/> or <see cref="ObjectDisposedException"/>; the first is reported as <see cref="InvalidOperationException"/> in its place.</remarks>
/// <param name="webView">The web view's WebView2.</param>
internal sealed class WinUIWebView2Documents(CoreWebView2 webView) : IWebViewDocuments
{
    /// <inheritdoc />
    public bool HasDocumentStartScripts
        => true;

    /// <inheritdoc />
    public Task<IDisposable> AddDocumentStartScriptAsync(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        Task<string> adding;

        try
        {
            adding = webView.AddScriptToExecuteOnDocumentCreatedAsync(script).AsTask();
        }
        catch (COMException exception)
        {
            throw Unavailable(exception);
        }

        return WaitForScriptAsync(adding);
    }

    /// <inheritdoc />
    public async Task RunAsync(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        try
        {
            await webView.ExecuteScriptAsync(script).AsTask().ConfigureAwait(true);
        }
        catch (COMException exception)
        {
            throw Unavailable(exception);
        }
    }

    private static InvalidOperationException Unavailable(COMException exception)
        => new("The web view's browser process couldn't take the theme's script.", exception);

    private async Task<IDisposable> WaitForScriptAsync(Task<string> adding)
    {
        try
        {
            return new DocumentStartScript(webView, await adding.ConfigureAwait(true));
        }
        catch (COMException exception)
        {
            throw Unavailable(exception);
        }
    }

    // A script removed from a web view that's gone has nothing left to remove from.
    private sealed class DocumentStartScript(CoreWebView2 webView, string id) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                webView.RemoveScriptToExecuteOnDocumentCreated(id);
            }
            catch (Exception exception) when (exception is COMException or ObjectDisposedException)
            {
                // The web view is gone, and its scripts with it.
            }
        }
    }
}
#endif
