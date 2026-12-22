namespace Forma.Framework.Composer.Editing;

using System.Diagnostics.CodeAnalysis;

/// <summary>Text to put into the document at the selection the editor held as the dialog opened.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed record TextInsertion : ComposerInsertion
{
    /// <summary>The text to put into the document.</summary>
    public required string Text { get; init; }
}
