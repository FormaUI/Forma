namespace Forma.Blazor.Components;

using Microsoft.Extensions.Logging;

/// <summary>The messages a component writes for what it refuses while it is disabled or read-only.</summary>
internal static partial class DisableableLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "An event the browser sent {RuntimeId} while it is disabled or read-only was refused.")]
    public static partial void EventRefused(ILogger logger, Guid runtimeId);
}
