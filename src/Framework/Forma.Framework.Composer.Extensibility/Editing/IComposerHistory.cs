namespace Forma.Framework.Composer.Editing;

using Forma.Framework.Composer.Documents;

/// <summary>The undo and redo stack shared by every editor in one composer.</summary>
public interface IComposerHistory
{
    /// <summary>Whether a state is available to undo to.</summary>
    bool CanUndo { get; }

    /// <summary>Whether a state is available to redo to.</summary>
    bool CanRedo { get; }

    /// <summary>Records a document state on the undo stack, discarding the states left to redo.</summary>
    void Record(ComposerDocument document, ComposerSelection? selection = null);

    /// <summary>Records a document state on the undo stack, discarding the states left to redo, with <paramref name="previousSelection"/>, the selection the state below held as the change to <paramref name="document"/> began, which an undo of the state puts back.</summary>
    /// <remarks>A history that keeps no previous selection records the state with <paramref name="selection"/> alone, so its undo answers the state below with the selection that state recorded.</remarks>
    void Record(ComposerDocument document, ComposerSelection? selection, ComposerSelection? previousSelection)
        => Record(document, selection);

    /// <summary>Steps back to the state preceding the current one, answering it, where null means there is none; a history that keeps previous selections answers it with the undone state's previous selection as its selection, where the undone state has one.</summary>
    ComposerHistoryState? Undo();

    /// <summary>Steps forward to the state following the current one, answering it, where null means there is none.</summary>
    ComposerHistoryState? Redo();

    /// <summary>Discards every recorded state.</summary>
    void Clear();
}
