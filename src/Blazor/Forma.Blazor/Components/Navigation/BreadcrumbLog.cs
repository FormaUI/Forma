namespace Forma.Blazor.Components.Navigation;

using Microsoft.Extensions.Logging;

/// <summary>The messages the breadcrumb writes for what it refuses.</summary>
internal static partial class BreadcrumbLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "A drop the browser reported to {RuntimeId} names no segment of the trail, and was refused.")]
    public static partial void DropRefused(ILogger logger, Guid runtimeId);
}
