namespace Forma.Framework.Culture.Router;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

using Forma.Framework.Culture.Browser.Interop;

/// <summary>The culture pairs an application serves, and the addresses carrying them.</summary>
/// <remarks>
/// A path is read as a request reads it, unescaped, and a relative URL as a link writes it, escaped, its token segments
/// compared unescaped; the page's coordinator builds and reads addresses from the mapping <see cref="GetMap"/> publishes
/// by the same rules. An address after its culture segment that opens with a declared page's path, segment by segment and
/// in any case, the longest where two do, is that page's, which every address in another culture takes the page's path
/// in, or its fallback in a culture without it.
/// </remarks>
public sealed partial class CultureRouter : ICultureAddressing
{
    private const string CookieName = "forma-culture-route";
    private readonly Dictionary<string, CultureRoute> _routesByToken = [with(StringComparer.OrdinalIgnoreCase)];

    // Every path a page declares, by the culture it's the page's in, the longest first, so an address takes the page whose
    // path it opens with the longest.
    private readonly List<(CulturePage Page, string[] Segments)> _pagePaths = [];

    /// <summary>Creates a router over the routes <paramref name="options"/> registers.</summary>
    public CultureRouter(CultureRouterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(options.Routes);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DefaultCulture);

        if (options.Routes.Count == 0)
        {
            throw new ArgumentException("At least one culture must be registered.", nameof(options));
        }

        foreach (var route in options.Routes)
        {
            Validate(route, nameof(options));
            Register(route.Token, route, nameof(options));

            foreach (var alias in route.Aliases)
            {
                Register(alias, route, nameof(options));
            }
        }

