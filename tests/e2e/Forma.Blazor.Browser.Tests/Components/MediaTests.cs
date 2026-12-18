namespace Forma.Blazor.Browser.Tests.Components;

/// <summary>The media components' interactions, in every runtime.</summary>
public sealed class MediaTests
{
    public sealed class VideoPlayer(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_load_its_embedded_player_only_once_its_play_control_is_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "video-player");
            await using var _ = context;
            var play = page.GetByRole(AriaRole.Button, new() { Name = "Play Check video", Exact = true });
            var frame = page.Locator("#check iframe");
            await Assertions.Expect(play).ToHaveAccessibleDescriptionAsync("Loads from another site, which will see this visit.");
            await Assertions.Expect(frame).ToHaveCountAsync(0);

            // Act
            await play.ClickAsync();

            // Assert
            await Assertions.Expect(play).ToHaveCountAsync(0);
            await Assertions.Expect(frame).ToHaveAttributeAsync("title", "Check video");
            await Assertions.Expect(page.FrameLocator("#check iframe").Locator("body")).ToHaveTextAsync("ready");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_start_a_file_it_autoplays_muted(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "video-player");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);

            // Act
            var video = page.Locator("#native video");

            // Assert — a browser starts a video on its own only while it plays silently
            await Assertions.Expect(video).ToHaveJSPropertyAsync("muted", true);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_load_a_service_s_script_for_its_markup_once_played(string runtime)
        {
            // Arrange — the service's script, served by the check, counting the times it loads
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "video-player");
            await using var _ = context;
            var play = page.GetByRole(AriaRole.Button, new() { Name = "Play Post", Exact = true });

            // Act
            await play.ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#markup .check-embed")).ToHaveTextAsync("A post");
            await ComponentChecks.WaitForPageStateAsync(
                page,
                "() => ({ isReached: window.formaEmbedLoads === 1, description: `the service's script loaded ${window.formaEmbedLoads ?? 0} times` })",
                null,
                "The service's script didn't load once");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_only_the_next_post_once_a_service_s_script_replaced_the_markup_before_it(string runtime)
        {
            // Arrange — the service's script having replaced the first post's markup with the post it rendered
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "video-markup");
            await using var _ = context;

            // The first post is the service's script's to render before the check acts, so an early run releases the scripts as it opens.
            await ScriptHold.ReleaseAsync(page);
            var posts = page.Locator("#check .check-embed");
            await Assertions.Expect(posts).ToHaveTextAsync(["A post"]);

            // Act
            await page.Locator("#next-post").ClickAsync();

            // Assert
            await Assertions.Expect(posts).ToHaveTextAsync(["The next post"]);
        }
    }
}
