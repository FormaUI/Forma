namespace Forma.Framework.Browser;

/// <summary>A change a text field's edits made to the text .NET holds: the text as it now stands, whether the field committed it, and the selection the field held after it.</summary>
public sealed record TextChange
{
    /// <summary>The text as it now stands.</summary>
    public required string Text { get; init; }

    /// <summary>Whether the field committed its text with the change, as it does losing the focus.</summary>
    public bool IsCommit { get; init; }

    /// <summary>The selection the field held after the edit that made the change, in the offsets of the text the field counts: a field's in its value, an editor's in the text it shows. It is null where the field held none, where the selection it sent falls outside the text, and for a change no edit of the field's made, as its whole text sent in place of its edits.</summary>
    public TextRange? Selection { get; init; }

    /// <summary>Whether the text can't follow the field's edits, an edit having been lost on its way or refused with the field's whole text, the text being the last it held.</summary>
    public bool IsFaulted { get; init; }

    /// <summary>Whether the text can't follow the field's edits because the field's whole text was refused, for its length or because it can't be read, rather than lost on its way.</summary>
    public bool IsRefused { get; init; }
}
