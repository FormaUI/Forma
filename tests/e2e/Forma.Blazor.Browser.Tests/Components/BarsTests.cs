namespace Forma.Blazor.Browser.Tests.Components;

/// <summary>The bars' interactions, in every runtime.</summary>
public sealed class BarsTests
{
    public sealed class SearchToolbar(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_report_its_search_and_its_command(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "search-toolbar");
            await using var _ = context;
            var toolbar = page.Locator("#search-toolbar");

            // Act
            await toolbar.GetByRole(AriaRole.Searchbox, new() { Name = "Search Orders", Exact = true }).FillAsync("invoices");
            await toolbar.GetByRole(AriaRole.Button, new() { Name = "Export", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("invoices export");
        }
    }

    public sealed class SelectionToolbar(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_caption_the_selection_count_and_clear_it(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "selection-toolbar");
            await using var _ = context;
            var toolbar = page.Locator("#selection-toolbar");
            var caption = toolbar.Locator(".forma-selection-toolbar-caption");
            // The first selection opens the toolbar above the button, moving the button down, so the second press waits for the count it
            // drew, and with it the toolbar's opening, rather than landing where the button stood.
            await page.Locator("#select").ClickAsync();
            await Assertions.Expect(caption).ToHaveTextAsync("1 selected");
            await page.Locator("#select").ClickAsync();
            await Assertions.Expect(caption).ToHaveTextAsync("2 selected");

            // Act
            await toolbar.GetByRole(AriaRole.Button, new() { Name = "Clear Selection", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(caption).ToHaveTextAsync("0 selected");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("0");
        }
    }

    public sealed class StatusStrip(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_read_out_what_the_page_changes_and_run_its_command(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "status-strip");
            await using var _ = context;
            var strip = page.Locator("#status-strip");
            var readout = strip.GetByRole(AriaRole.Status);
            await Assertions.Expect(readout).ToHaveTextAsync("0 words");

            // Act
            await page.Locator("#add-word").ClickAsync();
            await page.Locator("#add-word").ClickAsync();
            await strip.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(readout).ToHaveTextAsync("2 words");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("save");
        }
    }

    public sealed class Toolbar(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_run_its_commands_and_move_focus_along_it_by_arrow_keys(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "toolbar");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var toolbar = page.GetByRole(AriaRole.Toolbar, new() { Name = "Formatting", Exact = true });
            var bold = toolbar.GetByRole(AriaRole.Button, new() { Name = "Bold", Exact = true });
            var italic = toolbar.GetByRole(AriaRole.Button, new() { Name = "Italic", Exact = true });
            var underline = toolbar.GetByRole(AriaRole.Button, new() { Name = "Underline", Exact = true });

            // The toolbar takes the arrow keys once its script has taken every control but one out of the tab order, a script's
            // first answer.
            await Assertions.Expect(italic).ToHaveAttributeAsync("tabindex", "-1");

            // Act
            await bold.ClickAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(italic).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("End");
            await Assertions.Expect(underline).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("bold underline");
            await Assertions.Expect(underline).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_run_the_command_its_shortcut_names_in_its_target_until_it_is_hidden(string runtime)
        {
            // Arrange — Bold's shortcut run in the text area, then the toolbar's items swapped for Italic's
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "toolbar");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var editor = page.Locator("#editor");
            var result = page.Locator("#shortcut-result");
            var shortcuts = page.GetByRole(AriaRole.Toolbar, new() { Name = "Shortcuts", Exact = true });

            // A shortcut answers once its button is enabled, as the registration carrying it has answered.
            await Assertions.Expect(shortcuts.GetByRole(AriaRole.Button, new() { Name = "Bold", Exact = true })).ToBeEnabledAsync();
            await ComponentChecks.PressWhenEnabledAsync(editor, "Control+b");
            await Assertions.Expect(result).ToHaveTextAsync("bold");
            await page.Locator("#swap").ClickAsync();
            await Assertions.Expect(shortcuts.GetByRole(AriaRole.Button, new() { Name = "Italic", Exact = true })).ToBeEnabledAsync();

            // Act — Bold's shortcut pressed between two of Italic's, so the commands read in full only once every press was answered
            await ComponentChecks.PressWhenEnabledAsync(editor, "Control+i");
            await ComponentChecks.PressWhenEnabledAsync(editor, "Control+b");
            await ComponentChecks.PressWhenEnabledAsync(editor, "Control+i");
            await Assertions.Expect(result).ToHaveTextAsync("bold italic italic");
            await page.Locator("#hide").ClickAsync();
            await ComponentChecks.WaitForNoInputScopeAsync(page, "#editor");
            await ComponentChecks.PressWhenEnabledAsync(editor, "Control+i");
            await ComponentChecks.SettleAsync(page);

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("bold italic italic");
        }
    }
}
