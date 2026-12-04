namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;

using Forma.Framework.Culture.Blazor.Server;
using Forma.Framework.Culture.Router;
using Forma.Framework.Culture.Router.AspNetCore;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>An application built as a host builds one, in English and Hebrew addresses, on a loopback port, which draws a status code's page and a failure's by re-executing the request.</summary>
internal sealed class CultureLinksHost(WebApplication application) : IAsyncDisposable
{
    /// <summary>The path whose request fails, which the exception handler draws the failure's page for.</summary>
    public const string FailingPath = "/fails";

    /// <summary>Starts the application.</summary>
    public static async Task<CultureLinksHost> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddRazorComponents();
        builder.Services.AddFormaCultureServerIntegration();
        builder.Services.AddFormaCultureRouting(new CultureRouterOptions
        {
            Prefix = CulturePrefix.ExceptDefault,
            DefaultCulture = "en",
            Routes =
            [
                new() { Token = "en", UICulture = new("en") },
                new() { Token = "he", UICulture = new("he") }
            ],
        });

        var application = builder.Build();
        application.UseFormaCultureRouting();
        application.UseExceptionHandler("/error");
        application.UseStatusCodePagesWithReExecute("/status/{0}");
        application.UseRouting();
        application.UseAntiforgery();
        application.MapGet(FailingPath, static () => Throw());
        application.MapRazorComponents<CultureLinksDocument>();
        await application.StartAsync().ConfigureAwait(false);

        return new CultureLinksHost(application);
    }

    /// <summary>Asks for <paramref name="address"/>, following no redirect.</summary>
    public async Task<HttpResponseMessage> GetAsync(string address)
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true };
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
