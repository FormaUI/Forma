namespace Forma.Framework.Composer.Editing;

using Forma.Framework.Composer.Documents;

/// <summary>A state of the composer's history: the document, with the selection the change to it left and the one it began at.</summary>
/// <param name="Document">The document the state holds.</param>
/// <param name="Selection">The selection the change to the document left, where null records none.</param>
public sealed record ComposerHistoryState(ComposerDocument Document, ComposerSelection? Selection)
{
    /// <summary>The selection the state below held as the change to this state began, which an undo of this state puts back, where null records none.</summary>
    public ComposerSelection? PreviousSelection { get; init; }
}
