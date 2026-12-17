namespace Forma.Blazor.Components.Navigation;

using Forma.Framework.Culture.Browser.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

/// <summary>Which of a navigation's links is the page the reader is on.</summary>
/// <remarks>
/// Addresses are compared without their query and fragment, ignoring case. A link is current where the page's address is the link's,
/// or, for a link matching by prefix, lies beneath it; of several such links, the one whose address is longest is current.
/// </remarks>
internal static class CurrentLink
{
    /// <summary>
    /// The page's address the browser shows: the one the reader asked for where the server renders the page for it at another, as a
    /// status page a request re-executed.
    /// </summary>
    /// <param name="navigation">The navigation manager of the component reading the address.</param>
    /// <param name="services">The services of the component reading the address.</param>
    /// <param name="rendererInfo">The renderer the component reading the address renders in.</param>
    public static string ReadLocation(NavigationManager navigation, IServiceProvider services, RendererInfo rendererInfo)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(rendererInfo);

        return (rendererInfo.IsInteractive ? null : services.GetService<IRequestedAddressSource>()?.GetRequestedUri()?.AbsoluteUri)
            ?? navigation.Uri;
    }

    /// <summary>The index of the current link among <paramref name="links"/> on the page at <paramref name="location"/>, -1 where none is current.</summary>
    /// <param name="links">The address each link links to and how the page's address matches it, in order.</param>
    /// <param name="location">The page's absolute address.</param>
    /// <param name="navigation">The navigation manager the links' addresses are resolved against.</param>
    public static int FindIndex(IEnumerable<(string Url, NavLinkMatch Match)> links, string location, NavigationManager navigation)
    {
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(location);
        ArgumentNullException.ThrowIfNull(navigation);

        var pageAddress = GetPageAddress(new Uri(location));
        var baseAddress = new Uri(navigation.BaseUri);
        var currentIndex = -1;
        var currentAddressLength = -1;
        var index = 0;

        foreach (var (url, match) in links)
        {
            // A link whose address can't be read as one, such as a scheme with nothing after it, is no page's.
            if (Uri.TryCreate(baseAddress, url, out var linkUri)
                && GetPageAddress(linkUri) is var linkAddress
                && linkAddress.Length > currentAddressLength
                && IsMatch(pageAddress, linkAddress, match))
            {
                currentIndex = index;
                currentAddressLength = linkAddress.Length;
            }

            index++;
        }

        return currentIndex;
    }

    // An address's scheme, host and path, without a trailing separator, so an address compares alike with one or without.
    private static string GetPageAddress(Uri address)
        => address.GetLeftPart(UriPartial.Path).TrimEnd('/');

    private static bool IsMatch(string pageAddress, string linkAddress, NavLinkMatch match)
        => string.Equals(pageAddress, linkAddress, StringComparison.OrdinalIgnoreCase)
            || (match == NavLinkMatch.Prefix
                && pageAddress.Length > linkAddress.Length
                && pageAddress[linkAddress.Length] == '/'
                && pageAddress.StartsWith(linkAddress, StringComparison.OrdinalIgnoreCase));
}
