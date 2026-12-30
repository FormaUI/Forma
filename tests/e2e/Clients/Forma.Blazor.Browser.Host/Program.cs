using System.Globalization;

using Forma.Blazor;
using Forma.Blazor.Browser.Host;
using Forma.Blazor.Browser.Host.Client.Navigation;
using Forma.Blazor.Browser.Host.Components;
using Forma.Framework.Culture;
using Forma.Framework.Culture.Browser.Interop;
using Forma.Framework.Culture.Router;
using Forma.Framework.Culture.Router.AspNetCore;
using Forma.Framework.Localization.Runtime;

using Microsoft.AspNetCore.Components.Server.Circuits;

var builder = WebApplication.CreateBuilder(args);

// What Forma logs, the failures it absorbs at Debug among it, written a line apiece, which a check that fails tells from what the host
// wrote while it ran.
builder.Logging.AddSimpleConsole(console => console.SingleLine = true).AddFilter("Forma", LogLevel.Debug);

// Started from its build output, as a filtered browser run starts it, the host serves every library's static files from where
// the build left them, which the manifest beside it maps; a published host has no such manifest, and this does nothing there.
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddFormaLocalization();
builder.AddFormaServerIntegration(options =>
{
    options.CultureArrangement = HostModes.Arrangement;
    options.CultureSwitchPolicy = HostModes.UsesCultureCookie ? new CultureSwitchPolicy { Persistence = CultureSwitchPersistence.Cookie } : null;
});
if (HostModes.Arrangement is CultureArrangement.Independent)
{
    // The client's culture is its own, so the server hands it nothing.
    builder.Configuration.AddInMemoryCollection([new("Components:UseCultureFromServer", "false")]);
}

if (HostModes.UsesCultureAddresses)
{
    builder.Services.AddFormaCultureRouting(new CultureRouterOptions
    {
        Prefix = CulturePrefix.ExceptDefault,
        Switch = CultureSwitchMode.InPlace,
        SwitchTimeout = HostModes.SwitchTimeout,
        DefaultCulture = "en",
        Routes =
        [
            new() { Token = "en", UICulture = new("en") },
            new() { Token = "he", UICulture = new("he") },
        ],
        Pages = [new() { Name = "news", Paths = new Dictionary<string, string> { ["en"] = "culture/news", ["he"] = "culture/hadashot" } }],
    });
}

if (HostModes.UsesCultureAddresses)
{
    builder.Services.AddSingleton<ICultureDestinationResolver, LocalizedPages>();
}

builder.Services.AddSingleton<DelayedSwitches>();
builder.Services.AddScoped<CircuitConnection>();
builder.Services.AddScoped<CircuitHandler>(services => services.GetRequiredService<CircuitConnection>());
builder.Services.AddScoped<NavigationRecorder>();

var app = builder.Build();

if (HostModes.RequestCulture is { } requestCulture)
{
    CultureInfo.DefaultThreadCurrentCulture = requestCulture;
    CultureInfo.DefaultThreadCurrentUICulture = requestCulture;

    // Every request, the circuit's own connection among them, runs in the host's one culture.
    app.Use((context, next) =>
    {
        CultureInfo.CurrentCulture = requestCulture;
        CultureInfo.CurrentUICulture = requestCulture;

        return next(context);
    });
}

if (HostModes.UsesCultureAddresses)
{
    app.UseFormaCultureRouting();
}

if (HostModes.UsesCultureCookie)
{
    app.UseRequestLocalization(new RequestLocalizationOptions()
        .SetDefaultCulture("en-US")
        .AddSupportedCultures("en-US", "he")
        .AddSupportedUICultures("en-US", "he"));
}

// Routed once, after the culture segment is removed.
app.UseRouting();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapGet("/_check/ready", () => "ready");
app.MapGet("/_check/delayed", (string key, DelayedSwitches switches) => switches.Get(key).Count);
app.MapGet("/_check/delayed-failures", (string key, DelayedSwitches switches) => switches.Get(key).Failures);
app.MapPost("/_check/delayed/release", (string key, DelayedSwitches switches, CancellationToken cancellationToken) => switches.Get(key).ReleaseAsync(cancellationToken));
app.MapGet("/_check/delayed/disconnected", (string key, DelayedSwitches switches, CancellationToken cancellationToken) => switches.Get(key).WaitForDisconnectionAsync(cancellationToken));
app.MapGet("/_check/delayed/settled", (string key, int after, DelayedSwitches switches, CancellationToken cancellationToken) => switches.Get(key).WaitForSettledAsync(after, cancellationToken));
app.MapRazorComponents<App>()
    .AddFormaCultureAddresses()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Forma.Blazor.Browser.Host.Client.Components.InteractionPanel).Assembly);
app.Run();
