namespace Forma.Blazor.Components.Composer.RichTextEditor;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Serialization.Metadata;

using Forma.Blazor.Components.Composer.Dialogs;
using Forma.Blazor.Components.Composer.Interop;
using Forma.Blazor.Components.Composer.RichTextEditor.Plugins;
using Forma.Blazor.Components.Inputs;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.JavaScript.Interop;
using Forma.Framework.Sanitization;
using Forma.Framework.Suggestions;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>The visual rich text canvas, filling the surface the engine gives its editor.</summary>
public sealed partial class FormaRichTextEditor : FormaComponentBase, IEditorSelection
{
    /// <summary>The composer state cascaded from the parent shell.</summary>
    [CascadingParameter] public ComposerContext? Composer { get; set; }

    // The composer the canvas fills the surface of, which freezes its selection while a dialog is open and shows a restored one.
    [CascadingParameter] private FormaComposer? Owner { get; set; }

    /// <summary>The composer interaction cascaded from the parent shell.</summary>
    [CascadingParameter] public IComposerInteraction? Interaction { get; set; }

    /// <summary>The editor plugin cascaded by the composer surface.</summary>
    [CascadingParameter] public IComposerEditorPlugin? Editor { get; set; }

    /// <summary>The options of the composer the canvas belongs to.</summary>
    [CascadingParameter] public ComposerOptions? ComposerOptions { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaComposer);

    private const string InsertTextCommand = "insertText";
    private const string InsertResourceCommand = "insertResource";

    // The commands whose text the canvas writes as markup.
    private static readonly HashSet<string> MarkupCommands = [with(StringComparer.Ordinal), "insertHtml", "replaceContent"];

    // The canvas commits at its own pace, so each edit it sends is a commit.
    private TextEditOptions EditOptions
        => new() { MaxLength = MaxLength };

    private int MaxLength
        => ComposerOptions?.MaxLength ?? ComposerOptions.DefaultMaxLength;

    private ElementReference _editorElement;
    private DotNetObjectReference<FormaRichTextEditor>? _selfReference;
    private RichTextEditor _canvas = default!;
    private DomTextEdits _edits = default!;
    private IDisposable? _editsRegistration;
    private IDisposable? _focusRegistration;
    private IDisposable? _insertionsRegistration;
    private IDisposable? _selectionRegistration;
    private InputRegistration _inputRegistration = default!;

    // The selection a restored state was recorded with, which the canvas takes with the focus once it shows the restored document.
    private ComposerSelection? _shownSelection;

    // Whether the canvas takes the focus once it has rendered, with the selection it holds, as it does once the dialog whose insertion it
    // took has gone.
    private bool _isFocusPending;

    // The document the canvas shows: the one it last sent, until the composer's document departs from what the canvas committed.
    private string _canvasText = string.Empty;
    private string? _committedContent;
    private string? _receivedContent;
    private string _announcement = string.Empty;
    private string? _announcedBlockType;
    private IReadOnlySet<string> _activeStyles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private bool _isAttached;
    private bool _hasEditsAnswered;

    private RichTextDialogState _dialog = RichTextDialogState.None;
    private bool _isLinkAnchorMode;

    // The open dialog, which closes onto the canvas once the canvas takes its insertion.
    private ComposerDialogBase? _openDialog;

    // Whether the open dialog's insertion is under way, so a confirm pressed again meanwhile inserts nothing more, and the dialog, busy,
    // takes no dismissal.
    private bool _isDialogInserting;

    private RichTextEditorPlugin _editorPlugin = default!;

    private TextLabelSource _textLabels = default!;

    /// <summary>The texts of the suggestions the list last offered, whose labels the canvas holds before it shows them.</summary>
    private IReadOnlyList<string> _suggestedTexts = [];

    private bool IsDisabled
        => Composer?.IsDisabled ?? false;

    private bool IsReadOnly
        => Composer?.IsReadOnly ?? false;

    // A static render shows the document and takes no edit, since the canvas's script never runs there, and an interactive one takes
    // none until the canvas's edits have first attached, which write the document into it.
    private bool IsCanvasDisabled
        => IsDisabled || !RendererInfo.IsInteractive || !_hasEditsAnswered;

