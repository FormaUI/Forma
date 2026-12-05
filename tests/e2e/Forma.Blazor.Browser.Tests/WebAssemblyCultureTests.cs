namespace Forma.Blazor.Browser.Tests;

using static Forma.Blazor.Browser.Tests.CulturePages;

/// <summary>The culture under WebAssembly: each runtime following the page's coordinator from the pair the server rendered, a client culture declared independent, and a standalone app's page.</summary>
public sealed class WebAssemblyCultureTests(BrowserHost host)
{
    [Fact]
    public async Task Should_run_an_event_after_a_webassembly_switch_and_work_it_schedules_in_the_new_pair()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        await OpenWebAssemblyPanelAsync(page, "webassembly/culture");
        await page.Locator("#wasm-switch").ClickAsync();
        await Assertions.Expect(page.Locator("#wasm-state")).ToHaveTextAsync("he/he");

        // Act
        await page.Locator("#wasm-read").ClickAsync();
        await page.Locator("#wasm-read-later").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("#wasm-ambient")).ToHaveTextAsync("he/he");
        await Assertions.Expect(page.Locator("#wasm-later")).ToHaveTextAsync("he/he");
    }

    [Fact]
    public async Task Should_follow_a_webassembly_switch_in_the_document()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        await OpenWebAssemblyPanelAsync(page, "webassembly/culture");

        // Act
        await page.Locator("#wasm-switch").ClickAsync();
        await Assertions.Expect(page.Locator("#wasm-state")).ToHaveTextAsync("he/he");

        // Assert
        await WaitForDocumentAsync(page, "he/rtl");
    }

    [Fact]
    public async Task Should_start_webassembly_in_the_pair_the_server_rendered()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;

        // Act
        await OpenWebAssemblyPanelAsync(page, "he/webassembly/culture");

        // Assert
        await Assertions.Expect(page.Locator("#wasm-first")).ToHaveTextAsync("he/he");
    }

    [Theory]
    [InlineData("#server-island #switch-state", "#wasm-state", "he/he")]
    [InlineData("#webassembly-island #wasm-switch", "#server-island #state", "he")]
    public async Task Should_reach_both_runtimes_with_a_switch_from_either(string switching, string reached, string pair)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await host.GetStateAddressAsync());
        await using var _ = context;
        await OpenWebAssemblyPanelAsync(page, "culture/both");
        await WaitForPanelAsync(page);

        // Act
        await page.Locator(switching).ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator(reached)).ToHaveTextAsync(pair);
        await WaitForDocumentAsync(page, "he/rtl");
    }

    [Fact]
    public async Task Should_agree_with_the_server_s_next_response_after_a_webassembly_switch_by_address()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        await OpenWebAssemblyPanelAsync(page, "webassembly/culture");
        await page.Locator("#wasm-switch").ClickAsync();
        await Assertions.Expect(page.Locator("#wasm-state")).ToHaveTextAsync("he/he");

        // Act
        await PageNavigations.ReloadAsync(page);
        await PageStates.WaitForRuntimeAsync(page, "#wasm-runtime", "^WebAssembly True$");

        // Assert
        Assert.Contains("/he/", page.Url, StringComparison.Ordinal);
        Assert.Equal("he/rtl", await GetDocumentAsync(page));
        await Assertions.Expect(page.Locator("#wasm-first")).ToHaveTextAsync("he/he");
    }

    [Fact]
    public async Task Should_agree_with_the_server_s_next_response_after_a_webassembly_switch_under_the_cookie_policy()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await host.GetCookieAddressAsync());
        await using var _ = context;
        await OpenWebAssemblyPanelAsync(page, "webassembly/culture");
        await page.Locator("#wasm-switch").ClickAsync();
        await Assertions.Expect(page.Locator("#wasm-state")).ToHaveTextAsync("he/he");

        // Act
        await PageNavigations.ReloadAsync(page);
        await PageStates.WaitForRuntimeAsync(page, "#wasm-runtime", "^WebAssembly True$");

        // Assert
        Assert.Equal("he/rtl", await GetDocumentAsync(page));
        await Assertions.Expect(page.Locator("#wasm-first")).ToHaveTextAsync("he/he");
    }

    [Fact]
    public async Task Should_run_auto_on_webassembly_in_the_pair_once_its_resources_downloaded()
    {
        // Arrange — the first visit renders on the Server while the runtime downloads
        var (context, page) = await host.OpenPageAsync();
        await using var _ = context;
        var downloads = new FrameworkDownloads(page);
        await PageNavigations.GotoAsync(page, "he/auto/culture");
        await PageStates.WaitForRuntimeAsync(page, "#wasm-runtime", "^Server True$");
        await downloads.StopOnceDownloadedAsync();

        // Act
        await PageNavigations.ReloadAsync(page);

        // Assert
        await PageStates.WaitForRuntimeAsync(page, "#wasm-runtime", "^WebAssembly True$");
        await Assertions.Expect(page.Locator("#wasm-first")).ToHaveTextAsync("he/he");
    }

    [Fact]
    public async Task Should_switch_an_independent_client_culture_alone()
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await host.GetIndependentAddressAsync());
        await using var _ = context;
        await OpenWebAssemblyPanelAsync(page, "webassembly/culture", isCoordinated: false);
        var address = page.Url;
        var cookies = GetCookies(await context.CookiesAsync());

        // Act
        await page.Locator("#wasm-switch").ClickAsync();
        await Assertions.Expect(page.Locator("#wasm-state")).ToHaveTextAsync("he/he");
        await page.Locator("#wasm-read").ClickAsync();

        // Assert — the runtime registered nothing with the page's coordinator as it started, and only through it does a switch reach
        // the document, the address or a cookie, so what they hold now they keep
        await Assertions.Expect(page.Locator("#wasm-ambient")).ToHaveTextAsync("he/he");
        var registered = await page.EvaluateAsync<string?>("() => document.documentElement.getAttribute('data-forma-culture-registered')");
        var document = await GetDocumentAsync(page);
        var cookiesAfter = GetCookies(await context.CookiesAsync());
        Assert.Multiple(
            () => Assert.DoesNotContain("webassembly", registered ?? string.Empty, StringComparison.Ordinal),
            () => Assert.Equal(address, page.Url),
            () => Assert.Equal("en/ltr", document),
            () => Assert.Equal(cookies, cookiesAfter));
    }

    [Fact]
    public async Task Should_start_a_standalone_app_s_page_from_its_runtime_s_pair_and_follow_its_switch_in_the_host_s_strings_and_the_library_s()
    {
        // Arrange — a browser in German, whose language the standalone runtime starts in
        var (context, page) = await host.OpenPageAsync(await host.GetStandaloneAddressAsync(), "de-DE");
        await using var _ = context;
        await PageNavigations.GotoAsync(page, string.Empty);
        await PageStates.WaitForRuntimeAsync(page, "#standalone-state", "^de-DE/de-DE$");
        await WaitForRegistrationAsync(page, "webassembly");
        await WaitForDocumentAsync(page, "de-DE/ltr");
        await Assertions.Expect(page.Locator("#standalone-host-string")).ToHaveTextAsync("Host String");
        await Assertions.Expect(page.Locator("#standalone-own-string")).ToHaveTextAsync("Own String");

        // Act
        await page.Locator("#standalone-switch").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("#standalone-state")).ToHaveTextAsync("he/he");
        await WaitForDocumentAsync(page, "he/rtl");
        await Assertions.Expect(page.Locator("#standalone-host-string")).ToHaveTextAsync("מחרוזת המארח");
        await Assertions.Expect(page.Locator("#standalone-own-string")).ToHaveTextAsync("מחרוזת הלקוח");
        await Assertions.Expect(page.Locator("nav[aria-label='ניווט עמודים']")).ToHaveCountAsync(1);
    }

    private static string GetCookies(IReadOnlyList<BrowserContextCookiesResult> cookies)
        => string.Join("; ", cookies.Select(cookie => $"{cookie.Name}={cookie.Value}").Order(StringComparer.Ordinal));

    // The page at path, once its WebAssembly panel is interactive and, where the page coordinates the client's culture, the runtime's
    // culture state is registered with the page's coordinator, which a switch the panel requests goes through.
    private static async Task OpenWebAssemblyPanelAsync(IPage page, string path, bool isCoordinated = true)
    {
        await PageNavigations.GotoAsync(page, path);
        await PageStates.WaitForRuntimeAsync(page, "#wasm-runtime", "^WebAssembly True$");

        if (isCoordinated)
        {
            await WaitForRegistrationAsync(page, "webassembly");
        }
    }
}
