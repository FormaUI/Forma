namespace Forma.Blazor.Components.Composer.PlainTextEditor;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Inputs;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Suggestions;

using Microsoft.AspNetCore.Components;

/// <summary>The canvas of the plain text editor.</summary>
public sealed partial class FormaPlainTextEditor : FormaComponentBase, IEditorSelection
{
    // Keystrokes within this delay commit as one history state, and the selection they move is reported once they pause.
    private static readonly TimeSpan CommitDelay = TimeSpan.FromMilliseconds(400);

    private static readonly TextSelectionWatchOptions SelectionOptions = new();

    /// <summary>The context of the composer the canvas belongs to.</summary>
    [CascadingParameter] public ComposerContext? Composer { get; set; }

    /// <summary>The interaction the canvas invokes on the composer.</summary>
    [CascadingParameter] public IComposerInteraction? Interaction { get; set; }

    /// <summary>The editor plugin cascaded by the composer surface.</summary>
    [CascadingParameter] public IComposerEditorPlugin? Editor { get; set; }

    // The composer the canvas fills the surface of, which freezes its selection while a dialog is open and shows a restored one.
    [CascadingParameter] private FormaComposer? Owner { get; set; }

    /// <summary>The options of the composer the canvas belongs to.</summary>
    [CascadingParameter] public ComposerOptions? ComposerOptions { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    [Inject] private TimeProvider Clock { get; set; } = default!;

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaComposer);

    private ElementReference _textareaElement;
    private TextEntry _textEntry = default!;
    private DomTextEdits _edits = default!;
    private InputRegistration _inputRegistration = default!;
    private CancellationTokenSource? _commitCancellation;
    private CancellationTokenSource? _selectionCancellation;
    private IDisposable? _editsRegistration;
    private IDisposable? _focusRegistration;
    private IDisposable? _insertionsRegistration;
    private IDisposable? _selectionRegistration;
    private IDomObservation<TextSelectionWatchOptions, TextSelection>? _selection;
    private string? _typedContent;
    private string? _committedContent;

    // The selection frozen as a dialog opened, where its insertion goes.
    private ComposerSelection? _frozenSelection;

    // The selection the textarea held as the typing the next commit records began, which an undo of that commit puts back.
    private ComposerSelection? _typingStart;

    // The selection the textarea takes once it shows the text it renders.
    private ComposerSelection? _shownSelection;

    // Whether the textarea takes the focus once it has rendered, with its selection, as it does showing a restored state or once the dialog
    // whose insertion it took has gone.
    private bool _isFocusPending;

    // Uncommitted typing renders ahead of the document's content.
    private string Content
        => _typedContent ?? Composer?.Document.Content ?? string.Empty;

    private bool IsDisabled
        => Composer?.IsDisabled ?? false;

    // A composer disabled with a reason keeps its text reachable, read-only, so its reader can learn why.
    private bool ShowsDisabledReason
        => IsDisabled && !string.IsNullOrWhiteSpace(Composer?.DisabledReason);

    // A static page shows the document and takes no edit, since nothing reads the textarea's text there; an interactive page's
    // prerender takes the reader's typing from the start and hands it on.
    private bool IsTextareaDisabled
        => (IsDisabled && !ShowsDisabledReason) || (!RendererInfo.IsInteractive && AssignedRenderMode is null);

    private bool IsReadOnly
        => Composer?.IsReadOnly ?? false;

    private bool UpdatesOnChange
        => ComposerOptions?.PlainTextUpdateOn is TextUpdate.Change;

    // The text the textarea renders, which a render never writes back over the reader's typing.
    private string? ShownText
        => _edits.GetShownText(Content);

    private int MaxLength
        => ComposerOptions?.MaxLength ?? ComposerOptions.DefaultMaxLength;

    private TextEditOptions EditOptions
        => new() { SendsOnInput = !UpdatesOnChange, MaxLength = MaxLength };

    // The suggestions of the plugins in play on the editor that are providers, offered once the textarea's scripts run.
    private CompositeSuggestionProvider? SuggestionProvider
        => Owner?.SuggestionProvider;

    private bool IsOffering
        => SuggestionProvider is not null && RendererInfo.IsInteractive;

    private string SuggestionListId
        => $"forma-{Context.RuntimeId:N}-suggestions";

    private FormaSuggestionList? SuggestionList { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _edits = new DomTextEdits(Context.DomEngine, Content, HandleTextChangedAsync);
        _textEntry = new TextEntry(Context.JS);
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);

        _editsRegistration = Interaction?.JoinEdits(SettleAsync);
        _focusRegistration = Interaction?.JoinFocus(FocusEditableAsync);
        _insertionsRegistration = (Editor as PlainTextEditorPlugin)?.JoinInsertions(InsertAsync);
        _selectionRegistration = Owner?.JoinSelection(this);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Updating on change, the selection arrives with the commit, so the textarea's selection is followed only while it updates on input. The
        // watch starts inactive, so _selection holds it before anything is awaited and a render landing meanwhile syncs the same watch.
        if (firstRender)
        {
            _selection = await Context.DomWatcher.GetElement(_textareaElement).Text.WatchSelectionAsync(HandleSelectionAsync, shouldObserve: false);
        }

