namespace Forma.Framework.Browser;

using Microsoft.AspNetCore.Components;

/// <summary>How a text field offers suggestions at the caret: the characters that open its list, and the list its owner renders each answer in.</summary>
public sealed record TextSuggestionOptions
{
    /// <summary>The characters that open the list.</summary>
    public IReadOnlyList<string> Triggers { get; init; } = [];

    /// <summary>The list, a manual popover that is or holds the listbox its owner renders the latest answer in.</summary>
    public required ElementReference List { get; init; }

    /// <inheritdoc />
    public bool Equals(TextSuggestionOptions? other)
        => other is not null && Triggers.SequenceEqual(other.Triggers, StringComparer.Ordinal) && List.Id == other.List.Id;

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Triggers.Count, List.Id);
}
