namespace Forma.Blazor.Components.Menus;

using Microsoft.Extensions.Logging;

/// <summary>The messages the share menu writes for the shares and the account connections it reports as failed.</summary>
internal static partial class ShareMenuLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The share target {TargetId} failed sharing the item of the share menu {RuntimeId}, which reports it in the menu.")]
    public static partial void ShareFailed(ILogger logger, Exception exception, string targetId, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The share target {TargetId} threw an unexpected exception sharing the item of the share menu {RuntimeId}, which reports it in the menu.")]
    public static partial void ShareThrew(ILogger logger, Exception exception, string targetId, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The share connections failed connecting an account for the share target {TargetId} of the share menu {RuntimeId}, which reports it in the menu.")]
    public static partial void ConnectFailed(ILogger logger, Exception exception, string targetId, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The share connections threw an unexpected exception connecting an account for the share target {TargetId} of the share menu {RuntimeId}, which reports it in the menu.")]
    public static partial void ConnectThrew(ILogger logger, Exception exception, string targetId, Guid runtimeId);
}
