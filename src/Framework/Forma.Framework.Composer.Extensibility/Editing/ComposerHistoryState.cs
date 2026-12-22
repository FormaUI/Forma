namespace Forma.Framework.Composer.Editing;

using Forma.Framework.Composer.Documents;

/// <summary>A state of the composer's history: the document, with the selection recorded with it.</summary>
/// <param name="Document">The document the state holds.</param>
/// <param name="Selection">The selection recorded with the document, where null records none.</param>
public sealed record ComposerHistoryState(ComposerDocument Document, ComposerSelection? Selection);
