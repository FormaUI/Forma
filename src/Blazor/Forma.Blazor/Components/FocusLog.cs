namespace Forma.Blazor.Components;

using Microsoft.Extensions.Logging;

/// <summary>The messages a component writes for a focus it asked for that the browser couldn't confirm.</summary>
internal static partial class FocusLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "The focus {RuntimeId} asked for was cut short by a dropped connection, which may have left it moved, and isn't asked again.")]
    public static partial void FocusCutShort(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The circuit dropped while {RuntimeId} asked for the focus.")]
    public static partial void CircuitDroppedWhileFocusing(ILogger logger, Guid runtimeId);
}
