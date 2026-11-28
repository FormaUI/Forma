namespace Forma.Framework.Coordination.Blazor.WebView;

using Microsoft.Extensions.Logging;

/// <summary>The messages a web view's follower writes for the failures it absorbs.</summary>
internal static partial class CoordinationWebViewLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "A web view left the application's coordinator, since its UI thread no longer takes work.")]
    public static partial void ThreadStopped(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A web view left the application's coordinator, since its document couldn't follow {Value}.")]
    public static partial void DocumentDidNotFollow(ILogger logger, object value);
}
