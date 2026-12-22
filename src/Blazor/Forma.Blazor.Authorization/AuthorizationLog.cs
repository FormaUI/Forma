namespace Forma.Blazor.Components.Authorization;

using Microsoft.Extensions.Logging;

/// <summary>The messages the route view logs.</summary>
internal static partial class AuthorizationLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "An authorization attempt of {RuntimeId} that could no longer commit, superseded, overtaken by a change of the authentication context or ended after disposal, failed, and changed nothing on screen.")]
    public static partial void EndedAttemptFailed(ILogger logger, Exception exception, Guid runtimeId);
}
