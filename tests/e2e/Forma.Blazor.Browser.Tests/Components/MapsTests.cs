namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

/// <summary>The world map's shading and its table, in every runtime.</summary>
public sealed partial class MapsTests
{
    public sealed class WorldMap(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_shade_each_country_by_its_class_and_keep_its_table_for_assistive_technology_without_a_tab_stop(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-map"));

            // Act
            await page.Keyboard.PressAsync("Tab");

            // Assert — Tab passes over the map, each country takes its class's step, one without a value none, and the table reads every value
            await Assertions.Expect(page.Locator("#after-map")).ToBeFocusedAsync();
            await Assertions.Expect(map.Locator("path[data-country='BR']")).ToHaveClassAsync(Step(1));
            await Assertions.Expect(map.Locator("path[data-country='FR']")).ToHaveClassAsync(Step(2));
            await Assertions.Expect(map.Locator("path[data-country='IN']")).ToHaveClassAsync(Step(3));
            await Assertions.Expect(map.Locator("path[data-country='US']")).ToHaveClassAsync(Step(4));
            await Assertions.Expect(map.Locator("path[data-country='AU']")).ToHaveClassAsync(Step(5));
            await Assertions.Expect(map.Locator("path[data-country='DE']")).Not.ToHaveClassAsync(AnyStep());
            await Assertions.Expect(page.GetByRole(AriaRole.Table, new() { Name = "Visitors", Exact = true }).Locator("tbody tr")).ToHaveCountAsync(5);
        }

        private static Regex Step(int step)
            => new($@"\bis-step-{step}\b");
    }

    [GeneratedRegex(@"\bis-step-")]
    private static partial Regex AnyStep();
}