    private bool ContentEditable
        => !IsCanvasDisabled && !IsReadOnly;

    private bool IsSelectionBarShown
        => Composer?.IsSelectionBarShown ?? true;

    // The suggestions of the plugins in play on the editor that are providers, offered once the canvas's script runs.
    private CompositeSuggestionProvider? SuggestionProvider
        => Owner?.SuggestionProvider;

    private bool IsOffering
        => SuggestionProvider is not null && RendererInfo.IsInteractive;

    private string SuggestionListId
        => $"forma-{Context.RuntimeId:N}-suggestions";

    private FormaSuggestionList? SuggestionList { get; set; }

    // The canvas draws its content as markup, so it takes the content of an HTML document alone.
    private string? DocumentContent
        => Composer?.Document is { } document && document.Format == ComposerDocumentFormat.Html ? document.Content : null;

    /// <summary>Whether the composer holds any gutter markers.</summary>
    private bool HasMarkers
        => Composer?.Regions.GutterMarkers.Count > 0;

    private string EditorClass
        => HasMarkers ? "forma-composer-rich-text-editor has-gutter" : "forma-composer-rich-text-editor";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _canvas = new RichTextEditor(Context.JS);
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);
        _selfReference = DotNetObjectReference.Create(this);
        _textLabels = new TextLabelSource(plugin => RunRequestAsync(() => RefreshTextLabelsAsync(plugin)), DispatchExceptionAsync);

        // The canvas attaches empty, and the document is written into it as a text of .NET's own.
        _edits = new DomTextEdits(Context.DomEngine, string.Empty, HandleContentChangedAsync);
        _committedContent = _receivedContent = DocumentContent;
        _canvasText = _committedContent ?? string.Empty;

        _editorPlugin = Editor as RichTextEditorPlugin
            ?? throw new InvalidOperationException($"{nameof(FormaRichTextEditor)} requires a cascaded {nameof(RichTextEditorPlugin)}.");

        _editsRegistration = Interaction?.JoinEdits(SettleAsync);
        _focusRegistration = Interaction?.JoinFocus(FocusEditableAsync);

        _insertionsRegistration = _editorPlugin.JoinInsertions(InsertAsync);
        _selectionRegistration = Owner?.JoinSelection(this);
        _editorPlugin.CommandRequested += HandlePluginCommand;
        _editorPlugin.LinkDialogRequested += HandleLinkDialogRequested;
        _editorPlugin.TableDialogRequested += HandleTableDialogRequested;
        _editorPlugin.VideoDialogRequested += HandleVideoDialogRequested;
        _editorPlugin.ImageDialogRequested += HandleImageDialogRequested;
        _editorPlugin.EmbedDialogRequested += HandleEmbedDialogRequested;
    }

    // The canvas takes the document's content only when the document changed since it was last received, and departs from what the canvas
    // committed, so a render that brings the document as it stood never writes over what was typed since.
    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        var documentContent = DocumentContent;

        if (documentContent == _receivedContent)
        {
            return;
        }

        _receivedContent = documentContent;

        if (documentContent != _committedContent)
        {
            _committedContent = documentContent;
            _canvasText = documentContent ?? string.Empty;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _isAttached = await _canvas.AttachAsync(_editorElement, _selfReference!);

            // The composer's routes are registered on the editable itself, so they are answered before its native shortcuts.
            if (Composer is { } context)
            {
                await _inputRegistration.SyncAsync(_editorElement, new InputProfile { InputRoutes = context.KeyBindings.ToInputRoutes() });
            }

            StateHasChanged();
        }

        // The canvas's script provides the document its edits read, so they follow it once it is attached.
        if (_isAttached)
        {
            await SyncTextLabelsAsync();
            await _edits.SyncAsync(_editorElement, _canvasText, EditOptions);

            // A canvas that takes no edits offers nothing, and an accepted suggestion is an operation of its own on the history.
            if (IsOffering && SuggestionList is { } suggestionList && !IsDisposed)
            {
                await suggestionList.SyncAsync(_editorElement, shouldOffer: ContentEditable, commitsAcceptance: true);
            }

            if (_shownSelection is { } shownSelection)
            {
                _shownSelection = null;
                await _canvas.SelectAsync(shownSelection.Start, shownSelection.End);
            }

            if (_isFocusPending)
            {
                _isFocusPending = false;
                await _canvas.FocusAsync();
            }

            if (!_hasEditsAnswered)
            {
                _hasEditsAnswered = true;
                StateHasChanged();
            }
        }
    }

    // The composer settles the canvas's edits, which it joined, before the command the router matched reads the document.
    private Task HandleActionAsync(string action, InputInfo input)
    {
        ArgumentNullException.ThrowIfNull(input);

        return Interaction?.ExecuteCommandAsync(action) ?? Task.CompletedTask;
    }

    // Each commit the canvas sends becomes the composer's document, and a text that can't follow the reader's edits is shown on the composer's
    // field once the change is handled, so a render the report causes finds the document as the change left it.
    private async Task HandleContentChangedAsync(TextChange change)
    {
        _canvasText = change.Text;

        try
        {
            if (Composer is null || Interaction is null || change.IsFaulted || Composer.Document.Format != ComposerDocumentFormat.Html)
            {
                return;
            }

            var sanitizedText = Composer.Sanitizer.Sanitize(change.Text);
            _committedContent = sanitizedText;

            // The composer records the new state with the selection the commit left and the one its typing began at, each in the offsets
            // the canvas reports its selection in, so an undo puts the caret where the typing was and a redo where the commit had it; an
            // operation that knows its selections, as a text insertion does, records the state again with them.
            var committedDocument = Composer.Document with { Content = sanitizedText };
            await (Owner is { } owner
                ? owner.TakeCanvasCommitAsync(committedDocument, ToComposerSelection(change.Selection), ToComposerSelection(change.PreviousSelection))
                : Interaction.ChangeDocumentAsync(committedDocument));
        }
        finally
        {
            Interaction?.ReportTextFault(change.IsFaulted, change.IsRefused);
        }
    }

    // A selection the canvas sent, in the offsets it reports its selection in, as the composer records it.
    private static ComposerSelection? ToComposerSelection(TextRange? range)
        => range is null ? null : new ComposerSelection { Start = range.Start, End = range.End };

    // The canvas takes the focus the composer is given.
    private async ValueTask<bool> FocusEditableAsync(bool preventScroll)
    {
        if (_editorElement.Id is null)
        {
            return false;
        }

        await _editorElement.FocusAsync(preventScroll);

        return true;
    }

    // What reads the document reads every edit the reader made in the canvas, its pause cut short.
    private async Task<bool> SettleAsync()
    {
        if (!_isAttached)
        {
            return true;
        }

        await _canvas.CommitAsync();

        return await _edits.SettleAsync();
    }

    /// <summary>Reports the canvas's selection snapshot to the composer.</summary>
    /// <remarks>A snapshot carrying no list of styles, or a style that is none, is refused and logged.</remarks>
    [JSInvokable]
    public async Task HandleSelectionChangedAsync(RichTextSelectionDto dto)
    {
        if (dto is null || dto.ActiveStyles is not { } styles || styles.Any(style => style is null))
        {
            RichTextEditorLog.SelectionRefused(Context.Logger, Context.RuntimeId);
            return;
        }

        if (Composer is null || Interaction is null)
        {
            return;
        }

        AnnounceBlock(dto.BlockType);

        var selection = new ComposerSelection
        {
            Start = dto.Start,
            End = dto.End,
            BlockType = dto.BlockType,
            ActiveStyles = new HashSet<string>(dto.ActiveStyles, StringComparer.OrdinalIgnoreCase),
        };

        _activeStyles = selection.ActiveStyles;
        await Interaction.ReportSelectionAsync(selection);
    }

    /// <summary>Gives the labels the plugin named <paramref name="plugin"/> shows <paramref name="texts"/> by, for the canvas to draw.</summary>
    /// <remarks>A plugin not in play on the editor, or texts that are none or hold one that is none, are refused and logged, and answer no labels.</remarks>
    [JSInvokable]
    public async Task<IReadOnlyList<TextLabelDto>> GetTextLabelsAsync(string? plugin, IReadOnlyList<string?>? texts)
    {
        if (IsDisposed)
        {
            return [];
        }

        if (_textLabels.Find(plugin) is not { } labelPlugin || texts is null || texts.Any(text => text is null))
        {
            RichTextEditorLog.TextLabelsRefused(Context.Logger, Context.RuntimeId);
            return [];
        }

        return await _textLabels.AskAsync(labelPlugin, [.. texts.Select(text => text!)], _textLabels.Token);
    }

    /// <summary>Sanitizes the markup a paste or a drop brings with the composer's sanitizer, for the canvas to put in.</summary>
    /// <param name="markup">The markup, as the transfer carries it.</param>
    /// <returns>The markup the composer's sanitizer keeps, which is <see langword="null"/> where none goes in.</returns>
    /// <remarks>
    /// Markup the composer's sanitizer keeps more of than the composer's maximum length, or that can't be read, is refused, and markup
    /// that reaches a disposed editor goes in nowhere, as does markup that reaches an editor in no composer; each is logged, and answers
    /// <see langword="null"/>, where the canvas puts in the transfer's text instead.
    /// </remarks>
    [JSInvokable]
    public async Task<string?> SanitizeMarkupAsync(JSTransfer markup)
    {
        if (IsDisposed)
        {
            RichTextEditorLog.MarkupUnplaced(Context.Logger, Context.RuntimeId);
            return null;
        }

        if (markup is null)
        {
            RichTextEditorLog.MarkupRefused(Context.Logger, null, Context.RuntimeId);
            return null;
        }

        string? text;

        // The markup is read up to three bytes of UTF-8 for each UTF-16 code unit the composer's maximum length counts, and what the
        // sanitizer keeps of it is measured against that length.
        try
        {
            text = await markup.ReadTextAsync(3L * MaxLength);
        }
        catch (JSTransferException ex) when (ex.IsRefused)
        {
            RichTextEditorLog.MarkupRefused(Context.Logger, ex, Context.RuntimeId);
            return null;
        }
        catch (JSTransferException ex)
        {
            RichTextEditorLog.MarkupLost(Context.Logger, ex, Context.RuntimeId);
            return null;
        }

        if (text is null)
        {
            RichTextEditorLog.MarkupRefused(Context.Logger, null, Context.RuntimeId);
            return null;
        }

        if (IsDisposed)
        {
            RichTextEditorLog.MarkupUnplaced(Context.Logger, Context.RuntimeId);
            return null;
        }

        if (Composer is not { } composer)
        {
            RichTextEditorLog.MarkupUncomposed(Context.Logger, Context.RuntimeId);
            return null;
        }

        var sanitized = composer.Sanitizer.Sanitize(text);

        if (sanitized.Length > MaxLength)
        {
            RichTextEditorLog.MarkupRefused(Context.Logger, null, Context.RuntimeId);
            return null;
        }

        return sanitized;
    }

    /// <summary>Reopens the image dialog on an image in the document.</summary>
    /// <param name="image">The image's current values, as the transfer carries them.</param>
    [JSInvokable]
    public Task HandleImageActivatedAsync(JSTransfer image)
        => ReopenAsync(RichTextDialogKind.Image, image, RichTextEditorJsonContext.Default.ImageDialogResult);

    /// <summary>Reopens the video dialog on a video in the document.</summary>
    /// <param name="video">The video's current values, as the transfer carries them.</param>
    [JSInvokable]
    public Task HandleVideoActivatedAsync(JSTransfer video)
        => ReopenAsync(RichTextDialogKind.Video, video, RichTextEditorJsonContext.Default.VideoDialogResult);

    /// <summary>Reopens the embed dialog on an embed in the document.</summary>
    /// <param name="embed">The embed's current values, as the transfer carries them.</param>
    [JSInvokable]
    public Task HandleEmbedActivatedAsync(JSTransfer embed)
        => ReopenAsync(RichTextDialogKind.Embed, embed, RichTextEditorJsonContext.Default.EmbedDialogResult);

    /// <summary>Reopens the link dialog on a link or a named anchor in the document.</summary>
    /// <param name="isAnchor">Whether the link is a named anchor.</param>
    [JSInvokable]
    public Task HandleLinkActivatedAsync(bool isAnchor)
    {
        if (Composer is null || Interaction is null || IsDisabled || IsReadOnly)
        {
            return Task.CompletedTask;
        }

        HandleLinkDialogRequested(isAnchor);

        return Task.CompletedTask;
    }

    // The canvas has already selected the element whole, so confirming replaces it. What the element holds can be large, an image's
    // data address among it, so it crosses through the transfer; values that aren't the dialog's are refused.
    private async Task ReopenAsync<TResult>(RichTextDialogKind kind, JSTransfer values, JsonTypeInfo<TResult> typeInfo)
        where TResult : ComposerDialogResult
    {
        if (values is null)
        {
            RichTextEditorLog.ActivationRefused(Context.Logger, null, kind.ToString(), Context.RuntimeId);
            return;
        }

        TResult? result;

        try
        {
            result = await values.ReadJsonAsync(typeInfo, Context.JS.TransferOptions.MaximumLength);
        }
        catch (JSTransferException ex) when (ex.IsRefused)
        {
            RichTextEditorLog.ActivationRefused(Context.Logger, ex, kind.ToString(), Context.RuntimeId);
            return;
        }
        catch (JSTransferException ex)
        {
            RichTextEditorLog.ActivationLost(Context.Logger, ex, kind.ToString(), Context.RuntimeId);
            return;
        }

        if (result is null)
        {
            RichTextEditorLog.ActivationRefused(Context.Logger, null, kind.ToString(), Context.RuntimeId);
            return;
        }

        if (Composer is null || Interaction is null || IsDisabled || IsReadOnly)
        {
            return;
        }

        _dialog = new RichTextDialogState(kind, result);
        StateHasChanged();
    }

    /// <summary>Runs the named composer command.</summary>
    public void HandleCommand(string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        if (Composer is null || Interaction is null || IsDisabled || IsReadOnly)
        {
            return;
        }

        // Plugin command names route through the engine's command registry, which brings the document in step with the canvas first.
        var interaction = Interaction;
        _ = RunRequestAsync(() => interaction.ExecuteCommandAsync(command));
    }

    private void HandleLinkDialogRequested(bool isAnchor)
    {
        _isLinkAnchorMode = isAnchor;

        _ = RunRequestAsync(async () =>
        {
            var target = await _canvas.BeginLinkDialogAsync(isAnchor);

            // A single link or anchor the selection holds prefills its address, its name and its tab.
            var singleTarget = target?.Count == 1 ? target : null;
            _dialog = new RichTextDialogState(
                RichTextDialogKind.Link,
                new LinkDialogResult
                {
                    IsAnchor = isAnchor,
                    Name = (isAnchor ? singleTarget?.Name : null) ?? target?.Text ?? string.Empty,
                    Href = singleTarget?.Href ?? string.Empty,
                    OpenInNewTab = singleTarget?.OpensInNewTab ?? false,
                });

            StateHasChanged();
        });
    }

    private void HandleTableDialogRequested()
    {
        _dialog = new RichTextDialogState(RichTextDialogKind.Table);
        StateHasChanged();
    }

    private void HandleVideoDialogRequested()
    {
        _dialog = new RichTextDialogState(RichTextDialogKind.Video);
        StateHasChanged();
    }

    private void HandleImageDialogRequested()
    {
        _dialog = new RichTextDialogState(RichTextDialogKind.Image);
        StateHasChanged();
    }

    private void HandleEmbedDialogRequested()
    {
        _dialog = new RichTextDialogState(RichTextDialogKind.Embed);
        StateHasChanged();
    }

    private void CloseDialog()
        => _dialog = RichTextDialogState.None;

    // A cancelled dialog releases the selection the canvas froze as it opened, so the next command lands on the selection the author makes.
    private async Task CancelDialogAsync()
    {
        CloseDialog();

        if (_isAttached)
        {
            await _canvas.ReleaseSelectionAsync();
        }
    }

    private Task HandleLinkInsertedAsync(LinkDialogResult result)
        => InsertFromDialogAsync("createLink", result);

    private Task HandleTableInsertedAsync(TableDialogResult result)
        => InsertFromDialogAsync("insertTable", result);

    private Task HandleVideoInsertedAsync(VideoDialogResult result)
        => InsertFromDialogAsync("insertVideo", result);

    private Task HandleImageInsertedAsync(ImageDialogResult result)
        => InsertFromDialogAsync("insertImage", result);

    private Task HandleEmbedInsertedAsync(EmbedDialogResult result)
        => InsertFromDialogAsync("insertEmbed", result);

    // The canvas tries a dialog's insertion with the dialog open and busy, so no dismissal closes it meanwhile. One it took closes the dialog
    // onto the canvas, which takes the focus in the step that closes it and then the selection the insertion left as it renders, so the
    // author types on where it went, as a plugin's dialog closes onto its editor; one it refused closes the dialog handing the focus back to
    // what opened it.
    private async Task InsertFromDialogAsync(string command, ComposerDialogResult result)
    {
        if (_isDialogInserting)
        {
            return;
        }

        _isDialogInserting = true;
        StateHasChanged();

        try
        {
            if (await ExecuteCommandAsync(command, result))
            {
                if (_openDialog is { } openDialog)
                {
                    await openDialog.CloseAsync(_editorElement);
                }

                CloseDialog();
                FocusOnceRendered();
            }
            else
            {
                CloseDialog();
            }
        }
        finally
        {
            _isDialogInserting = false;
        }
    }

    private Task<bool> ExecuteCommandAsync(string command, string? value = null)
        => ApplyCommandAsync(command, () => _canvas.ExecuteCommandAsync(command, value));

    private Task<bool> ExecuteCommandAsync(string command, int value)
        => ApplyCommandAsync(command, () => _canvas.ExecuteCommandAsync(command, value));

    private Task<bool> ExecuteCommandAsync(string command, ComposerDialogResult result)
        => ApplyCommandAsync(command, () => _canvas.ExecuteCommandAsync(command, result));

    private Task<bool> ExecuteCommandAsync(string command, ComposerInsertion insertion)
        => ApplyCommandAsync(command, () => _canvas.ExecuteCommandAsync(command, insertion));

    /// <summary>Runs a command on the canvas and takes the document and the selection it leaves, answering whether the canvas ran it.</summary>
    private async Task<bool> ApplyCommandAsync(string command, Func<ValueTask<RichTextCommandResult?>> execute)
    {
        if (Composer is null || Interaction is null || IsDisabled || IsReadOnly)
        {
            return false;
        }

        if (!_isAttached)
        {
            RichTextEditorLog.CommandNotRun(Context.Logger, command, Context.RuntimeId);
            return false;
        }

        // The document the command leaves reaches the canvas's edits ahead of its answer, and is the composer's once they are applied.
        var result = await execute();
        if (result is null)
        {
            return false;
        }

        if (await _edits.SettleAsync() && result.Selection is not null)
        {
            var before = _activeStyles;
            await HandleSelectionChangedAsync(result.Selection);
            AnnounceFormatting(before, _activeStyles);
        }

        return true;
    }

    // The plugin hands over only the text or the number a command takes.
    private void HandlePluginCommand(string command, object? value)
        => _ = RunRequestAsync(() => value switch
        {
            null => ExecuteCommandAsync(command),
            string text => ExecuteCommandAsync(command, GetCommandText(command, text)),
            int number => ExecuteCommandAsync(command, number),
            _ => throw new UnreachableException($"The command '{command}' carries a {value.GetType()}."),
        });

    // An insertion goes in on the renderer and is taken once the canvas has run it: a resource as the canvas builds it, or as its name alone
    // at an address the canvas doesn't allow, and a text as text; the canvas takes no other kind.
    private async Task<bool> InsertAsync(ComposerInsertion insertion)
    {
        var isInserted = false;
        await InvokeAsync(async () => isInserted = insertion switch
        {
            ResourceInsertion resource when IsAllowed(resource) => await ExecuteCommandAsync(InsertResourceCommand, resource),
            ResourceInsertion resource => await ApplyCommandAsync(InsertTextCommand, async () =>
            {
                await PrimeTextLabelsAsync([resource.Name], _textLabels.Token);
                return await _canvas.ExecuteCommandAsync(InsertTextCommand, resource.Name);
            }),
            TextInsertion { Text.Length: > 0 } text => await ApplyCommandAsync(InsertTextCommand, async () =>
            {
                await PrimeTextLabelsAsync([text.Text], _textLabels.Token);
                return await _canvas.WriteTextAsync(text.Text);
            }),
            _ => false,
        });

        return isInserted;
    }

    async Task<ComposerSelection?> IEditorSelection.FreezeAsync()
    {
        if (!_isAttached)
        {
            return null;
        }

        var frozenSelection = await _canvas.FreezeSelectionAsync();

        return frozenSelection is null ? null : new ComposerSelection { Start = frozenSelection.Start, End = frozenSelection.End };
    }

    async Task IEditorSelection.ReleaseAsync()
    {
        if (_isAttached)
        {
            await _canvas.ReleaseSelectionAsync();
        }
    }

    void IEditorSelection.Show(ComposerSelection selection)
    {
        _shownSelection = selection;
        StateHasChanged();
    }

    void IEditorSelection.Focus()
        => FocusOnceRendered();

    ElementReference IEditorSelection.Element
        => _editorElement;

    // The canvas takes the focus as the render completes, so a dialog the render takes away no longer stands over it.
    private void FocusOnceRendered()
    {
        _isFocusPending = true;
        StateHasChanged();
    }

    // A plugin's request runs on the renderer apart from the plugin's call, and its failure is the editor's own, as one from an event is.
    // The canvas shows text by the labels of the plugins in play on the editor; a pattern the browser won't compile fails the component.
    private async Task SyncTextLabelsAsync()
    {
        if (await _textLabels.SyncAsync(Owner?.TextLabelPlugins ?? []))
        {
            await _textLabels.ReportFailedPatternsAsync(await _canvas.ConfigureTextLabelsAsync(_textLabels.Plugins));
        }
    }

    // The suggestions' texts are labeled as they're written, their labels asked for before the list shows them.
    private Task PrimeSuggestionLabelsAsync(IReadOnlyList<Suggestion> suggestions, CancellationToken cancellationToken)
    {
        _suggestedTexts = [.. suggestions.Select(suggestion => suggestion.Text)];

        return PrimeTextLabelsAsync(_suggestedTexts, cancellationToken);
    }

    // A plugin's labels changed: the canvas asks it again for every text it shows, and drops the labels it holds for the texts it
    // doesn't, so the labels of the suggestions an open list offers are asked for and held again.
    private async Task RefreshTextLabelsAsync(IComposerTextLabelPlugin plugin)
    {
        await _canvas.RefreshTextLabelsAsync(plugin.Id);

        if (SuggestionList is { IsOpen: true })
        {
            await PrimeTextLabelsAsync(_suggestedTexts, _textLabels.Token);
        }
    }

    // The labels of texts about to be written are asked for, and held in the canvas, before they're written, so none shows unlabeled first.
    private async Task PrimeTextLabelsAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
    {
        if (!_isAttached || _textLabels.Plugins.Count == 0 || texts.Count == 0)
        {
            return;
        }

        using var primeCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _textLabels.Token);
        var refreshes = _textLabels.Refreshes;

        foreach (var match in await _canvas.MatchTextLabelsAsync(texts) ?? [])
        {
            if (match is null || _textLabels.Find(match.Plugin) is not { } plugin || match.Texts is not { } matchedTexts || matchedTexts.Any(text => text is null))
            {
                RichTextEditorLog.TextLabelMatchRefused(Context.Logger, Context.RuntimeId);
                continue;
            }

            string[] unheldTexts = [.. matchedTexts.Select(text => text!)];
            var labels = await _textLabels.AskAsync(plugin, unheldTexts, primeCancellation.Token);

            // A text an ask that was cut short, or answered before the plugin's labels changed, is asked for again once the canvas shows it.
            if (primeCancellation.IsCancellationRequested || _textLabels.Refreshes != refreshes)
            {
                return;
            }

            await _canvas.HoldTextLabelsAsync(plugin.Id, unheldTexts, labels);
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The request failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task RunRequestAsync(Func<Task> request)
    {
        try
        {
            await InvokeAsync(request);
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    // Markup a plugin writes into the canvas passes the composer's sanitizer first, as what the canvas commits does.
    private string GetCommandText(string command, string text)
        => MarkupCommands.Contains(command) && Composer is { } composer ? composer.Sanitizer.Sanitize(text) : text;

    // A stored file goes in as the canvas builds it: embedded by its own kind where it is embedded, and linked where it is
    // linked or can't be embedded; one at an address any of those doesn't allow goes in as its name alone.
    private bool IsAllowed(ResourceInsertion resource)
    {
        AddressKind? embeddedKind = !resource.Embed ? null : resource.Kind switch
        {
            _ when resource.Kind.Equals("image", StringComparison.OrdinalIgnoreCase) => AddressKind.ImageSource,
            _ when resource.Kind.Equals("video", StringComparison.OrdinalIgnoreCase) => AddressKind.VideoSource,
            _ when resource.Kind.Equals("audio", StringComparison.OrdinalIgnoreCase) => AddressKind.AudioSource,
            _ => null,
        };

        var isLinked = resource.Link || embeddedKind is null;

        return (embeddedKind is not { } kind || Context.GetAllowedAddress(resource.Source, kind) is not null)
            && (!isLinked || Context.GetAllowedAddress(resource.Source, AddressKind.Link) is not null);
    }

    /// <summary>The formatting a command can turn on or off, by the style the canvas reports and the name it is announced by.</summary>
    private static readonly (string Style, string Name)[] Formats =
    [
        ("bold", "Bold"),
        ("italic", "Italic"),
        ("underline", "Underline"),
        ("strike", "Strikethrough"),
        ("subscript", "Subscript"),
        ("superscript", "Superscript"),
        ("code", "Code"),
    ];

    // Announces the first formatting a command turned on or off; the caret moving through formatting is left to the screen reader.
    private void AnnounceFormatting(IReadOnlySet<string> before, IReadOnlySet<string> after)
    {
        foreach (var (style, name) in Formats)
        {
            var wasOn = before.Contains(style);
            var isOn = after.Contains(style);

            if (wasOn != isOn)
            {
                _announcement = isOn ? L["{Format} on", L[name]] : L["{Format} off", L[name]];
                StateHasChanged();

                return;
            }
        }
    }

    // A block is announced once, as the caret enters it.
    private void AnnounceBlock(string? blockType)
    {
        if (string.IsNullOrEmpty(blockType) || string.Equals(blockType, _announcedBlockType, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _announcedBlockType = blockType;
        _announcement = blockType.ToUpperInvariant() switch
        {
            "H1" => L["Heading 1"],
            "H2" => L["Heading 2"],
            "H3" => L["Heading 3"],
            "H4" => L["Heading 4"],
            "H5" => L["Heading 5"],
            "H6" => L["Heading 6"],
            "BLOCKQUOTE" => L["Blockquote"],
            "PRE" => L["Code Block"],
            _ => L["Paragraph"],
        };
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        // The plugin is unset when OnInitialized threw for a missing cascade, and disposal still runs.
        if (_editorPlugin is not null)
        {
            _editorPlugin.CommandRequested -= HandlePluginCommand;
            _editorPlugin.LinkDialogRequested -= HandleLinkDialogRequested;
            _editorPlugin.TableDialogRequested -= HandleTableDialogRequested;
            _editorPlugin.VideoDialogRequested -= HandleVideoDialogRequested;
            _editorPlugin.ImageDialogRequested -= HandleImageDialogRequested;
            _editorPlugin.EmbedDialogRequested -= HandleEmbedDialogRequested;
        }

        _textLabels?.Dispose();

        await _inputRegistration.DisposeAsync();
        _editsRegistration?.Dispose();
        _focusRegistration?.Dispose();
        _insertionsRegistration?.Dispose();
        _selectionRegistration?.Dispose();
        _selfReference?.Dispose();

        // The edits are made before the plugin is checked, so disposal after a missing cascade finds none.
        if (_edits is not null)
        {
            await _edits.DisposeAsync();
        }

        await _canvas.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
