namespace Forma.Blazor.Components.Files;

using Microsoft.Extensions.Logging;

/// <summary>The messages the file viewer writes for the failures it absorbs.</summary>
internal static partial class FileViewerLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "A resource provider failed resolving the resource of the file viewer {RuntimeId}, which shows it as a file with no preview.")]
    public static partial void ResolveFailed(ILogger logger, Exception exception, Guid runtimeId);
}