        // A browser's timer holds a delay of up to 2^31 - 1 milliseconds, and runs a longer one at once.
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.SwitchTimeout, TimeSpan.Zero, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.SwitchTimeout, TimeSpan.FromMilliseconds(int.MaxValue), nameof(options));

        Routes = [.. options.Routes];
        Prefix = options.Prefix;
        Switch = options.Switch;
        SwitchTimeout = options.SwitchTimeout;
        DefaultRoute = Routes.FirstOrDefault(route => string.Equals(route.Token, options.DefaultCulture, StringComparison.Ordinal))
            ?? throw new ArgumentException($"DefaultCulture '{options.DefaultCulture}' is not the token of any registered culture.", nameof(options));

        ArgumentNullException.ThrowIfNull(options.Pages, nameof(options));
        RegisterPages(options.Pages, nameof(options));
        Pages = [.. options.Pages];
    }

    /// <summary>The route serving a request that names none.</summary>
    public CultureRoute DefaultRoute { get; }

    /// <summary>Every route the application serves, in registration order.</summary>
    public IReadOnlyList<CultureRoute> Routes { get; }

    /// <summary>Where a culture token appears in a URL.</summary>
    public CulturePrefix Prefix { get; }

    /// <summary>How a switch to another route navigates.</summary>
    public CultureSwitchMode Switch { get; }

    /// <summary>How long a switch in place waits for its navigation to land, past which it completes as timed out.</summary>
    public TimeSpan SwitchTimeout { get; }

    /// <summary>The pages whose path differs by culture, in registration order.</summary>
    public IReadOnlyList<CulturePage> Pages { get; }

    // Google reads an ISO 639-1 language with an optional ISO 15924 script and ISO 3166-1 alpha-2 region.
    [GeneratedRegex("^[a-z]{2}(-[a-z]{4})?(-[a-z]{2})?\\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HrefLangPattern { get; }

    /// <summary>The name of the cookie naming the route last chosen by the application at <paramref name="pathBase"/>.</summary>
    /// <remarks>Under a path base the name carries the path base, escaped, so a request never carries two culture cookies of one name, however many applications share the host.</remarks>
    /// <param name="pathBase">The application's path base, unescaped, empty at the host's root.</param>
    public static string GetCookieName(string pathBase)
    {
        ArgumentNullException.ThrowIfNull(pathBase);

        return pathBase.Length == 0 ? CookieName : CookieName + Uri.EscapeDataString(pathBase);
    }

    /// <summary>The path the cookie naming the route last chosen by the application at <paramref name="pathBase"/> is written at.</summary>
    /// <param name="pathBase">The application's path base, escaped, empty at the host's root.</param>
    public static string GetCookiePath(string pathBase)
    {
        ArgumentNullException.ThrowIfNull(pathBase);

        return pathBase.Length == 0 ? "/" : pathBase;
    }

    /// <summary>The route carrying the pair of <paramref name="culture"/> and <paramref name="uiCulture"/>, or <see langword="null"/> where none carries it.</summary>
    public CultureRoute? FindRoute(CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);

        return Routes.FirstOrDefault(route => string.Equals(route.Culture.Name, culture.Name, StringComparison.OrdinalIgnoreCase)
            && string.Equals(route.UICulture.Name, uiCulture.Name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The route <paramref name="token"/> or one of its aliases selects, in any case, or <see langword="null"/> where none does.</summary>
    public CultureRoute? FindRoute(string token)
    {
        ArgumentNullException.ThrowIfNull(token);

        return _routesByToken.GetValueOrDefault(token);
    }

    /// <summary>The path <paramref name="path"/>, unescaped, in the culture of <paramref name="route"/>.</summary>
    public string GetPath(CultureRoute route, string path)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(path);

        GuardAgainstConsecutiveCultures(GetSegments(path), path, nameof(path));

        var stripped = StripToken(path, segment => segment);

        return PrefixPath(route, route.Token, Localize(route, GetSegments(stripped)) is { } localized
            ? "/" + string.Join('/', localized.Segments.Concat(GetSegments(stripped).Skip(localized.Length)))
            : stripped);
    }

    /// <summary>The relative URL <paramref name="relativeUrl"/>, escaped, in the culture of <paramref name="route"/>, query included.</summary>
    [SuppressMessage("Design", "CA1054:URI parameters should not be strings")]
    [SuppressMessage("Design", "CA1055:URI return values should not be strings")]
    public string GetUrl(CultureRoute route, string relativeUrl)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(relativeUrl);

        var queryStart = relativeUrl.IndexOf('?', StringComparison.Ordinal);
        var path = "/" + (queryStart < 0 ? relativeUrl : relativeUrl[..queryStart]);
        var query = queryStart < 0 ? string.Empty : relativeUrl[queryStart..];

        GuardAgainstConsecutiveCultures([.. GetSegments(path).Select(Uri.UnescapeDataString)], relativeUrl, nameof(relativeUrl));

        var (address, _) = LocalizeAddress(route, StripToken(path, Uri.UnescapeDataString).TrimStart('/') + query);
        var addressQueryStart = address.IndexOf('?', StringComparison.Ordinal);
        var addressPath = "/" + (addressQueryStart < 0 ? address : address[..addressQueryStart]);

        return PrefixPath(route, Uri.EscapeDataString(route.Token), addressPath) + (addressQueryStart < 0 ? string.Empty : address[addressQueryStart..]);
    }

    /// <summary>Where the page at <paramref name="relativeAddress"/>, escaped and relative to the application's root, its culture segment included, leads in the culture of <paramref name="route"/>: a declared page's path there, its fallback where the culture lacks the page, or the page's own address there.</summary>
    /// <param name="route">The culture the reader goes to.</param>
    /// <param name="relativeAddress">The page's address, escaped and relative to the application's root, its query included.</param>
    /// <returns>The destination, without its culture segment.</returns>
    public CultureDestination GetDestination(CultureRoute route, string relativeAddress)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(relativeAddress);

        var (address, isFallback) = LocalizeAddress(route, ReadAddress(relativeAddress).Address);

        return isFallback ? CultureDestination.Fallback(address) : CultureDestination.Localized(address);
    }

    /// <summary>The page at <paramref name="relativeAddress"/>, escaped and relative to the application's root, its culture segment included, in each culture that has it, in registration order.</summary>
    /// <param name="relativeAddress">The page's address, escaped and relative to the application's root, its query included.</param>
    /// <returns>The page's address in each culture that has it; a culture whose destination is a fallback is left out.</returns>
    public IReadOnlyList<CultureAlternate> GetAlternates(string relativeAddress)
    {
        ArgumentNullException.ThrowIfNull(relativeAddress);

        return [.. Routes
            .Select(route => (Route: route, Destination: GetDestination(route, relativeAddress)))
            .Where(alternate => !alternate.Destination.IsFallback)
            .Select(alternate => new CultureAlternate(alternate.Route, GetUrl(alternate.Route, alternate.Destination.RelativeAddress)))];
    }

    /// <summary>Matches the unescaped <paramref name="path"/> against the registered routes.</summary>
    public CultureMatch Match(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var segments = GetSegments(path);
        GuardAgainstConsecutiveCultures(segments, path, nameof(path));

        var normalizedPath = path.Length == 0 ? "/" : path;
        var route = segments.Length > 0 ? FindRoute(segments[0]) : null;
        var effectiveRoute = route ?? DefaultRoute;
        var remainder = route is null ? normalizedPath : "/" + string.Join('/', segments.Skip(1));
        var localized = Localize(effectiveRoute, GetSegments(remainder));
        var canonicalRemainder = localized is { } page
            ? "/" + string.Join('/', page.Segments.Concat(GetSegments(remainder).Skip(page.Length)))
            : remainder;
        var canonicalPath = PrefixPath(effectiveRoute, effectiveRoute.Token, canonicalRemainder);

        return new CultureMatch(effectiveRoute, remainder, canonicalPath, string.Equals(canonicalPath, normalizedPath, StringComparison.Ordinal))
        {
            IsFallback = localized?.IsFallback ?? false,
        };
    }

    /// <summary>Whether the unescaped <paramref name="path"/> names a culture in two consecutive segments.</summary>
    public bool HasConsecutiveCultures(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        return HasConsecutiveCultures(GetSegments(path));
    }

    /// <inheritdoc />
    public bool CanAddress(CultureInfo culture, CultureInfo uiCulture)
        => FindRoute(culture, uiCulture) is not null;

    /// <inheritdoc />
    /// <remarks>A path base doesn't end in a segment that is a culture's token, so a base that ends in one is a culture's base.</remarks>
    public string GetRoot(string baseAddress)
    {
        ArgumentException.ThrowIfNullOrEmpty(baseAddress);

        var basePath = baseAddress.TrimEnd('/');
        var lastSegmentStart = basePath.LastIndexOf('/', StringComparison.Ordinal) + 1;
        var lastSegment = Uri.UnescapeDataString(basePath[lastSegmentStart..]);

        return lastSegment.Length == 0 || !IsToken(lastSegment) ? baseAddress : basePath[..lastSegmentStart];
    }

    /// <inheritdoc />
    /// <remarks>
    /// Interactive routing finds a page within the base, so under a base in a route's culture it finds the pages of the
    /// document's culture and none at another route's address, which loads as a new document. Under
    /// <see cref="CultureSwitchMode.InPlace"/> the base is the application's root, within which every route's address lies.
    /// </remarks>
    public string GetDocumentBase(string root, CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);

        if (Switch is CultureSwitchMode.InPlace)
        {
            return root;
        }

        var route = FindRoute(culture, uiCulture) ?? DefaultRoute;

        return IsUnprefixed(route) ? root : $"{root.TrimEnd('/')}/{Uri.EscapeDataString(route.Token)}/";
    }

    /// <inheritdoc />
    /// <remarks>A pair no route carries is addressed in the default route, as a page naming no culture is served.</remarks>
    public string GetAddress(string root, string relativeAddress, CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);
        ArgumentNullException.ThrowIfNull(relativeAddress);

        return root.TrimEnd('/') + GetUrl(FindRoute(culture, uiCulture) ?? DefaultRoute, relativeAddress);
    }

    /// <inheritdoc />
    public CultureRouteMap GetMap(string root)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);

        var pathBase = root.TrimEnd('/');

        return new CultureRouteMap
        {
            Routes = [.. Routes.Select(route => new CultureRouteMapEntry
            {
                Token = route.Token,
                Aliases = route.Aliases,
                Culture = route.Culture.Name,
                UICulture = route.UICulture.Name,
                Direction = route.UICulture.TextInfo.IsRightToLeft ? "rtl" : "ltr",
            })],
            DefaultToken = DefaultRoute.Token,
            PrefixesDefault = Prefix is CulturePrefix.Always,
            SwitchesInPlace = Switch is CultureSwitchMode.InPlace,
            SwitchTimeout = SwitchTimeout,
            Root = root,
            CookieName = GetCookieName(Uri.UnescapeDataString(pathBase)),
            CookiePath = GetCookiePath(pathBase),
            Pages = [.. Pages.Select(page => new CultureRouteMapPage { Name = page.Name, Paths = page.Paths, Fallback = page.Fallback })],
        };
    }

    /// <summary>The route the culture segment of <paramref name="relativeAddress"/>, escaped and relative to the application's root, names, the default route where it names none, and the address without that segment, its query kept.</summary>
    internal (CultureRoute Route, string Address) ReadAddress(string relativeAddress)
    {
        var queryStart = relativeAddress.IndexOf('?', StringComparison.Ordinal);
        var path = queryStart < 0 ? relativeAddress : relativeAddress[..queryStart];
        var query = queryStart < 0 ? string.Empty : relativeAddress[queryStart..];
        var segments = GetSegments(path);

        return segments.Length > 0 && FindRoute(Uri.UnescapeDataString(segments[0])) is { } route
            ? (route, string.Join('/', segments.Skip(1)) + query)
            : (DefaultRoute, path.TrimStart('/') + query);
    }

    /// <summary>Whether <paramref name="segment"/> is a registered route's token or alias, in any case.</summary>
    internal bool IsToken(string segment)
        => _routesByToken.ContainsKey(segment);

    private static string[] GetSegments(string path)
        => path.Split('/', StringSplitOptions.RemoveEmptyEntries);

    // The declared page whose path the unescaped `segments` open with, the longest, and how many of them that path takes.
    private (CulturePage Page, int Length)? FindPage(string[] segments)
    {
        foreach (var (page, pathSegments) in _pagePaths)
        {
            if (pathSegments.Length <= segments.Length && pathSegments.Select((segment, index) => string.Equals(segment, segments[index], StringComparison.OrdinalIgnoreCase)).All(isSame => isSame))
            {
                return (page, pathSegments.Length);
            }
        }

        return null;
    }

    // The unescaped segments the declared page that `segments` open with takes in the culture of `route`, how many of
    // `segments` they stand for, and whether they are its fallback, which stands for every one of them; null where the
    // address is no declared page's.
    private (string[] Segments, int Length, bool IsFallback)? Localize(CultureRoute route, string[] segments)
    {
        if (FindPage(segments) is not var (page, length))
        {
            return null;
        }

        return page.Paths.TryGetValue(route.Token, out var path)
            ? (GetSegments(path), length, false)
            : (GetSegments(page.Fallback ?? string.Empty), segments.Length, true);
    }

    // The escaped address without its culture segment, its query included, in the culture of `route`: a declared page's
    // path there, the rest of the address and its query kept, or its fallback, which drops both, where the culture lacks it.
    private (string Address, bool IsFallback) LocalizeAddress(CultureRoute route, string address)
    {
        var queryStart = address.IndexOf('?', StringComparison.Ordinal);
        var path = queryStart < 0 ? address : address[..queryStart];
        var query = queryStart < 0 ? string.Empty : address[queryStart..];
        var segments = GetSegments(path);

        if (Localize(route, [.. segments.Select(Uri.UnescapeDataString)]) is not { } localized)
        {
            return (address, false);
        }

        var localizedPath = string.Join('/', localized.Segments.Select(Uri.EscapeDataString).Concat(segments.Skip(localized.Length)));

        return localized.IsFallback ? (localizedPath, true) : (localizedPath + query, false);
    }

    // Every page names a path in a registered culture, by its token, opening with no culture's token; no two pages declare
    // one path, and a fallback opens with no culture's token either.
    private void RegisterPages(IReadOnlyList<CulturePage> pages, string parameterName)
    {
        var owners = new Dictionary<string, CulturePage>(StringComparer.OrdinalIgnoreCase);

        foreach (var page in pages)
        {
            ArgumentNullException.ThrowIfNull(page, parameterName);
            ArgumentException.ThrowIfNullOrWhiteSpace(page.Name, parameterName);
            ArgumentNullException.ThrowIfNull(page.Paths, parameterName);

            if (page.Paths.Count == 0)
            {
                throw new ArgumentException($"Page '{page.Name}' names no path.", parameterName);
            }

            foreach (var (token, path) in page.Paths)
            {
                if (!Routes.Any(route => string.Equals(route.Token, token, StringComparison.Ordinal)))
                {
                    throw new ArgumentException($"Page '{page.Name}' names a path for '{token}', which is not the token of any registered culture.", parameterName);
                }

                var segments = GetSegments(path ?? string.Empty);

                if (segments.Length == 0)
                {
                    throw new ArgumentException($"Page '{page.Name}' names no path for '{token}'.", parameterName);
                }

                if (IsToken(segments[0]))
                {
                    throw new ArgumentException($"Page '{page.Name}' names the path '{path}' for '{token}', which opens with a culture's token.", parameterName);
                }

                var key = string.Join('/', segments);

                if (owners.TryGetValue(key, out var owner) && !ReferenceEquals(owner, page))
                {
                    throw new ArgumentException($"Pages '{owner.Name}' and '{page.Name}' both declare the path '{key}'.", parameterName);
                }

                owners[key] = page;
                _pagePaths.Add((page, segments));
            }

            if (page.Fallback is { } fallback && GetSegments(fallback) is [var first, ..] && IsToken(first))
            {
                throw new ArgumentException($"Page '{page.Name}' names the fallback '{fallback}', which opens with a culture's token.", parameterName);
            }
        }

        _pagePaths.Sort((first, second) => second.Segments.Length.CompareTo(first.Segments.Length));
    }

    private static void Validate(CultureRoute route, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentException.ThrowIfNullOrWhiteSpace(route.Token);
        ArgumentNullException.ThrowIfNull(route.UICulture);
        ArgumentNullException.ThrowIfNull(route.Aliases);

        if (route.Token.Contains('/', StringComparison.Ordinal))
        {
            throw new ArgumentException($"Culture token '{route.Token}' must be a single path segment.", parameterName);
        }

        if (!HrefLangPattern.IsMatch(route.HrefLang))
        {
            throw new ArgumentException(
                $"Culture '{route.Token}' has hreflang '{route.HrefLang}', which is not a language with an optional script and region. Set {nameof(CultureRoute.HrefLang)} to a supported value.",
                parameterName);
        }
    }

    private bool HasConsecutiveCultures(string[] segments)
        => segments.Length > 1 && IsToken(segments[0]) && IsToken(segments[1]);

    private void GuardAgainstConsecutiveCultures(string[] segments, string path, string parameterName)
    {
        if (HasConsecutiveCultures(segments))
        {
            throw new ArgumentException($"Path '{path}' names a culture in two consecutive segments.", parameterName);
        }
    }

    private bool IsUnprefixed(CultureRoute route)
        => Prefix is CulturePrefix.ExceptDefault && string.Equals(route.Token, DefaultRoute.Token, StringComparison.Ordinal);

    // The path under the route's token, as written by `token`, or the path itself where the route carries none.
    private string PrefixPath(CultureRoute route, string token, string path)
        => IsUnprefixed(route) ? path : path == "/" ? "/" + token : "/" + token + path;

    // The path without the culture segment it opens with, each segment read through `read` to compare it with the tokens.
    private string StripToken(string path, Func<string, string> read)
    {
        var normalizedPath = path.Length == 0 ? "/" : path;
        var segments = GetSegments(normalizedPath);

        if (segments.Length > 0 && IsToken(read(segments[0])))
        {
            return segments.Length == 1 ? "/" : "/" + string.Join('/', segments.Skip(1));
        }

        return normalizedPath;
    }

    private void Register(string token, CultureRoute route, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        if (!_routesByToken.TryAdd(token, route))
        {
            throw new ArgumentException($"Token '{token}' is registered by more than one culture.", parameterName);
        }
    }
}
