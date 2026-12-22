namespace Forma.Blazor.Components.Composer;

using Forma.Framework.Composer.Documents;

using Microsoft.Extensions.Logging;

/// <summary>The messages the composer logs.</summary>
internal static partial class ComposerLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "The command {Command} wasn't run for {RuntimeId}, since the editor didn't settle the reader's edits.")]
    public static partial void CommandNotRun(ILogger logger, string command, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The command {Command} run for {RuntimeId} isn't claimed by the composer or a plugin in play.")]
    public static partial void CommandUnclaimed(ILogger logger, string command, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The view {View} wasn't shown for {RuntimeId}, since the editor didn't settle the reader's edits.")]
    public static partial void ViewNotShown(ILogger logger, string view, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The editor {Editor} wasn't switched to for {RuntimeId}, since the editor didn't settle the reader's edits.")]
    public static partial void EditorNotSwitched(ILogger logger, string editor, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The editor {Editor} wasn't switched to for {RuntimeId}, since the document couldn't be converted from {Format} to {TargetFormat}.")]
    public static partial void DocumentNotConverted(ILogger logger, string editor, ComposerDocumentFormat format, ComposerDocumentFormat targetFormat, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "An insertion wasn't put into the document of {RuntimeId}, since the document was replaced after its dialog opened.")]
    public static partial void InsertionRefused(ILogger logger, Guid runtimeId);
}
