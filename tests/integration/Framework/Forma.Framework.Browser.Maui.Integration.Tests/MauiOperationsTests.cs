namespace Forma.Framework.Browser.Maui.Integration.Tests;

using Forma.Tests.Maui;
using Forma.Tests.Shared;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Devices;

using Xunit;

public sealed class MauiOperationsTests : IDisposable
{
    private readonly TempDirectory _cache = new("forma-maui-");

    public void Dispose()
        => _cache.Dispose();

    [Fact]
    public async Task Should_hand_the_share_sheet_a_file_written_to_the_cache()
    {
        // Arrange
        var share = new FakeShare();
        var operations = new MauiOperations(share, new FakeFileSystem(_cache.Root), new FakeDeviceInfo(DevicePlatform.Android), NullLogger<MauiOperations>.Instance);

        // Act
        var isTaken = await operations.TrySaveAsync("Report.html", "<p>Report</p>", "text/html");

        // Assert
        var request = Assert.IsType<ShareFileRequest>(Assert.Single(share.Requests));
        Assert.Multiple(
            () => Assert.True(isTaken),
            () => Assert.Equal("Report.html", request.Title),
            () => Assert.Equal("text/html", request.File!.ContentType),
            () => Assert.StartsWith(_cache.Root, request.File!.FullPath, StringComparison.Ordinal),
            () => Assert.Equal("<p>Report</p>", File.ReadAllText(request.File!.FullPath)));
    }

    [Fact]
    public async Task Should_answer_and_log_that_it_took_no_file_the_share_sheet_refused()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        var share = new FakeShare { Failure = new FeatureNotSupportedException("The platform has no share sheet.") };
        var operations = new MauiOperations(share, new FakeFileSystem(_cache.Root), new FakeDeviceInfo(DevicePlatform.Android), new Logger<MauiOperations>(loggerFactory));

        // Act
        var isTaken = await operations.TrySaveAsync("Report.html", "<p>Report</p>", "text/html");

        // Assert
        Assert.Multiple(
            () => Assert.False(isTaken),
            () => Assert.Equal(LogLevel.Warning, Assert.Single(loggerFactory.Entries).Level));
    }

    [Fact]
    public async Task Should_answer_and_log_that_it_took_no_file_where_its_cache_takes_none()
    {
        // Arrange — the cache stands where a file is, so no folder can be made in it
        using var loggerFactory = new FakeLoggerFactory();
        var cache = Path.Combine(_cache.Root, "cache");
        await File.WriteAllTextAsync(cache, "in the way", TestContext.Current.CancellationToken);
        var share = new FakeShare();
        var operations = new MauiOperations(share, new FakeFileSystem(cache), new FakeDeviceInfo(DevicePlatform.Android), new Logger<MauiOperations>(loggerFactory));

        // Act
        var isTaken = await operations.TrySaveAsync("Report.html", "<p>Report</p>", "text/html");

        // Assert
        Assert.Multiple(
            () => Assert.False(isTaken),
            () => Assert.Empty(share.Requests),
            () => Assert.Equal(LogLevel.Warning, Assert.Single(loggerFactory.Entries).Level));
    }

    [Fact]
    public async Task Should_answer_and_log_that_it_shared_nothing_the_share_sheet_refused()
    {
        // Arrange
        using var loggerFactory = new FakeLoggerFactory();
        var share = new FakeShare { Failure = new PermissionException("The application may not share.") };
        var operations = new MauiOperations(share, new FakeFileSystem(_cache.Root), new FakeDeviceInfo(DevicePlatform.iOS), new Logger<MauiOperations>(loggerFactory));

        // Act
        var isTaken = await operations.TryShareAsync("Report", "https://example.com/report");

        // Assert
        Assert.Multiple(
            () => Assert.False(isTaken),
            () => Assert.Equal(LogLevel.Warning, Assert.Single(loggerFactory.Entries).Level));
    }
}
