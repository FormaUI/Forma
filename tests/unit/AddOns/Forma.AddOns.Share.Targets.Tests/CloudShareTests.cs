namespace Forma.AddOns.Share.Targets.Tests;

using Forma.Framework.Resources;
using Forma.Framework.Share;
using Forma.Framework.Share.Targets;
using Forma.Tests.Share;

using Xunit;

public sealed class CloudShareTests
{
    private static FakeShareTokenSource CreateTokens()
        => new() { Tokens = { ["dropbox"] = "token-123", ["google-drive"] = "token-123", ["onedrive"] = "token-123", ["tiktok"] = "token-123" } };

    private static ShareItem CreateFile(string source = "https://example.com/files/kit.zip")
        => new() { Kind = ShareItemKind.File, Name = "kit.zip", Resource = new ResourceInfo(source) };

    // What a read past the limit can take before it stops: one buffer's worth.
    private const long ReadAllowance = 128 * 1024;

    private static async Task AssertRefusesLargerThanAsync(Func<HttpClient, AccountShare> createTarget, long limit, bool declaresLength)
    {
        // Arrange
        using var handler = new RecordingHandler { DeclaresLength = declaresLength };
        handler.GeneratedDownloads["https://example.com/files/kit.zip"] = limit + 1;
        using var http = new HttpClient(handler);
        using var target = createTarget(http);

        // Act
        var sharing = target.ShareAsync(CreateFile(), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => sharing);
        Assert.Multiple(
            () => Assert.Null(handler.Request),
            () => Assert.InRange(handler.GeneratedBytesRead, 0, limit + ReadAllowance));
    }

    private static async Task AssertTimesOutAStalledSourceAsync(Func<HttpClient, AccountShare> createTarget, CancellationToken cancellationToken)
    {
        // Arrange
        using var handler = new RecordingHandler { StalledDownloads = { "https://example.com/files/kit.zip" } };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(100) };
        using var target = createTarget(http);

        // Act
        var sharing = target.ShareAsync(CreateFile(), cancellationToken);

