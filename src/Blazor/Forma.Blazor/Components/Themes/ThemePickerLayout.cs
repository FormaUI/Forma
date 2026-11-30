namespace Forma.Blazor.Components.Themes;

/// <summary>How a <see cref="FormaThemePicker"/> offers its choices.</summary>
public enum ThemePickerLayout
{
    /// <summary>A list of the themes and a list of the schemes side by side, applied by a button where the page is rendered statically.</summary>
    Lists,

    /// <summary>A button for each theme and each scheme in a column, each applying its choice as it's pressed, the choice in force pressed.</summary>
    Buttons,
}
