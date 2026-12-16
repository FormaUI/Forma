using Forma.Blazor;
using Forma.Framework.Localization.Runtime;

using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddFormaLocalization();
builder.Services.AddFormaWebAssemblyIntegration();

await builder.Build().RunAsync();
