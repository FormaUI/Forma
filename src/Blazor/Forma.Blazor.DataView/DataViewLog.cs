namespace Forma.Blazor.Components.DataView;

using Microsoft.Extensions.Logging;

/// <summary>The messages the data view logs.</summary>
internal static partial class DataViewLog
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "The range a selection gesture spanned was lost on its way to {RuntimeId} and not selected.")]
    public static partial void RangeLost(ILogger logger, Exception exception, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Error, Message = "The source of {RuntimeId} failed to load its items, which the data view shows couldn't be loaded until a refresh asks again.")]
    public static partial void LoadFailed(ILogger logger, Exception exception, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A page appended to {RuntimeId} failed to load and is offered again.")]
    public static partial void AppendFailed(ILogger logger, Exception exception, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A selection gesture the browser sent {RuntimeId} carries no range, or reaches a position below the first, and was refused.")]
    public static partial void RangeRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A move the browser sent {RuntimeId} names no way to select, or an anchor below the first position, and moves the focus alone.")]
    public static partial void SeekRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A column count the browser reported to {RuntimeId} isn't one cards can be laid out in, and was refused.")]
    public static partial void ColumnsRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A column fit the browser reported to {RuntimeId} names no column or carries a width no table or column can take, and was refused.")]
    public static partial void ColumnFitRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A column fit the browser reported to {RuntimeId} names a column the grid doesn't hold, whose width was left out.")]
    public static partial void ColumnWidthRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A column fit the browser reported to {RuntimeId} carries a width wider than any screen, which was taken at the widest a screen shows.")]
    public static partial void ColumnWidthCapped(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A frozen extent the browser reported to {RuntimeId} isn't a width the frozen columns can take, and was refused.")]
    public static partial void FrozenExtentRefused(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A frozen extent the browser reported to {RuntimeId} is wider than any screen, and was taken at the widest a screen shows.")]
    public static partial void FrozenExtentCapped(ILogger logger, Guid runtimeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The source of {RuntimeId} answers a node among its own children or theirs, so the tree leaves the node out beneath itself.")]
    public static partial void ChildrenCircle(ILogger logger, Guid runtimeId);
}