        var editsSync = _edits.SyncAsync(_textareaElement, Content, EditOptions);

        // The composer's routes are registered on the textarea, ahead of its native shortcuts, alongside its edits, which may still be
        // attaching; a command pressed before the edits listen settles them once they land.
        var routesSync = firstRender && Composer is { } context
            ? _inputRegistration.SyncAsync(_textareaElement, new InputProfile { InputRoutes = context.KeyBindings.ToInputRoutes() })
            : Task.CompletedTask;

        await editsSync;

        if (_shownSelection is { } shownSelection)
        {
            _shownSelection = null;
            await _textEntry.TryWriteSelectionAsync(_textareaElement, shownSelection.Start, shownSelection.End);
        }

        if (_isFocusPending)
        {
            _isFocusPending = false;
            await FocusEditableAsync(preventScroll: false);
        }

        if (_selection is { } selection)
        {
            await selection.SyncAsync(_textareaElement, SelectionOptions, !UpdatesOnChange);
        }

        // A textarea that takes no edits offers nothing, and an accepted suggestion is an operation of its own on the history.
        if (IsOffering && SuggestionList is { } suggestionList && !IsDisposed)
        {
            await suggestionList.SyncAsync(_textareaElement, shouldOffer: !IsDisabled && !IsReadOnly, commitsAcceptance: true);
        }

