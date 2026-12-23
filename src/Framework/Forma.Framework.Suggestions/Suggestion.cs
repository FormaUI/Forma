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

    /// <summary>What the list shows beside the label, in a column aligned across the list.</summary>
    public string? Description { get; init; }

    /// <summary>The heading the list shows over the suggestion, which it shares with the suggestions listed under it.</summary>
    public string? Group { get; init; }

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
