using Forma.Blazor;
using Forma.Blazor.Browser.Host.Client.Navigation;
using Forma.Framework.Culture;

using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// What Forma logs, the failures it absorbs at Debug among it, which a check that fails tells from what its page's console logged.
builder.Logging.AddFilter("Forma", LogLevel.Debug);

// The host hands the runtime its arrangement's variable, which the client declares as the server does.
builder.Services.AddFormaWebAssemblyIntegration(options => options.CultureArrangement = Environment.GetEnvironmentVariable("FORMA_BROWSER_ARRANGEMENT") == "independent"
    ? CultureArrangement.Independent
    : CultureArrangement.Coordinated);
builder.Services.AddScoped<NavigationRecorder>();
await builder.Build().RunAsync().ConfigureAwait(false);
