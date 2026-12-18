namespace Forma.Blazor.Components.Composer.Plugins;

using Microsoft.Extensions.Logging;

/// <summary>The messages the explorer plugin writes for the failures it absorbs.</summary>
internal static partial class ExplorerPluginLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "The catalog provider failed reading the folders of the explorer dialog {RuntimeId}, which shows no folders.")]
    public static partial void FoldersFailed(ILogger logger, Exception exception, Guid runtimeId);
}
