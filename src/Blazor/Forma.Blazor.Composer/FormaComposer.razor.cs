namespace Forma.Blazor.Components.Composer;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Composer.Assets;
using Forma.Blazor.Components.Composer.Dialogs;
using Forma.Blazor.Components.Composer.PlainTextEditor;
using Forma.Blazor.Components.Composer.Plugins;
using Forma.Blazor.Components.Feedback;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Composer.Assets;
using Forma.Framework.Composer.Dialogs;
using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Composer.Syntax;
using Forma.Framework.Css;
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Localization;
using Forma.Framework.Plugins;
using Forma.Framework.Resources;
using Forma.Framework.Sanitization;
using Forma.Framework.Suggestions;

using Microsoft.AspNetCore.Components;

/// <summary>The composer, an input that edits a document through the editor plugins it hosts.</summary>
/// <param name="syntaxHighlighter">The host's syntax highlighter, where null classifies no code.</param>
/// <param name="definition">The composer definition the application registered, where null means only the fallback editor.</param>
public sealed partial class FormaComposer(
    IComposerSyntaxHighlighter? syntaxHighlighter = null,
    ComposerDefinition? definition = null)
    : FormaInputBase<ComposerDocument>, IComposerInteraction, IComposerDialogInteraction, IDisableable
{
    private readonly ComposerDefinition? _definition = definition;
    private PluginScope<IComposerPlugin> _ownPlugins = PluginScope<IComposerPlugin>.Empty;
    private readonly ComposerCommandRegistry _commandRegistry = new();
    private readonly ComposerRegionRegistry _regionRegistry = new();
    private ComposerSelection _selection = ComposerSelection.Empty;

    private ComposerPluginCatalog _pluginCatalog = default!;
    private ComposerKeyBindingCatalog _keyBindingCatalog = ComposerKeyBindingCatalog.Empty;
    private InputRegistration _inputRegistration = default!;

    // The keys the page's router binds the composer's commands to, which its bars name, once its shortcuts' registration has answered.
    private ComposerKeyShortcuts? _keyShortcuts;
    private static readonly FocusInteractionOptions TabOrderOptions = new() { RegionSelectors = [".forma-composer-canvas"] };
    private JSComposerAssetLoader _assetLoader = default!;
    private IComposerHistory _history = default!;
    private readonly IComposerSyntaxHighlighter _syntaxHighlighter = syntaxHighlighter ?? NullSyntaxHighlighter.Instance;
    private IComposerEditorPlugin _activeEditor = default!;
    private Func<Task<bool>>? _settleEditorEditsAsync;
    private Func<bool, ValueTask<bool>>? _focusEditorAsync;
    private IReadOnlyList<IComposerViewPlugin>? _activeViews;
    private IComposerViewPlugin? _activeView;
    private IReadOnlyList<IComposerPlugin> _surfacePlugins = [];
    private CompositeSuggestionProvider? _suggestionProvider;
    private IReadOnlyList<IComposerTextLabelPlugin> _textLabelPlugins = [];
    private bool _isInitialized;
    private bool _isJsStarted;
    private readonly ComposerChrome _chrome = new();
    private bool _isAttachOpen;
    private bool _isShortcutsOpen;
    private ComposerInsertionRequest? _dialog;
    private Dictionary<string, object>? _dialogParameters;
    private object? _dialogInstance;
    private bool _isDialogBodyReady;
    private string? _dialogRefusal;

    // The room and the confirming action the last dialog opened with, which its shell keeps once it has closed.
    private ComposerDialogSize? _dialogShellSize;
    private bool _isDialogShellConfirmActionShown = true;
    private FormaComposerDialog? _dialogShell;

    // The confirmation of the open dialog under way, which a confirmation asked for before it ends is.
    private Task? _dialogConfirmation;

    // Cancels what the open dialog's body does to answer a confirmation once the dialog closes, and identifies the dialog's opening.
    private CancellationTokenSource? _dialogCancellation;

    // Whether the open dialog's confirmation has handed the body's answer to the editor, which a body's cancel then lets land, and the
    // dialog, busy, takes no dismissal.
    private bool _isDialogInserting;

    // The selection the editor held as the open dialog opened, frozen there, and the revision of the document it was taken in.
    private DialogSelection? _dialogSelection;

    // The selection of the editor in the surface, which the composer freezes while a plugin's dialog is open and shows as the history restores a state.
    private IEditorSelection? _editorSelection;

    // The revision the composer's document stands at, which moves with each document the composer takes, its own or one the host binds.
    private int _documentRevision;
    private ComposerDocument? _revisedDocument;

    // The document of the history's top state, as the composer last recorded or restored it, which a document the host binds leaves behind.
    private ComposerDocument? _recordedDocument;

    // The host's answer to the documents the composer raised, until the host's handlers have completed and the composer has taken it.
    private HostAnswer? _hostAnswer;

    /// <summary>The options of the composer.</summary>
    [Parameter] public ComposerOptions Options { get; set; } = ComposerOptions.Default;

    /// <summary>The definition of this composer alone, in place of the one the application registered.</summary>
    [Parameter] public ComposerDefinition? Plugins { get; set; }

    /// <summary>The identifier of the active editor plugin.</summary>
    [Parameter] public string? ActiveEditorId { get; set; }

    /// <summary>Callback invoked when the active editor plugin changes.</summary>
    [Parameter] public EventCallback<string> ActiveEditorIdChanged { get; set; }

    /// <summary>Whether the composer is disabled.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Why the composer is disabled, which it shows as its tooltip.</summary>
    [Parameter] public string? DisabledReason { get; set; }

    /// <summary>Whether the composer is read-only.</summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>The undo and redo history of this composer, where null builds one holding <see cref="ComposerOptions.HistoryCapacity"/> steps.</summary>
    [Parameter] public IComposerHistory? History { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;
    [Inject] private IHtmlSanitizer Sanitizer { get; set; } = default!;
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Inject] private IEnumerable<IComposerDocumentConverter> RegisteredConverters { get; set; } = default!;

    private bool ShowToolbar
        => Options.ShowToolbar && !ReadOnly;

    private bool ShowTabs
        => Options.ShowEditorSwitcher && (_pluginCatalog.Editors.Count > 1 || ActiveViews.Count > 0);

    // The editors the switcher lists: those available, and the fallback editor while it shows a document none of them can.
    private IReadOnlyList<IComposerEditorPlugin> SwitcherEditors
        => _pluginCatalog.Editors.Contains(_activeEditor) ? _pluginCatalog.Editors : [.. _pluginCatalog.Editors, _activeEditor];

    private IReadOnlyList<IComposerViewPlugin> ActiveViews
        => _activeViews ??= _pluginCatalog.GetViews(_activeEditor);

    private string ActiveTabId
        => _activeView?.Id ?? _activeEditor.Id;

    private ComposerPluginLocalizer Localizer
        => field ??= new ComposerPluginLocalizer(Services.GetStringLocaleFactory(), L);

    private ComposerDocument CurrentDocument
        => Value ?? new ComposerDocument(ComposerDocumentFormat.Html, string.Empty);

    // The sanitizer the composer and its plugins share.
    private DocumentSanitizer SharedSanitizer
        => field ??= new DocumentSanitizer(Sanitizer);

    private ComposerContext? _context;
    private ComposerDocument? _sanitizedValue;
    private DocumentConverterRegistry _converterRegistry = new();

    /// <inheritdoc />
    protected override bool HasFieldContainer
        => false;

    // The composer's own scope answers the shortcuts of every plugin in play.
    private InputProfile RootProfile
        => new() { InputRoutes = _keyBindingCatalog.ToInputRoutes() };

    // The same instance comes back until a member changes.
    private ComposerContext? Composer
    {
        get
        {
            if (!_isInitialized)
            {
                return null;
            }

            var builtContext = BuildComposer();

            if (builtContext != _context)
            {
                _context = builtContext;
            }

            return _context;
        }
    }

    bool IDisableable.IsDisabled
        => Disabled;

    string? IDisableable.DisabledReason
        => DisabledReason;

    private ComposerContext BuildComposer()
        => new()
        {
            ActiveEditor = _activeEditor,
            ActiveView = _activeView,
            Document = CurrentDocument,
            Selection = _selection,
            IsDisabled = Disabled,
            DisabledReason = DisabledReason,
            IsReadOnly = ReadOnly,
            IsMaximized = _chrome.IsMaximized,
            IsSelectionBarShown = _chrome.IsSelectionBarShown,
            History = _history,
            Sanitizer = SharedSanitizer,
            AssetLoader = _assetLoader,
            Regions = _regionRegistry,
            SyntaxHighlighter = _syntaxHighlighter,
            KeyBindings = _keyBindingCatalog,
            DescribedBy = DescribedBy,
        };

    /// <inheritdoc />
    protected override bool CanFocus
        => (!Disabled || ShowsDisabledReason) && base.CanFocus;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        ArgumentNullException.ThrowIfNull(Options);
        JoinForm(SettleEditorAsync);
        _assetLoader = new JSComposerAssetLoader(Context.JS);
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);

        _history = History ?? new ComposerHistory(Options.HistoryCapacity);

        _commandRegistry.RegisterEngineCommand(ComposerCommands.Undo, HandleUndoAsync);
        _commandRegistry.RegisterEngineCommand(ComposerCommands.Redo, HandleRedoAsync);
        _commandRegistry.RegisterEngineCommand(ComposerCommands.Maximize, HandleMaximizeAsync);
        _commandRegistry.RegisterEngineCommand(ComposerCommands.SelectionBar, HandleSelectionBarAsync);
        _commandRegistry.RegisterEngineCommand(ComposerCommands.Attach, HandleAttachAsync);
        _commandRegistry.RegisterEngineCommand(ComposerCommands.Shortcuts, HandleShortcutsAsync);
        _regionRegistry.Changed += HandleRegionsChanged;

        await LoadPluginsAsync();
        _converterRegistry = new DocumentConverterRegistry(RegisteredConverters);
        SanitizeValue();

        // The first state records no selection, since no editor has reported one, so an undo reaching it leaves the focus where it was.
        Record(CurrentDocument, selection: null);
        _isInitialized = true;
    }

    private Task HandleMaximizeAsync()
    {
        _chrome.ToggleMaximized();
        StateHasChanged();
        return Task.CompletedTask;
    }

    // A view shows the document as the reader left it, and takes the editor's surface, whose edits go with it.
    private async Task ShowViewAsync(IComposerViewPlugin? view)
    {
        if (view is not null && !await SettleEditorAsync())
        {
            ComposerLog.ViewNotShown(Context.Logger, view.Id, Context.RuntimeId);
            return;
        }

        _activeView = view;

        await RescopeAsync();

        StateHasChanged();
    }

    // A tab names either an editor or one of the active editor's views.
    private Task SelectTabAsync(string tabId)
    {
        var view = ActiveViews.FirstOrDefault(candidate => candidate.Id == tabId);

        return view is not null ? ShowViewAsync(view) : SwitchEditorAsync(tabId);
    }

    private Task HandleSelectionBarAsync()
    {
        _chrome.ToggleSelectionBar();
        StateHasChanged();
        return Task.CompletedTask;
    }

    private Task HandleAttachAsync()
    {
        _isAttachOpen = true;
        StateHasChanged();
        return Task.CompletedTask;
    }

    private Task HandleShortcutsAsync()
    {
        _isShortcutsOpen = true;
        StateHasChanged();
        return Task.CompletedTask;
    }

    // The attach dialog's options, from the file upload plugin in play.
    private FileUploadPluginOptions _attachOptions = FileUploadPluginOptions.Default;
    private async Task HandleAttachedAsync(IReadOnlyList<ResourceInfo> attachedResources)
    {
        _isAttachOpen = false;

        // The dialog hands back everything it has uploaded, which replaces any earlier copy of the same attachment.
        var keptAttachments = CurrentDocument.Attachments.Where(held => !attachedResources.Contains(held)).ToList();

        await HandleDocumentChangedAsync(CurrentDocument with { Attachments = [.. keptAttachments, .. attachedResources] });
    }

    private async Task LoadPluginsAsync()
    {
        // Each composer activates its own plugins, since an editor plugin carries events its canvas subscribes to.
        _ownPlugins = (Plugins ?? _definition ?? ComposerDefinition.Empty).Activate(Services);

        _pluginCatalog = await ComposerPluginCatalog.CreateAsync(_ownPlugins.Instances, new PlainTextEditorPlugin());
        _activeEditor = _pluginCatalog.ResolveEditor(ActiveEditorId, Options.DefaultEditorId, CurrentDocument.Format);
        _activeViews = null;

        RebuildScope();
    }

    // The plugins coming into play also answer the composer's shortcuts and have their assets loaded.
    private async Task RescopeAsync()
    {
        RebuildScope();

        if (!_isJsStarted)
        {
            return;
        }

        await _inputRegistration.SyncAsync(RootElement, RootProfile);
        await ReadKeyShortcutsAsync();
        await LoadSurfaceAssetsAsync();
    }

    // The keys the page's router binds each of the composer's commands to on its root, the host's bindings in force, which its bars name;
    // answers whether they differ from the catalog's, which the bars name until then.
    private async Task<bool> ReadKeyShortcutsAsync()
    {
        List<string> commands = [.. _keyBindingCatalog.Bindings.Select(binding => binding.Command).Distinct(StringComparer.Ordinal)];
        var keys = commands.Count == 0 ? null : await InputRouter.GetKeyShortcutsAsync(RootElement, commands);

        _keyShortcuts = keys is null ? null : new ComposerKeyShortcuts(commands.Zip(keys).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal));

        return _keyShortcuts is { } shortcuts && commands.Exists(command => shortcuts.Find(command) != _keyBindingCatalog.FindByCommand(command)?.AriaKeyShortcuts);
    }

    // Every plugin in play on the active surface has its assets, those loaded eagerly at start among them.
    private ValueTask LoadSurfaceAssetsAsync()
        => _assetLoader.LoadAssetsAsync(_pluginCatalog.GetSurfacePlugins(_activeEditor, _activeView).SelectMany(plugin => plugin.Assets));

    // A command is answered by the plugins in play for the active editor and view.
    private void RebuildScope()
    {
        _surfacePlugins = _pluginCatalog.GetFeaturePlugins(_activeEditor, _activeView);

        var inPlay = _pluginCatalog.GetSurfacePlugins(_activeEditor, _activeView);

        _commandRegistry.RegisterPlugins(inPlay);
        _keyBindingCatalog = new ComposerKeyBindingCatalog([ComposerKeyBindingSource.Default, .. inPlay]);
        _attachOptions = _surfacePlugins.OfType<FileUploadPlugin>().FirstOrDefault()?.Options ?? FileUploadPluginOptions.Default;

        // The plugins in play on the active editor that are providers offer their suggestions in it, merged in the order they're registered.
        List<ISuggestionProvider> providers = [.. _pluginCatalog.GetSurfacePlugins(_activeEditor).OfType<ISuggestionProvider>()];
        _suggestionProvider = providers.Count == 0 ? null : new CompositeSuggestionProvider(providers);

        // The plugins in play on the active editor that label text label it in the rich text canvas, matching in the order they're registered.
        _textLabelPlugins = [.. _pluginCatalog.GetSurfacePlugins(_activeEditor).OfType<IComposerTextLabelPlugin>()];
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        ArgumentNullException.ThrowIfNull(Options);
        ArgumentOutOfRangeException.ThrowIfLessThan(Options.MaxLength, 1, nameof(Options));

        // While the host's answer is awaited, the composer's document is its own, and the document the host binds waits to answer it.
        if (_hostAnswer is { } hostAnswer)
        {
            hostAnswer.Bind(Value);
            Value = hostAnswer.HeldDocument;
        }
        else
        {
            SanitizeValue();
            ReviseDocument();
        }

        if (_isInitialized)
        {
            await RealignEditorAsync();

            if (ActiveEditorId is not null && ActiveEditorId != _activeEditor.Id)
            {
                await SwitchEditorAsync(ActiveEditorId);
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The host has rendered after its handlers completed by the end of a render the composer began after them, so its bind is the
        // answer.
        if (_hostAnswer is { RunningHandlers: 0, IsDueAfterRender: true, IsRenderedSinceDue: true } dueAnswer)
        {
            await TakeAnswerAsync(dueAnswer);
            StateHasChanged();
        }

        // The shell reads its title, notice and messages off the body, which the renderer creates as the shell renders.
        if (_dialog is not null && !_isDialogBodyReady && DialogBody is not null)
        {
            _isDialogBodyReady = true;
            StateHasChanged();
        }

        // Interop starts on the first render after the plugins have loaded.
        if (_isJsStarted || !_isInitialized)
        {
            return;
        }

        _isJsStarted = true;

        // The shortcuts route through the composer's scope; the active editor also registers them on its editable element, ahead of the native control.
        await _inputRegistration.SyncAsync(RootElement, RootProfile);

        // Taken away while its shortcuts registered, it has no context left to arrange its tab order through.
        if (IsDisposed)
        {
            return;
        }

        if (await ReadKeyShortcutsAsync())
        {
            StateHasChanged();
        }

        // The canvas is where focus lands first; Tab then reaches the composer's own commands before leaving it.
        await Context.DomEngine.GetElement(RootElement).Focus.AttachAsync(TabOrderOptions);
        await _assetLoader.LoadAssetsAsync(_pluginCatalog.Plugins.SelectMany(plugin => plugin.Assets).Where(asset => asset.Loading == ComposerAssetLoading.Eager));
        await LoadSurfaceAssetsAsync();
    }

    // Runs the composer command named by the action the router matched.
    private Task HandleActionAsync(string action, InputInfo input)
    {
        ArgumentNullException.ThrowIfNull(input);

        return HandleCommandAsync(action);
    }

    /// <summary>Runs a composer command by name.</summary>
    public async Task HandleCommandAsync(string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        if (Disabled || ReadOnly)
        {
            return;
        }

        if (Composer is not { } context)
        {
            return;
        }

        await InvokeAsync(async () =>
        {
            if (!await SettleEditorAsync())
            {
                ComposerLog.CommandNotRun(Context.Logger, command, Context.RuntimeId);
                return;
            }

            if (Composer is not { } settledComposer)
            {
                return;
            }

            switch (await _commandRegistry.ExecuteAsync(command, settledComposer, this))
            {
                case ComposerCommandResult.Plugin:
                    StateHasChanged();
                    break;

                case ComposerCommandResult.Unhandled:
                    ComposerLog.CommandUnclaimed(Context.Logger, command, Context.RuntimeId);
                    break;
            }
        });
    }

    /// <summary>Switches the active editor plugin, converting the document to its format.</summary>
    public async Task SwitchEditorAsync(string targetEditorId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetEditorId);

        var target = _pluginCatalog.Editors.FirstOrDefault(e => e.Id == targetEditorId);

        if (target is null)
        {
            return;
        }

        if (target.Id == _activeEditor.Id)
        {
            if (_activeView is not null)
            {
                await ShowViewAsync(null);
            }

            return;
        }

        // The document converts as the reader left it.
        if (!await SettleEditorAsync())
        {
            ComposerLog.EditorNotSwitched(Context.Logger, target.Id, Context.RuntimeId);
            return;
        }

        if (target.Format != CurrentDocument.Format && !TryConvertTo(target.Format))
        {
            ComposerLog.DocumentNotConverted(Context.Logger, target.Id, CurrentDocument.Format, target.Format, Context.RuntimeId);
            return;
        }

        _activeEditor = target;
        _activeView = null;
        _activeViews = null;

        await RescopeAsync();

        if (ActiveEditorIdChanged.HasDelegate)
        {
            await ActiveEditorIdChanged.InvokeAsync(target.Id);
        }

        StateHasChanged();
    }

    // The active editor is one that can show the document, which a document of another format, bound by the host or restored from the
    // history, changes; the editor is replaced before anything renders, so no editor draws a document of another format as its own.
    private async Task RealignEditorAsync()
    {
        if (ComposerPluginCatalog.CanShow(_activeEditor, CurrentDocument.Format))
        {
            return;
        }

        _activeEditor = _pluginCatalog.ResolveEditor(ActiveEditorId, Options.DefaultEditorId, CurrentDocument.Format);
        _activeView = null;
        _activeViews = null;

        await RescopeAsync();

        if (ActiveEditorIdChanged.HasDelegate)
        {
            await ActiveEditorIdChanged.InvokeAsync(_activeEditor.Id);
        }
    }

    // The editor in the surface brings the document in step with what the reader did in it, before anything reads it.
    private Task<bool> SettleEditorAsync()
        => _settleEditorEditsAsync?.Invoke() ?? Task.FromResult(true);

    private bool TryConvertTo(ComposerDocumentFormat format)
    {
        var conversion = _converterRegistry.Convert(CurrentDocument, format);

        if (!conversion.Succeeded)
        {
            return false;
        }

        var convertedDocument = Sanitize(new ComposerDocument(format, conversion.Content ?? string.Empty));
        RaiseChange(convertedDocument, _selection);

        return true;
    }

    // The composer's document becomes the one given, at the next revision, and goes to the host where it differs from the bound value, as
    // InputBase's CurrentValue sends it. The composer keeps the task of the host's handler, and holds its document until every handler it
    // started has completed and a render begun after them has ended, so it takes the host's answer from the document the host has bound by
    // then.
    private void TakeDocument(ComposerDocument document)
    {
        if (document == Value)
        {
            return;
        }

        var hostAnswer = HoldAnswer();

        if (hostAnswer is not null)
        {
            hostAnswer.HeldDocument = document;
            hostAnswer.RunningHandlers++;
        }

        Value = document;
        ReviseDocument();

        var handler = InvokeValueChangedAsync(document);
        EditContext?.NotifyFieldChanged(FieldIdentifier);

        _ = AwaitHandlerAsync(handler, hostAnswer);
    }

    // The host's handler, with what it throws as it's invoked in the task it answers.
    private async Task InvokeValueChangedAsync(ComposerDocument document)
        => await ValueChanged.InvokeAsync(document);

    // A handler that throws still completes its wait, and its exception goes to the renderer once the composer has taken the host's answer,
    // as an event handler's does.
    [SuppressMessage("Design", "CA1031", Justification = "A host's handler failing is the host's failure, handed to the renderer as it would be from an event.")]
    private async Task AwaitHandlerAsync(Task handler, HostAnswer? hostAnswer)
    {
        try
        {
            try
            {
                await handler;
            }
            finally
            {
                if (hostAnswer is not null)
                {
                    CompleteHandler(hostAnswer);
                }
            }
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    // The last of the host's handlers to complete has the composer take the host's answer once a render it begins after then has ended,
    // since the host's render after its handler may still be queued, as within an event, where a handler resumes inline as another event
    // completes what it awaits, or as another component's after-render does.
    private void CompleteHandler(HostAnswer hostAnswer)
    {
        hostAnswer.RunningHandlers--;

        if (hostAnswer.RunningHandlers > 0 || IsDisposed)
        {
            return;
        }

        hostAnswer.IsDueAfterRender = true;
        hostAnswer.IsRenderedSinceDue = false;
        StateHasChanged();
    }

    // The host's answer the composer awaits, begun where none is, in an interactive render alone: a render that isn't interactive runs no
    // after-render to take an answer in, so there the composer holds nothing and raises its document unheld.
    private HostAnswer? HoldAnswer()
        => RendererInfo.IsInteractive ? _hostAnswer ??= new HostAnswer() : null;

    /// <summary>Marks the composer's render as it starts, where the host's answer is due: such a render runs after the host's render, queued
    /// before it, so the answer can be taken once it ends.</summary>
    private void MarkDueAnswerRendered()
    {
        if (_hostAnswer is { IsDueAfterRender: true } dueAnswer)
        {
            dueAnswer.IsRenderedSinceDue = true;
        }
    }

    // The revision moves on as the document differs from the one it stood at, compared by value, so a host binding an equal document
    // anew leaves it where it is.
    private void ReviseDocument()
    {
        if (!IsSameDocument(Value, _revisedDocument))
        {
            _revisedDocument = Value;
            _documentRevision++;
        }
    }

    Task IComposerInteraction.ChangeDocumentAsync(ComposerDocument document)
        => HandleDocumentChangedAsync(document);

    Task IComposerInteraction.RequestRenderAsync()
        => HandleRequestRenderAsync();

    Task IComposerInteraction.ReportSelectionAsync(ComposerSelection selection)
        => HandleSelectionChangedAsync(selection);

    Task IComposerInteraction.ExecuteCommandAsync(string command)
        => HandleCommandAsync(command);

    Task IComposerInteraction.OpenDialogAsync(ComposerInsertionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!typeof(IComposerInsertionDialog).IsAssignableFrom(request.Body))
        {
            throw new ArgumentException(
                $"{request.Body.Name} cannot be opened as a composer dialog, because it does not implement {nameof(IComposerInsertionDialog)}.",
                nameof(request));
        }

        return InvokeAsync(() => OpenDialogAsync(request));
    }

    // The dialog opens over the editor's selection as the reader left it, frozen there until the dialog closes.
    private async Task OpenDialogAsync(ComposerInsertionRequest request)
    {
        await CloseDialogAsync();

        await SettleEditorAsync();
        var frozenSelection = _editorSelection is { } editorSelection ? await editorSelection.FreezeAsync() : null;

        _dialog = request;
        _dialogShellSize = request.Size;
        _isDialogShellConfirmActionShown = request.ShowConfirmAction;
        _dialogParameters = request.Parameters.ToDictionary(parameter => parameter.Key, parameter => parameter.Value!, StringComparer.Ordinal);
        _dialogCancellation = new CancellationTokenSource();
        _dialogSelection = new DialogSelection(frozenSelection ?? _selection, _documentRevision);

        StateHasChanged();
    }

    /// <summary>Takes the selection of the editor in the surface, which the composer freezes while a plugin's dialog is open and shows as its history restores a state.</summary>
    /// <returns>The registration, which takes the selection out as it is disposed.</returns>
    internal IDisposable JoinSelection(IEditorSelection editorSelection)
    {
        ArgumentNullException.ThrowIfNull(editorSelection);

        _editorSelection = editorSelection;

        return new SelectionRegistration(this, editorSelection);
    }

    IDisposable IComposerInteraction.JoinEdits(Func<Task<bool>> settleEditsAsync)
    {
        ArgumentNullException.ThrowIfNull(settleEditsAsync);

        _settleEditorEditsAsync = settleEditsAsync;

        return new EditsRegistration(this, settleEditsAsync);
    }

    IDisposable IComposerInteraction.JoinFocus(Func<bool, ValueTask<bool>> focusAsync)
    {
        ArgumentNullException.ThrowIfNull(focusAsync);

        _focusEditorAsync = focusAsync;

        return new FocusRegistration(this, focusAsync);
    }

    void IComposerInteraction.ReportTextFault(bool isFaulted, bool isRefused)
        => ReportTextFault(isFaulted, isRefused ? L["Your text is longer than this field accepts. Shorten it to try again."] : L["Your text couldn't be confirmed. Try again to send it as it is."]);

    async ValueTask<bool> IComposerInteraction.TryInsertAsync(ComposerInsertion insertion)
    {
        ArgumentNullException.ThrowIfNull(insertion);

        var isInserted = false;
        await InvokeAsync(async () => isInserted = await InsertAsync(insertion));

        return isInserted;
    }

    // An insertion is one operation on the history: the reader's typing settles as a state of its own, and the document the editor leaves is
    // recorded with the selection after it and the selection the insertion goes over, which an undo of it puts back. One a dialog collected
    // goes where the editor's selection stood as the dialog opened, and nowhere once the document that selection was taken in is gone.
    private async Task<bool> InsertAsync(ComposerInsertion insertion)
    {
        if (Disabled || ReadOnly || !await SettleEditorAsync())
        {
            return false;
        }

        if (_dialogSelection is { } dialogSelection && dialogSelection.Revision != _documentRevision)
        {
            ComposerLog.InsertionRefused(Context.Logger, Context.RuntimeId);
            return false;
        }

        var insertedOver = _dialogSelection?.Selection ?? _selection;
        var documentBefore = CurrentDocument;

        if (!await _activeEditor.TryInsertAsync(insertion))
        {
            return false;
        }

        // An insertion that changed nothing records nothing, so the state the document holds keeps the selection it was committed with.
        if (!IsSameDocument(CurrentDocument, documentBefore))
        {
            Record(CurrentDocument, _selection, insertedOver);
        }

        return true;
    }

    // The dialog's body, rendered by its type with its parameters, its instance held so the composer reaches it.
    private RenderFragment RenderDialogBody(ComposerInsertionRequest dialog)
        => builder =>
        {
            builder.OpenComponent(0, dialog.Body);

            foreach (var (name, value) in _dialogParameters ?? [])
            {
                builder.AddComponentParameter(1, name, value);
            }

            builder.AddComponentReferenceCapture(2, instance => _dialogInstance = instance);
            builder.CloseComponent();
        };

    private IComposerInsertionDialog? DialogBody
        => _dialogInstance as IComposerInsertionDialog;

    // The body's messages, followed by the composer's refusal of an insertion no editor took.
    private IReadOnlyList<string> DialogMessages
    {
        get
        {
            var refusedMessages = DialogBody?.Messages ?? [];

            return _dialogRefusal is null ? refusedMessages : [.. refusedMessages, _dialogRefusal];
        }
    }

    private static DialogSize GetDialogSize(ComposerDialogSize size)
        => size switch
        {
            ComposerDialogSize.Small => DialogSize.Small,
            ComposerDialogSize.Large => DialogSize.Large,
            ComposerDialogSize.ExtraLarge => DialogSize.ExtraLarge,
            _ => DialogSize.Medium,
        };

    Task IComposerDialogInteraction.ConfirmAsync()
        => ConfirmDialogAsync();

    // The body's cancel is the cancelling action's, which renders the dialog closed as the shell's event does.
    async Task IComposerDialogInteraction.CancelAsync()
    {
        await CancelDialogAsync();
        StateHasChanged();
    }

    private Task HandleDialogConfirmAsync()
        => ConfirmDialogAsync();

    // A cancel closes the dialog, its body's work cancelled and its answer dropped, unless the answer is in the editor's hands already, which
    // then lands before the dialog closes, so the document holds it once.
    private async Task CancelDialogAsync()
    {
        var cancellation = _dialogCancellation;

        if (_isDialogInserting && _dialogConfirmation is { IsCompleted: false } confirmation)
        {
            await confirmation;
        }

        if (cancellation is not null && ReferenceEquals(_dialogCancellation, cancellation))
        {
            await CloseDialogAsync();
        }
    }

    // One confirmation of the open dialog runs at a time, whichever of its confirming action and its body asks for it.
    private Task ConfirmDialogAsync()
    {
        if (_dialogConfirmation is { IsCompleted: false } pending)
        {
            return pending;
        }

        return _dialogConfirmation = RunDialogConfirmationAsync();
    }

    // The body's answer goes into the document only while the opening of the dialog that asked for it is still open, and closes it once
    // inserted. The dialog is open while its body answers, and inserting once the answer is in the editor's hands, busy, so no dismissal
    // closes it before the insertion lands.
    private async Task RunDialogConfirmationAsync()
    {
        if (_dialog is null || DialogBody is not { } body || _dialogCancellation is not { } cancellation)
        {
            return;
        }

        _dialogRefusal = null;
        ComposerInsertion? insertion;

        try
        {
            insertion = await body.TryConfirmAsync(cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }

        if (!ReferenceEquals(_dialogCancellation, cancellation))
        {
            return;
        }

        if (insertion is not null)
        {
            bool isInserted;
            _isDialogInserting = true;
            StateHasChanged();

            try
            {
                isInserted = await InsertAsync(insertion);
            }
            finally
            {
                _isDialogInserting = false;
            }

            if (!ReferenceEquals(_dialogCancellation, cancellation))
            {
                return;
            }

            if (isInserted)
            {
                await CloseShellFocusingEditorAsync();
                await CloseDialogAsync();
                _editorSelection?.Focus();
            }
            else
            {
                _dialogRefusal = L["This could not be inserted into the document."].Value;
            }
        }

        StateHasChanged();
    }

    // The dialog closes, and the editor's selection, frozen while it was open, follows the reader again.
    private async Task CloseDialogAsync()
    {
        var wasOpen = _dialogSelection is not null;

        ClearDialog();

        if (wasOpen && _editorSelection is { } editorSelection)
        {
            await editorSelection.ReleaseAsync();
        }
    }

    // The editor that took a dialog's insertion takes the focus, so the reader types on where the insertion went: the shell closes handing
    // the focus to the editor's element in the step that closes it, before the render that takes the dialog's body away, and the editor
    // then puts its selection back as it renders.
    private Task CloseShellFocusingEditorAsync()
        => _dialogShell is { } dialogShell && _editorSelection is { } editorSelection
            ? dialogShell.CloseAsync(editorSelection.Element)
            : Task.CompletedTask;

    private void ClearDialog()
    {
        _dialog = null;
        _dialogParameters = null;
        _dialogInstance = null;
        _isDialogBodyReady = false;
        _dialogRefusal = null;
        _dialogConfirmation = null;
        _dialogSelection = null;

        _dialogCancellation?.Cancel();
        _dialogCancellation?.Dispose();
        _dialogCancellation = null;
    }

    /// <summary>Takes the document the rich text canvas committed, whose state records the selection the commit carries, rather than the
    /// selection last reported, which may stand anywhere in the text typed since.</summary>
    /// <param name="document">The document the canvas committed.</param>
    /// <param name="selection">The selection the canvas held after the commit, in the offsets it reports its selection in, or null where it held none.</param>
    /// <param name="previousSelection">The selection the canvas held as the typing the commit carries began, which an undo of it puts back, or null where none began it.</param>
    /// <returns>A task that completes once the document is the composer's.</returns>
    internal Task TakeCanvasCommitAsync(ComposerDocument document, ComposerSelection? selection, ComposerSelection? previousSelection)
        => HandleDocumentChangedAsync(document, selection, previousSelection);

    /// <summary>Takes the document an editor's typing committed, whose state records the selection last reported and <paramref name="previousSelection"/>,
    /// where the typing began, so an undo of the typing puts the caret back where it was.</summary>
    /// <param name="document">The document the typing committed.</param>
    /// <param name="previousSelection">The selection the editor held as the typing began, or null where it held none.</param>
    /// <returns>A task that completes once the document is the composer's.</returns>
    internal Task TakeTypingAsync(ComposerDocument document, ComposerSelection? previousSelection)
        => HandleDocumentChangedAsync(document, _selection, previousSelection);

    private Task HandleDocumentChangedAsync(ComposerDocument document)
        => HandleDocumentChangedAsync(document, _selection);

    private Task HandleDocumentChangedAsync(ComposerDocument document, ComposerSelection? recordedSelection, ComposerSelection? previousSelection = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        RaiseChange(Sanitize(document), recordedSelection, previousSelection);
        StateHasChanged();

        return Task.CompletedTask;
    }

    private Task HandleRequestRenderAsync()
    {
        StateHasChanged();
        return Task.CompletedTask;
    }

    private void HandleRegionsChanged()
        => _ = InvokeAsync(StateHasChanged);

    private Task HandleSelectionChangedAsync(ComposerSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);

        if (selection == _selection)
        {
            return Task.CompletedTask;
        }

        _selection = selection;
        StateHasChanged();

        return Task.CompletedTask;
    }

    // The composer's own change goes on the history and, where it differs from the document bound, to the host, whose answer is awaited
    // with the changes raised since the last undo or redo.
    private void RaiseChange(ComposerDocument document, ComposerSelection? selection, ComposerSelection? previousSelection = null)
    {
        var documentBefore = CurrentDocument;
        Record(document, selection, previousSelection);

        if (document == Value)
        {
            return;
        }

        if (HoldAnswer() is { } hostAnswer)
        {
            hostAnswer.DocumentBeforeChanges ??= documentBefore;
            hostAnswer.LastChange = new ComposerHistoryState(document, selection) { PreviousSelection = previousSelection };

            if (!IsSameDocument(document, documentBefore))
            {
                hostAnswer.RecordedChanges++;
            }
        }

        TakeDocument(document);
    }

    // The document the host bound by the composer's render after its handlers completed becomes the composer's, and answers the changes they
    // were raised for. The last change's document lets them stand. The document before the first refuses them: they come off the history,
    // the state below them standing as an undo of them shows it, with nothing left to redo. Any other, as a host normalizing what it takes
    // binds, takes the place of the state the last change recorded, with its selections, so an undo of the change takes one step. An undo's
    // or a redo's document, answered by another, leaves the host's a state of its own, as any document the host binds is.
    private async Task TakeAnswerAsync(HostAnswer hostAnswer)
    {
        if (!ReferenceEquals(_hostAnswer, hostAnswer))
        {
            return;
        }

        _hostAnswer = null;

        if (hostAnswer.HasBound)
        {
            Value = hostAnswer.BoundDocument;
        }

        SanitizeValue();
        ReviseDocument();

        if (hostAnswer.LastChange is { } lastChange
            && !IsSameDocument(CurrentDocument, lastChange.Document)
            && IsSameDocument(_recordedDocument, lastChange.Document))
        {
            if (IsSameDocument(CurrentDocument, hostAnswer.DocumentBeforeChanges))
            {
                TakeOffRefusedChanges(hostAnswer.RecordedChanges);
            }
            else
            {
                TakeOffRecordedState();
                _history.Record(CurrentDocument, lastChange.Selection, lastChange.PreviousSelection);
                _recordedDocument = CurrentDocument;
            }
        }

        await RealignEditorAsync();
    }

    // The history's last state comes off it, leaving the state below it on top as it was recorded.
    private void TakeOffRecordedState()
    {
        if (_history.CanUndo)
        {
            _history.Undo();
        }
        else
        {
            _history.Clear();
        }
    }

    // The history's last states, as many as the refused changes recorded, are undone, the state below them taking the selection the undo
    // shows, and nothing is left to redo.
    private void TakeOffRefusedChanges(int recordedChanges)
    {
        ComposerHistoryState? restoredState = null;

        for (var undone = 0; undone < recordedChanges && _history.Undo() is { } belowState; undone++)
        {
            restoredState = belowState;
        }

        if (restoredState is not null)
        {
            _history.Record(restoredState.Document, restoredState.Selection);
        }
        else
        {
            _history.Clear();
            _history.Record(CurrentDocument);
        }

        _recordedDocument = CurrentDocument;
    }

    // Every state goes on the history through here, once the document the host bound since the history's last state is a state of its own.
    // A record of the document the change awaiting the host's answer raised is that change's state as the history now holds it.
    private void Record(ComposerDocument document, ComposerSelection? selection, ComposerSelection? previousSelection = null)
    {
        RecordBoundDocument();

        _history.Record(document, selection, previousSelection);
        _recordedDocument = document;

        if (_hostAnswer is { LastChange: { } lastChange } hostAnswer && IsSameDocument(document, lastChange.Document))
        {
            hostAnswer.LastChange = new ComposerHistoryState(document, selection) { PreviousSelection = previousSelection ?? lastChange.PreviousSelection };
        }
    }

    // A document the host bound since the history's last state becomes a state of its own, with no selection, since none was committed with
    // it, so an undo of the change recorded next, or an undo or a redo the reader asks for, goes back to the host's document. A history
    // holding a single state, as before anything is recorded, takes it in that state's place, so a host loading its document after the first
    // render adds no undo step.
    private void RecordBoundDocument()
    {
        if (!IsBoundDocumentStanding)
        {
            return;
        }

        if (!_history.CanUndo && !_history.CanRedo)
        {
            _history.Clear();
        }

        _history.Record(CurrentDocument);
        _recordedDocument = CurrentDocument;
    }

    // Whether the host bound a document other than the history's last state, which the next record or move of the history records first.
    private bool IsBoundDocumentStanding
        => _recordedDocument is { } recordedDocument && !IsSameDocument(CurrentDocument, recordedDocument);

    /// <summary>The provider of the suggestions the active editor offers, merging those of the plugins in play on it that are providers.</summary>
    internal CompositeSuggestionProvider? SuggestionProvider
        => _suggestionProvider;

    /// <summary>The plugins in play on the active editor whose labels the rich text canvas shows text by, in the order they're registered.</summary>
    internal IReadOnlyList<IComposerTextLabelPlugin> TextLabelPlugins
        => _textLabelPlugins;

    /// <summary>Whether a state is available to undo to, a document the host bound since the history's last state counting as one.</summary>
    internal bool CanUndo
        => _history.CanUndo || (IsBoundDocumentStanding && _history.CanRedo);

    /// <summary>Whether a state is available to redo to, which none is once the host bound a document since the history's last state.</summary>
    internal bool CanRedo
        => _history.CanRedo && !IsBoundDocumentStanding;

    private static bool IsSameDocument(ComposerDocument? document, ComposerDocument? otherDocument)
        => ComposerDocumentComparer.Instance.Equals(document, otherDocument);

    /// <summary>Sanitizes the document the host bound.</summary>
    private void SanitizeValue()
    {
        if (Value is null || Value == _sanitizedValue)
        {
            return;
        }

        var sanitizedValue = Sanitize(Value);
        _sanitizedValue = sanitizedValue;

        if (sanitizedValue != Value)
        {
            TakeDocument(sanitizedValue);
        }
    }

    // Every document crossing to the host is sanitized; only an HTML document carries markup.
    private ComposerDocument Sanitize(ComposerDocument document)
        => document.Format == ComposerDocumentFormat.Html
            ? document with { Content = SharedSanitizer.Sanitize(document.Content) }
            : document;

    private Task HandleUndoAsync()
    {
        RecordBoundDocument();

        return RestoreAsync(_history.Undo());
    }

    private Task HandleRedoAsync()
    {
        RecordBoundDocument();

        return RestoreAsync(_history.Redo());
    }

    // A state the history holds becomes the composer's, its document shown by an editor that can show it. Where the state records a
    // selection and the editor that showed it still shows it, that editor takes the focus with the selection put back, as a command run from
    // the toolbar gives it; a state without one leaves the focus where it was, since the editor has no caret to put back.
    private async Task RestoreAsync(ComposerHistoryState? restoredState)
    {
        if (restoredState is null)
        {
            return;
        }

        // The restored document is the history's top state before it goes to the host, so another document the host answers with, at once
        // or once its handler completes, is a state of its own.
        var editor = _activeEditor;
        var restoredDocument = Sanitize(restoredState.Document);
        _hostAnswer?.ForgetChanges();
        _recordedDocument = restoredDocument;
        TakeDocument(restoredDocument);

        await RealignEditorAsync();

        if (restoredState.Selection is { } restoredSelection)
        {
            _selection = restoredSelection;

            if (_activeEditor == editor)
            {
                _editorSelection?.Show(restoredSelection);
            }
        }

        StateHasChanged();
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Add("forma-composer")
            .Add("forma-composer-disabled", Disabled)
            .Add("forma-composer-readonly", ReadOnly)
            .Add("forma-composer-resizable", Options.IsResizable && !Disabled)
            .Add("forma-composer-maximized", _chrome.IsMaximized);
    }

    /// <inheritdoc />
    protected override ValueTask<bool> FocusControlAsync(bool preventScroll)
        => _focusEditorAsync is { } focusAsync ? focusAsync(preventScroll) : ValueTask.FromResult(false);

    /// <inheritdoc />
    protected override bool TryParseValueFromString(
        string? value,
        [MaybeNullWhen(false)] out ComposerDocument result,
        [NotNullWhen(false)] out string? validationErrorMessage)
    {
        if (string.IsNullOrEmpty(value))
        {
            result = new ComposerDocument(ComposerDocumentFormat.Html, string.Empty);
            validationErrorMessage = null;
            return true;
        }

        var newlineIndex = value.IndexOf('\n', StringComparison.Ordinal);

        if (newlineIndex < 0)
        {
            result = new ComposerDocument(ComposerDocumentFormat.Html, value);
            validationErrorMessage = null;
            return true;
        }

        var formatId = value[..newlineIndex].Trim();
        var content = value[(newlineIndex + 1)..];

        if (string.IsNullOrWhiteSpace(formatId))
        {
            result = new ComposerDocument(ComposerDocumentFormat.Html, content);
            validationErrorMessage = null;
            return true;
        }

        result = new ComposerDocument(new ComposerDocumentFormat(formatId), content);
        validationErrorMessage = null;
        return true;
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        _regionRegistry.Changed -= HandleRegionsChanged;

        await _inputRegistration.DisposeAsync();
        ClearDialog();
        await _assetLoader.DisposeAsync();
        await _ownPlugins.DisposeAsync();
        await base.DisposeAsyncCore();
    }

    /// <summary>The host's sanitizer, keeping the text it sanitized last with the result and answering either with that result, so a document the canvas commits, and commits again unchanged, is sanitized once as it becomes the composer's document and the host's bound value.</summary>
    private sealed class DocumentSanitizer(IHtmlSanitizer sanitizer) : IHtmlSanitizer
    {
        private string? _html;
        private string? _sanitizedHtml;

        /// <inheritdoc />
        public IMarkupPolicy MarkupPolicy
            => sanitizer.MarkupPolicy;

        /// <inheritdoc />
        public string Sanitize(string html)
        {
            if (_sanitizedHtml is null || (!ReferenceEquals(html, _html) && !ReferenceEquals(html, _sanitizedHtml)))
            {
                _sanitizedHtml = sanitizer.Sanitize(html);
                _html = html;
            }

            return _sanitizedHtml;
        }
    }

    /// <summary>The focus of the editor in the surface, joined to the composer until the editor leaves.</summary>
    private sealed class FocusRegistration(FormaComposer composer, Func<bool, ValueTask<bool>> focusAsync) : IDisposable
    {
        public void Dispose()
        {
            if (composer._focusEditorAsync == focusAsync)
            {
                composer._focusEditorAsync = null;
            }
        }
    }

    /// <summary>The selection of the editor in the surface, joined to the composer until the editor leaves.</summary>
    private sealed class SelectionRegistration(FormaComposer composer, IEditorSelection editorSelection) : IDisposable
    {
        public void Dispose()
        {
            if (composer._editorSelection == editorSelection)
            {
                composer._editorSelection = null;
            }
        }
    }

    /// <summary>The selection the editor held as a dialog opened, and the revision of the document it was taken in.</summary>
    private readonly record struct DialogSelection(ComposerSelection Selection, int Revision);

    /// <summary>The host's answer the composer awaits to the documents it raised: the handlers still running, the composer's document
    /// meanwhile, the changes raised since the last undo or redo, and the document the host bound last.</summary>
    private sealed class HostAnswer
    {
        /// <summary>How many of the host's handlers the composer started that haven't completed.</summary>
        public int RunningHandlers { get; set; }

        /// <summary>The document the composer raised last, which it shows and records whatever the host binds meanwhile.</summary>
        public ComposerDocument? HeldDocument { get; set; }

        /// <summary>Whether the answer is taken once the composer has rendered after the host's handlers completed.</summary>
        public bool IsDueAfterRender { get; set; }

        /// <summary>Whether the composer began a render since the answer became due.</summary>
        public bool IsRenderedSinceDue { get; set; }

        /// <summary>The document the composer held before the first of the changes, or null where none was raised.</summary>
        public ComposerDocument? DocumentBeforeChanges { get; set; }

        /// <summary>The last change's state, as the history holds it, or null where none was raised.</summary>
        public ComposerHistoryState? LastChange { get; set; }

        /// <summary>How many states the changes put on the history.</summary>
        public int RecordedChanges { get; set; }

        /// <summary>Whether the host bound a document while its handlers ran.</summary>
        public bool HasBound { get; private set; }

        /// <summary>The document the host bound last.</summary>
        public ComposerDocument? BoundDocument { get; private set; }

        /// <summary>Takes a document the host bound.</summary>
        public void Bind(ComposerDocument? document)
        {
            BoundDocument = document;
            HasBound = true;
        }

        /// <summary>Drops the changes, which an undo or a redo leaves answered by nothing the host binds.</summary>
        public void ForgetChanges()
        {
            DocumentBeforeChanges = null;
            LastChange = null;
            RecordedChanges = 0;
        }
    }

    /// <summary>The edits of the editor in the surface, joined to the composer until the editor leaves.</summary>
    private sealed class EditsRegistration(FormaComposer composer, Func<Task<bool>> settleEditsAsync) : IDisposable
    {
        public void Dispose()
        {
            if (composer._settleEditorEditsAsync == settleEditsAsync)
            {
                composer._settleEditorEditsAsync = null;
            }
        }
    }
}
