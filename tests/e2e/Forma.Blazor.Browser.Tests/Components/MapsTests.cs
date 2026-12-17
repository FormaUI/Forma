namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

/// <summary>The world map's shading, its readouts, selecting and choosing by pointer, touch and keyboard, its clusters' popovers and its table, in every runtime and statically.</summary>
public sealed partial class MapsTests
{
    public sealed class WorldMap(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_shade_each_country_by_its_class_and_show_the_readout_of_the_country_under_the_pointer(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");

            // Act
            await map.Locator("[data-country='BR'] path").HoverAsync();

            // Assert — each country takes its class's step, one without a value none, and Brazil's readout alone shows
            await Assertions.Expect(Country(map, "BR")).ToHaveClassAsync(Step(1));
            await Assertions.Expect(Country(map, "FR")).ToHaveClassAsync(Step(2));
            await Assertions.Expect(Country(map, "IN")).ToHaveClassAsync(Step(3));
            await Assertions.Expect(Country(map, "US")).ToHaveClassAsync(Step(4));
            await Assertions.Expect(Country(map, "AU")).ToHaveClassAsync(Step(5));
            await Assertions.Expect(Country(map, "DE")).Not.ToHaveClassAsync(AnyStep());
            await ExpectReadoutAsync(map, "Brazil", "5");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_choose_a_country_from_its_table_behind_the_toggle_a_map_to_choose_from_shows(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            var table = page.GetByRole(AriaRole.Table, new() { Name = "Visitors", Exact = true });
            await map.Locator(".forma-world-map-table-toggle").ClickAsync();
            await Assertions.Expect(table.Locator("tbody tr")).ToHaveCountAsync(6);

            // Act
            await table.GetByRole(AriaRole.Button, new() { Name = "Brazil", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("BR");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_read_the_countries_from_the_keyboard_from_the_highest_value_and_outline_the_one_it_reads(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            var control = map.Locator("input.forma-world-map-range");
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-map"));

            // Act — Tab reaches the range control on Australia, the highest value, and the arrow moves to the next
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(control).ToBeFocusedAsync();
            await Assertions.Expect(control).ToHaveAttributeAsync("aria-valuetext", "Australia, 45");
            await page.Keyboard.PressAsync("ArrowRight");

            // Assert — the United States read, said, outlined and its readout shown
            await Assertions.Expect(control).ToHaveAttributeAsync("aria-valuetext", "United States, 35");
            await Assertions.Expect(map.Locator(".forma-world-map-country.is-read")).ToHaveAttributeAsync("data-country", "US");
            await ExpectReadoutAsync(map, "United States", "35");
            await Assertions.Expect(Country(map, "US").Locator("path")).ToHaveCSSAsync("stroke-width", "2px");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_country_a_click_lands_on_and_choose_it_from_its_card(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            await ComponentChecks.WaitForInputRouteAsync(page, "#check", "map.select");

            // Act
            await map.Locator("[data-country='BR'] path").ClickAsync();
            await ExpectCardAsync(map, "Brazil", "5");
            await map.Locator(".forma-world-map-choose").ClickAsync();

            // Assert — Brazil outlined 2px apart from the keyboard's outline, and chosen
            await Assertions.Expect(Country(map, "BR")).ToHaveClassAsync(new Regex(@"\bis-selected\b"));
            await Assertions.Expect(Country(map, "BR").Locator("path")).ToHaveCSSAsync("stroke-width", "2px");
            await Assertions.Expect(map.Locator(".forma-world-map-choose")).ToHaveTextAsync("Show Regions");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("BR");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_country_a_tap_lands_on(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            await ComponentChecks.WaitForInputRouteAsync(page, "#check", "map.select");

            // Act
            await TapAsync(map.Locator("[data-country='IN'] path"));

            // Assert
            await ExpectCardAsync(map, "India", "25");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_country_its_range_control_reads_on_Enter_and_choose_it_from_the_keyboard(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            await ComponentChecks.WaitForInputRouteAsync(page, "#check", "map.select");
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-map"));
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(map.Locator("input.forma-world-map-range")).ToHaveAttributeAsync("aria-valuetext", "Australia, 45");

            // Act — Enter selects Australia, and Tab reaches the card's button, which Enter presses
            await page.Keyboard.PressAsync("Enter");
            await ExpectCardAsync(map, "Australia", "45");
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(map.Locator(".forma-world-map-choose")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(Country(map, "AU")).ToHaveClassAsync(new Regex(@"\bis-selected\b"));
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("AU");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_a_cluster_s_countries_in_its_popover_and_select_one_from_it(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            var popover = await OpenClusterAsync(page, map, "Hong Kong");

            // Act
            await popover.Locator("button.forma-world-map-cluster-country").Filter(new() { HasText = "Hong Kong" }).ClickAsync();

            // Assert — the popover closed, and Hong Kong selected
            await Assertions.Expect(popover).ToBeHiddenAsync();
            await ExpectCardAsync(map, "Hong Kong SAR China", "12");
        }

        [Fact]
        public async Task Should_show_the_readout_of_the_country_under_the_pointer_and_take_no_tab_stop_when_rendered_statically()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/world-map");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            var map = page.Locator("#check");
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-map"));

            // Act
            await map.Locator("[data-country='BR'] path").HoverAsync();
            await page.Keyboard.PressAsync("Tab");

            // Assert — the readout shows without a renderer, and Tab passes over the map, which leaves its range control out
            await ExpectReadoutAsync(map, "Brazil", "5");
            await Assertions.Expect(page.Locator("#after-map")).ToBeFocusedAsync();
            await Assertions.Expect(map.Locator("input.forma-world-map-range")).ToHaveCountAsync(0);
        }

        [Fact]
        public async Task Should_list_a_cluster_s_countries_in_its_popover_when_rendered_statically()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/world-map");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            var map = page.Locator("#check");

            // Act
            var popover = await OpenClusterAsync(page, map, "Hong Kong");

            // Assert — the browser opens the popover without a renderer, its countries text, which selects nothing
            await Assertions.Expect(popover.Locator(".forma-world-map-cluster-country")).ToHaveTextAsync([new Regex(@"^\s*Hong Kong SAR China\s+12\s*$"), new Regex(@"^\s*Macao SAR China\s+No data\s*$")]);
            await Assertions.Expect(popover.Locator("button")).ToHaveCountAsync(0);
        }

        private static ILocator Country(ILocator map, string code)
            => map.Locator($".forma-world-map-country[data-country='{code}']");

        // Opens the popover of the cluster the map draws holding the country named, and answers it once it shows.
        private static async Task<ILocator> OpenClusterAsync(IPage page, ILocator map, string name)
        {
            var opener = map.Locator(".forma-world-map-cluster-group").Filter(new() { HasText = name }).Locator("button.forma-world-map-cluster:visible");
            await opener.ClickAsync();
            var popover = page.Locator($"#{await opener.GetAttributeAsync("popovertarget")}");
            await Assertions.Expect(popover).ToBeVisibleAsync();

            return popover;
        }

        // A finger's press and release at the middle of the element, and the click the browser raises after them.
        private static async Task TapAsync(ILocator element)
        {
            var box = (await element.BoundingBoxAsync())!;
            var point = new { X = (double)box.X + (box.Width / 2), Y = (double)box.Y + (box.Height / 2) };
            await element.DispatchEventAsync("pointerdown", new { pointerType = "touch", isPrimary = true, pointerId = 7, button = 0, buttons = 1, bubbles = true, composed = true, cancelable = true, clientX = point.X, clientY = point.Y });
            await element.DispatchEventAsync("pointerup", new { pointerType = "touch", isPrimary = true, pointerId = 7, button = 0, buttons = 0, bubbles = true, composed = true, cancelable = true, clientX = point.X, clientY = point.Y });
            await element.DispatchEventAsync("click", new { pointerType = "touch", pointerId = 7, button = 0, detail = 1, bubbles = true, composed = true, cancelable = true, clientX = point.X, clientY = point.Y });
        }

        // Expects the selected country's card, naming the country and its value.
        private static async Task ExpectCardAsync(ILocator map, string name, string value)
        {
            await Assertions.Expect(map.Locator(".forma-world-map-card-name")).ToHaveTextAsync(name);
            await Assertions.Expect(map.Locator(".forma-world-map-card-value")).ToHaveTextAsync(value);
        }

        // Expects the map to show one readout, naming the country and its value.
        private static async Task ExpectReadoutAsync(ILocator map, string name, string value)
        {
            var shown = map.Locator(".forma-world-map-readout:visible");
            await Assertions.Expect(shown).ToHaveCountAsync(1);
            await Assertions.Expect(shown.Locator(".forma-world-map-readout-name")).ToHaveTextAsync(name);
            await Assertions.Expect(shown.Locator(".forma-world-map-readout-value")).ToHaveTextAsync(value);
        }

        private static Regex Step(int step)
            => new($@"\bis-step-{step}\b");
    }

    [GeneratedRegex(@"\bis-step-")]
    private static partial Regex AnyStep();
}
