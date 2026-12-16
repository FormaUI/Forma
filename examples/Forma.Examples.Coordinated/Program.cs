using Forma.Blazor;
using Forma.Examples.Coordinated.Components;
using Forma.Framework.Localization.Runtime;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();
builder.Services.AddFormaLocalization();
builder.AddFormaServerIntegration();

var app = builder.Build();

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Forma.Examples.Coordinated.Client._Imports).Assembly);

app.Run();
