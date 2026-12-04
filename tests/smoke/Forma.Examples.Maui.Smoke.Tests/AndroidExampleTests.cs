namespace Forma.Examples.Maui.Smoke.Tests;

using Forma.Tests.Hosts;

/// <summary>The MAUI example host on Android, built from Forma's packages as the library's README sets an application up: its strings switching with the culture, its theme drawn in its web view, its stylesheets loading from the application's package, and its sharing and printing reaching the platform's share sheet.</summary>
public sealed class AndroidExampleTests
{
    private const string Welcome = "ברוכים הבאים";
    private const string PaginationLabel = "ניווט עמודים";


    [Fact]
    public async Task Should_switch_the_web_view_with_strings_from_the_files_its_application_embeds_and_the_library_s_pack()
    {
        // Arrange
        await using var application = await AndroidApplication.StartAsync();
        var page = application.Page;
        await Assertions.Expect(page.Locator(".welcome")).ToHaveTextAsync("Welcome");

        // Act
        await page.Locator(".hebrew").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("lang", "he");
        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Assertions.Expect(page.Locator(".welcome")).ToHaveTextAsync(Welcome);
        await Assertions.Expect(page.Locator("nav")).ToHaveAttributeAsync("aria-label", PaginationLabel);
    }

    [Fact]
    public async Task Should_draw_the_application_s_theme_in_its_web_view_s_document()
    {
        // Arrange
        await using var application = await AndroidApplication.StartAsync();

        // Act
        var html = application.Page.Locator("html");

        // Assert
        await Assertions.Expect(html).ToHaveAttributeAsync("data-forma-theme", "forma");
        await Assertions.Expect(html).ToHaveAttributeAsync("data-forma-scheme", "system");
    }

    [Fact]
    public async Task Should_load_the_library_s_stylesheets_from_its_packaged_assets()
    {
        // Arrange
        await using var application = await AndroidApplication.StartAsync();
        await PageStates.WaitForAsync(application.Page, PageStates.StylesheetsLoadedState, null, "The page's stylesheets didn't load");

        // Act
        var empty = await application.Page.EvaluateAsync<string[]>("() => [...document.styleSheets].filter(sheet => sheet.cssRules.length === 0).map(sheet => sheet.href)");
        var primary = await application.Page.EvaluateAsync<string>("() => getComputedStyle(document.documentElement).getPropertyValue('--primary-color').trim()");

        // Assert
        Assert.Multiple(
            () => Assert.True(empty.Length == 0, $"The page linked stylesheets that loaded no rules:{Environment.NewLine}{string.Join(Environment.NewLine, empty)}"),
            () => Assert.NotEmpty(primary));
    }

    [Theory]
    [InlineData("Share")]
    [InlineData("Print")]
    public async Task Should_hand_the_share_menu_s_command_to_the_platform_s_share_sheet(string command)
    {
        // Arrange
        await using var application = await AndroidApplication.StartAsync();
        var page = application.Page;
        await page.Locator(".forma-dropdown-menu-anchor button").ClickAsync();
        await Assertions.Expect(page.Locator("[popover]").Filter(new() { Has = page.GetByRole(AriaRole.Menu) })).ToHaveAttributeAsync("data-forma-layer", new System.Text.RegularExpressions.Regex(@"^\d+$"));
        var item = page.GetByRole(AriaRole.Menuitem, new() { Name = command, Exact = true });
        Assert.False(AndroidDevice.IsShareSheet(await AndroidDevice.GetFocusedWindowAsync(TestContext.Current.CancellationToken)), "A share sheet stood in front before the command ran.");
        using var log = await AndroidDevice.WatchEventsAsync(TestContext.Current.CancellationToken);

        // Act
        await item.ClickAsync();

        // Assert — the device logs the input focus entering the share sheet as it comes to the front
        await log.WaitForLineAsync(line => line.Contains("input_focus", StringComparison.Ordinal) && line.Contains("Focus entering", StringComparison.Ordinal) && AndroidDevice.IsShareSheet(line), "the input focus entering the share sheet", TestContext.Current.CancellationToken);
    }
}
