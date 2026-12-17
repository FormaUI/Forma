namespace Forma.Blazor.Components.Menus;

using Microsoft.Extensions.Logging;

/// <summary>The messages the share menu writes for the shares it reports as failed.</summary>
internal static partial class ShareMenuLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The share target {TargetId} failed sharing the item of the share menu {RuntimeId}, which reports it in the menu.")]
    public static partial void ShareFailed(ILogger logger, Exception exception, string targetId, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The share target {TargetId} threw an unexpected exception sharing the item of the share menu {RuntimeId}, which reports it in the menu.")]
    public static partial void ShareThrew(ILogger logger, Exception exception, string targetId, Guid runtimeId);
}
