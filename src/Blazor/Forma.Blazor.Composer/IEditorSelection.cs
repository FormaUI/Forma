namespace Forma.Blazor.Components.Composer;

using Forma.Framework.Composer.Editing;

using Microsoft.AspNetCore.Components;

/// <summary>The selection of the editor in a composer's surface, which the composer freezes while a plugin's dialog is open, shows as its history restores a state, and gives the focus to once a dialog's insertion has gone in.</summary>
internal interface IEditorSelection
{
    /// <summary>Freezes the editor's selection, so the selection a dialog's own controls take doesn't move it, and answers it, where null means the editor holds none.</summary>
    Task<ComposerSelection?> FreezeAsync();

    /// <summary>Releases the selection <see cref="FreezeAsync"/> froze, so the editor's edits go where its reader's selection stands again.</summary>
    Task ReleaseAsync();

    /// <summary>Gives the editor the focus with its selection at <paramref name="selection"/> as it shows the document the composer now holds, so the reader's next keystroke lands there.</summary>
    void Show(ComposerSelection selection);

    /// <summary>Gives the editor the focus once it has rendered, with the selection its last edit left, so the reader types on where an insertion went.</summary>
    void Focus();

    /// <summary>The element the reader types into, which a closing dialog hands the focus to.</summary>
    ElementReference Element { get; }
}
