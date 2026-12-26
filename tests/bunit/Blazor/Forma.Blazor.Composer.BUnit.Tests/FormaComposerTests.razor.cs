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

    /// <summary>A host that binds back what its normalization makes of each document the composer raises.</summary>
    public sealed class NormalizingHost : ComponentBase
    {
        /// <summary>The component the host binds, the composer or a preset rendering one.</summary>
        [Parameter] public Type Editor { get; set; } = typeof(FormaComposer);

        [Parameter] public ComposerDocument Initial { get; set; } = default!;

        [Parameter] public Func<ComposerDocument, ComposerDocument> Normalize { get; set; } = default!;

        [Parameter] public ComposerOptions Options { get; set; } = ComposerOptions.Default;

        [Parameter] public IComposerHistory? History { get; set; }

        /// <summary>The gate the host's handler waits on before it binds back its answer, where null binds it back at once. The host's
        /// Release button lets it go within the button's click, where the handler resumes.</summary>
        [Parameter] public TaskCompletionSource? Gate { get; set; }

        public ComposerDocument Document { get; private set; } = default!;

        /// <summary>A copy of a document, its attachments in a list of its own.</summary>
        public static ComposerDocument Copy(ComposerDocument document)
            => document with { Attachments = [.. document.Attachments] };

        /// <summary>A document with the white space its content ends in trimmed.</summary>
        public static ComposerDocument TrimEnd(ComposerDocument document)
            => document with { Content = document.Content.TrimEnd() };

        /// <summary>The document the host binds unchanged, as a host taking what it's given does.</summary>
        public static ComposerDocument Keep(ComposerDocument document)
            => document;

        /// <summary>Binds a document of the host's own, as a host loading its next record does.</summary>
        public void Load(ComposerDocument document)
        {
            Document = document;
            StateHasChanged();
        }

        protected override void OnInitialized()
            => Document = Initial;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Expression<Func<ComposerDocument>> valueExpression = () => Document;
            builder.OpenComponent(0, Editor);
            builder.AddComponentParameter(1, nameof(FormaComposer.Value), Document);
            builder.AddComponentParameter(2, nameof(FormaComposer.ValueChanged), EventCallback.Factory.Create<ComposerDocument>(this, AnswerAsync));
            builder.AddComponentParameter(3, nameof(FormaComposer.ValueExpression), valueExpression);
            builder.AddComponentParameter(4, nameof(FormaComposer.Options), Options);

            if (History is not null)
            {
                builder.AddComponentParameter(5, nameof(FormaComposer.History), History);
            }

            builder.CloseComponent();

            if (Gate is { } gate)
            {
                builder.OpenElement(6, "button");
                builder.AddAttribute(7, "type", "button");
                builder.AddAttribute(8, "class", "release");
                builder.AddAttribute(9, "onclick", EventCallback.Factory.Create(this, () => gate.TrySetResult()));
                builder.AddContent(10, "Release");
                builder.CloseElement();
            }
        }

        // The host takes what it makes of the document once its gate, where it has one, is let go, and renders before then too.
        private async Task AnswerAsync(ComposerDocument document)
        {
            if (Gate is { } gate)
            {
                await gate.Task;
            }

            Document = Normalize(document);
        }
    }
}
