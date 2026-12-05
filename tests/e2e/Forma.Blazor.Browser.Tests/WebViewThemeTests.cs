namespace Forma.Blazor.Browser.Tests;

/// <summary>The one theme choice a Blazor Hybrid application holds across its web views, as the theme design's Blazor Hybrid sections state it, in the WebView check host's web views.</summary>
/// <remarks>Each check starts an application of its own, which registers Forma's two themes and the check theme; its first web view, <c>A</c>, starts at <c>/en/probe</c>, whose page records the theme and the scheme its root named as its first script ran, which its first paint draws.</remarks>
[Collection(WebViewChecks.Name)]
public sealed class WebViewThemeTests
{
    private static Task<string> ReadFirstPaintAsync(IPage webView)
        => webView.EvaluateAsync<string>("() => formaProbe.firstPaint");

    private static async Task ExpectDrawnAsync(IPage webView, string theme, string scheme)
    {
        await Assertions.Expect(webView.Locator("html")).ToHaveAttributeAsync("data-forma-theme", theme);
        await Assertions.Expect(webView.Locator("html")).ToHaveAttributeAsync("data-forma-scheme", scheme);
        await Assertions.Expect(webView.Locator("#theme")).ToHaveTextAsync($"{theme} {scheme}");
    }

    [Fact]
    public async Task Should_draw_a_web_view_s_document_in_the_application_s_choice_from_its_first_paint()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync();

        // Act
        var webView = await application.GetWebViewAsync("A");

        // Assert
        Assert.Equal("forma system", await ReadFirstPaintAsync(webView));
        await ExpectDrawnAsync(webView, "forma", "system");
    }

    [Fact]
    public async Task Should_start_the_application_in_the_choice_its_store_holds()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync(new Dictionary<string, string> { ["FORMA_WEBVIEW_THEME_STORE"] = "check dark" });

        // Act
        var webView = await application.GetWebViewAsync("A");

        // Assert
        Assert.Equal("check dark", await ReadFirstPaintAsync(webView));
        await ExpectDrawnAsync(webView, "check", "dark");
    }

    [Fact]
    public async Task Should_switch_every_web_view_s_document_and_the_state_they_read()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync();
        var (first, second) = await application.OpenTwoWebViewsAsync();

        // Act
        await first.Locator("#switch-theme").ClickAsync();

        // Assert
        await Assertions.Expect(first.Locator("#theme-switched")).ToHaveTextAsync("switched");
        await ExpectDrawnAsync(first, "check", "dark");
        await ExpectDrawnAsync(second, "check", "dark");
    }

    [Fact]
    public async Task Should_draw_a_web_view_opened_after_a_switch_in_the_switched_choice_from_its_first_paint()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync();
        var first = await application.GetWebViewAsync("A");
        await first.Locator("#switch-theme").ClickAsync();
        await Assertions.Expect(first.Locator("#theme-switched")).ToHaveTextAsync("switched");

        // Act
        await first.Locator("#open").ClickAsync();
        var second = await application.GetWebViewAsync("B");

        // Assert
        Assert.Equal("check dark", await ReadFirstPaintAsync(second));
        await ExpectDrawnAsync(second, "check", "dark");
    }

    [Fact]
    public async Task Should_draw_a_reloaded_document_in_the_choice_in_force_from_its_first_paint()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync();
        var webView = await application.GetWebViewAsync("A");
        await webView.Locator("#switch-theme").ClickAsync();
        await Assertions.Expect(webView.Locator("#theme-switched")).ToHaveTextAsync("switched");

        // Act
        await PageNavigations.ReloadAsync(webView);
        await Assertions.Expect(webView.Locator("#theme")).ToHaveTextAsync("check dark");

        // Assert
        Assert.Equal("check dark", await ReadFirstPaintAsync(webView));
        await ExpectDrawnAsync(webView, "check", "dark");
    }

    [Fact]
    public async Task Should_switch_every_web_view_from_the_application_s_native_code()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync();
        var (first, second) = await application.OpenTwoWebViewsAsync();

        // Act
        await first.Locator("#switch-theme-native").ClickAsync();

        // Assert
        await Assertions.Expect(first.Locator("#theme-switched")).ToHaveTextAsync("switched from native code");
        await ExpectDrawnAsync(first, "check", "light");
        await ExpectDrawnAsync(second, "check", "light");
    }

    [Fact]
    public async Task Should_keep_switching_once_a_web_view_was_disposed()
    {
        // Arrange
        await using var application = await WebViewCheckHost.StartAsync();
        var (first, second) = await application.OpenTwoWebViewsAsync();
        await second.Locator("#close-disposing").ClickAsync();
        await Assertions.Expect(first.Locator("#released")).ToHaveTextAsync("B");

        // Act
        await first.Locator("#switch-theme").ClickAsync();

        // Assert
        await Assertions.Expect(first.Locator("#theme-switched")).ToHaveTextAsync("switched");
        await ExpectDrawnAsync(first, "check", "dark");
    }
}
