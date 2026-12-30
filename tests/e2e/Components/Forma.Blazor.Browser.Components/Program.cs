using System.Globalization;

using Forma.Blazor;
using Forma.Blazor.Browser.Components;
using Forma.Blazor.Browser.Components.Checks;
using Forma.Blazor.Browser.Components.Checks.Authorization;
using Forma.Blazor.Browser.Components.Components;
using Forma.Framework.Localization.Runtime;
using Forma.Framework.Themes;
using Forma.Framework.Themes.Blazor.Server;

using Microsoft.AspNetCore.Localization;

// The checks read what the components render in en-US, its direction, its numbers and its strings, whatever culture the machine runs in;
// a circuit starts from the culture its thread runs in, and the page tells its WebAssembly runtime the same.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");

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
builder.Services.AddCheckedComponents();
builder.Services.AddFormaLocalization();
builder.AddFormaServerIntegration(options =>
{
    options.InputRouting = CheckServices.InputRouting;

    // A request whose address names a theme in its given-theme query is given that theme in its dark scheme, keeping nothing.
    options.GivenThemeChoice = context => context.Request.Query["given-theme"] is { Count: > 0 } given ? new ThemeChoice(given.ToString(), ColorSchemePreference.Dark) : null;
});

var app = builder.Build();

// Kept running by the check loop between its runs, the host stops itself once it has been idle for the time the loop names.
IdleStop.Use(app);

// Every check page is served under a strict Content Security Policy, so what Forma emits that it would block fails a check.
app.UseCheckContentSecurityPolicy();

// A statically rendered check renders, and binds what its form posts, in the culture its address names in its culture query, so a
// check can read a page in another culture, or in another direction, as the reconnect notice's does in Hebrew; every other request
// stays in en-US.
CultureInfo[] checkCultures = [CultureInfo.GetCultureInfo("en-US"), CultureInfo.GetCultureInfo("de-DE"), CultureInfo.GetCultureInfo("he")];
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new("en-US"),
    SupportedCultures = checkCultures,
    SupportedUICultures = checkCultures,
    RequestCultureProviders = [new QueryStringRequestCultureProvider()],
});
app.UseFormaThemes();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapFormaThemes();
app.MapGet("/_check/ready", () => "ready");

// Opens the gate a statically rendered page's policy waits on for the token its address names, which nothing on the page can open.
app.MapPost("/_check/authorization-gates/{token}", (string token, AuthorizationGates gates) =>
{
    gates.Open(token);

    return Results.NoContent();
});
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Routes).Assembly);
app.Run();
