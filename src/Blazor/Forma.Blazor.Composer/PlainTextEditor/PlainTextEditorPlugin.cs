namespace Forma.Blazor.Components.Composer.PlainTextEditor;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Composer.Assets;
using Forma.Framework.Composer.Documents;
using Forma.Framework.Composer.Editing;
using Forma.Framework.Composer.Plugins;
using Forma.Framework.Icons;

/// <summary>The editor plugin that authors plain text, and the editor a composer falls back to.</summary>
public sealed class PlainTextEditorPlugin : IComposerEditorPlugin
{
    private Func<ComposerInsertion, Task<bool>>? _insertAsync;

    /// <inheritdoc />
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type EditorComponent
        => typeof(FormaPlainTextEditor);

    /// <inheritdoc />
    public ComposerDocumentFormat Format
        => ComposerDocumentFormat.PlainText;

    /// <inheritdoc />
    public Icon Icon
        => Glyph.FileText;

    /// <inheritdoc />
    public string Id
        => "plain-text";

    /// <inheritdoc />
    public string Title
        => "Plain Text";

    /// <inheritdoc />
    public ValueTask<bool> IsAvailableAsync(CancellationToken cancellationToken = default)
        => ValueTask.FromResult(true);

    /// <inheritdoc />
    public async ValueTask<bool> TryInsertAsync(ComposerInsertion insertion, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(insertion);

        // Without an editor joined, nothing takes the insertion.
        return _insertAsync is { } insertAsync && await insertAsync(insertion);
    }

    /// <summary>Takes the editor in the surface, which <paramref name="insertAsync"/> puts each insertion the plugin is given into, answering whether it did, so the plugin answers an insertion once the editor has run it.</summary>
    /// <remarks>The editor answers for each kind of insertion, refusing a kind it doesn't take.</remarks>
    /// <returns>The registration, which takes the editor out as it is disposed.</returns>
    public IDisposable JoinInsertions(Func<ComposerInsertion, Task<bool>> insertAsync)
    {
        ArgumentNullException.ThrowIfNull(insertAsync);

        _insertAsync = insertAsync;

        return new InsertionsRegistration(this, insertAsync);
    }

    /// <summary>The editor in the surface, joined to the plugin until the editor leaves.</summary>
    private sealed class InsertionsRegistration(PlainTextEditorPlugin editor, Func<ComposerInsertion, Task<bool>> insertAsync) : IDisposable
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
