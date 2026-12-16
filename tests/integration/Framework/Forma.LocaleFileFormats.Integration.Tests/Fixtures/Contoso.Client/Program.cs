using Forma.Framework.Localization.Runtime;

using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.Services.AddFormaLocalization();

await builder.Build().RunAsync();
