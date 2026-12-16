namespace Contoso.Hybrid;

using System.Windows;

using Forma.Framework.Localization.Runtime;

using Microsoft.AspNetCore.Components.WebView.Wpf;
using Microsoft.Extensions.DependencyInjection;

/// <summary>Opens a window whose web view's components read their strings through Forma's localization.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var services = new ServiceCollection();
        services.AddWpfBlazorWebView();
        services.AddFormaLocalization();

        var webView = new BlazorWebView { HostPage = "wwwroot/index.html", Services = services.BuildServiceProvider() };
        new Application().Run(new Window { Content = webView });
    }
}
