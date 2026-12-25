namespace Forma.Framework.Browser;

using Microsoft.AspNetCore.Components;

/// <summary>How a text field offers suggestions at the caret: the characters that open its list, the list its owner renders each answer in, and whether an acceptance commits at once.</summary>
public sealed record TextSuggestionOptions
{
    /// <summary>The characters that open the list.</summary>
    public IReadOnlyList<string> Triggers { get; init; } = [];

    /// <summary>The list, a manual popover that is or holds the listbox its owner renders the latest answer in.</summary>
    public required ElementReference List { get; init; }

    /// <summary>Whether an accepted suggestion is committed at once, the typing before it committed first, so each is an edit of its own.</summary>
    public bool CommitsAcceptance { get; init; }

    /// <inheritdoc />
    public bool Equals(TextSuggestionOptions? other)
        => other is not null && Triggers.SequenceEqual(other.Triggers, StringComparer.Ordinal) && List.Id == other.List.Id && CommitsAcceptance == other.CommitsAcceptance;

    /// <inheritdoc />
    public override int GetHashCode()
        => HashCode.Combine(Triggers.Count, List.Id, CommitsAcceptance);
}
