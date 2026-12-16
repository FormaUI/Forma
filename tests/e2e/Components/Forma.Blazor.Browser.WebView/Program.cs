namespace Forma.Blazor.Browser.WebView;

using System.Globalization;
using System.Windows;

using Forma.Blazor.Browser.Components.Checks;
using Forma.Framework.Culture;
using Forma.Framework.Culture.Router;
using Forma.Framework.Localization.Runtime;
using Forma.Framework.Themes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Web.WebView2.Core;

/// <summary>Starts the WebView check host: its services, shared by every web view, and its first web view.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // What the browser check reports where a web view never comes up: the WebView2 runtime the host found, or none.
        try
        {
            Console.WriteLine($"WebView2 runtime {CoreWebView2Environment.GetAvailableBrowserVersionString()}");
        }
        catch (WebView2RuntimeNotFoundException exception)
        {
            Console.Error.WriteLine($"No WebView2 runtime is installed: {exception.Message}");
            Environment.Exit(2);
        }

        // A culture assigned to the UI thread, as MAUI assigns the device's, which a switch has to reach past.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        var shell = new ProbeShell();
        var services = new ServiceCollection();

        // Forma's registrations resolve the same before the platform's as after them, culture routing's among them; what the checked
        // components need goes ahead of Forma's, so it takes the place of Forma's defaults.
        services.AddCheckedComponents();

        if (Environment.GetEnvironmentVariable("FORMA_WEBVIEW_ORDER") == "forma-first")
        {
            AddRouting(services);
            services.AddFormaLocalization();
            services.AddFormaWebViewIntegration(ConfigureForma);
            services.AddWpfBlazorWebView();
        }
        else
        {
            services.AddWpfBlazorWebView();
            services.AddFormaWebViewIntegration(ConfigureForma);
            AddRouting(services);
            services.AddFormaLocalization();
        }

        // What Forma and the web view log, written for the browser check to report where a web view never opens or never closes; the
        // renderer's own debug lines, one for each component it renders and each event it dispatches, are left out.
        services.AddLogging(logging => logging
            .AddSimpleConsole(console => console.SingleLine = true)
            .SetMinimumLevel(LogLevel.Debug)
            .AddFilter("Microsoft.AspNetCore.Components.RenderTree", LogLevel.Information));
        services.AddSingleton(shell);

        if (Environment.GetEnvironmentVariable("FORMA_WEBVIEW_THEME_STORE") is { Length: > 0 } stored)
        {
            services.AddSingleton<IThemePreferenceStore>(new ProbeThemeStore(stored));
        }
        services.AddScoped(provider => new ProbeScope(provider.GetRequiredService<ProbeShell>()));
        shell.Services = services.BuildServiceProvider();

        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.DispatcherUnhandledException += (_, args) => Console.Error.WriteLine(args.Exception);
        application.Startup += (_, _) => shell.Open("/en/probe");
        application.Run();
    }

    // The checks' input policy, and a culture for each web view where the check asks for one.
    private static void ConfigureForma(WebViewIntegrationOptions options)
    {
        options.InputRouting = CheckServices.InputRouting;

        if (Environment.GetEnvironmentVariable("FORMA_WEBVIEW_CULTURE") == "per-web-view")
        {
            options.CultureArrangement = CultureArrangement.Independent;
        }
    }

    // The probe's address of its own in Spanish, which the host's resolver names, or which the host declares beside the routes
    // where the check asks for that.
    private static void AddRouting(IServiceCollection services)
    {
        var declaresPages = Environment.GetEnvironmentVariable("FORMA_WEBVIEW_DESTINATIONS") == "declared";

        if (!declaresPages)
        {
            services.AddSingleton<ICultureDestinationResolver, LocalizedProbe>();
        }

        services.AddFormaCultureRouting(new CultureRouterOptions
        {
            DefaultCulture = "en",
            Switch = CultureSwitchMode.InPlace,
            Routes =
            [
                new() { Token = "en", UICulture = CultureInfo.GetCultureInfo("en-US") },
                new() { Token = "es", UICulture = CultureInfo.GetCultureInfo("es-ES") },
                new() { Token = "he", UICulture = CultureInfo.GetCultureInfo("he") },
            ],
            Pages = declaresPages
                ? [new() { Name = "localized-probe", Paths = new Dictionary<string, string> { ["en"] = "localized-probe", ["es"] = "sonda-traducida", ["he"] = "localized-probe" } }]
                : [],
        });
    }
}
