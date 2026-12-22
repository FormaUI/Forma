namespace Forma.Blazor.Components.Composer.RichTextEditor;

using System.Diagnostics.CodeAnalysis;

using Forma.Blazor.Components.Composer.RichTextEditor.Plugins;
using Forma.Framework.Composer.Assets;
using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Icons;

/// <summary>The visual rich text editor for FormaComposer.</summary>
public sealed class RichTextEditorPlugin : IComposerEditorPlugin
{
    /// <summary>The identifier for the rich text editor plugin.</summary>
    public const string EditorId = "rich-text";

    private Func<ComposerInsertion, Task<bool>>? _insertAsync;

    /// <summary>Raised when a plugin requests execution of a rich text command on the active canvas, with the text or number it takes.</summary>
    public event Action<string, object?>? CommandRequested;

    /// <summary>Raised when a plugin requests opening the link or anchor dialog.</summary>
    public event Action<bool>? LinkDialogRequested;

    /// <summary>Raised when a plugin requests opening the table creation dialog.</summary>
    public event Action? TableDialogRequested;

    /// <summary>Raised when a plugin requests opening the video dialog.</summary>
    public event Action? VideoDialogRequested;

    /// <summary>Raised when a plugin requests opening the image insertion dialog.</summary>
    public event Action? ImageDialogRequested;

    /// <summary>Raised when a plugin requests opening the embed dialog.</summary>
    public event Action? EmbedDialogRequested;

    /// <inheritdoc />
    public string Id => EditorId;

    /// <inheritdoc />
    public string Title => "Rich Text";

    /// <inheritdoc />
    public Icon Icon => Glyph.Edit;

    /// <inheritdoc />
    public ComposerDocumentFormat Format => ComposerDocumentFormat.Html;

    /// <inheritdoc />
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type EditorComponent => typeof(FormaRichTextEditor);

    /// <inheritdoc />
    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    /// <inheritdoc />
    public async ValueTask<bool> TryInsertAsync(ComposerInsertion insertion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(insertion);

        // Without a canvas joined, nothing takes the insertion.
        return _insertAsync is { } insertAsync && await insertAsync(insertion);
    }

    /// <summary>Takes the canvas in the surface, which <paramref name="insertAsync"/> puts each insertion the plugin is given into, answering whether it did, so the plugin answers an insertion once the canvas has run it.</summary>
    /// <remarks>The canvas answers for each kind of insertion, refusing a kind it doesn't take.</remarks>
    /// <returns>The registration, which takes the canvas out as it is disposed.</returns>
    public IDisposable JoinInsertions(Func<ComposerInsertion, Task<bool>> insertAsync)
    {
        ArgumentNullException.ThrowIfNull(insertAsync);

        _insertAsync = insertAsync;

        return new InsertionsRegistration(this, insertAsync);
    }

    /// <summary>Requests execution of a rich text command on the active canvas, with the text it takes.</summary>
    public void RequestCommand(string command, string? value = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        CommandRequested?.Invoke(command, value);
    }

    /// <summary>Requests execution of a rich text command on the active canvas, with the number it takes.</summary>
    public void RequestCommand(string command, int value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        CommandRequested?.Invoke(command, value);
    }

    /// <summary>Requests opening the link or anchor dialog.</summary>
    public void RequestLinkDialog(bool isAnchor = false)
        => LinkDialogRequested?.Invoke(isAnchor);

    /// <summary>Requests opening the table creation dialog.</summary>
    public void RequestTableDialog()
        => TableDialogRequested?.Invoke();

    /// <summary>Requests opening the video dialog.</summary>
    public void RequestVideoDialog()
        => VideoDialogRequested?.Invoke();

    /// <summary>Requests opening the image insertion dialog.</summary>
    public void RequestImageDialog()
        => ImageDialogRequested?.Invoke();

    /// <summary>Requests opening the embed insertion dialog.</summary>
    public void RequestEmbedDialog()
        => EmbedDialogRequested?.Invoke();

    /// <summary>The canvas in the surface, joined to the plugin until the canvas leaves.</summary>
    private sealed class InsertionsRegistration(RichTextEditorPlugin editor, Func<ComposerInsertion, Task<bool>> insertAsync) : IDisposable
    {
        public void Dispose()
        {
            if (editor._insertAsync == insertAsync)
            {
                editor._insertAsync = null;
            }
        }
    }
}
