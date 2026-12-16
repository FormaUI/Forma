namespace Forma.Examples.Maui;

using Forma.Blazor;
using Forma.Framework.Browser.Maui;
using Forma.Framework.Localization.Runtime;
#if ANDROID || WINDOWS
using Forma.Framework.Themes.Blazor.WebView.Maui;
#endif

/// <summary>Builds the application: one set of services every native window's web view resolves from, so every web view shares its culture.</summary>
public static class MauiProgram
{
    /// <summary>Creates the application.</summary>
    /// <returns>The application.</returns>
    public static MauiApp CreateMauiApp()
    {
        CultureSettings.Apply();

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();
        builder.Services.AddFormaWebViewIntegration();
        builder.Services.AddFormaBrowserMauiIntegration();
        builder.Services.AddFormaLocalization();
#if ANDROID || WINDOWS
        builder.Services.AddFormaThemeMauiIntegration();
#endif
        builder.Services.AddSingleton<NativeWindows>();
        var app = builder.Build();

        CultureSettings.SaveOnSwitch(app.Services);

        return app;
    }
}
