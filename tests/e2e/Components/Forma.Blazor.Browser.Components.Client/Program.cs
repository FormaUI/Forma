using Forma.Blazor;
using Forma.Blazor.Browser.Components.Checks;

using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// What Forma logs, the failures it absorbs at Debug among it, which a check that fails tells from what its page's console logged.
builder.Logging.AddFilter("Forma", LogLevel.Debug);
builder.Services.AddCheckedComponents();
builder.Services.AddFormaWebAssemblyIntegration(options => options.InputRouting = CheckServices.InputRouting);
await builder.Build().RunAsync().ConfigureAwait(false);
