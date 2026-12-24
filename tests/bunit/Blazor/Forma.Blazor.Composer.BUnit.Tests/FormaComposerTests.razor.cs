namespace Forma.Blazor.Composer.BUnit.Tests;

using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;

public sealed partial class FormaComposerTests
{
    public FormaComposerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Router = JSInterop.SetupModule("./_content/forma/input/scripts/InputRouter.js");
    }

    /// <summary>The input router module that records the composer's registrations.</summary>
    internal BunitJSModuleInterop Router { get; }

    /// <summary>A history of a host's own, written before a record carried the selection its change began at, which records a selection alone.</summary>
    internal sealed class SelectionOnlyHistory : IComposerHistory
    {
        private readonly ComposerHistory _history = new();

        public bool CanUndo
            => _history.CanUndo;

        public bool CanRedo
            => _history.CanRedo;

        public void Record(ComposerDocument document, ComposerSelection? selection = null)
            => _history.Record(document, selection);

        public ComposerHistoryState? Undo()
            => _history.Undo();

        public ComposerHistoryState? Redo()
            => _history.Redo();

        public void Clear()
            => _history.Clear();
    }
}
