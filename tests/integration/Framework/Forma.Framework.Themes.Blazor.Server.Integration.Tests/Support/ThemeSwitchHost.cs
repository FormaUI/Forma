namespace Forma.Framework.Themes.Blazor.Server.Integration.Tests.Support;

using Forma.Framework.Localization;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>An application built as a host builds one, taking theme switches on a loopback port, which validates antiforgery tokens where it is set to.</summary>
internal sealed class ThemeSwitchHost(WebApplication application) : IAsyncDisposable
{
    /// <summary>Starts an application registering Forma's theme and Harbor, which calls <c>UseAntiforgery()</c> where <paramref name="validatesTokens"/>.</summary>
    public static async Task<ThemeSwitchHost> StartAsync(bool validatesTokens)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddFormaThemeServerIntegration();
        builder.Services.AddFormaThemes(themes =>
        {
            themes.Add(Define("forma"));
            themes.Add(Define("harbor"));
        });

        if (validatesTokens)
        {
            builder.Services.AddAntiforgery();
        }

        var application = builder.Build();
        application.UseFormaThemes();

        if (validatesTokens)
        {
            application.UseAntiforgery();
        }

        application.MapFormaThemes();
        await application.StartAsync().ConfigureAwait(false);

        return new ThemeSwitchHost(application);
    }

    /// <summary>Posts a switch to Harbor in its dark scheme, carrying no antiforgery token, from where <paramref name="site"/> says a browser sent it.</summary>
    public async Task<HttpResponseMessage> PostSwitchAsync(string site)
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, CheckCertificateRevocationList = true };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(application.Urls.Single()) };
        using var request = new HttpRequestMessage(HttpMethod.Post, ThemeApplicationBuilderExtensions.SwitchPath)
        {
            Content = new FormUrlEncodedContent([new("theme", "harbor"), new("scheme", "dark"), new("returnUrl", "/settings")]),
        };
        request.Headers.Add("Sec-Fetch-Site", site);

        return await client.SendAsync(request).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await application.StopAsync().ConfigureAwait(false);
        await application.DisposeAsync().ConfigureAwait(false);
    }

    private static ThemeDefinition Define(string name)
        => new(name, LocalizableText.For<ThemeSwitchHost>(name), ColorSchemes.Light | ColorSchemes.Dark, $"css/{name}.css");
}
