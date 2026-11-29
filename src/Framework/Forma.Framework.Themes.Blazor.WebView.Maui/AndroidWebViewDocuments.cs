#if ANDROID
namespace Forma.Framework.Themes.Blazor.WebView.Maui;

using System.Collections.Concurrent;

using Forma.Framework.Themes.WebView;

using AndroidX.WebKit;

using WebView = Android.Webkit.WebView;

/// <summary>An Android web view's documents: the scripts it runs as each document is created, where its system web view supports them, and the document it shows.</summary>
/// <remarks>A web view the application closed, or a system web view that refuses a call, reports a Java exception, which is reported as <see cref="InvalidOperationException"/> in its place.</remarks>
internal sealed class AndroidWebViewDocuments : IWebViewDocuments
{
    // Every origin, since the web view's own pages are the only ones it shows.
    private static readonly HashSet<string> Origins = ["*"];

    // The web view answers each script it ran on its UI thread, in the order it ran them, through the one callback it holds.
    private readonly ConcurrentQueue<TaskCompletionSource> _runs = new();
    private readonly Callback _callback;

    private readonly WebView _webView;

    /// <summary>Creates the documents of <paramref name="webView"/>.</summary>
    /// <param name="webView">The platform's web view.</param>
    public AndroidWebViewDocuments(WebView webView)
    {
        _webView = webView;
        _callback = new Callback(_runs);
    }

    /// <inheritdoc />
    public bool HasDocumentStartScripts { get; } = WebViewFeature.IsFeatureSupported(WebViewFeature.DocumentStartScript);

    /// <inheritdoc />
    public Task<IDisposable> AddDocumentStartScriptAsync(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        try
        {
            return WebViewCompat.AddDocumentStartJavaScript(_webView, script, Origins) is { } handler
                ? Task.FromResult<IDisposable>(new DocumentStartScript(handler))
                : throw new InvalidOperationException("The web view added no document-start script.");
        }
        catch (Java.Lang.Exception exception)
        {
            throw Unavailable(exception);
        }
    }

    /// <inheritdoc />
    public Task RunAsync(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var ran = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _runs.Enqueue(ran);

        try
        {
            _webView.EvaluateJavascript(script, _callback);
        }
        catch (Java.Lang.Exception exception)
        {
            throw Unavailable(exception);
        }

        return ran.Task;
    }

    private static InvalidOperationException Unavailable(Java.Lang.Exception exception)
        => new("The web view couldn't take the theme's script.", exception);

    // A script removed from a web view that's gone has nothing left to remove from.
    private sealed class DocumentStartScript(IScriptHandler handler) : IDisposable
    {
        public void Dispose()
        {
            try
            {
                handler.Remove();
            }
            catch (Java.Lang.Exception)
            {
                // The web view is gone, and its scripts with it.
            }
        }
    }

    private sealed class Callback(ConcurrentQueue<TaskCompletionSource> runs) : Java.Lang.Object, Android.Webkit.IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value)
        {
            if (runs.TryDequeue(out var ran))
            {
                ran.TrySetResult();
            }
        }
    }
}
#endif
