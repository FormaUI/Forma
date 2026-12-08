namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;

using Forma.Framework.Culture.Blazor.Server;
using Forma.Framework.Culture.Router;
using Forma.Framework.Culture.Router.AspNetCore;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>An application built as a host builds one, in English and Hebrew addresses, on a loopback port, which renders its pages at their culture addresses, signs a reader in with a cookie, and draws a status code's page and a failure's by re-executing the request.</summary>
internal sealed class CultureLinksHost(WebApplication application) : IAsyncDisposable
{
    /// <summary>The path whose request fails, which the exception handler draws the failure's page for.</summary>
    public const string FailingPath = "/fails";

    /// <summary>Starts the application.</summary>
    /// <param name="prefix">Which routes carry their token in the address.</param>
    /// <param name="switchMode">How a switch of culture navigates.</param>
    /// <param name="pathBase">The path base the application is served under, empty at the host's root.</param>
    /// <param name="usesCultureRouting">Whether the pipeline runs culture routing's middleware.</param>
    /// <param name="cultureAddressCalls">How many times the pages are given their culture addresses.</param>
    /// <param name="routing">Where the application routes, relative to culture routing.</param>
    public static async Task<CultureLinksHost> StartAsync(CulturePrefix prefix = CulturePrefix.ExceptDefault, CultureSwitchMode switchMode = CultureSwitchMode.FullLoad, string pathBase = "", bool usesCultureRouting = true, int cultureAddressCalls = 1, RoutingPlacement routing = RoutingPlacement.After)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddRazorComponents();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        builder.Services.AddAuthorization();
        builder.Services.AddFormaCultureServerIntegration();
        builder.Services.AddFormaCultureRouting(new CultureRouterOptions
        {
            Prefix = prefix,
            Switch = switchMode,
            DefaultCulture = "en",
            Routes =
            [
                new() { Token = "en", UICulture = new("en") },
                new() { Token = "he", UICulture = new("he") }
            ],
        });

        var application = builder.Build();

        if (pathBase.Length > 0)
        {
            application.UsePathBase(pathBase);
        }

        if (routing == RoutingPlacement.Before)
        {
            application.UseRouting();
        }

        if (usesCultureRouting)
        {
            application.UseFormaCultureRouting();
        }

        application.UseExceptionHandler("/error");
        application.UseStatusCodePagesWithReExecute("/status/{0}");

        if (routing == RoutingPlacement.After)
        {
            application.UseRouting();
        }

        application.UseAuthentication();
        application.UseAuthorization();
        application.UseAntiforgery();
        application.MapGet(FailingPath, static () => Throw());
        var components = application.MapRazorComponents<CultureLinksDocument>();

        for (var call = 0; call < cultureAddressCalls; call++)
        {
            components.AddFormaCultureAddresses();
        }

        await application.StartAsync().ConfigureAwait(false);

        return new CultureLinksHost(application);
    }

    /// <summary>Asks for <paramref name="address"/>, following no redirect and sending no cookie.</summary>
    public async Task<HttpResponseMessage> GetAsync(string address)
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, CheckCertificateRevocationList = true };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(application.Urls.Single()) };

        return await client.GetAsync(new Uri(address, UriKind.Relative)).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await application.StopAsync().ConfigureAwait(false);
        await application.DisposeAsync().ConfigureAwait(false);
    }

    private static string Throw()
        => throw new InvalidOperationException("The request fails.");
}
