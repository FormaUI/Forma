namespace Forma.Framework.Composer.Editing;

using Forma.Framework.Composer.Documents;

/// <summary>An undo and redo stack bounded to a number of recorded states and to the characters they hold together.</summary>
public sealed class ComposerHistory : IComposerHistory
{
    /// <summary>The characters the states of a history hold together by default, which keep its memory near 16 MiB.</summary>
    public const long DefaultMaxCharacters = 8 * 1024 * 1024;

    private readonly int _maxCapacity;
    private readonly long _maxCharacters;

    // The top of the undo stack is the state the document currently holds, so undoing needs a second entry beneath it.
    private readonly List<ComposerHistoryState> _undoStack = [];
    private readonly List<ComposerHistoryState> _redoStack = [];

    // The characters the states on both stacks hold.
    private long _characterCount;

    /// <summary>Creates a history retaining at most the given number of states, holding at most the given number of characters together.</summary>
    /// <param name="maxCapacity">The most states the history retains.</param>
    /// <param name="maxCharacters">The most characters the states hold together; the state the document holds stays, however long it is.</param>
    public ComposerHistory(int maxCapacity = 100, long maxCharacters = DefaultMaxCharacters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCharacters, 1);
        _maxCapacity = maxCapacity;
        _maxCharacters = maxCharacters;
    }

    /// <inheritdoc />
    public bool CanUndo
        => _undoStack.Count > 1;

    /// <inheritdoc />
    public bool CanRedo
        => _redoStack.Count > 0;

    /// <inheritdoc />
    public void Record(ComposerDocument document, ComposerSelection? selection = null)
        => Record(document, selection, previousSelection: null);

    /// <inheritdoc />
    /// <remarks>A record of a document equal by value to the top state's, in its format, its content and its attachments, replaces that state, keeping its previous selection where <paramref name="previousSelection"/> names none, so the state keeps the caret its change began at.</remarks>
    public void Record(ComposerDocument document, ComposerSelection? selection, ComposerSelection? previousSelection)
    {
        ArgumentNullException.ThrowIfNull(document);

        foreach (var (redone, _) in _redoStack)
        {
            _characterCount -= redone.Content.Length;
        }

        _redoStack.Clear();

        if (_undoStack.Count > 0 && ComposerDocumentComparer.Instance.Equals(_undoStack[^1].Document, document))
        {
            _undoStack[^1] = _undoStack[^1] with { Document = document, Selection = selection, PreviousSelection = previousSelection ?? _undoStack[^1].PreviousSelection };
            return;
        }

        _undoStack.Add(new ComposerHistoryState(document, selection) { PreviousSelection = previousSelection });
        _characterCount += document.Content.Length;

        // The oldest states go first, and the one the document holds stays.
        while (_undoStack.Count > 1 && (_undoStack.Count > _maxCapacity || _characterCount > _maxCharacters))
        {
            _characterCount -= _undoStack[0].Document.Content.Length;
            _undoStack.RemoveAt(0);
        }
    }

    /// <inheritdoc />
    public ComposerHistoryState? Undo()
    {
        if (!CanUndo)
        {
            return null;
        }

        var index = _undoStack.Count - 1;
        var undone = _undoStack[index];
        _redoStack.Add(undone);
        _undoStack.RemoveAt(index);

        // The state below is answered with the caret the undone change began at, and kept with its own for a redo back to it.
        return undone.PreviousSelection is { } previousSelection ? _undoStack[^1] with { Selection = previousSelection } : _undoStack[^1];
    }

    /// <inheritdoc />
    public ComposerHistoryState? Redo()
    {
        if (!CanRedo)
        {
            return null;
        }

        var index = _redoStack.Count - 1;
        var redoEntry = _redoStack[index];
        _redoStack.RemoveAt(index);
        _undoStack.Add(redoEntry);

        return redoEntry;
    }

    /// <inheritdoc />
    public void Clear()
    {
        _undoStack.Clear();
        _redoStack.Clear();
        _characterCount = 0;
    }
}
