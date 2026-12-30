namespace Forma.Blazor.Components.Menus;

using Forma.Blazor.Components.Buttons;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>A drop-down menu choosing the one language an editor shows, each language marked by how much of the editor's text is written in it.</summary>
/// <typeparam name="TValue">The host's value for a language.</typeparam>
public sealed partial class FormaLanguagePicker<TValue> : FormaElementBase, IDisableable
{
    // The trigger drawn light, so the mark it carries reads on the surface beneath it.
    private static readonly ButtonOptions DefaultTriggerOptions = new() { Variant = ButtonVariant.Tertiary };

    /// <summary>The languages the picker offers.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<LanguageOption<TValue>> Languages { get; set; } = [];

    /// <summary>The language the editor shows.</summary>
    [Parameter, EditorRequired] public TValue Value { get; set; } = default!;

    /// <summary>Raised with the language chosen.</summary>
    [Parameter] public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>The appearance of the trigger button.</summary>
    [Parameter] public ButtonOptions TriggerOptions { get; set; } = DefaultTriggerOptions;

    /// <summary>How wide the picker's trigger stands, where null fits its choice.</summary>
    [Parameter] public CssLength? Width { get; set; }

    /// <summary>Whether the picker's trigger is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the picker's trigger is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    private LanguageOption<TValue> _chosen = default!;

    private FormaDropDownMenu Menu { get; set; } = default!;

    /// <inheritdoc />
    public override ElementReference RootElement
        => Menu is null ? default : Menu.RootElement;

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Languages);

        var cultureNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var language in Languages)
        {
            ArgumentNullException.ThrowIfNull(language, nameof(Languages));
            ArgumentNullException.ThrowIfNull(language.Culture, nameof(Languages));
            ArgumentException.ThrowIfNullOrWhiteSpace(language.Name, nameof(Languages));

            if (!Enum.IsDefined(language.Fill))
            {
                throw new ArgumentOutOfRangeException(nameof(Languages), language.Fill, $"The fill of '{language.Name}' isn't a {nameof(LanguageFill)}.");
            }

            if (!cultureNames.Add(language.Culture.Name))
            {
                throw new ArgumentException($"{nameof(Languages)} offers the culture '{language.Culture.Name}' more than once.", nameof(Languages));
            }
        }

        _chosen = Languages.FirstOrDefault(IsChosen)
            ?? throw new ArgumentException($"{nameof(Value)} ({Value}) isn't the value of any of the {nameof(Languages)}.", nameof(Value));

        ArgumentNullException.ThrowIfNull(TriggerOptions);
    }

    private bool IsChosen(LanguageOption<TValue> language)
        => EqualityComparer<TValue>.Default.Equals(language.Value, Value);

    // The picker is controlled: the host applies the language chosen through Value.
    private async Task ChooseAsync(LanguageOption<TValue> language)
    {
        if (!IsChosen(language))
        {
            await ValueChanged.InvokeAsync(language.Value);
        }
    }

    private string Describe(LanguageOption<TValue> language)
    {
        string fill = language.Fill switch
        {
            LanguageFill.Full => L["Complete"],
            LanguageFill.Partial => L["Partly Written"],
            _ => L["Empty"],
        };

        return language.IsReadOnly ? L["{State}, Read Only", fill] : fill;
    }

    private static string GetFillClass(LanguageFill fill)
        => fill switch
        {
            LanguageFill.Full => "forma-language-picker-fill forma-language-picker-fill-full",
            LanguageFill.Partial => "forma-language-picker-fill forma-language-picker-fill-partial",
            _ => "forma-language-picker-fill forma-language-picker-fill-empty",
        };

    private static string GetDirection(LanguageOption<TValue> language)
        => language.Culture.TextInfo.IsRightToLeft ? "rtl" : "ltr";

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-language-picker");
}
