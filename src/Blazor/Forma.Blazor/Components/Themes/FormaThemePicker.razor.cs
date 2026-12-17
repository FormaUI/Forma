namespace Forma.Blazor.Components.Themes;

using Forma.Blazor.Components.Buttons;
using Forma.Blazor.Components.Inputs;
using Forma.Framework.Css;
using Forma.Framework.Culture.Browser.Interop;
using Forma.Framework.Localization;
using Forma.Framework.Themes;
using Forma.Framework.Themes.Browser.Interop;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

/// <summary>The reader's choice of theme and color scheme: the registered themes the page can draw, and the System, Light and Dark preferences.</summary>
/// <remarks>
/// Interactive, it switches the page through the theme system's switch at each change, in place. Statically rendered, it posts the
/// choice to the endpoint <c>MapFormaThemes()</c> maps: its lists from a form with an Apply button, and each of its buttons from its
/// group's form, which carries the other choice in force. It leaves the themes out where the host registered one theme, and,
/// interactive, leaves out a theme whose stylesheet didn't load on the page.
/// </remarks>
public sealed partial class FormaThemePicker : FormaElementBase
{
    // The address the theme system's endpoint takes a switch at, relative to the document's base.
    private const string SwitchAddress = "_forma/themes";

    /// <summary>How the picker offers its choices.</summary>
    [Parameter] public ThemePickerLayout Layout { get; set; } = ThemePickerLayout.Lists;

    [Inject] private ThemeRegistry Registry { get; set; } = default!;

    [Inject] private IThemeState ThemeState { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private IReadOnlyList<string>? _selectableThemes;

    private ThemeChoice Choice
        => ThemeState.Choice;

    private string SchemeValue
        => ThemeAttributes.GetSchemeValue(Choice.Scheme);

    private string ThemeLabelId
        => $"{ElementId}-theme-label";

    private string SchemeLabelId
        => $"{ElementId}-scheme-label";

    // A choice's button submits its group's form where the page is rendered statically.
    private ButtonType ChoiceButtonType
        => RendererInfo.IsInteractive ? ButtonType.Button : ButtonType.Submit;

    // The page's own address in the reader's culture, which the endpoint sends the reader back to: the address the browser shows,
    // the one the reader asked for where the server renders the page for it at another, as a status page a request re-executed.
    private string ReturnAddress
    {
        get
        {
            var addressing = Services.GetService<ICultureAddressing>();
            var baseAddress = new Uri(Navigation.BaseUri).AbsolutePath;
            var root = addressing?.GetRoot(baseAddress) ?? baseAddress;
            var relativeAddress = Services.GetService<IRequestedAddressSource>()?.GetRequestedUri()?.PathAndQuery is { } requestedAddress && requestedAddress.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                ? requestedAddress[root.Length..]
                : baseAddress[root.Length..] + Navigation.ToBaseRelativePath(Navigation.Uri);

            return addressing?.GetAddress(root, relativeAddress, Context.CultureState.Culture, Context.CultureState.UICulture) ?? root + relativeAddress;
        }
    }

    private IReadOnlyList<SelectOption<string>> ThemeOptions
        => [.. Registry.Themes
            .Where(theme => _selectableThemes is null || _selectableThemes.Contains(theme.Name, StringComparer.Ordinal) || theme.Name == Choice.Theme)
            .Select(theme => new SelectOption<string>(theme.Name, Localize(theme.DisplayName)))];

    private IReadOnlyList<SelectOption<string>> SchemeOptions
        =>
        [
            new(ThemeAttributes.GetSchemeValue(ColorSchemePreference.System), L["System"]),
            new(ThemeAttributes.GetSchemeValue(ColorSchemePreference.Light), L["Light"]),
            new(ThemeAttributes.GetSchemeValue(ColorSchemePreference.Dark), L["Dark"]),
        ];

    /// <inheritdoc />
    protected override void OnInitialized()
        => ThemeState.Subscribe(RenderAgainAsync);

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && Services.GetService<ThemeCoordinatorRegistration>() is { } registration)
        {
            _selectableThemes = await registration.GetSelectableThemesAsync();

            if (_selectableThemes is not null)
            {
                StateHasChanged();
            }
        }
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder
            .Add("forma-theme-picker")
            .Add("forma-theme-picker-buttons", Layout == ThemePickerLayout.Buttons);

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        ThemeState.Unsubscribe(RenderAgainAsync);

        return base.DisposeAsyncCore();
    }

    // A press switches the page where it's interactive, and submits the button's form where it's rendered statically.
    private EventCallback<MouseEventArgs> CreateSwitchCallback(Func<Task> switching)
        => RendererInfo.IsInteractive ? EventCallback.Factory.Create<MouseEventArgs>(this, switching) : default;

    private Task ChangeThemeAsync(string theme)
        => SwitchAsync(new ThemeChoice(theme, Choice.Scheme));

    private Task ChangeSchemeAsync(string scheme)
        => ThemeAttributes.TryParseScheme(scheme, out var preference) ? SwitchAsync(new ThemeChoice(Choice.Theme, preference)) : Task.CompletedTask;

    // A switch the page refuses leaves the choice in force, and one its store fails leaves the page's, which the picker shows again.
    private async Task SwitchAsync(ThemeChoice choice)
    {
        if (Services.GetService<IThemeSwitch>() is not { } themeSwitch)
        {
            return;
        }

        try
        {
            await themeSwitch.SwitchAsync(choice);
        }
        catch (Exception exception) when (exception is InvalidOperationException or TaskCanceledException)
        {
            ThemesLog.SwitchRefused(Context.Logger, choice.Theme, exception);
            StateHasChanged();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            ThemesLog.SwitchFailed(Context.Logger, choice.Theme, exception);
            StateHasChanged();
        }
    }

    private string Localize(LocalizableText text)
        => Services.GetService<IStringLocaleFactory>() is { } factory ? factory.Localize(text, Context.CultureState) : text.Key;

    private Task RenderAgainAsync()
        => InvokeAsync(StateHasChanged);
}
