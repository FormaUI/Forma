namespace Forma.Blazor.Browser.Tests.Components;

/// <summary>The symbols' interactions, in every runtime.</summary>
public sealed class SymbolsTests
{
    public sealed class Icon(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_the_glyph_it_is_given_and_name_only_the_mark_its_label_names(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "icon");
            await using var _ = context;
            var brand = page.Locator("#brand");
            var glyphPath = page.Locator("#glyph path").First;
            var drawn = await glyphPath.GetAttributeAsync("d");
            Assert.NotNull(drawn);

            // Act
            await page.Locator("#swap").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Star");
            await Assertions.Expect(glyphPath).Not.ToHaveAttributeAsync("d", drawn);
            await Assertions.Expect(page.Locator("#glyph")).ToHaveAttributeAsync("aria-hidden", "true");
            await Assertions.Expect(brand).ToHaveRoleAsync(AriaRole.Img);
            await Assertions.Expect(brand).ToHaveAccessibleNameAsync("Forma on GitHub");
        }
    }

    public sealed class Emoji(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_the_emoji_it_is_given_under_its_name(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "emoji");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var emoji = page.Locator("#emoji");
            await WaitForDrawnFromItsSheetAsync(page, "#emoji");
            await Assertions.Expect(emoji).ToHaveAccessibleNameAsync("grinning face");
            var drawn = await emoji.Locator("use").GetAttributeAsync("href");

            // Act
            await page.Locator("#swap").ClickAsync();

            // Assert
            await Assertions.Expect(emoji.Locator("use")).Not.ToHaveAttributeAsync("href", drawn!);
            await WaitForDrawnFromItsSheetAsync(page, "#emoji");
            await Assertions.Expect(emoji).ToHaveRoleAsync(AriaRole.Img);
            await Assertions.Expect(emoji).ToHaveAccessibleNameAsync("party popper");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("party popper");
        }
    }

    public sealed class EmojiPicker(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_pick_an_emoji_from_the_category_chosen_and_keep_it_among_the_recents(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "emoji-picker");
            await using var _ = context;
            var picker = page.Locator("#picker");
            var animals = picker.GetByRole(AriaRole.Tab, new() { Name = "Animals & Nature", Exact = true });

            // Act — the category chosen, its emoji drawn in the panel once its tab reads as chosen, and one of them picked
            await animals.ClickAsync();
            await Assertions.Expect(animals).ToHaveAttributeAsync("aria-selected", "true");
            await picker.GetByRole(AriaRole.Button, new() { Name = "monkey face", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("\U0001F435");
            await Assertions.Expect(animals).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(picker.GetByRole(AriaRole.Tab, new() { Name = "Recently Used", Exact = true })).ToBeVisibleAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_more_of_its_group_from_their_sheets_as_it_scrolls_to_its_end(string runtime)
        {
            // Arrange — the first of the group drawn from its sheet
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "emoji-picker");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var panel = page.Locator("#picker .forma-emoji-picker-panel");
            var cells = page.Locator("#picker .forma-emoji-picker-emoji");
            var sentinel = page.Locator("#picker .forma-emoji-picker-sentinel");
            await WaitForDrawnFromItsSheetAsync(page, "#picker .forma-emoji-picker-emoji svg");
            var first = await cells.CountAsync();

            // Act — the panel scrolled to its end, and again each time its group grows, until nothing is left to load
            var drawn = first;

            while (await sentinel.CountAsync() > 0)
            {
                await panel.EvaluateAsync("panel => { panel.scrollTop = panel.scrollHeight; }");
                await ComponentChecks.WaitForPageStateAsync(page, GrowingState, drawn, "The emoji picker drew no more of its group as it scrolled to its end");
                drawn = await cells.CountAsync();
            }

            // Assert
            Assert.True(drawn > first, $"The emoji picker drew {drawn} of its group, as many as the {first} it drew first.");
            await WaitForDrawnFromItsSheetAsync(page, "#picker .forma-emoji-picker-grid button:last-of-type svg");
            await Assertions.Expect(panel).ToBeVisibleAsync();
        }

        // Where the picker's group stands after a scroll: more drawn than before it, or all of it loaded, its sentinel gone.
        private const string GrowingState = """
            before => {
                const drawn = document.querySelectorAll('#picker .forma-emoji-picker-emoji').length;
                const isLoaded = document.querySelector('#picker .forma-emoji-picker-sentinel') === null;

                return { isReached: drawn > before || isLoaded, description: `${drawn} of its group are drawn, as before the scroll, and more is left to load` };
            }
            """;
    }

    // Waits until the sprite the element the selector names draws stands in the document, which its sheet's arrival puts there, failing
    // with the sprite it names, or that it names none.
    private static Task WaitForDrawnFromItsSheetAsync(IPage page, string selector)
        => ComponentChecks.WaitForPageStateAsync(
            page,
            """
            selector => {
                const href = document.querySelector(selector)?.querySelector('use')?.getAttribute('href');

                if (href == null) {
                    return { isReached: false, description: `${selector} draws no sprite` };
                }

                return { isReached: document.getElementById(href.slice(1)) !== null, description: `${selector} draws ${href}, which no sheet in the document holds` };
            }
            """,
            selector,
            $"{selector} wasn't drawn from its sheet");
}