        // Assert
        await Assert.ThrowsAsync<TimeoutException>(() => sharing);
        Assert.Null(handler.Request);
    }

    // A resource long enough to take many chunks.
    private const long StreamedLength = 1024 * 1024;

    private static async Task ShareGeneratedAsync(RecordingHandler handler, Func<HttpClient, AccountShare> createTarget, CancellationToken cancellationToken)
    {
        handler.GeneratedDownloads["https://example.com/files/kit.zip"] = StreamedLength;
        using var http = new HttpClient(handler, disposeHandler: false);
        using var target = createTarget(http);

        await target.ShareAsync(CreateFile(), cancellationToken);
    }

    public sealed class Dropbox
    {
        [Fact]
        public async Task Should_ask_the_api_to_save_the_resources_address()
        {
            // Arrange
            using var handler = new RecordingHandler();
            using var http = new HttpClient(handler);
            using var target = new DropboxShare(CreateTokens(), http);

            // Act
            await target.ShareAsync(CreateFile(), TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("https://api.dropboxapi.com/2/files/save_url", handler.Request!.RequestUri!.ToString()),
                () => Assert.Equal("Bearer token-123", handler.Request!.Headers.Authorization!.ToString()),
                () => Assert.Contains("\"/kit.zip\"", handler.Body, StringComparison.Ordinal),
                () => Assert.Contains("https://example.com/files/kit.zip", handler.Body, StringComparison.Ordinal));
        }
    }

    public sealed class GoogleDrive
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public Task Should_fail_a_resource_larger_than_one_upload_takes_without_reading_past_it(bool declaresLength)
            => AssertRefusesLargerThanAsync(http => new GoogleDriveShare(CreateTokens(), http), 5L * 1024 * 1024, declaresLength);

        [Fact(Timeout = 10_000)]
        public Task Should_time_out_a_resource_whose_body_stalls_after_its_headers()
            => AssertTimesOutAStalledSourceAsync(http => new GoogleDriveShare(CreateTokens(), http), TestContext.Current.CancellationToken);

        [Fact]
        public async Task Should_stream_a_resource_that_declares_its_length_into_the_upload_as_it_reads_it()
        {
            // Arrange
            using var handler = new RecordingHandler();

            // Act
            await ShareGeneratedAsync(handler, http => new GoogleDriveShare(CreateTokens(), http), TestContext.Current.CancellationToken);

            // Assert — nothing of the resource read before the upload started, all of it by its end, and the upload declaring its length
            Assert.Multiple(
                () => Assert.Equal(0, handler.GeneratedBytesReadBeforeRequest),
                () => Assert.Equal(StreamedLength, handler.GeneratedBytesRead),
                () => Assert.InRange(handler.RequestContentLength ?? 0, StreamedLength + 1, long.MaxValue));
        }

        [Fact]
        public async Task Should_fetch_the_resource_and_upload_it_under_its_name()
        {
            // Arrange
            using var handler = new RecordingHandler();
            handler.Downloads["https://example.com/files/kit.zip"] = [1, 2, 3];
            using var http = new HttpClient(handler);
            using var target = new GoogleDriveShare(CreateTokens(), http);

            // Act
            await target.ShareAsync(CreateFile(), TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.StartsWith("https://www.googleapis.com/upload/drive/v3/files", handler.Request!.RequestUri!.ToString(), StringComparison.Ordinal),
                () => Assert.Equal("Bearer token-123", handler.Request!.Headers.Authorization!.ToString()),
                () => Assert.Contains("kit.zip", handler.Body, StringComparison.Ordinal));
        }
    }

    public sealed class OneDrive
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public Task Should_fail_a_resource_larger_than_one_upload_takes_without_reading_past_it(bool declaresLength)
            => AssertRefusesLargerThanAsync(http => new OneDriveShare(CreateTokens(), http), 250L * 1024 * 1024, declaresLength);

        [Fact(Timeout = 10_000)]
        public Task Should_time_out_a_resource_whose_body_stalls_after_its_headers()
            => AssertTimesOutAStalledSourceAsync(http => new OneDriveShare(CreateTokens(), http), TestContext.Current.CancellationToken);

        [Theory]
        [InlineData(true, 0)]
        [InlineData(false, StreamedLength)]
        public async Task Should_stream_a_resource_that_declares_its_length_into_the_upload_and_read_one_that_does_not_first(bool declaresLength, long readBeforeUpload)
        {
            // Arrange
            using var handler = new RecordingHandler { DeclaresLength = declaresLength };

            // Act
            await ShareGeneratedAsync(handler, http => new OneDriveShare(CreateTokens(), http), TestContext.Current.CancellationToken);

            // Assert — the upload declares the resource's length either way
            Assert.Multiple(
                () => Assert.Equal(readBeforeUpload, handler.GeneratedBytesReadBeforeRequest),
                () => Assert.Equal(StreamedLength, handler.GeneratedBytesRead),
                () => Assert.Equal(StreamedLength, handler.RequestContentLength));
        }

        [Fact]
        public async Task Should_put_the_resource_under_its_name_through_graph()
        {
            // Arrange
            using var handler = new RecordingHandler();
            handler.Downloads["https://example.com/files/kit.zip"] = [1, 2, 3];
            using var http = new HttpClient(handler);
            using var target = new OneDriveShare(CreateTokens(), http);

            // Act
            await target.ShareAsync(CreateFile(), TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(HttpMethod.Put, handler.Request!.Method),
                () => Assert.Contains("graph.microsoft.com/v1.0/me/drive/root:/kit.zip:/content", handler.Request!.RequestUri!.ToString(), StringComparison.Ordinal),
                () => Assert.Equal("Bearer token-123", handler.Request!.Headers.Authorization!.ToString()));
        }
    }

    public sealed class TikTok
    {
        [Fact]
        public async Task Should_start_a_publish_that_pulls_the_video_from_its_address()
        {
            // Arrange
            using var handler = new RecordingHandler();
            using var http = new HttpClient(handler);
            using var target = new TikTokShare(CreateTokens(), http);
            var clip = new ShareItem { Kind = ShareItemKind.Image, Name = "Finish line", Resource = new ResourceInfo("https://example.com/clips/finish.mp4") };

            // Act
            await target.ShareAsync(clip, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("https://open.tiktokapis.com/v2/post/publish/video/init/", handler.Request!.RequestUri!.ToString()),
                () => Assert.Contains("PULL_FROM_URL", handler.Body, StringComparison.Ordinal),
                () => Assert.Contains("https://example.com/clips/finish.mp4", handler.Body, StringComparison.Ordinal));
        }
    }

    public sealed class EveryTarget
    {
        [Fact]
        public void Should_refuse_an_item_with_nothing_to_fetch()
        {
            // Arrange
            var inMemory = new ShareItem { Kind = ShareItemKind.File, Name = "notes.txt", Resource = new ResourceInfo("data:text/plain,notes") };
            using var dropbox = new DropboxShare(CreateTokens());
            using var drive = new GoogleDriveShare(CreateTokens());
            using var onedrive = new OneDriveShare(CreateTokens());
            using var tiktok = new TikTokShare(CreateTokens());

            // Assert
            Assert.Multiple(
                () => Assert.False(dropbox.Supports(inMemory)),
                () => Assert.False(drive.Supports(inMemory)),
                () => Assert.False(onedrive.Supports(inMemory)),
                () => Assert.False(tiktok.Supports(inMemory)));
        }
    }
}
