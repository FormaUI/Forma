namespace Forma.Blazor.Browser.Tests.Components;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The menus' main interactions, in every runtime.</summary>
public sealed class MenusTests
{
    public sealed class DropDownMenu(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_move_through_its_items_by_arrow_keys_and_run_the_focused_one(string runtime)
        {
            // Arrange — the menu opened on its first item, then moved down twice, out of the group and past the divider, and up once
            var (context, page) = await OpenAsync(host, runtime, "drop-down-menu");
            await using var _ = context;
            var trigger = page.Locator("#menu");
            var menu = page.GetByRole(AriaRole.Menu);
            await trigger.ClickAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await Assertions.Expect(menu).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("ArrowDown");
            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(page.Locator("#delete")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("ArrowUp");
            await Assertions.Expect(page.Locator("#duplicate")).ToBeFocusedAsync();

            // Act
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Duplicate");
            await Assertions.Expect(menu).ToBeHiddenAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(trigger).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_before_a_command_asks_for_confirmation_and_hold_the_focus_on_its_trigger_after(string runtime)
        {
            // Arrange — the menu opened
            var (context, page) = await OpenAsync(host, runtime, "drop-down-menu");
            await using var _ = context;
            var trigger = page.Locator("#menu");
            var menu = page.GetByRole(AriaRole.Menu);
            var dialog = page.GetByRole(AriaRole.Dialog);
            await trigger.ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));

            // Act
            await page.Locator("#delete").ClickAsync();

            // Assert — the menu gone while the dialog asks
            await Assertions.Expect(dialog).ToContainTextAsync("Delete the file?");
            await Assertions.Expect(menu).ToBeHiddenAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");

            // Act
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Keep", Exact = true }).ClickAsync();

            // Assert — the focus on the trigger once the dialog is answered
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Keep");
            await Assertions.Expect(dialog).ToBeHiddenAsync();
            await Assertions.Expect(trigger).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hold_tab_within_itself_and_wrap_at_either_end(string runtime)
        {
            // Arrange — the menu opened and moved to its last item
            var (context, page) = await OpenAsync(host, runtime, "drop-down-menu");
            await using var _ = context;
            await page.Locator("#menu").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = page.GetByRole(AriaRole.Menu) }));
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("End");
            await Assertions.Expect(page.Locator("#pin")).ToBeFocusedAsync();

            // Act
            await page.Keyboard.PressAsync("Tab");

