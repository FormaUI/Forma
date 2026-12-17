namespace Forma.Framework.Browser.Maui;

using Microsoft.Extensions.Logging;

/// <summary>The messages the MAUI integration writes for what the platform couldn't do.</summary>
internal static partial class MauiLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The platform's share sheet couldn't take the file {Name}, which was left unsaved.")]
    public static partial void SaveFailed(ILogger logger, Exception exception, string name);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The platform's share sheet couldn't take an address, which was left unshared.")]
    public static partial void ShareFailed(ILogger logger, Exception exception);
}
