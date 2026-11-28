namespace Forma.Framework.Themes.Blazor.WebView;

using Microsoft.Extensions.Logging;

/// <summary>The application's theme choice in each web view's documents: every document a web view creates draws the choice in force from its first paint, and the document it shows follows each choice the application accepts.</summary>
public sealed class WebViewThemes
{
    private readonly ApplicationThemeCoordinator _coordinator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<WebViewThemes> _logger;

    internal WebViewThemes(ApplicationThemeCoordinator coordinator, TimeProvider timeProvider, ILogger<WebViewThemes> logger)
    {
        _coordinator = coordinator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Attaches the web view whose documents <paramref name="documents"/> reaches, called on the web view's UI thread before it shows its first document.</summary>
    /// <param name="documents">The web view's documents, as its platform reaches them.</param>
    public void Attach(IWebViewDocuments documents)
    {
        ArgumentNullException.ThrowIfNull(documents);

        if (!documents.HasDocumentStartScripts)
        {
            ThemesWebViewLog.DocumentStartScriptsMissing(_logger);
        }

        new WebViewThemeDocuments(_coordinator, documents, _timeProvider, _logger).Attach();
    }
}
