namespace Forma.Framework.Culture.Router.AspNetCore;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

/// <summary>The response's cookies while a page renders at its culture address, which writes a cookie at the application's base where it would stand at the page's.</summary>
/// <remarks>
/// A cookie with no path of its own, such as antiforgery's, is written at the request's path base, which the culture
/// segment joins while the page renders. Such a cookie belongs to the application, so one written or deleted at the
/// page's base is written or deleted at the application's.
/// </remarks>
/// <param name="cookies">The response's cookies.</param>
/// <param name="pageBase">The base the page renders under, the application's with the culture segment, such as <c>/app/he</c>.</param>
/// <param name="applicationBase">The application's path base, such as <c>/app</c>, empty at the host's root.</param>
internal sealed class CultureAddressCookies(IResponseCookies cookies, PathString pageBase, PathString applicationBase) : IResponseCookiesFeature, IResponseCookies
{
    /// <inheritdoc />
    public IResponseCookies Cookies
        => this;

    /// <inheritdoc />
    public void Append(string key, string value)
        => cookies.Append(key, value);

    /// <inheritdoc />
    public void Append(string key, string value, CookieOptions options)
        => cookies.Append(key, value, GetApplicationOptions(options));

    /// <inheritdoc />
    public void Append(ReadOnlySpan<KeyValuePair<string, string>> keyValuePairs, CookieOptions options)
        => cookies.Append(keyValuePairs, GetApplicationOptions(options));

    /// <inheritdoc />
    public void Delete(string key)
        => cookies.Delete(key);

    /// <inheritdoc />
    public void Delete(string key, CookieOptions options)
        => cookies.Delete(key, GetApplicationOptions(options));

    // The options with the page's base replaced by the application's.
    private CookieOptions GetApplicationOptions(CookieOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var standsAtPageBase = string.Equals(options.Path, pageBase.ToString(), StringComparison.Ordinal)
            || string.Equals(options.Path, pageBase.Value, StringComparison.Ordinal);

        return standsAtPageBase ? new CookieOptions(options) { Path = applicationBase.HasValue ? applicationBase.ToString() : "/" } : options;
    }
}