        await routesSync;
    }

    // The composer settles the textarea's edits, which it joined, before the command the router matched reads the document.
    private Task HandleActionAsync(string action, InputInfo input)
    {
        ArgumentNullException.ThrowIfNull(input);

        return Interaction?.ExecuteCommandAsync(action) ?? Task.CompletedTask;
    }

    // The textarea takes the focus the composer is given.
    private async ValueTask<bool> FocusEditableAsync(bool preventScroll)
    {
        if (_textareaElement.Id is null)
        {
            return false;
        }

        await _textareaElement.FocusAsync(preventScroll);

        return true;
    }

    // What reads the document reads the reader's edits made before it, applied and committed, and the selection as it stands.
    private async Task<bool> SettleAsync()
    {
        if (!await _edits.SettleAsync())
        {
            return false;
        }

        if (_commitCancellation is not null)
        {
            await _commitCancellation.CancelAsync();
        }

        if (_selectionCancellation is not null)
        {
            await _selectionCancellation.CancelAsync();
        }

        await ReportSelectionAsync();
        await CommitAsync();

        return true;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var documentContent = Composer?.Document.Content;

        // A document changed beneath the editor drops what was typed toward the last one, and where that typing began.
        if (documentContent != _committedContent)
        {
            _typedContent = null;
            _typingStart = null;
            _committedContent = documentContent;
        }
    }

    // Typing commits after a pause, and the textarea's commit at once with the selection it leaves, since updating on change no keystroke
    // reports either; a text that can't follow the reader's edits commits nothing, and is shown on the composer's field once the change is
    // handled, so a render the report causes finds the document as the change left it.
    private async Task HandleTextChangedAsync(TextChange change)
    {
        try
        {
            if (!change.IsFaulted)
            {
                await TakeTextChangeAsync(change);
            }
        }
        finally
        {
            Interaction?.ReportTextFault(change.IsFaulted, change.IsRefused);
        }
    }

    private async Task TakeTextChangeAsync(TextChange change)
    {
        _typedContent = change.Text;

        if (change.PreviousSelection is { } previousSelection)
        {
            _typingStart ??= new ComposerSelection { Start = previousSelection.Start, End = previousSelection.End };
        }

        if (change.IsCommit)
        {
            if (_commitCancellation is not null)
            {
                await _commitCancellation.CancelAsync();
            }

            await ReportSelectionAsync();
            await CommitAsync();
            return;
        }

        if (_commitCancellation is not null)
        {
            await _commitCancellation.CancelAsync();
            _commitCancellation.Dispose();
        }

        _commitCancellation = new CancellationTokenSource();
        _ = CommitAfterPauseAsync(_commitCancellation.Token);
    }

    // The pause is waited out apart from the edit, so the next keystroke's edit is applied meanwhile and restarts it.
    [SuppressMessage("Design", "CA1031", Justification = "The commit failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task CommitAfterPauseAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(CommitDelay, Clock, cancellationToken);
            await ReportSelectionAsync();
            await CommitAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    private Task HandleSelectionAsync(TextSelection selection)
        => InvokeAsync(async () =>
        {
            if (_selectionCancellation is not null)
            {
                await _selectionCancellation.CancelAsync();
                _selectionCancellation.Dispose();
            }

            _selectionCancellation = new CancellationTokenSource();
            _ = ReportSelectionAfterPauseAsync(new ComposerSelection { Start = selection.Start, End = selection.End }, _selectionCancellation.Token);
        });

    [SuppressMessage("Design", "CA1031", Justification = "The report failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task ReportSelectionAfterPauseAsync(ComposerSelection selection, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(CommitDelay, Clock, cancellationToken);

            if (Interaction is { } interaction)
            {
                await interaction.ReportSelectionAsync(selection);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    private async Task ReportSelectionAsync()
    {
        if (Composer is null || Interaction is null)
        {
            return;
        }

        var range = await _textEntry.ReadSelectionAsync(_textareaElement);

        if (range is not null)
        {
            await Interaction.ReportSelectionAsync(new ComposerSelection { Start = range.Start, End = range.End });
        }
    }

    // An insertion goes in on the renderer and is taken once the textarea's text holds it; the editor takes a text alone.
    private async Task<bool> InsertAsync(ComposerInsertion insertion)
    {
        var isInserted = false;
        await InvokeAsync(async () => isInserted = insertion is TextInsertion { Text.Length: > 0 } text && await InsertTextAsync(text.Text));

        return isInserted;
    }

    // The text goes over the selection frozen as the dialog opened, or the textarea's own where none was, and commits at once with the caret
    // after it; a selection outside the text, or a text the field hasn't room for, takes nothing.
    private async Task<bool> InsertTextAsync(string text)
    {
        if (Composer is null || Interaction is null || IsDisabled || IsReadOnly || !await SettleAsync())
        {
            return false;
        }

        var content = Content;
        var selection = _frozenSelection ?? await ReadSelectionAsync();

        if (selection is null || selection.Start < 0 || selection.Start > selection.End || selection.End > content.Length
            || content.Length - (selection.End - selection.Start) + text.Length > MaxLength)
        {
            return false;
        }

        var caret = selection.Start + text.Length;
        var caretSelection = new ComposerSelection { Start = caret, End = caret };

        _frozenSelection = null;
        _typedContent = string.Concat(content.AsSpan(0, selection.Start), text, content.AsSpan(selection.End));

        await CommitAsync();

        // The textarea holds the text and the caret after it before the insertion returns, ahead of the composer closing the dialog onto
        // it, so a key typed as the focus arrives lands after the text, and no write a render makes later replaces what was typed.
        await _edits.SyncAsync(_textareaElement, Content, EditOptions);
        await _textEntry.TryWriteSelectionAsync(_textareaElement, caret, caret);
        await Interaction.ReportSelectionAsync(caretSelection);
        StateHasChanged();

        return true;
    }

    async Task<ComposerSelection?> IEditorSelection.FreezeAsync()
        => _frozenSelection = await ReadSelectionAsync();

    Task IEditorSelection.ReleaseAsync()
    {
        _frozenSelection = null;

        return Task.CompletedTask;
    }

    void IEditorSelection.Show(ComposerSelection selection)
    {
        _shownSelection = selection;
        _isFocusPending = true;
        StateHasChanged();
    }

    // The textarea takes the focus as the render completes, so a dialog the render takes away no longer stands over it.
    void IEditorSelection.Focus()
    {
        _isFocusPending = true;
        StateHasChanged();
    }

    ElementReference IEditorSelection.Element
        => _textareaElement;

    // The textarea's selection, where null means it holds none.
    private async Task<ComposerSelection?> ReadSelectionAsync()
    {
        var range = _textareaElement.Id is null ? null : await _textEntry.ReadSelectionAsync(_textareaElement);

        return range is null ? null : new ComposerSelection { Start = range.Start, End = range.End };
    }

    // The composer records the document a commit leaves with the selection it was last told of, so each commit follows a report of the
    // selection the textarea holds.
    private async Task CommitAsync()
    {
        // Typing that left the document as it was, or that nothing holds any longer, records nothing, and where it began goes with it.
        var typingStart = _typingStart;
        _typingStart = null;

        if (Composer is null || Interaction is null || _typedContent is null || Composer.Document.Content == _typedContent)
        {
            return;
        }

        _committedContent = _typedContent;

        // The state records the selection the typing began at, so an undo of the typing puts the caret back where it was.
        var typedDocument = Composer.Document with { Content = _typedContent };
        await (Owner is { } owner ? owner.TakeTypingAsync(typedDocument, typingStart) : Interaction.ChangeDocumentAsync(typedDocument));
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        _editsRegistration?.Dispose();
        _focusRegistration?.Dispose();
        _insertionsRegistration?.Dispose();
        _selectionRegistration?.Dispose();

        if (_commitCancellation is not null)
        {
            await _commitCancellation.CancelAsync();
            _commitCancellation.Dispose();
        }

        if (_selectionCancellation is not null)
        {
            await _selectionCancellation.CancelAsync();
            _selectionCancellation.Dispose();
        }

        if (_selection is { } selection)
        {
            await selection.DisposeAsync();
        }

        await _edits.DisposeAsync();

        await _inputRegistration.DisposeAsync();
        await _textEntry.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
