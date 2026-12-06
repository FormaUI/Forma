namespace Forma.Framework.Culture.Router.AspNetCore;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

/// <summary>Adds culture routing to the request pipeline, and culture addresses to the pages of a component application.</summary>
public static class CultureRoutingExtensions
{
    /// <summary>Adds the culture routing middleware to the request pipeline, over the router <c>AddFormaCultureRouting</c> registered.</summary>
    public static IApplicationBuilder UseFormaCultureRouting(this IApplicationBuilder app)
        => app.UseMiddleware<CultureRoutingMiddleware>();

    /// <summary>Renders each page of <paramref name="builder"/> at its culture address, the address the reader asked for, its culture segment included.</summary>
    /// <remarks>
    /// <para>
    /// The culture routing middleware removes the culture segment before routing and leaves the path base the application's, so
    /// authentication, antiforgery and the rest of the pipeline see the application's root. While a page renders, the segment
    /// joins the path base, as <c>UsePathBase</c> moves a base, so the page's navigation manager, the address its forms post to
    /// and its links stand at the address the browser shows. A cookie the page writes at the base it renders under, as
    /// antiforgery writes its own, is written at the application's base.
    /// </para>
    /// <para>A page whose address names no culture, a repeated call and an application without culture routing render as they would without it.</para>
    /// </remarks>
    public static RazorComponentsEndpointConventionBuilder AddFormaCultureAddresses(this RazorComponentsEndpointConventionBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(static endpoint =>
        {
            if (endpoint.RequestDelegate is not { } render
                || !endpoint.Metadata.OfType<ComponentTypeMetadata>().Any()
                || endpoint.Metadata.OfType<CultureAddressMetadata>().Any())
            {
                return;
            }

            endpoint.Metadata.Add(new CultureAddressMetadata());
            endpoint.RequestDelegate = context => RenderAtCultureAddressAsync(context, render);
        });

        return builder;
    }

    private static async Task RenderAtCultureAddressAsync(HttpContext context, RequestDelegate render)
    {
        if (context.Features.Get<CultureSegmentFeature>() is not { } feature)
        {
            await render(context).ConfigureAwait(false);

            return;
        }

        var request = context.Request;
        var pathBase = request.PathBase;
        var pageBase = pathBase.Add(feature.Segment);
        var cookies = context.Response.Cookies;
        var cookiesFeature = context.Features.Get<IResponseCookiesFeature>();

        request.PathBase = pageBase;
        context.Features.Set<IResponseCookiesFeature>(new CultureAddressCookies(cookies, pageBase, pathBase));

        try
        {
            await render(context).ConfigureAwait(false);
        }
        finally
        {
            request.PathBase = pathBase;
            context.Features.Set(cookiesFeature);
        }
    }

    // Marks a page that renders at its culture address, so a second call leaves it as it is.
    private sealed class CultureAddressMetadata;
}
