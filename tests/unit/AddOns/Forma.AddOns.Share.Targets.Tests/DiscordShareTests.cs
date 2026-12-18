namespace Forma.AddOns.Share.Targets.Tests;

using System.Net;
using System.Text;
using System.Text.Json;

using Forma.Framework.Resources;
using Forma.Framework.Share;
using Forma.Framework.Share.Targets;

using Xunit;

public sealed class DiscordShareTests
{
    private static readonly Uri Webhook = new("https://discord.com/api/webhooks/123/abc");

    [Fact]
    public async Task Should_post_the_items_name_and_address_to_the_webhook()
    {
        // Arrange
        using var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        using var target = new DiscordShare(Webhook, http);
        var item = new ShareItem { Name = "Stage 12", Address = "https://example.com/news/stage-12" };

        // Act
        await target.ShareAsync(item, TestContext.Current.CancellationToken);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(Webhook, handler.Request!.RequestUri),
            () => Assert.Contains("Stage 12", handler.Body, StringComparison.Ordinal),
            () => Assert.Contains("https://example.com/news/stage-12", handler.Body, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Should_fall_back_to_a_resources_public_address()
    {
        // Arrange
        using var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        using var target = new DiscordShare(Webhook, http);
        var item = new ShareItem { Kind = ShareItemKind.File, Name = "kit.zip", Resource = new ResourceInfo("https://example.com/files/kit.zip") };

        // Act
        await target.ShareAsync(item, TestContext.Current.CancellationToken);

        // Assert
        Assert.Contains("https://example.com/files/kit.zip", handler.Body, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_refuse_an_item_that_lives_nowhere_reachable()
    {
        // Arrange
        using var target = new DiscordShare(Webhook);
        var inMemory = new ShareItem { Kind = ShareItemKind.File, Name = "notes.txt", Resource = new ResourceInfo("data:text/plain,notes") };

        // Assert
        Assert.False(target.Supports(inMemory));
        Assert.True(target.Supports(new ShareItem { Address = "https://example.com/a" }));
    }

    [Fact]
    public async Task Should_surface_a_failed_post_rather_than_swallowing_it()
    {
        // Arrange
        using var handler = new RecordingHandler(HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler);
        using var target = new DiscordShare(Webhook, http);

        // Act + Assert
        await Assert.ThrowsAsync<HttpRequestException>(
            () => target.ShareAsync(new ShareItem { Address = "https://example.com/a" }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Should_post_a_name_holding_a_mention_without_notifying_anyone()
    {
        // Arrange
        using var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        using var target = new DiscordShare(Webhook, http);
        var item = new ShareItem { Name = "@everyone", Address = "https://example.com/files/everyone.zip" };

        // Act
        await target.ShareAsync(item, TestContext.Current.CancellationToken);

        // Assert
        using var message = JsonDocument.Parse(handler.Body!);
        Assert.Multiple(
            () => Assert.Equal("@everyone\nhttps://example.com/files/everyone.zip", message.RootElement.GetProperty("content").GetString()),
            () => Assert.Equal(0, message.RootElement.GetProperty("allowed_mentions").GetProperty("parse").GetArrayLength()));
    }

    [Fact]
    public async Task Should_shorten_a_name_that_would_carry_the_message_past_discords_length()
    {
        // Arrange
        using var handler = new RecordingHandler();
        using var http = new HttpClient(handler);
        using var target = new DiscordShare(Webhook, http);
        const string address = "https://example.com/files/kit.zip";
        var item = new ShareItem { Name = string.Concat(Enumerable.Repeat("\U0001F3C1", 1500)), Address = address };

        // Act
        await target.ShareAsync(item, TestContext.Current.CancellationToken);

        // Assert
        using var message = JsonDocument.Parse(handler.Body!);
        var content = message.RootElement.GetProperty("content").GetString()!;
        Assert.Multiple(
            () => Assert.InRange(content.Length, 1990, 2000),
            () => Assert.EndsWith($"…\n{address}", content, StringComparison.Ordinal),
            () => Assert.All(content[..^(address.Length + 2)].EnumerateRunes(), rune => Assert.Equal(new Rune(0x1F3C1), rune)));
    }

    [Fact]
    public void Should_refuse_an_address_longer_than_a_message_discord_takes()
    {
        // Arrange
        using var target = new DiscordShare(Webhook);
        var item = new ShareItem { Name = "Long", Address = $"https://example.com/{new string('a', 2000)}" };

        // Act
        var supports = target.Supports(item);

        // Assert
        Assert.False(supports);
    }
}
