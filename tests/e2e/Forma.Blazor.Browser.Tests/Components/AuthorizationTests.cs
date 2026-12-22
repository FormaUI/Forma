namespace Forma.Blazor.Browser.Tests.Components;

/// <summary>The authorize route view keeping its layout's instance across moves between two of its pages while the next page is authorized, moving the focus once the destination is shown, in every runtime, and writing the committed page statically.</summary>
public sealed class AuthorizationTests
{
    public sealed class AuthorizeRouteView(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_layout_while_the_next_page_is_authorized_and_focus_the_page_once_shown(string runtime)
        {
            // Arrange — the first page shown in the layout's first instance, and the gate shut
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "authorize-route-view");
            await using var _ = context;
            var destination = page.Locator(".check-destination");
            var layoutInstance = page.Locator("#layout-instance");
            await Assertions.Expect(destination).ToHaveTextAsync("First Page");
            await Assertions.Expect(layoutInstance).ToHaveTextAsync("1");
            await page.Locator("#shut-gate").ClickAsync();

            // Act — from the keyboard, so the control pressed holds the focus in every engine
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#to-second"));
            await page.Keyboard.PressAsync("Enter");
            await ComponentChecks.SettleAsync(page);

            // Assert — the first page stands in its layout, the focus on the control pressed, until the gate opens;
            // then the second page stands in the same instance of the layout, holding the focus
            await Assertions.Expect(destination).ToHaveTextAsync("First Page");
            await Assertions.Expect(page.Locator("#to-second")).ToBeFocusedAsync();
            await page.Locator("#open-gate").ClickAsync();
            await Assertions.Expect(destination).ToHaveTextAsync("Second Page");
            await ComponentChecks.ExpectFocusedAsync(page, destination);
            await Assertions.Expect(layoutInstance).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_layout_through_moves_back_and_forth_once_each_is_authorized(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "authorize-route-view");
            await using var _ = context;
            var destination = page.Locator(".check-destination");
            await Assertions.Expect(destination).ToHaveTextAsync("First Page");

            // Act
            await page.Locator("#to-second").ClickAsync();
            await Assertions.Expect(destination).ToHaveTextAsync("Second Page");
            await page.Locator("#to-first").ClickAsync();

            // Assert
            await Assertions.Expect(destination).ToHaveTextAsync("First Page");
            await Assertions.Expect(page.Locator("#layout-instance")).ToHaveTextAsync("1");
        }

        [Fact]
        public async Task Should_write_the_committed_page_in_its_layout_when_rendered_statically()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;

            // Act
            await PageNavigations.GotoAsync(page, "static/authorize-route-view");

            // Assert — the static render waited for the page's check, so it wrote the page rather than the authorizing state
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            await Assertions.Expect(page.Locator("#layout-body .check-destination")).ToHaveTextAsync("First Page");
            await Assertions.Expect(page.Locator("#layout-instance")).ToHaveTextAsync("1");
            await Assertions.Expect(page.Locator("#layout-body")).Not.ToContainTextAsync("Authorizing");
        }
    }
}
