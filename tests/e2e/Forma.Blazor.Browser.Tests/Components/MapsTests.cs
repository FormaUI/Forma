namespace Forma.Blazor.Browser.Tests.Components;

using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>The world map's shading, its readouts, selecting and choosing by pointer, touch and keyboard, its clusters' popovers and its table, in every runtime and statically, and its patterns and borders in forced colors and print.</summary>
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
            await Assertions.Expect(Country(map, "DZ")).ToHaveClassAsync(Step(2));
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
            await Assertions.Expect(table.Locator("tbody tr")).ToHaveCountAsync(7);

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

            // Assert — Brazil outlined apart from the keyboard's outline, and chosen
            await Assertions.Expect(Country(map, "BR")).ToHaveClassAsync(new Regex(@"\bis-selected\b"));
            await ExpectSelectionOutlineAsync(map, "BR");
            await Assertions.Expect(map.Locator(".forma-world-map-choose")).ToHaveTextAsync("Show Regions");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("BR");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_country_tapped_before_its_scope_registers_once_it_does(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late, and the map's held
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var map = page.Locator("#check");
            await ComponentChecks.WaitForPageStateAsync(page, "() => ({ isReached: globalThis.formaCountHeldScriptCalls() > 0, description: 'no registration was held' })", null, "The map's registration wasn't held");

            // Act — India tapped while the registration is held, then the registration answered
            await TapAsync(map.Locator("[data-country='IN'] path"));
            await InteropHold.ReleaseAsync(page);

            // Assert — the tap selected India once the map's scope registered
            await ExpectCardAsync(map, "India", "25");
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

            // Act — Enter selects Australia, which the map announces, and Tab reaches the card's button, in a group Australia names,
            // which Enter presses
            await page.Keyboard.PressAsync("Enter");
            await ExpectCardAsync(map, "Australia", "45");
            await Assertions.Expect(map.Locator(".forma-world-map-announcement")).ToHaveTextAsync("Australia, 45, selected");
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(map.GetByRole(AriaRole.Group, new() { Name = "Australia", Exact = true }).GetByRole(AriaRole.Button, new() { Name = "Show Regions", Exact = true })).ToBeFocusedAsync();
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
        public async Task Should_show_the_readout_of_the_country_under_the_pointer_and_open_its_table_from_the_keyboard_when_rendered_statically()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/world-map");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            var map = page.Locator("#check");
            var table = page.GetByRole(AriaRole.Table, new() { Name = "Visitors", Exact = true });
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-map"));

            // Act
            await map.Locator("[data-country='BR'] path").HoverAsync();
            await ExpectReadoutAsync(map, "Brazil", "5");
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(map.Locator("summary.forma-world-map-table-toggle")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");

            // Assert — the readout showed without a renderer, and Tab reaches the table's toggle in place of the range control the map
            // leaves out, which Enter opens on the values from the highest
            await Assertions.Expect(map.Locator("input.forma-world-map-range")).ToHaveCountAsync(0);
            await Assertions.Expect(table).ToBeVisibleAsync();
            await Assertions.Expect(table.Locator("tbody tr").First).ToHaveTextAsync(new Regex(@"^\s*Australia\s*45\s*$"));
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

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_fill_each_class_with_a_pattern_of_its_own_and_keep_the_selection_s_mark_in_forced_colors(string runtime)
        {
            // Arrange — Hong Kong, in a cluster, selected from its popover
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#check");
            var popover = await OpenClusterAsync(page, map, "Hong Kong");
            await popover.Locator("button.forma-world-map-cluster-country").Filter(new() { HasText = "Hong Kong" }).ClickAsync();
            await ExpectCardAsync(map, "Hong Kong SAR China", "12");

            // Act
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

            // Assert — the patterns, the ring marking the selected cluster, which forced colors would otherwise drop, and Australia,
            // in the solid last step, outlined apart from its shape once selected
            await ExpectPatternsAsync(page, map);
            await Assertions.Expect(map.Locator(".forma-world-map-cluster-group.is-selected > .forma-world-map-cluster:visible")).ToHaveCSSAsync("box-shadow", new Regex("^(?!none$)."));
            await Country(map, "AU").Locator("path").ClickAsync();
            await ExpectCardAsync(map, "Australia", "45");
            await ExpectSelectionOutlineAsync(map, "AU");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_fill_each_class_with_a_pattern_of_its_own_in_print(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;

            // Act
            await page.EmulateMediaAsync(new() { Media = Media.Print });

            // Assert
            await ExpectPatternsAsync(page, page.Locator("#check"));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_neighbors_in_the_two_densest_classes_apart_by_their_borders_in_forced_colors_and_print(string runtime)
        {
            // Arrange — China, Mongolia and the United States in the fourth class, Mexico, Kazakhstan and Russia in the fifth
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "world-map");
            await using var _ = context;
            var map = page.Locator("#neighbors");
            (string First, string Second)[] neighbors = [("CN", "MN"), ("US", "MX"), ("KZ", "RU")];

            foreach (var media in (PageEmulateMediaOptions[])[new() { ForcedColors = ForcedColors.Active }, new() { ForcedColors = ForcedColors.None, Media = Media.Print }])
            {
                // Act
                await page.EmulateMediaAsync(media);

                // Assert — along each shared border, the border draws lighter than either country beside it
                foreach (var (first, second) in neighbors)
                {
                    var (border, firstSide, secondSide) = await ReadBorderAsync(page, map, first, second);
                    Assert.True(border - Math.Max(firstSide, secondSide) > 0.1, string.Create(CultureInfo.InvariantCulture, $"With {(media.Media == Media.Print ? "print" : "forced colors")}, the border between {first} and {second} draws {border:P0} of the way from the text color to the surface, and the countries beside it {firstSide:P0} and {secondSide:P0}."));
                }
            }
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

        // Expects the selected country outlined in the text color, apart from its shape by a ring in the surface, which its shape's
        // border draws.
        private static async Task ExpectSelectionOutlineAsync(ILocator map, string code)
        {
            var (ink, surface) = await ReadInkAndSurfaceAsync(map);
            var outline = map.Locator(".forma-world-map-selection path");
            var shape = Country(map, code).Locator("path");
            await Assertions.Expect(outline).ToHaveCSSAsync("stroke", ink);
            await Assertions.Expect(outline).ToHaveCSSAsync("stroke-width", "6px");
            await Assertions.Expect(shape).ToHaveCSSAsync("stroke", surface);
            await Assertions.Expect(shape).ToHaveCSSAsync("stroke-width", "2px");
            Assert.Equal(await shape.GetAttributeAsync("d"), await outline.GetAttributeAsync("d"));
        }

        // The map's text color and its surface, as its patterns paint them.
        private static async Task<(string Ink, string Surface)> ReadInkAndSurfaceAsync(ILocator map)
        {
            var colors = await map.EvaluateAsync<string[]>("map => ['.forma-world-map-pattern-ink', '.forma-world-map-pattern-surface'].map(part => getComputedStyle(map.querySelector(part)).fill)");

            return (colors[0], colors[1]);
        }

        // Expects each class's countries filled with its step's pattern and a country without a value plain on the surface, bordered in
        // the text color, the dots and the legend's keys repeating them, and each class's countries painted darker than the class
        // before, from sparse to solid.
        private static async Task ExpectPatternsAsync(IPage page, ILocator map)
        {
            var (ink, surface) = await ReadInkAndSurfaceAsync(map);
            var fills = await map.EvaluateAsync<string[]>("""
                (map, surface) => ['BR', 'DZ', 'IN', 'US', 'AU', 'DE'].map(code => {
                    const fill = getComputedStyle(map.querySelector(`[data-country='${code}'] path`)).fill;
                    const id = /#([^")]+)/.exec(fill)?.[1];
                    return id === undefined ? (fill === surface ? 'plain' : fill)
                        : document.getElementById(id)?.localName === 'pattern' ? `pattern ${id.slice(id.lastIndexOf('-') + 1)}` : `missing ${id}`;
                })
                """, surface);
            var keys = await map.EvaluateAsync<string[]>("""
                (map, [ink, surface]) => [...map.querySelectorAll('.forma-world-map-legend .forma-world-map-key')].map(key => {
                    const style = getComputedStyle(key);
                    return style.backgroundImage !== 'none' ? 'pattern'
                        : style.backgroundColor === ink ? 'ink'
                        : style.backgroundColor === surface ? 'plain' : style.backgroundColor;
                })
                """, new[] { ink, surface });
            // Cabo Verde, in the first class, and the Maldives, without a value, each drawn as a dot at the check's width
            var dots = await map.EvaluateAsync<string[]>("""
                (map, surface) => ['CV', 'MV'].map(code => {
                    const dot = [...map.querySelectorAll(`[data-country='${code}'] .forma-world-map-dot`)].find(each => getComputedStyle(each).display !== 'none');
                    const style = getComputedStyle(dot);
                    return style.backgroundImage.startsWith('radial-gradient') ? 'pattern 1'
                        : style.backgroundImage === 'none' && style.backgroundColor === surface ? 'plain' : style.backgroundImage;
                })
                """, surface);
            var shares = new List<double>();
            foreach (var code in (string[])["BR", "DZ", "IN", "US", "AU"])
            {
                shares.Add(await ReadInkShareAsync(page, map, code, ink, surface));
            }

            var reading = $"The classes' patterns paint {string.Join(", ", shares.Select(share => share.ToString("P0", CultureInfo.InvariantCulture)))} of their countries in the text color.";
            Assert.Multiple(
                () => Assert.NotEqual(ink, surface),
                () => Assert.Equal(["pattern 1", "pattern 2", "pattern 3", "pattern 4", "pattern 5", "plain"], fills),
                () => Assert.Equal(["pattern", "pattern", "pattern", "pattern", "ink", "plain"], keys),
                () => Assert.Equal(["pattern 1", "plain"], dots),
                () => Assert.True(shares[0] > 0.05, reading),
                () => Assert.True(shares[4] > 0.95, reading),
                () => Assert.All(shares.Zip(shares.Skip(1)), pair => Assert.True(pair.Second - pair.First > 0.08, reading)));
            await Assertions.Expect(Country(map, "DE").Locator("path")).ToHaveCSSAsync("stroke", ink);
        }

        // How far from the text color toward the surface the border between two neighbors draws, and each country 3 pixels beside it,
        // at the median of the points along the border they share, so a pattern's holes leave the reading alone, read from a screenshot
        // of the drawing scrolled into view.
        private static async Task<(double Border, double First, double Second)> ReadBorderAsync(IPage page, ILocator map, string first, string second)
        {
            await map.Locator(".forma-world-map-drawing").EvaluateAsync("drawing => drawing.scrollIntoView({ block: 'center' })");
            var (ink, surface) = await ReadInkAndSurfaceAsync(map);
            var samples = await map.EvaluateAsync<double[][]>("""
                (map, [first, second, gap]) => {
                    const [inFirst, inSecond] = [first, second].map(code => map.querySelector(`[data-country='${code}'] path`));
                    const matrix = inFirst.getScreenCTM();
                    const step = gap / matrix.a;
                    const length = inFirst.getTotalLength();
                    const count = 6000;
                    const inside = (path, point, normal, distance) => path.isPointInFill(new DOMPoint(point.x + (normal[0] * distance * step), point.y + (normal[1] * distance * step)));
                    const shared = [];
                    for (let index = 1; index < count - 1; index++) {
                        const [before, point, after] = [index - 1, index, index + 1].map(each => inFirst.getPointAtLength(length * each / count));
                        const chord = Math.hypot(after.x - before.x, after.y - before.y);
                        if (chord === 0 || chord > 4 * length / count) {
                            continue;
                        }

                        const normal = [-(after.y - before.y) / chord, (after.x - before.x) / chord];
                        for (const sign of [1, -1]) {
                            const toFirst = [normal[0] * sign, normal[1] * sign];
                            if ([1, 2].every(distance => inside(inFirst, point, toFirst, distance) && inside(inSecond, point, toFirst, -distance))) {
                                shared.push([point.x, point.y, point.x + (toFirst[0] * step), point.y + (toFirst[1] * step), point.x - (toFirst[0] * step), point.y - (toFirst[1] * step)]);
                            }
                        }
                    }

                    const toViewport = ([x, y]) => [(matrix.a * x) + matrix.e, (matrix.d * y) + matrix.f];
                    return shared.map(sample => [0, 2, 4].flatMap(offset => toViewport(sample.slice(offset, offset + 2))));
                }
                """, new object[] { first, second, 3 });
            Assert.True(samples.Length >= 10, $"The border between {first} and {second} is found at {samples.Length} points.");
            var across = samples.SelectMany(sample => (double[])[sample[0], sample[2], sample[4]]).ToArray();
            var down = samples.SelectMany(sample => (double[])[sample[1], sample[3], sample[5]]).ToArray();
            var (left, top) = (Math.Floor(across.Min()) - 2, Math.Floor(down.Min()) - 2);
            var (right, bottom) = (Math.Ceiling(across.Max()) + 2, Math.Ceiling(down.Max()) + 2);
            var png = await page.ScreenshotAsync(new() { Clip = new() { X = (float)left, Y = (float)top, Width = (float)(right - left), Height = (float)(bottom - top) } });
            var levels = await page.EvaluateAsync<double[]>("""
                async ([png, samples, left, top, ink, surface]) => {
                    const image = new Image();
                    image.src = `data:image/png;base64,${png}`;
                    await image.decode();
                    const canvas = document.createElement('canvas');
                    [canvas.width, canvas.height] = [image.width, image.height];
                    const context = canvas.getContext('2d');
                    context.drawImage(image, 0, 0);
                    const pixels = context.getImageData(0, 0, image.width, image.height).data;
                    const level = color => color.match(/\d+/g).slice(0, 3).reduce((sum, part) => sum + Number(part), 0) / 3;
                    const [inkLevel, surfaceLevel] = [level(ink), level(surface)];
                    const read = (x, y) => {
                        const offset = ((Math.floor((y - top) * devicePixelRatio) * image.width) + Math.floor((x - left) * devicePixelRatio)) * 4;
                        return (((pixels[offset] + pixels[offset + 1] + pixels[offset + 2]) / 3) - inkLevel) / (surfaceLevel - inkLevel);
                    };
                    return [0, 2, 4].map(offset => samples.map(sample => read(sample[offset], sample[offset + 1])).sort((first, second) => first - second)[Math.floor(samples.length / 2)]);
                }
                """, new object[] { Convert.ToBase64String(png), samples, left, top, ink, surface });

            return (levels[0], levels[1], levels[2]);
        }

        // The share of the country's paint in the ink rather than the surface, read from a screenshot of a square inside its shape.
        private static async Task<double> ReadInkShareAsync(IPage page, ILocator map, string code, string ink, string surface)
        {
            const int Size = 32;
            var corner = await Country(map, code).Locator("path").EvaluateAsync<double[]?>("""
                (path, size) => {
                    const matrix = path.getScreenCTM();
                    const box = path.getBBox();
                    const [halfWidth, halfHeight] = [size / 2 / matrix.a, size / 2 / matrix.d];
                    const covers = ([x, y]) => [-1, 0, 1].every(across => [-1, 0, 1].every(down => path.isPointInFill(new DOMPoint(x + (across * halfWidth), y + (down * halfHeight)))));
                    const middle = [box.x + (box.width / 2), box.y + (box.height / 2)];
                    const centers = Array.from({ length: 39 * 39 }, (_, index) => [box.x + (box.width * ((index % 39) + 1) / 40), box.y + (box.height * (Math.floor(index / 39) + 1) / 40)]);
                    const center = centers.sort((first, second) => Math.hypot(first[0] - middle[0], first[1] - middle[1]) - Math.hypot(second[0] - middle[0], second[1] - middle[1])).find(covers);
                    return center === undefined ? null : [(matrix.a * (center[0] - halfWidth)) + matrix.e, (matrix.d * (center[1] - halfHeight)) + matrix.f];
                }
                """, Size);
            Assert.True(corner is not null, $"A square {Size} pixels across fits nowhere inside {code}'s shape.");
            var png = await page.ScreenshotAsync(new() { Clip = new() { X = (float)corner[0], Y = (float)corner[1], Width = Size, Height = Size } });

            return await page.EvaluateAsync<double>("""
                async ([png, ink, surface]) => {
                    const image = new Image();
                    image.src = `data:image/png;base64,${png}`;
                    await image.decode();
                    const canvas = document.createElement('canvas');
                    [canvas.width, canvas.height] = [image.width, image.height];
                    const context = canvas.getContext('2d');
                    context.drawImage(image, 0, 0);
                    const pixels = context.getImageData(0, 0, image.width, image.height).data;
                    let total = 0;
                    for (let index = 0; index < pixels.length; index += 4) {
                        total += (pixels[index] + pixels[index + 1] + pixels[index + 2]) / 3;
                    }

                    const level = color => color.match(/\d+/g).slice(0, 3).reduce((sum, part) => sum + Number(part), 0) / 3;
                    return ((total / (pixels.length / 4)) - level(surface)) / (level(ink) - level(surface));
                }
                """, new[] { Convert.ToBase64String(png), ink, surface });
        }

        private static Regex Step(int step)
            => new($@"\bis-step-{step}\b");
    }

    [GeneratedRegex(@"\bis-step-")]
    private static partial Regex AnyStep();
}
