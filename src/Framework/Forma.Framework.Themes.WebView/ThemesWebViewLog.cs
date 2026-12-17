namespace Forma.Framework.Themes.WebView;

using Microsoft.Extensions.Logging;

/// <summary>The messages the web view half of the theme system writes for what it absorbs.</summary>
internal static partial class ThemesWebViewLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "The application's theme store failed to read, so the application starts in the default choice.")]
    public static partial void StoreReadFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The application's theme store failed to keep a choice, which stays accepted; the next switch writes the store again.")]
    public static partial void StoreWriteFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A web view runs no script as each document is created, so it draws the host page's default theme until the application's next switch.")]
    public static partial void DocumentStartScriptsMissing(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A web view failed to add the script naming the theme choice in force, so a document it opened since drew the host page's default; the next choice adds its own.")]
    public static partial void DocumentStartScriptNotAdded(ILogger logger, Exception exception);
}
