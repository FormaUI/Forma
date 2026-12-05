namespace Forma.Blazor.Browser.Tests;

/// <summary>What a runtime observes of a navigation under the Server's router and WebAssembly's, which the culture design's interactive landings rest on.</summary>
public sealed class NavigationBoundaryTests(BrowserHost host)
{
    // Whether the runtime's log holds every entry expected, and where it doesn't, those it lacks and those it holds.
    private const string LogState = """
        expected => {
            const entries = [...document.querySelectorAll('#nav-log li')].map(entry => entry.textContent);
            const missing = expected.filter(entry => !entries.includes(entry));

            return missing.length === 0
                ? { isReached: true }
                : { isReached: false, description: `it lacks ${missing.join(', ')}, holding ${entries.join(' | ') || 'nothing'}` };
        }
        """;

    /// <summary>The runtimes whose routers are checked.</summary>
    public static TheoryData<string> Runtimes { get; } = ["Server", "WebAssembly"];

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task Should_accept_the_destination_its_router_navigates_to(string runtime)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(runtime));
        await using var _ = context;
        await OpenAsync(page, runtime);

        // Act
        await page.Locator("#go-b").ClickAsync();

        // Assert
        var log = await WaitForLogAsync(page, "start 2 /nav/b", "accepted 2");
        var entries = log.ToList();
        Assert.True(entries.IndexOf("start 2 /nav/b") < entries.IndexOf("accepted 2"), string.Join(" | ", log));
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task Should_never_accept_a_navigation_a_newer_one_cancelled(string runtime)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(runtime));
        await using var _ = context;
        await OpenAsync(page, runtime);

        // Act — the slow destination waits until the second navigation supersedes it
        await page.Locator("#go-slow-then-b").ClickAsync();

        // Assert
        var log = await WaitForLogAsync(page, "canceled 2", "accepted 3");
        Assert.Multiple(
            () => Assert.Contains("start 2 /nav/slow", log),
            () => Assert.Contains("start 3 /nav/b", log),
            () => Assert.DoesNotContain("accepted 2", log));
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task Should_start_no_navigation_a_location_changing_handler_prevented(string runtime)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(runtime));
        await using var _ = context;
        await OpenAsync(page, runtime);
        await page.Locator("#guard").CheckAsync();
        await Assertions.Expect(page.Locator("#guarded")).ToHaveTextAsync("True");

        // Act
        await page.Locator("#link-b").ClickAsync();
        await WaitForLogAsync(page, "prevented /nav/b");
        var address = new Uri(page.Url).AbsolutePath;

        // Assert — the navigation the router starts once the guard is gone takes the number the one the guard prevented would have
        // taken, had it started at all, however late
        await page.Locator("#guard").UncheckAsync();
        await Assertions.Expect(page.Locator("#guarded")).ToHaveTextAsync("False");
        await page.Locator("#go-a").ClickAsync();
        var log = await WaitForLogAsync(page, "accepted 2");
        Assert.Multiple(
            () => Assert.Contains("start 2 /nav/a", log),
            () => Assert.DoesNotContain(log, entry => entry.StartsWith("start", StringComparison.Ordinal) && entry.EndsWith("/nav/b", StringComparison.Ordinal)),
            () => Assert.EndsWith("/nav/a", address, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task Should_navigate_back_and_forward_through_the_router(string runtime)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(runtime));
        await using var _ = context;
        await OpenAsync(page, runtime);
        await page.Locator("#go-b").ClickAsync();
        await WaitForLogAsync(page, "accepted 2");

        // Act
        await PageNavigations.GoBackAsync(page);
        await WaitForLogAsync(page, "accepted 3");
        await PageNavigations.GoForwardAsync(page);

        // Assert
        var log = await WaitForLogAsync(page, "accepted 4");
        Assert.Multiple(
            () => Assert.Contains("location /nav/a intercepted=True", log),
            () => Assert.Contains("start 3 /nav/a", log),
            () => Assert.Contains("start 4 /nav/b", log));
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task Should_land_on_no_page_for_an_address_no_route_names(string runtime)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(runtime));
        await using var _ = context;
        await OpenAsync(page, runtime);

        // Act
        await page.Locator("#go-missing").ClickAsync();

        // Assert
        await WaitForLogAsync(page, "accepted 2");
        await Assertions.Expect(page.Locator("#nav-page")).ToHaveTextAsync("not found");
    }

    [Theory]
    [MemberData(nameof(Runtimes))]
    public async Task Should_start_a_new_runtime_for_a_navigation_that_replaces_the_document(string runtime)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await GetAddressAsync(runtime));
        await using var _ = context;
        await OpenAsync(page, runtime);
        var before = await page.Locator("#nav-runtime").TextContentAsync();

        // Act — the new document stands in place of the old, then its runtime starts
        await ReplaceDocumentAsync(page, "#reload-b", "/nav/b");
        await PageStates.WaitForRuntimeAsync(page, "#nav-runtime", $"^{runtime} ");

        // Assert
        var log = await WaitForLogAsync(page, "accepted 1");
        var after = await page.Locator("#nav-runtime").TextContentAsync();
        Assert.Multiple(
            () => Assert.NotEqual(before, after),
            () => Assert.Equal(["start 1 /nav/b", "accepted 1"], log));
    }

    private Task<Uri> GetAddressAsync(string runtime)
        => runtime == "Server" ? host.GetNavigationServerAddressAsync() : host.GetNavigationWebAssemblyAddressAsync();

    // Presses the trigger, which navigates the page to a new document at the path, and waits until that document has replaced the page
    // and its content has loaded, in that order.
    private static Task ReplaceDocumentAsync(IPage page, string trigger, string path)
        => PageNavigations.RunAndWaitForDocumentAsync(page, () => page.Locator(trigger).ClickAsync(), path, LoadState.DOMContentLoaded);

    private static async Task OpenAsync(IPage page, string runtime)
    {
        await PageNavigations.GotoAsync(page, "nav/a");
        await PageStates.WaitForRuntimeAsync(page, "#nav-runtime", $"^{runtime} ");
        await WaitForLogAsync(page, "accepted 1");
    }

    // Waits until the runtime's log holds every entry expected, for as long as the page goes on changing, failing with the entries it
    // lacks and those it holds; then reads the log.
    private static async Task<IReadOnlyList<string>> WaitForLogAsync(IPage page, params string[] expected)
    {
        await ComponentChecks.WaitForPageStateAsync(page, LogState, expected, "The runtime's log didn't record what the navigation should have");

        return await page.Locator("#nav-log li").AllTextContentsAsync();
    }
}
