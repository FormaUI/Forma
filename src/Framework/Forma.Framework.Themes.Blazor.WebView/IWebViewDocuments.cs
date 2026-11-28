namespace Forma.Framework.Themes.Blazor.WebView;

/// <summary>A web view's documents as its platform reaches them: the scripts the web view runs as each document is created, and the document it shows now.</summary>
/// <remarks>Each member is called on the web view's UI thread, and starts the platform's call before it returns, so a script added before the web view's first navigation runs in its first document. A platform's failure, the web view gone among them, is reported as <see cref="InvalidOperationException"/>.</remarks>
public interface IWebViewDocuments
{
    /// <summary>Whether the web view runs a script as each document is created, as every web view does but an Android one whose system web view lacks the feature.</summary>
    bool HasDocumentStartScripts { get; }

    /// <summary>Adds <paramref name="script"/> to the scripts the web view runs as each document is created, before the document's own content.</summary>
    /// <param name="script">The script.</param>
    /// <returns>The script added, whose disposal removes it.</returns>
    /// <exception cref="InvalidOperationException">The platform couldn't add the script.</exception>
    Task<IDisposable> AddDocumentStartScriptAsync(string script);

    /// <summary>Runs <paramref name="script"/> in the document the web view shows now.</summary>
    /// <param name="script">The script.</param>
    /// <returns>A task that completes once the script has run.</returns>
    /// <exception cref="InvalidOperationException">The platform couldn't run the script.</exception>
    Task RunAsync(string script);
}
