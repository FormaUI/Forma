namespace Forma.Blazor.Components.Composer;

using Forma.Framework.Composer.Editing;

/// <summary>The selection of the editor in a composer's surface, which the composer freezes while a plugin's dialog is open and shows as its history restores a state.</summary>
internal interface IEditorSelection
{
    /// <summary>Freezes the editor's selection, so the selection a dialog's own controls take doesn't move it, and answers it, where null means the editor holds none.</summary>
    Task<ComposerSelection?> FreezeAsync();

    /// <summary>Releases the selection <see cref="FreezeAsync"/> froze, so the editor's edits go where its reader's selection stands again.</summary>
    Task ReleaseAsync();

    /// <summary>Puts the editor's selection at <paramref name="selection"/> as it shows the document the composer now holds.</summary>
    void Show(ComposerSelection selection);
}