            // Assert
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Shift+Tab");
            await Assertions.Expect(page.Locator("#pin")).ToBeFocusedAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Menu)).ToBeVisibleAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_to_an_item_drawn_ahead_of_the_rest_while_open_by_its_place_on_the_page(string runtime)
        {
            // Arrange — Pin, the last item, run by keyboard, which keeps the menu open and draws Unpin first
            var (context, page) = await OpenAsync(host, runtime, "drop-down-menu");
            await using var _ = context;
            await page.Locator("#menu").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = page.GetByRole(AriaRole.Menu) }));
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("End");
            await Assertions.Expect(page.Locator("#pin")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#unpin")).ToBeVisibleAsync();

            // Act
            await page.Keyboard.PressAsync("Home");

            // Assert
            await Assertions.Expect(page.Locator("#unpin")).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_to_the_item_whose_label_the_typed_characters_begin(string runtime)
        {
            // Arrange — the menu opened on Rename, its type-ahead's pause one no check outlasts, since the order of the keys is what it reads
            var (context, page) = await OpenAsync(host, runtime, $"drop-down-menu?{LongTypeAheadPause}");
            await using var _ = context;
            await page.Locator("#menu").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = page.GetByRole(AriaRole.Menu) }));
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();

            // Act — "d" reaches Duplicate, and "de" moves on to Delete
            await TypeAsync(page, runtime, "de");

            // Assert — the focus on Delete, nothing run
            await Assertions.Expect(page.Locator("#delete")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#result")).ToBeEmptyAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_trigger_disabled_until_its_arrows_are_registered_and_open_on_them_once_they_are(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late
            var (context, page) = await OpenAsync(host, runtime, "drop-down-menu", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var trigger = page.Locator("#menu");
            await Assertions.Expect(trigger).ToBeDisabledAsync();

            // Act
            await InteropHold.ReleaseAsync(page);
            await Assertions.Expect(trigger).ToBeEnabledAsync();
            await PressWhenEnabledAsync(trigger, "ArrowDown");

            // Assert — the menu open on its first item
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_focus_its_page_gives_it_before_its_arrows_are_registered_and_open_on_them_once_they_are(string runtime)
        {
            // Arrange — the page focusing the trigger in its first render, the input router's registrations held in the page, as a busy page
            // answers them late
            var (context, page) = await OpenAsync(host, runtime, "drop-down-menu-focus", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var trigger = page.Locator("#menu");
            await Assertions.Expect(page.Locator("#asked")).ToHaveTextAsync("menu");
            await Assertions.Expect(trigger).ToBeDisabledAsync();
            await Assertions.Expect(trigger).ToBeFocusedAsync();

            // Act — the registrations answered, and an early run's scripts released, the focus still on the trigger as it becomes ready
            await InteropHold.ReleaseAsync(page);
            await ReleaseScriptsAsync(page);
            await Assertions.Expect(trigger).ToBeEnabledAsync();
            await Assertions.Expect(trigger).ToBeFocusedAsync();
            await PressWhenEnabledAsync(trigger, "ArrowDown");

            // Assert — the menu open on its first item
            await Assertions.Expect(page.Locator("#rename")).ToBeFocusedAsync();
        }
    }

    public sealed class OverflowMenu(BrowserHost host)
    {
        private static readonly string[] OverflowCommands = ["Pin", "Archive", "Delete"];

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_its_items_and_run_the_one_chosen(string runtime)
        {
            // Arrange — the menu opened from its ellipsis, listing its items
            var (context, page) = await OpenAsync(host, runtime, "overflow-menu");
            await using var _ = context;
            var trigger = page.Locator("#more");
            var menu = page.GetByRole(AriaRole.Menu);
            await trigger.ClickAsync();
            await Assertions.Expect(trigger).ToHaveAccessibleNameAsync("More Actions");
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitem)).ToHaveTextAsync(OverflowCommands);

            // Act
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Archive", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Archive");
            await Assertions.Expect(menu).ToBeHiddenAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "false");
        }
    }

    public sealed class LanguagePicker(BrowserHost host)
    {
        private static readonly string[] LanguageNames = ["English, Complete", "Español, Partly Written", "עברית, Empty, Read Only"];

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_each_language_by_its_state_and_report_the_one_chosen(string runtime)
        {
            // Arrange — the menu opened from the trigger naming the language shown, listing each language with its state
            var (context, page) = await OpenAsync(host, runtime, "language-picker");
            await using var _ = context;
            var trigger = page.Locator("#language");
            var menu = page.GetByRole(AriaRole.Menu);
            await Assertions.Expect(trigger).ToHaveAccessibleNameAsync("Language: English, Complete");
            await trigger.ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            var items = menu.GetByRole(AriaRole.Menuitemradio);
            for (var index = 0; index < LanguageNames.Length; index++)
            {
                await Assertions.Expect(items.Nth(index)).ToHaveAccessibleNameAsync(LanguageNames[index]);
            }

            await Assertions.Expect(items.Nth(0)).ToHaveAttributeAsync("aria-checked", "true");

            // Act
            await items.Nth(1).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("es");
            await Assertions.Expect(menu).ToBeHiddenAsync();
            await Assertions.Expect(trigger).ToHaveAccessibleNameAsync("Language: Español, Partly Written");
            await Assertions.Expect(trigger.Locator(".forma-language-picker-name")).ToHaveAttributeAsync("lang", "es");
        }

        // Where each listed language's state ends, at its inline end.
        private const string StateEnds = "() => [...document.querySelectorAll('[role=menu] .forma-language-picker-state')].map(state => { const box = state.getBoundingClientRect(); return getComputedStyle(state).direction === 'rtl' ? box.left : box.right; })";

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_end_each_language_s_state_at_one_edge_the_chosen_one_s_among_them(string runtime)
        {
            // Arrange — English chosen, its item marked with the check the others lack
            var (context, page) = await OpenAsync(host, runtime, "language-picker");
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);

            // Act
            await page.Locator("#language").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));

            // Assert
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitemradio).Nth(0)).ToHaveAttributeAsync("aria-checked", "true");
            await WaitInPageAsync(page, $"() => {{ const ends = ({StateEnds})(); return ends.length === 3 && ends.every(end => Math.abs(end - ends[0]) < 0.5); }}", $"() => `the states end at ${{JSON.stringify(({StateEnds})())}}`", null, "The languages' states don't end at one edge");
        }

        // The color scheme the empty mark a selector names draws in, and the contrast of its inside with the surface beneath it.
        private const string EmptyMarkReading = """
            selector => {
                const canvas = document.createElement('canvas');
                canvas.width = canvas.height = 1;
                const pen = canvas.getContext('2d', { willReadFrequently: true });
                const read = color => { pen.clearRect(0, 0, 1, 1); pen.fillStyle = color; pen.fillRect(0, 0, 1, 1); const [r, g, b, a] = pen.getImageData(0, 0, 1, 1).data; return [r, g, b, a / 255]; };
                const over = (top, under) => top.slice(0, 3).map((channel, index) => channel * top[3] + under[index] * (1 - top[3]));
                const luminance = rgb => { const [r, g, b] = rgb.map(value => { value /= 255; return value <= 0.03928 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4; }); return 0.2126 * r + 0.7152 * g + 0.0722 * b; };
                const contrast = (first, second) => { const [lighter, darker] = [luminance(first), luminance(second)].sort((a, b) => b - a); return (lighter + 0.05) / (darker + 0.05); };
                const surfaceBeneath = element => {
                    const layers = [];
                    for (let current = element; current; current = current.parentElement) {
                        const layer = read(getComputedStyle(current).backgroundColor);
                        if (layer[3] > 0) { layers.push(layer); }
                        if (layer[3] === 1) { break; }
                    }
                    return layers.reverse().reduce((under, layer) => over(layer, under), [255, 255, 255]);
                };
                const mark = document.querySelector(selector);
                const surface = surfaceBeneath(mark.parentElement);
                return { scheme: getComputedStyle(mark).colorScheme, contrast: contrast(over(read(getComputedStyle(mark).backgroundColor), surface), surface) };
            }
            """;

        private const string TriggerEmptyMark = "#language .forma-language-picker-fill-empty";
        private const string MenuEmptyMark = "[role=menu] .forma-language-picker-fill-empty";

        // Waits until the empty mark a selector names draws in a scheme, its inside apart from what it sits on by the 3:1 a part of a graphic a reader needs takes.
        private static Task WaitForEmptyMarkApartAsync(IPage page, string selector, string scheme, string surface)
            => WaitInPageAsync(page, $"({{ selector, scheme }}) => {{ const reading = ({EmptyMarkReading})(selector); return reading.scheme === scheme && reading.contrast >= 3; }}", $"({{ selector }}) => `the empty mark draws in ${{JSON.stringify(({EmptyMarkReading})(selector))}}`", new { selector, scheme }, $"An empty mark's inside reads as {surface} beneath it in the {scheme} scheme");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_tint_the_inside_of_an_empty_mark_apart_from_its_trigger_in_any_state_and_its_menu_in_either_scheme(string runtime)
        {
            // Arrange — Hebrew listed with nothing written, its mark one circle with an empty inside
            var (context, page) = await OpenAsync(host, runtime, "language-picker");
            await using var _ = context;
            var trigger = page.Locator("#language");
            var menu = page.GetByRole(AriaRole.Menu);
            var layer = page.Locator("[popover]").Filter(new() { Has = menu });
            await trigger.ClickAsync();
            await WaitForLayerAsync(layer);

            // Act — Hebrew chosen, so the trigger shows its mark on every screen
            await menu.GetByRole(AriaRole.Menuitemradio).Nth(2).ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("he");
            await Assertions.Expect(menu).ToBeHiddenAsync();

            // Assert — in each scheme, the inside stands apart from the trigger at rest, under the pointer and open, and from the menu, so the mark reads as a shape rather than the letter O
            foreach (var scheme in new[] { "light", "dark" })
            {
                await page.Mouse.MoveAsync(0, 0);
                await page.EvaluateAsync("scheme => document.documentElement.setAttribute('data-forma-scheme', scheme)", scheme);
                await WaitForEmptyMarkApartAsync(page, TriggerEmptyMark, scheme, "the closed trigger");
                await trigger.HoverAsync();
                await WaitForEmptyMarkApartAsync(page, TriggerEmptyMark, scheme, "the trigger under the pointer");
                await trigger.ClickAsync();
                await WaitForLayerAsync(layer);
                await page.Mouse.MoveAsync(0, 0);
                await WaitForEmptyMarkApartAsync(page, TriggerEmptyMark, scheme, "the open trigger");
                await WaitForEmptyMarkApartAsync(page, MenuEmptyMark, scheme, "the menu");
                await page.Keyboard.PressAsync("Escape");
                await Assertions.Expect(menu).ToBeHiddenAsync();
            }
        }
    }

    public sealed class ShareMenu(BrowserHost host)
    {
        [Fact]
        public async Task Should_copy_its_link_from_its_sheet_on_a_static_page()
        {
            // Arrange — the page records what it copies, since every page of the browser shares the clipboard it would read
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await context.GrantPermissionsAsync(["clipboard-write"]);
            await page.AddInitScriptAsync(RecordingClipboard);
            await PageNavigations.GotoAsync(page, "static/share-menu");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            await page.Locator(".forma-share-menu > button").ClickAsync();
            var copy = page.Locator(".forma-share-menu-sheet button[data-forma-share-command=copy]");
            await Assertions.Expect(copy).ToBeEnabledAsync();
            await Assertions.Expect(page.Locator(".forma-share-menu-sheet button[data-forma-share-command=print]")).ToBeEnabledAsync();

            // Act
            await copy.ClickAsync();

            // Assert — the page's script ran the command no renderer could, closing the sheet first
            await Assertions.Expect(page.Locator(".forma-share-menu-sheet")).Not.ToBeVisibleAsync();
            await WaitInPageAsync(page, "address => (window.formaCopied ?? []).includes(address)", DescribeCopies, await copy.GetAttributeAsync("data-forma-share-url"), "The sheet didn't copy its link");
        }
        private static readonly string[] Networks = ["Facebook", "X", "WhatsApp", "Telegram", "Bluesky", "Reddit", "Snapchat", "LinkedIn"];

        // A share surface standing in for the platform's, recording what it is handed.
        private const string RecordingShareSurface = "Object.defineProperty(Navigator.prototype, 'share', { configurable: true, value(data) { (window.formaShared ??= []).push(data); return Promise.resolve(); } });";

        // A print standing in for the browser's dialog, counting its calls.
        private const string CountingPrint = "window.print = () => { window.formaPrints = (window.formaPrints ?? 0) + 1; };";

        // What the page copied.
        private const string DescribeCopies = "() => `the page copied ${JSON.stringify(window.formaCopied ?? [])}`";

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_the_networks_that_take_a_link_and_open_the_one_chosen_on_the_item(string runtime)
        {
            // Arrange — the menu opened on the link it shares, X's composer answered on this machine
            var (context, page) = await OpenAsync(host, runtime, "share-menu");
            await using var _ = context;
            await context.RouteAsync("https://x.com/**", route => route.FulfillAsync(new() { ContentType = "text/html", Body = "<title>X</title>" }));
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await Assertions.Expect(menu.Locator(".forma-share-menu-primary [role=menuitem][href]")).ToHaveTextAsync(Networks);

            var network = menu.GetByRole(AriaRole.Menuitem, new() { Name = "X", Exact = true });
            const string Composer = "https://x.com/intent/post?url=https%3A%2F%2Fexample.com%2Freports%2Fquarterly&text=Quarterly%20Report";

            // Act and Assert — a web view hands another site's address to the system's browser, which the check host records in its place
            if (runtime is "webview" or "android")
            {
                await network.ClickAsync();
                await WaitInPageAsync(page, "composer => window.formaOpenedExternally.includes(composer)", "() => `the page opened ${JSON.stringify(window.formaOpenedExternally)} outside it`", Composer, "X's composer didn't open outside the web view");
            }
            else
            {
                var composer = await page.RunAndWaitForPopupAsync(() => network.ClickAsync());
                await PageNavigations.WaitForLoadStateAsync(composer);
                Assert.Equal(Composer, composer.Url);
            }

            await Assertions.Expect(menu).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_its_commands_and_raise_the_action_behind_more(string runtime)
        {
            // Arrange — the menu opened on the item it shares, listing its own commands, with More expanded
            var (context, page) = await OpenAsync(host, runtime, "share-menu");
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await Assertions.Expect(menu).ToContainTextAsync("Quarterly Report");
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Email", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Copy Link", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Print", Exact = true })).ToBeVisibleAsync();
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "More", Exact = true }).ClickAsync();
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Less", Exact = true })).ToHaveAttributeAsync("aria-expanded", "true");

            // Act
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Archive", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("archive");
            await Assertions.Expect(menu).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_an_action_behind_more_where_it_shows_while_more_opens(string runtime)
        {
            // Arrange — the menu open, the opening of the actions behind More held 50 ms in, so the action the focus reaches is still clipped
            var (context, page) = await OpenAsync(host, runtime, "share-menu");
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await page.EvaluateAsync(HoldOpening);
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "More", Exact = true }).ClickAsync();
            await WaitInPageAsync(page, "() => (window.formaHeldOpening?.length ?? 0) > 0", "() => `the page held ${window.formaHeldOpening?.length ?? 0} transitions of the opening`", null, "More's opening wasn't held");
            var archive = menu.GetByRole(AriaRole.Menuitem, new() { Name = "Archive", Exact = true });

            // Act — the focus reaches the action, scrolling it into view as the keys do, and the opening then runs to its end
            await FocusWhenEnabledAsync(archive);
            var heldTop = await archive.EvaluateAsync<double>("action => action.getBoundingClientRect().top");
            await page.EvaluateAsync("() => Promise.all(window.formaHeldOpening.map(transition => { transition.finish(); return transition.finished; }))");

            // Assert
            Assert.Equal(heldTop, await archive.EvaluateAsync<double>("action => action.getBoundingClientRect().top"));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_on_its_whole_header_and_commands_without_scrolling(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "share-menu");
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);

            // Act
            await page.Locator("#share").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));

            // Assert
            Assert.Equal("header whole, menu unscrolled", await menu.EvaluateAsync<string>(DescribeFit));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_scroll_rather_than_clip_its_header_once_more_shows_more_than_it_holds(string runtime)
        {
            // Arrange — the menu open, with More's opening held
            var (context, page) = await OpenAsync(host, runtime, "share-menu");
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await page.EvaluateAsync(HoldOpening);
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "More", Exact = true }).ClickAsync();
            await WaitInPageAsync(page, "() => (window.formaHeldOpening?.length ?? 0) > 0", "() => `the page held ${window.formaHeldOpening?.length ?? 0} transitions of the opening`", null, "More's opening wasn't held");

            // Act — the opening runs to its end
            await page.EvaluateAsync("() => Promise.all(window.formaHeldOpening.map(transition => { transition.finish(); return transition.finished; }))");

            // Assert
            Assert.Equal("header whole, menu scrolled", await menu.EvaluateAsync<string>(DescribeFit));
        }

        // Whether the menu's header shows all of its height, and whether the menu scrolls along its block axis to show the rest.
        private const string DescribeFit = """
            menu => {
                const header = menu.querySelector('.forma-dropdown-menu-header');
                const isHeaderWhole = header.scrollHeight <= header.clientHeight;
                const isScrolled = menu.scrollHeight > menu.clientHeight;
                return `${isHeaderWhole ? 'header whole' : `header clipped to ${header.clientHeight} of ${header.scrollHeight}`}, ${isScrolled ? 'menu scrolled' : 'menu unscrolled'}`;
            }
            """;

        // Holds the transitions of the opening of the actions behind More 50 ms in, from the class change that starts them.
        private const string HoldOpening = """
            () => {
                const visibility = document.querySelector('[role=menu] .forma-visibility.is-animated');
                const observer = new MutationObserver(() => {
                    if (visibility.classList.contains('is-shown')) {
                        observer.disconnect();
                        const transitions = visibility.getAnimations({ subtree: true });
                        for (const transition of transitions) {
                            transition.pause();
                            transition.currentTime = 50;
                        }
                        window.formaHeldOpening = transitions;
                    }
                });
                observer.observe(visibility, { attributes: true, attributeFilter: ['class'] });
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_offer_the_platform_s_share_surface_where_the_browser_has_one_and_hand_it_the_item(string runtime)
        {
            // Arrange — a share surface standing in for the platform's, which records what it was handed
            var (context, page) = await OpenAsync(host, runtime, "share-menu", page => page.AddInitScriptAsync(RecordingShareSurface));
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            var share = menu.Locator(".forma-share-menu-primary [role=menuitem]").First;
            await Assertions.Expect(share).ToHaveTextAsync("Share");

            // Act
            await share.ClickAsync();

            // Assert
            await WaitInPageAsync(page, "() => window.formaShared?.length === 1", "() => `the page was handed to the share surface ${window.formaShared?.length ?? 0} times`", null, "The item wasn't handed to the share surface once");
            Assert.Equal("Quarterly Report|https://example.com/reports/quarterly", await page.EvaluateAsync<string>("() => `${window.formaShared[0].title}|${window.formaShared[0].url}`"));
            await Assertions.Expect(menu).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_copy_the_item_s_link_to_the_clipboard(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "share-menu", page => page.AddInitScriptAsync(RecordingClipboard));
            await using var _ = context;
            await AllowClipboardWriteAsync(context, runtime);
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();

            // Act
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Copy Link", Exact = true }).ClickAsync();

            // Assert
            await WaitInPageAsync(page, "() => (window.formaCopied ?? []).includes('https://example.com/reports/quarterly')", DescribeCopies, null, "The item's link wasn't copied");
            await Assertions.Expect(menu).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_print_the_page(string runtime)
        {
            // Arrange — the page's print standing in for the browser's dialog, which counts its calls
            var (context, page) = await OpenAsync(host, runtime, "share-menu", page => page.AddInitScriptAsync(CountingPrint));
            await using var _ = context;
            var menu = page.GetByRole(AriaRole.Menu);
            await page.Locator("#share").ClickAsync();

            // Act
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await menu.GetByRole(AriaRole.Menuitem, new() { Name = "Print", Exact = true }).ClickAsync();

            // Assert
            await WaitInPageAsync(page, "() => window.formaPrints === 1", "() => `the page printed ${window.formaPrints ?? 0} times`", null, "The page wasn't printed once");
            await Assertions.Expect(menu).ToBeHiddenAsync();
        }
    }
}
