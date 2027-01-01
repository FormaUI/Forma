namespace Forma.Framework.Input.Interop;

using Microsoft.Extensions.Logging;

/// <summary>The messages an input scope and the router write for the failures they absorb.</summary>
internal static partial class InputInteropLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "The circuit dropped while calling {Identifier} on the input scope of {RuntimeId}.")]
    public static partial void CircuitDroppedWhileCalling(ILogger logger, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The call to {Identifier} on the input scope of {RuntimeId} was canceled.")]
    public static partial void CallCanceled(ILogger logger, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The call to {Identifier} on the input scope of {RuntimeId} was cut short by a dropped connection, and is made again.")]
    public static partial void CallCutShort(ILogger logger, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Identifier} on the input scope of {RuntimeId} threw.")]
    public static partial void ScriptThrewWhileCalling(ILogger logger, Exception exception, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The circuit dropped while sending the host's input policy or routes through {Identifier} for {RuntimeId}.")]
    public static partial void CircuitDroppedWhileConfiguring(ILogger logger, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending the host's input policy or routes through {Identifier} for {RuntimeId} was canceled.")]
    public static partial void ConfigurationCanceled(ILogger logger, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Identifier}, which takes the host's input policy or routes, threw for {RuntimeId}, or the page doesn't publish it.")]
    public static partial void ScriptThrewWhileConfiguring(ILogger logger, Exception exception, string identifier, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "An action the browser sent an input scope of {RuntimeId} names no route of the scope's or carries an input that can't be read, and was refused.")]
    public static partial void ActionRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A dismissal the browser sent an input scope of {RuntimeId} names a behavior or a reason the router doesn't have, and was refused.")]
    public static partial void DismissalRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "An action the browser sent the host's routes on {RuntimeId} names no host route or carries an input that can't be read, and was refused.")]
    public static partial void HostActionRefused(ILogger logger, Guid runtimeId);
}
