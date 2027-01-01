namespace Forma.Blazor.Components.Files;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop;
using Forma.Framework.Browser.Interop.Behaviors;
using Forma.Framework.Css;
using Forma.Framework.Files;
using Forma.Framework.Input.Interop;
using Forma.Framework.Resources;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

/// <summary>A drop zone and file picker that validates a selection and hands the accepted files to the host.</summary>
public sealed partial class FormaFilePicker : FormaElementBase
{
    private const string DraggingClass = "forma-file-picker-dragging";
    private const string DropAction = "file-picker.drop";

    private const string HeirAttribute = "data-focus-heir";

    // The file input carries the mark, so a focus it held as it was made anew goes to the new one.
    private static readonly FocusInteractionOptions RecoveryOptions = new() { HeirAttribute = HeirAttribute };

    /// <summary>The files the picker accepts.</summary>
    [Parameter] public FilePickerOptions Options { get; set; } = FilePickerOptions.Default;

    /// <summary>The callback invoked with the files a selection rejected, each with its reason.</summary>
    [Parameter] public EventCallback<IReadOnlyList<RejectedFile>> OnFilesRejected { get; set; }

    /// <summary>The callback invoked with the files that passed validation.</summary>
    [Parameter, EditorRequired] public EventCallback<IReadOnlyList<IBrowserFile>> OnFilesSelected { get; set; }

    /// <summary>The text of the drop zone, which is also the input's accessible name.</summary>
    [Parameter] public string? Prompt { get; set; }

    /// <summary>The text of the drop zone under a coarse pointer, where nothing can be dropped, which is also the input's accessible name there.</summary>
    [Parameter] public string? TouchPrompt { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    private bool _isAttached;

    private bool _isAttaching;

    // The file input's generation, which moves on to make the input anew.
    private int _inputGeneration;

    // Whether the current input has handed a choice over, which shows its listener is there, and whose files read through it.
    private bool _hasInputChanged;

    // An input whose set-up was cut short while the picker attached, made anew once the hand-off of its focus is there.
    private bool _isInputRemakePending;

    private bool _isClearPending;

    private ElementReference _dropZoneElement;

    private bool _isBusy;

    private FileDropZone _fileDropZone = default!;

    private DomInteraction<FocusInteractionOptions>? _focusRecovery;

    private readonly List<RejectedFile> _rejections = [];

    // The size limit the refusals shown were judged against.
    private long _judgedMaxFileSize;

    private string EffectivePrompt
        => Prompt ?? L["Drop files here or click to browse"];

    private string EffectiveTouchPrompt
        => TouchPrompt ?? L["Tap to choose files"];

    // A static render hands the files to no one, so its input takes none.
    private bool IsInputDisabled
        => _isBusy || !RendererInfo.IsInteractive;

    // Blazor's file input, made anew under the next generation where a dropped connection cut its set-up short, and marked as the heir
    // the focus it held goes to.
    private RenderFragment FileInput
        => builder =>
        {
            builder.OpenComponent<FilePickerInput>(0);
            builder.SetKey(_inputGeneration);
            builder.AddComponentParameter(1, "class", "forma-file-picker-input");
            builder.AddComponentParameter(2, "accept", Options.Accept);
            builder.AddComponentParameter(3, "multiple", Options.AllowMultipleFiles);
            builder.AddComponentParameter(4, "disabled", IsInputDisabled);
            builder.AddComponentParameter(5, HeirAttribute, true);
            builder.AddComponentParameter(6, nameof(FilePickerInput.OnChange), EventCallback.Factory.Create<InputFileChangeEventArgs>(this, HandleChangeAsync));
            builder.AddComponentParameter(7, nameof(FilePickerInput.OnSetUpCutShort), EventCallback.Factory.Create(this, HandleInputSetUpCutShort));
            builder.CloseComponent();
        };

    /// <inheritdoc />
    protected override void OnInitialized()
        => _fileDropZone = new FileDropZone(Context.JS);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Options);

