namespace Forma.Blazor.Composer.BUnit.Tests;

using System.Linq.Expressions;

using Forma.Blazor.Components.Composer;
using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;

using Microsoft.AspNetCore.Components.Rendering;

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

    /// <summary>A host that binds back a copy of each document the composer raises, its attachments in a list of its own.</summary>
    public sealed class CopyingHost : ComponentBase
    {
        [Parameter] public ComposerDocument Initial { get; set; } = default!;

        [Parameter] public IComposerHistory? History { get; set; }

        public ComposerDocument Document { get; private set; } = default!;

        protected override void OnInitialized()
            => Document = Initial;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Expression<Func<ComposerDocument>> valueExpression = () => Document;
            builder.OpenComponent<FormaComposer>(0);
            builder.AddComponentParameter(1, nameof(FormaComposer.Value), Document);
            builder.AddComponentParameter(2, nameof(FormaComposer.ValueChanged), EventCallback.Factory.Create<ComposerDocument>(this, document => Document = document with { Attachments = [.. document.Attachments] }));
            builder.AddComponentParameter(3, nameof(FormaComposer.ValueExpression), valueExpression);
            builder.AddComponentParameter(4, nameof(FormaComposer.History), History);
            builder.CloseComponent();
        }
    }
}
