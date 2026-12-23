namespace Forma.Framework.Suggestions;

/// <summary>What the reader typed after a trigger, which a provider finds suggestions for.</summary>
/// <param name="Trigger">The trigger that opened the list.</param>
/// <param name="Text">The search text, what the reader typed after the trigger up to the caret.</param>
public sealed record SuggestionSearch(string Trigger, string Text)
{
    /// <summary>The trigger that opened the list.</summary>
    public string Trigger { get; } = Trigger ?? throw new ArgumentNullException(nameof(Trigger));

    /// <summary>The search text, what the reader typed after the trigger up to the caret.</summary>
    public string Text { get; } = Text ?? throw new ArgumentNullException(nameof(Text));
}
