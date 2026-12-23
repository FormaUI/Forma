namespace Forma.Framework.Suggestions;

using Forma.Framework.Icons;

/// <summary>A choice a field offers to write at the caret in place of the trigger and the search text.</summary>
/// <param name="Text">The text an accepted suggestion writes, exactly as given.</param>
/// <param name="Label">What the list shows for the suggestion.</param>
public sealed record Suggestion(string Text, string Label)
{
    /// <summary>The text an accepted suggestion writes, exactly as given.</summary>
    public string Text { get; } = ThrowIfNullOrEmpty(Text, nameof(Text));

    /// <summary>What the list shows for the suggestion.</summary>
    public string Label { get; } = ThrowIfNullOrEmpty(Label, nameof(Label));

    /// <summary>A second line the list shows beneath the label.</summary>
    public string? Description { get; init; }

    /// <summary>The glyph the list shows beside the label.</summary>
    public Icon? Icon { get; init; }

    /// <summary>The accessible name of the icon.</summary>
    public string? IconLabel { get; init; }

    private static string ThrowIfNullOrEmpty(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrEmpty(value, parameterName);

        return value;
    }
}
