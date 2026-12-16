namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

/// <summary>The world map's shading, its readouts from the pointer and from the keyboard, and its table, in every runtime and statically.</summary>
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

            // Assert — each country takes its class's step, one without a value none, Brazil's readout alone shows, and the table reads every value
            await Assertions.Expect(Country(map, "BR")).ToHaveClassAsync(Step(1));
            await Assertions.Expect(Country(map, "FR")).ToHaveClassAsync(Step(2));
            await Assertions.Expect(Country(map, "IN")).ToHaveClassAsync(Step(3));
            await Assertions.Expect(Country(map, "US")).ToHaveClassAsync(Step(4));
            await Assertions.Expect(Country(map, "AU")).ToHaveClassAsync(Step(5));
            await Assertions.Expect(Country(map, "DE")).Not.ToHaveClassAsync(AnyStep());
            await ExpectReadoutAsync(map, "Brazil", "5");
            await Assertions.Expect(page.GetByRole(AriaRole.Table, new() { Name = "Visitors", Exact = true }).Locator("tbody tr")).ToHaveCountAsync(5);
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

        private static ILocator Country(ILocator map, string code)
            => map.Locator($".forma-world-map-country[data-country='{code}']");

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
