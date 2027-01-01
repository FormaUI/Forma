namespace Forma.Blazor.Components.Files;

using Microsoft.Extensions.Logging;

/// <summary>The messages the file picker writes for what it refuses and what it recovers.</summary>
internal static partial class FilePickerLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "A file the browser chose in {RuntimeId} carries no name, no type or a size no file has, and was left out.")]
    public static partial void FileRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The connection came back before the browser answered the set-up of the file input in {RuntimeId}, so the picker made the input anew.")]
    public static partial void InputRemade(ILogger logger, Guid runtimeId);
}
