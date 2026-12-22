namespace Forma.Blazor.Browser.Components.Checks;

using System.Globalization;

using Forma.Blazor.Browser.Components.Checks.Authorization;
using Forma.Blazor.Browser.Components.Checks.Services;
using Forma.Blazor.Browser.Components.Checks.Themes;
using Forma.Blazor.Components.Composer;
using Forma.Blazor.Components.DataView;
using Forma.Framework.Catalog.Queries;
using Forma.Framework.Emojis.Twemoji;
using Forma.Framework.Input;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Localization;
using Forma.Framework.Media;
using Forma.Framework.Resources;
using Forma.Framework.Share.Targets;
using Forma.Framework.Themes;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

/// <summary>Registers what the checked components need before Forma's own registration, alike in every runtime, so what it registers takes the place of Forma's defaults.</summary>
public static class CheckServices
{
    /// <summary>The routes the host declares for the whole page, and the key it binds to a frame's step to the left in place of the arrow.</summary>
    public static InputRouterOptions InputRouting { get; } = new()
    {
        Routes = [new InputRoute("check.host", new KeyBinding("F2"))],
        Bindings = new Dictionary<string, InputBindingOverride>
        {
            ["frame.move-left"] = new()
            {
                Add = [new KeyBinding("h")],
                Remove = [new KeyBinding("ArrowLeft")],
            },
        },
    };

    /// <summary>The check theme the theme checks draw pages and parts of pages in, beside Forma's two.</summary>
    public static ThemeDefinition CheckTheme { get; } = new("check", LocalizableText.For<ThemesCheck>("Check"), ColorSchemes.Light | ColorSchemes.Dark, "_content/Forma.Blazor.Browser.Components.Checks/check-theme.css");

    /// <summary>Registers the clock each user scope's components measure time on, which a check holds and advances, the type-ahead of the pause a page's address names, the data view, the composer with its default plugins, the emoji pack, the social networks a share menu offers, the check theme, the store uploads are written to, the catalog the composer's stored-files dialog browses, the providers resolving the checks' own documents and player, the handler of the host's own shortcuts, and the gated policy of the authorize route view's check with its statically rendered pages' gates and the count of its layout's instances.</summary>
    /// <param name="services">The collection to register into.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddCheckedComponents(this IServiceCollection services)
        => services
            .AddScoped<CheckClock>()
            .AddScoped<TimeProvider>(provider => provider.GetRequiredService<CheckClock>())
            .AddTransient(CreateTypeAhead)
            .AddFormaDataViewServices()
            .AddFormaComposer(composer => composer
                .AddRichTextEditor(editor => editor.TryAddDefaultFeatures())
                .TryAddDefaultPlugins())
            .AddFormaTwemojiPack()
            .AddFormaShareNetworks()
            .AddFormaThemes(themes => themes.Add(CheckTheme))
            .AddScoped<IFileStore, MemoryFileStore>()
            .AddScoped<ICatalogProvider, CheckCatalog>()
            .AddScoped<IResourceProvider, CheckResourceProvider>()
            .AddScoped<IPlayerProvider, CheckPlayerProvider>()
            .AddScoped<CheckInputActions>()
            .AddScoped<IInputActionHandler>(provider => provider.GetRequiredService<CheckInputActions>())
            .AddAuthorizationCore(options => options.AddPolicy(AuthorizationGate.Policy, policy => policy.AddRequirements(new GatedRequirement())))
            .AddScoped<AuthorizationGate>()
            .AddSingleton<AuthorizationGates>()
            .AddScoped<IAuthorizationHandler, GatedRequirementHandler>()
            .AddScoped<LayoutInstances>();

    // A type-ahead of the pause, in milliseconds, the page's address names in its type-ahead-pause query, as a check names one its keys
    // can't outlast, and of the default pause where it names none.
    private static TypeAhead CreateTypeAhead(IServiceProvider provider)
    {
        var query = new Uri(provider.GetRequiredService<NavigationManager>().Uri).Query.TrimStart('?').Split('&');
        var pause = query.Select(part => part.Split('=', 2)).FirstOrDefault(pair => pair is ["type-ahead-pause", _])?[1];

        return pause is null ? new TypeAhead() : new TypeAhead(TimeSpan.FromMilliseconds(double.Parse(pause, CultureInfo.InvariantCulture)));
    }
}