        if (Options.MaxFileSize is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Options), Options.MaxFileSize, "MaxFileSize must be greater than zero.");
        }

        if (Options.MaxFiles is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(Options), Options.MaxFiles, "MaxFiles must be greater than zero.");
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_isAttached)
        {
            // Claimed before the await, so a render arriving mid-call attaches no second drop zone.
            _isAttached = true;
            _isAttaching = true;

            try
            {
                // The drop is a route the script declares itself, so the host's policy reaches the router before it does.
                await InputRouter.ConfigureAsync();
                _isAttached = await _fileDropZone.AttachAsync(_dropZoneElement, DropAction, DraggingClass);

                // The focus hand-off stands before the input is made anew, which waits for it.
                if (firstRender)
                {
                    _focusRecovery = await Context.DomEngine.GetElement(_dropZoneElement).Focus.AttachAsync(RecoveryOptions);
                }
            }
            finally
            {
                _isAttaching = false;
            }

            if (_isInputRemakePending && !IsDisposed)
            {
                RemakeInput();
                StateHasChanged();
            }
        }

        // A clear asked for before the script attached waits for it, so a file chosen as the page loads is still let go of.
        if (_isClearPending && _fileDropZone.IsAttached)
        {
            _isClearPending = !await _fileDropZone.ClearAsync();
        }
    }

    // A drop bypasses the browse dialog's own Accept filter, so every file is matched here.
    private static bool MatchesAccept(string accept, IBrowserFile file)
    {
        foreach (var pattern in accept.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var matches = pattern switch
            {
                _ when pattern.StartsWith('.', StringComparison.Ordinal) => file.Name.EndsWith(pattern, StringComparison.OrdinalIgnoreCase),
                _ when pattern.EndsWith("/*", StringComparison.Ordinal) => file.ContentType.StartsWith(pattern[..^1], StringComparison.OrdinalIgnoreCase),
                _ => string.Equals(pattern, file.ContentType, StringComparison.OrdinalIgnoreCase)
            };

            if (matches)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Clears the files chosen and the refusals shown, so the same file chosen again is taken again.</summary>
    public async Task ClearAsync()
    {
        if (IsDisposed)
        {
            return;
        }

        _rejections.Clear();
        _isClearPending = !await _fileDropZone.ClearAsync();
        StateHasChanged();
    }

    // A set-up cut short is made again by making the input anew, unless the input has handed a choice over, which its listener made.
    private void HandleInputSetUpCutShort()
    {
        if (_hasInputChanged)
        {
            return;
        }

        if (_isAttaching)
        {
            _isInputRemakePending = true;
        }
        else
        {
            RemakeInput();
        }
    }

    private void RemakeInput()
    {
        _isInputRemakePending = false;
        _hasInputChanged = false;
        _inputGeneration++;
        FilePickerLog.InputRemade(Context.Logger, Context.RuntimeId);
    }

    private async Task HandleChangeAsync(InputFileChangeEventArgs args)
    {
        _hasInputChanged = true;

        // A choice made after a clear still waiting on the script is the one the input keeps.
        _isClearPending = false;
        _rejections.Clear();

        if (args.FileCount == 0)
        {
            return;
        }

        _isBusy = true;

        try
        {
            var files = args.GetMultipleFiles(args.FileCount);
            var effectiveMax = Options.AllowMultipleFiles ? Options.MaxFiles : 1;
            var acceptedFiles = new List<IBrowserFile>();
            var rejectedFiles = new List<RejectedFile>();

            foreach (var file in files)
            {
                // A file the browser describes with no name, no type or a size no file has is one no host can read, so it is left out.
                if (file.Name is null || file.ContentType is null || file.Size < 0)
                {
                    FilePickerLog.FileRefused(Context.Logger, Context.RuntimeId);
                    continue;
                }

                var reason = GetRejection(file, acceptedFiles.Count, effectiveMax);

                if (reason is { } rejectionReason)
                {
                    rejectedFiles.Add(new RejectedFile(file.Name, rejectionReason));
                }
                else
                {
                    acceptedFiles.Add(file);
                }
            }

            if (rejectedFiles.Count > 0)
            {
                _judgedMaxFileSize = Options.MaxFileSize ?? 0;
                _rejections.AddRange(rejectedFiles);
                await OnFilesRejected.InvokeAsync(rejectedFiles);
            }

            if (acceptedFiles.Count > 0)
            {
                await OnFilesSelected.InvokeAsync(acceptedFiles);
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    private FileRejectionReason? GetRejection(IBrowserFile file, int acceptedCount, int? effectiveMax)
    {
        if (effectiveMax is { } cap && acceptedCount >= cap)
        {
            return FileRejectionReason.TooManyFiles;
        }

        if (!string.IsNullOrEmpty(Options.Accept) && !MatchesAccept(Options.Accept, file))
        {
            return FileRejectionReason.DisallowedType;
        }

        if (Options.MaxFileSize is { } max && file.Size > max)
        {
            return FileRejectionReason.TooLarge;
        }

        return null;
    }

    private string GetRejectionText(RejectedFile rejection)
    {
        var name = rejection.Name;

        return rejection.Reason switch
        {
            FileRejectionReason.DisallowedType => L["\"{Name}\" isn't an accepted file type.", name],
            FileRejectionReason.TooLarge => L["\"{Name}\" is larger than {Size}.", name, ResourceFormatter.FromByteCount(_judgedMaxFileSize, Context.CultureState.Culture)],
            FileRejectionReason.TooManyFiles => L["\"{Name}\" wasn't included \u2014 too many files at once.", name],
            _ => name
        };
    }

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-file-picker");

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _fileDropZone.DisposeAsync();

        if (_focusRecovery is not null)
        {
            await _focusRecovery.DisposeAsync();
        }

        await base.DisposeAsyncCore();
    }
}
