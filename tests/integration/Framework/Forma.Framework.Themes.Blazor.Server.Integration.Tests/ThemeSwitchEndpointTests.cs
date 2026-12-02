namespace Forma.Framework.Themes.Blazor.Server.Integration.Tests;

using System.Net;

using Forma.Framework.Themes.Blazor.Server.Integration.Tests.Support;

public sealed class ThemeSwitchEndpointTests
{
    public sealed class FetchMetadata
    {
        [Fact]
        public async Task Should_take_a_switch_without_a_token_from_the_application_s_own_page()
        {
            // Arrange
            await using var host = await ThemeSwitchHost.StartAsync(validatesTokens: false);

            // Act
            using var response = await host.PostSwitchAsync("same-origin");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(HttpStatusCode.Found, response.StatusCode),
                () => Assert.Equal("/settings", response.Headers.Location?.OriginalString),
                () => Assert.StartsWith("forma-theme=theme%3Dharbor%26scheme%3Ddark", Assert.Single(response.Headers.GetValues("Set-Cookie")), StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("same-site")]
        [InlineData("cross-site")]
        public async Task Should_refuse_a_switch_another_site_posts(string site)
        {
            // Arrange
            await using var host = await ThemeSwitchHost.StartAsync(validatesTokens: false);

            // Act
            using var response = await host.PostSwitchAsync(site);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
                () => Assert.False(response.Headers.Contains("Set-Cookie")));
        }
    }

    public sealed class AntiforgeryTokens
    {
        [Fact]
        public async Task Should_refuse_a_switch_without_a_token_from_the_application_s_own_page()
        {
            // Arrange
            await using var host = await ThemeSwitchHost.StartAsync(validatesTokens: true);

            // Act
            using var response = await host.PostSwitchAsync("same-origin");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode),
                () => Assert.False(response.Headers.Contains("Set-Cookie")));
        }
    }
}
