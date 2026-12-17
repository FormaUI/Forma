namespace Forma.Framework.Themes.WebView;

using Forma.Framework.State.WebView;

using Microsoft.Extensions.Logging;

/// <summary>A web view following the application's theme choice: its document-start script names the choice in force, replaced with each choice the application accepts, and the document it shows follows each one.</summary>
/// <remarks>
/// The web view joins the application's state synchronizer on its UI thread before its first navigation and adds the script for the choice the
/// application holds there, so its first document draws it from its first paint. Each choice accepted after it replaces the script, the
/// previous one removed once it was added, and runs in the document the web view shows, in the order the choices were accepted. A web view
/// without document-start scripts draws the host page's default until the application's next switch.
/// </remarks>
/// <param name="coordinator">The application's theme coordinator.</param>
/// <param name="documents">The web view's documents, as its platform reaches them.</param>
/// <param name="timeProvider">The clock a follow left unanswered is measured by.</param>
/// <param name="logger">The logger the web view writes what it absorbs to.</param>
internal sealed class WebViewThemeDocuments(ApplicationThemeCoordinator coordinator, IWebViewDocuments documents, TimeProvider timeProvider, ILogger logger)
    : WebViewStateFollower<ThemeChoice>(coordinator.Synchronizer, timeProvider, logger)
{
    private readonly ILogger _logger = logger;
    private Task<IDisposable?> _script = Task.FromResult<IDisposable?>(null);

    /// <summary>Joins the application's state synchronizer from the web view's UI thread and adds the script for the choice it holds.</summary>
    public void Attach()
    {
        var choice = Join();

        if (documents.HasDocumentStartScripts)
        {
            _script = AddAsync(ThemeDocumentScript.Create(coordinator.Registry, choice));
        }

        StartFollowing();
    }

    /// <inheritdoc />
    protected override async Task<bool> FollowDocumentAsync(ThemeChoice value, CancellationToken cancellationToken)
    {
        var script = ThemeDocumentScript.Create(coordinator.Registry, value);

        try
        {
            if (documents.HasDocumentStartScripts)
            {
                _script = ReplaceAsync(_script, script);
                await _script.WaitAsync(cancellationToken).ConfigureAwait(true);
            }

            await documents.RunAsync(script).WaitAsync(cancellationToken).ConfigureAwait(true);

            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException or OperationCanceledException)
        {
            return false;
        }
    }

    // The platform's call starts before the task is handed back, so a script added before the first navigation runs in the first document.
    private async Task<IDisposable?> AddAsync(string script)
        => await documents.AddDocumentStartScriptAsync(script).ConfigureAwait(true);

    // A script that failed to add leaves nothing to remove, and the choice after it adds its own.
    private async Task<IDisposable?> ReplaceAsync(Task<IDisposable?> previous, string script)
    {
        await ((Task)previous).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        if (previous.IsCompletedSuccessfully)
        {
            (await previous.ConfigureAwait(true))?.Dispose();
        }
        else if (previous.Exception?.InnerException is { } failure)
        {
            ThemesWebViewLog.DocumentStartScriptNotAdded(_logger, failure);
        }

        return await documents.AddDocumentStartScriptAsync(script).ConfigureAwait(true);
    }
}
