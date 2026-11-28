namespace Forma.Framework.Culture.Blazor.WebView;

using System.Globalization;

using Forma.Framework.Coordination.Blazor.WebView;
using Forma.Framework.Culture.Browser.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

/// <summary>A web view's registration with the application's culture coordinator, initialized as the web view's first component initializes: the web view's UI thread takes every pair the coordinator accepts, and its document follows it.</summary>
/// <remarks>
/// The registration follows the application's switch sequence from the web view's UI thread, the thread its first component initialized on,
/// which takes each pair for every event it dispatches after. The document starts from the accepted pair under a policy that follows the
/// coordinator, as a standalone app's page starts, and follows each pair accepted after it once its registration has started.
/// </remarks>
/// <param name="coordinator">The application's culture coordinator.</param>
/// <param name="documentRegistration">The web view's registration with its document's culture coordinator.</param>
/// <param name="cultureState">The culture state the web view's scope resolves, which is the application's.</param>
/// <param name="policy">How a switch persists the pair the application accepts.</param>
/// <param name="addressing">The culture addresses the web view's culture follows, where culture routing is registered.</param>
/// <param name="navigation">The web view's navigation, which names the application's root.</param>
/// <param name="timeProvider">The clock a follow left unanswered is measured by.</param>
/// <param name="logger">The logger the registration writes what it absorbs to.</param>
internal sealed class WebViewCultureRegistration(
    ApplicationCultureCoordinator coordinator,
    CultureCoordinatorRegistration documentRegistration,
    ICultureState cultureState,
    CultureSwitchPolicy policy,
    ICultureAddressing? addressing,
    NavigationManager navigation,
    TimeProvider timeProvider,
    ILogger<WebViewCultureRegistration> logger)
    : WebViewFollower<CulturePair>(coordinator.Sequence, timeProvider, logger), ICultureScopeInitializer, IDisposable
{
    private bool _isInitialized;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The web view's scope resolves a culture state of its own, where the application holds one for every web view.</exception>
    public void Initialize()
    {
        if (_isInitialized || IsReleased)
        {
            return;
        }

        if (!ReferenceEquals(cultureState, coordinator.CultureState))
        {
            throw new InvalidOperationException($"Each web view resolves a culture state of its own, while under Blazor Hybrid the application holds one culture across its web views: register {nameof(ICultureState)} as a singleton, and register Forma's WebView half before anything that registers the culture state for each scope.");
        }

        _isInitialized = true;
        var (culture, uiCulture) = Join();

        _ = RegisterDocumentAsync(new CultureCoordinatorStart
        {
            Marker = CulturePublication.GetMarkerAttributes(culture, uiCulture),
            Policy = CulturePublication.GetPolicyAttributes(policy, addressing?.GetMap(new Uri(navigation.BaseUri).AbsolutePath), follows: true, isWebView: true),
            Direction = uiCulture.TextInfo.IsRightToLeft ? "rtl" : "ltr",
        });

        StartFollowing();
    }

    /// <inheritdoc />
    public void Dispose()
        => Release();

    /// <inheritdoc />
    protected override void ApplyToThread(CulturePair value)
    {
        CultureInfo.CurrentCulture = value.Culture;
        CultureInfo.CurrentUICulture = value.UICulture;
    }

    /// <inheritdoc />
    protected override Task<bool> FollowDocumentAsync(CulturePair value, CancellationToken cancellationToken)
        => documentRegistration.FollowAsync(value.Culture, value.UICulture, cancellationToken);

    // A registration that fails is logged by the document's registration, and the web view's first delivery leaves the coordinator.
    private async Task RegisterDocumentAsync(CultureCoordinatorStart start)
        => await documentRegistration.RegisterAsync(start).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
}
