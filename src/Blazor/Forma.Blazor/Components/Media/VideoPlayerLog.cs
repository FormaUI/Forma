namespace Forma.Blazor.Components.Media;

using Microsoft.Extensions.Logging;

/// <summary>The messages the video player writes for the failures it absorbs.</summary>
internal static partial class VideoPlayerLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "A player provider failed resolving the video of the player {RuntimeId}, which shows the video unavailable.")]
    public static partial void ResolveFailed(ILogger logger, Exception exception, Guid runtimeId);
}
