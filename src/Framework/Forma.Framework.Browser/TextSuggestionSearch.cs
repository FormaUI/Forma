namespace Forma.Framework.Browser;

/// <summary>A search a text field's suggestions sent: the session and the revision it belongs to, the trigger, the search text, and the length of the field's text it was sent at.</summary>
public sealed record TextSuggestionSearch
{
    /// <summary>The number the browser minted for the stretch the search belongs to.</summary>
    public required int Session { get; init; }

    /// <summary>The search's revision, which the browser advances with each search it sends, and which the listbox names the answer it renders by.</summary>
    public required int Revision { get; init; }

    /// <summary>The trigger the stretch starts with.</summary>
    public required string Trigger { get; init; }

    /// <summary>What the reader typed after the trigger, up to the caret.</summary>
    public required string Text { get; init; }

    /// <summary>The length of the field's text as the search was sent, in UTF-16 code units.</summary>
    public required int FieldLength { get; init; }
}
