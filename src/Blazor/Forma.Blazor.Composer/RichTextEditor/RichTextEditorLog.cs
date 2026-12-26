namespace Forma.Blazor.Components.Composer.RichTextEditor;

using Microsoft.Extensions.Logging;

/// <summary>The messages the rich text editor logs.</summary>
internal static partial class RichTextEditorLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "What the {Kind} the reader reopened holds was lost on its way to {RuntimeId}, and its dialog stayed closed.")]
    public static partial void ActivationLost(ILogger logger, Exception exception, string kind, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "What the browser sent {RuntimeId} for the {Kind} the reader reopened isn't what its dialog takes, and its dialog stayed closed.")]
    public static partial void ActivationRefused(ILogger logger, Exception? exception, string kind, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The markup a paste or a drop brought was lost on its way to {RuntimeId}, and went in nowhere.")]
    public static partial void MarkupLost(ILogger logger, Exception exception, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The markup a paste or a drop brought {RuntimeId} is longer than its composer reads or keeps, or isn't a text, and was refused.")]
    public static partial void MarkupRefused(ILogger logger, Exception? exception, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The markup a paste or a drop brought reached {RuntimeId} once it was disposed, and went in nowhere.")]
    public static partial void MarkupUnplaced(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The markup a paste or a drop brought {RuntimeId} went in nowhere, since its editor stands in no composer.")]
    public static partial void MarkupUncomposed(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A selection the browser reported to {RuntimeId} carries no list of styles or a style that is none, and was refused.")]
    public static partial void SelectionRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "An ask for text labels the browser sent {RuntimeId} names a plugin not in play on its editor, or texts that are none, and was refused.")]
    public static partial void TextLabelsRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A match of text labels the browser answered {RuntimeId} names a plugin not in play on its editor, or texts that are none, and was refused.")]
    public static partial void TextLabelMatchRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The command {Command} wasn't run for {RuntimeId}, since its canvas isn't attached.")]
    public static partial void CommandNotRun(ILogger logger, string command, Guid runtimeId);
}
