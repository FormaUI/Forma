namespace Forma.Blazor.Browser.Tests.Probes;

/// <summary>Probe P7 of the static rendering plan, in Chrome: a menu of 10, 100 and 1,000 items drawn while closed in a manual popover, which its opener shows with no script.</summary>
public sealed class ClosedMenuProbeTests(BrowserHost host)
{
    /// <summary>The menus' sizes.</summary>
    public static TheoryData<int> MenuSizes { get; } = [10, 100, 1000];

    [Theory]
    [MemberData(nameof(MenuSizes))]
    public async Task Should_draw_a_closed_menu_s_items_hidden_and_show_them_as_its_opener_opens_it_with_no_script(int count)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
        await using var _ = context;
        await PageNavigations.GotoAsync(page, $"static/probes/closed-menu?count={count}");
        await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
        var drawnItems = page.Locator("#probe-menu-drawn [role='menuitem']");
        await Assertions.Expect(drawnItems).ToHaveCountAsync(count);
        await Assertions.Expect(drawnItems.First).ToBeHiddenAsync();

        // Act
        await page.Locator("#probe-menu-opener").ClickAsync();

        // Assert — the drawn items show, and the menu the library draws holds none of them while closed
        await Assertions.Expect(drawnItems.First).ToBeVisibleAsync();
        await Assertions.Expect(drawnItems.First).ToHaveTextAsync("Command 1");
        await Assertions.Expect(page.Locator(".forma-popover:not(#probe-menu-drawn) [role='menuitem']")).ToHaveCountAsync(0);
    }
}
