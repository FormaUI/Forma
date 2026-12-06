namespace Forma.Blazor.Showcase.Components.Metadata;

using Forma.Framework.Culture.Router;

using Microsoft.AspNetCore.Components;

/// <summary>Emits the canonical link and the hreflang set addressing the current page in each culture that has it.</summary>
public sealed partial class PageLocalization : ComponentBase
{
    private CultureRoute? _currentRoute;
    private string _origin = string.Empty;
    private string _relativePath = string.Empty;

    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private CultureRouter Router { get; set; } = default!;
    [Inject] private CultureSwitcher Switcher { get; set; } = default!;

    private IEnumerable<(string HrefLang, string Url)> Alternates
        => Router.GetAlternates(_relativePath).Select(alternate => (alternate.Route.HrefLang, _origin + alternate.Address));

    private string CanonicalUrl
        => GetUrl(_currentRoute ?? Switcher.CurrentRoute);

    private string XDefault
        => GetUrl(Router.DefaultRoute);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // The page's address relative to the application's root, where a page rendered at its culture address keeps its segment.
        var baseUri = new Uri(Navigation.BaseUri);
        var root = new Uri(baseUri, Router.GetRoot(baseUri.AbsolutePath));

        _relativePath = baseUri.AbsolutePath[root.AbsolutePath.Length..] + Navigation.ToBaseRelativePath(Navigation.Uri);
        _origin = root.AbsoluteUri.TrimEnd('/');

        var queryStart = _relativePath.IndexOf('?', StringComparison.Ordinal);
        var path = Uri.UnescapeDataString("/" + (queryStart < 0 ? _relativePath : _relativePath[..queryStart]));

        // An address that names no culture is in the switcher's current route.
        var match = Router.Match(path);

        _currentRoute = string.Equals(match.Path, path, StringComparison.Ordinal) ? null : match.Route;
    }

    private string GetUrl(CultureRoute route)
        => _origin + Router.GetUrl(route, _relativePath);
}
