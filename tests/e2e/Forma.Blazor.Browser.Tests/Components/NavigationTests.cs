namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

/// <summary>The navigation components' interactions, in every runtime.</summary>
public sealed partial class NavigationTests
{
    public sealed class Breadcrumb(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_report_the_segment_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "breadcrumb");
            await using var _ = context;
            var breadcrumb = page.Locator("#breadcrumb");

            // Act
            await breadcrumb.GetByRole(AriaRole.Button, new() { Name = "Store", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("store");
            await Assertions.Expect(breadcrumb.Locator("[aria-current=page]")).ToHaveTextAsync("Orders");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_each_segment_a_finger_presses_a_touch_target_each_way_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "breadcrumb");
            await using var _ = context;

            // Act
            await TouchScreen.OpenAsync(page);
            var segments = await page.Locator("#breadcrumb button.forma-breadcrumb-item, #linked-breadcrumb a.forma-breadcrumb-item")
                .EvaluateAllAsync<double[]>(ComponentChecks.ReadSmallestTarget);

            // Assert — the first trail's three buttons and the second's two links, the single letter's among them, a touch target's 44
            // pixels each way
            Assert.Equal(5, segments[0]);
            Assert.True(segments[1] >= 44 - 0.5, $"The narrowest segment stands {segments[1]}px wide.");
            Assert.True(segments[2] >= 44 - 0.5, $"The shortest segment stands {segments[2]}px tall.");
        }
    }

    public sealed class LinkTabs(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_go_to_the_page_of_the_tab_pressed_and_mark_that_tab_current(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "link-tabs");
            await using var _ = context;
            var tabs = page.Locator("#link-tabs");
            var membersPath = "link-tabs/members";
            await Assertions.Expect(tabs.Locator("[aria-current=page]")).ToHaveTextAsync("Overview");

            // Act
            await tabs.GetByRole(AriaRole.Link, new() { Name = "Members", Exact = true }).ClickAsync();

            // Assert — the narrow strip follows too, bringing its newly current tab into view
            await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(membersPath)}$"));
            await Assertions.Expect(tabs.Locator("[aria-current=page]")).ToHaveTextAsync("Members");
            await ComponentChecks.WaitForInStripViewAsync(page, "#narrow-link-tabs [aria-current=page]");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_mark_the_tab_of_the_page_it_opens_on_beneath_none_of_the_others(string runtime)
        {
            // Act
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "link-tabs/settings");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);

            // Assert — the overview matches only its own address, so a page beneath it leaves it unmarked, and the narrow strip scrolls
            // its last tab into view
            await Assertions.Expect(page.Locator("#link-tabs [aria-current=page]")).ToHaveTextAsync("Settings");
            await Assertions.Expect(page.Locator("#link-tabs [aria-current]")).ToHaveCountAsync(1);
            await ComponentChecks.WaitForInStripViewAsync(page, "#narrow-link-tabs [aria-current=page]");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_where_the_reader_moves_its_strip_away_from_its_current_tab(string runtime)
        {
            // Arrange — the narrow strip opens at its start, on its first tab, which is current
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "link-tabs");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var viewport = page.Locator("#narrow-link-tabs .forma-freeze-pane-viewport");
            var isCoarse = await page.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches");

            // Act — a pointer presses the forward arrow, whose scroll draws the back arrow beside the strip and so narrows it; a
            // finger, which has no arrows, drags the strip toward its end
            if (isCoarse)
            {
                await (await TouchScreen.OpenAsync(page)).DragAsync(viewport, -100, 0);
            }
            else
            {
                await ComponentChecks.WaitForInputScopeAsync(page, "#narrow-link-tabs .forma-freeze-pane-arrow-forward");
                await page.Locator("#narrow-link-tabs .forma-freeze-pane-arrow-forward").ClickAsync();
                await Assertions.Expect(page.Locator("#narrow-link-tabs .forma-freeze-pane-arrow-back")).ToBeVisibleAsync();
            }

            // Assert — once the strip has been measured at the width it scrolled to, two frames on, it stays where the reader moved it
            await ComponentChecks.SettleAsync(page);
            await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
            Assert.NotEqual(0, await viewport.EvaluateAsync<double>("viewport => viewport.scrollLeft"));
        }
    }

    public sealed class SideNavigation(BrowserHost host)
    {
        // Where the navigation of the id draws its parts: whether its summary shows, how many of its links show, and whether its column
        // stands beside its page or above it.
        private const string ReadLayout = """
            id => {
                const navigation = document.getElementById(id);
                const column = navigation.querySelector('.forma-side-navigation-column').getBoundingClientRect();
                const page = navigation.querySelector('.forma-side-navigation-page').getBoundingClientRect();
                const summary = navigation.querySelector('summary').checkVisibility() ? 'a summary' : 'no summary';
                const links = [...navigation.querySelectorAll('a')].filter(link => link.checkVisibility()).length;
                return `${summary}, ${links} links shown, ${page.top >= column.bottom ? 'above' : 'beside'} the page`;
            }
            """;

        // Each link of the wide navigation, by its title, with the style of the outline it draws.
        private const string ReadOutlines = """
            () => [...document.querySelectorAll('#side-navigation a')]
                .map(link => `${link.querySelector('.forma-side-navigation-link-title').textContent}: ${getComputedStyle(link).outlineStyle}`)
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_beside_its_page_where_wide_and_fold_its_links_into_a_disclosure_above_it_where_narrow(string runtime)
        {
            // Act
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "side-navigation");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);

            // Assert — the folded disclosure names the current page
            var wide = await page.EvaluateAsync<string>(ReadLayout, "side-navigation");
            var narrow = await page.EvaluateAsync<string>(ReadLayout, "narrow-side-navigation");
            Assert.Multiple(
                () => Assert.Equal("no summary, 3 links shown, beside the page", wide),
                () => Assert.Equal("a summary, 0 links shown, above the page", narrow));
            await Assertions.Expect(page.Locator("#narrow-side-navigation .forma-side-navigation-summary-text")).ToHaveTextAsync("Overview");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_mark_the_link_of_the_page_it_opens_on_and_name_it_in_its_summary(string runtime)
        {
            // Act
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "side-navigation/settings");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);

            // Assert
            await Assertions.Expect(page.Locator("#side-navigation [aria-current=page] .forma-side-navigation-link-title")).ToHaveTextAsync("Settings");
            await Assertions.Expect(page.Locator("#side-navigation [aria-current]")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#narrow-side-navigation .forma-side-navigation-summary-text")).ToHaveTextAsync("Settings");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_go_to_the_page_of_the_link_pressed_and_close_its_disclosure(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "side-navigation");
            await using var _ = context;
            var narrow = page.Locator("#narrow-side-navigation");
            var membersPath = "side-navigation/members";
            await narrow.Locator("summary").ClickAsync();
            await Assertions.Expect(narrow.Locator("details[open]")).ToHaveCountAsync(1);

            // Act
            await narrow.GetByRole(AriaRole.Link, new() { Name = "Members", Exact = true }).ClickAsync();

            // Assert — the wide navigation follows too
            await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(membersPath)}$"));
            await Assertions.Expect(narrow.Locator(".forma-side-navigation-summary-text")).ToHaveTextAsync("Members");
            await Assertions.Expect(narrow.Locator("details[open]")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#side-navigation [aria-current=page] .forma-side-navigation-link-title")).ToHaveTextAsync("Members");
        }

        [Fact]
        public async Task Should_reach_its_links_from_the_keyboard_where_wide_and_through_its_summary_where_narrow()
        {
            // Arrange — Chromium's, since WebKit leaves links out of the Tab order, as Safari does unless its reader asks for them
            var (context, page) = await ComponentChecks.OpenAsync(host, "server", "side-navigation");
            await using var _ = context;

            // Act
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-side-navigation"));
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(page.Locator("#side-navigation a").First).ToBeFocusedAsync();
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-narrow-side-navigation"));
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(page.Locator("#narrow-side-navigation summary")).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.PressAsync("Tab");

            // Assert
            await Assertions.Expect(page.Locator("#narrow-side-navigation a").First).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_and_close_its_disclosure_from_the_keyboard(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "side-navigation");
            await using var _ = context;
            var narrow = page.Locator("#narrow-side-navigation");
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#before-narrow-side-navigation"));
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(narrow.Locator("summary")).ToBeFocusedAsync();

            // Act
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(narrow.Locator("a").First).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Space");

            // Assert
            await Assertions.Expect(narrow.Locator("a").First).ToBeHiddenAsync();
        }

        [Fact]
        public async Task Should_open_and_close_its_disclosure_on_a_static_page()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/side-navigation");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            var narrow = page.Locator("#narrow-side-navigation");

            // Act
            await narrow.Locator("summary").ClickAsync();
            await Assertions.Expect(narrow.Locator("a").First).ToBeVisibleAsync();
            await narrow.Locator("summary").ClickAsync();

            // Assert
            await Assertions.Expect(narrow.Locator("a").First).ToBeHiddenAsync();
        }

        [Fact]
        public async Task Should_arrive_at_the_page_of_the_link_pressed_on_a_static_page_with_its_disclosure_closed()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/side-navigation");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            var narrow = page.Locator("#narrow-side-navigation");
            var membersPath = "static/side-navigation/members";
            await narrow.Locator("summary").ClickAsync();
            await Assertions.Expect(narrow.Locator("details[open]")).ToHaveCountAsync(1);

            // Act
            await narrow.GetByRole(AriaRole.Link, new() { Name = "Members", Exact = true }).ClickAsync();

            // Assert — the page the server sends has the disclosure closed, which an enhanced navigation's merge keeps
            await Assertions.Expect(page).ToHaveURLAsync(new Regex($"{Regex.Escape(membersPath)}$"));
            await Assertions.Expect(narrow.Locator(".forma-side-navigation-summary-text")).ToHaveTextAsync("Members");
            await Assertions.Expect(narrow.Locator("details[open]")).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_outline_its_current_link_and_its_focused_link_in_forced_colors(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "side-navigation/members");
            await using var _ = context;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            var current = page.Locator("#side-navigation [aria-current=page]");
            var currentColor = await current.EvaluateAsync<string>("link => getComputedStyle(link).outlineColor");

            // Act
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#side-navigation").GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }));
            var outlines = await page.EvaluateAsync<string[]>(ReadOutlines);
            await ComponentChecks.FocusWhenEnabledAsync(current);

            // Assert — focus draws its own outline on the current link too, in a color of its own
            var focusedCurrentColor = await current.EvaluateAsync<string>("link => getComputedStyle(link).outlineColor");
            Assert.Multiple(
                () => Assert.Equal(["Overview: none", "Members: solid", "Settings: solid"], outlines),
                () => Assert.NotEqual(currentColor, focusedCurrentColor));
        }
    }

    public sealed partial class Stepper(BrowserHost host)
    {
        [Fact]
        public async Task Should_show_its_steps_not_current_by_their_numbers_where_their_names_dont_fit_on_a_static_page()
        {
            // Arrange
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;

            // Act
            await PageNavigations.GotoAsync(page, "static/stepper");

            // Assert — the page's script measures the steppers no renderer does, the one held to 20rem too narrow for its names
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            await Assertions.Expect(page.Locator("#narrow .forma-stepper")).ToContainClassAsync("is-compact");
            await Assertions.Expect(page.Locator("#wide .forma-stepper")).Not.ToContainClassAsync("is-compact");
        }

        [Fact]
        public async Task Should_draw_every_name_whole_in_both_directions_on_a_static_page_whose_names_nothing_measures()
        {
            // Arrange — Blazor's script is served empty, so Blazor never starts and nothing installs the page's measuring
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await page.RouteAsync("**/_framework/blazor.web*.js*", route => route.FulfillAsync(new() { ContentType = "text/javascript", Body = string.Empty }));

            // Act
            await PageNavigations.GotoAsync(page, "static/stepper");
            var names = new List<string>();

            foreach (var box in new[] { "wide", "narrow", "long", "rtl" })
            {
                names.AddRange(await page.EvaluateAsync<string[]>(ReadNames, box));
            }

            // Assert — every stepper is left unmeasured, and every name is drawn whole, a step going on to a further row where its row is full
            await Assertions.Expect(page.Locator(".forma-stepper.is-compact")).ToHaveCountAsync(0);
            Assert.Equal(
                [
                    "wide: spill 0", "Find your event whole", "Choose your photos whole", "Pay whole", "Download whole",
                    "narrow: spill 0", "Find your event whole", "Choose your photos whole", "Pay whole", "Download whole",
                    "long: spill 0", "Find Your Event whole", "Choose Your Photos whole", "Pay whole", "Download Without the Watermark whole",
                    "rtl: spill 0", "מצאו את האירוע whole", "בחרו את התמונות whole", "תשלום whole", "הורדה בלי סימן המים whole",
                ],
                names);
        }

        // How far a stepper's steps reach past it, and how each name is drawn: by its number alone, whole, or cut, where its box
        // clips it or one of its words is broken that its box is wide enough to hold.
        private const string ReadNames = """
            box => {
                const list = document.querySelector(`#${box} .forma-stepper-list`);
                const measure = document.createElement('canvas').getContext('2d');
                return [
                    `${box}: spill ${Math.round(list.scrollWidth - list.clientWidth)}`,
                    ...[...list.querySelectorAll('.forma-stepper-label')].map(name => {
                        const bounds = name.getBoundingClientRect();
                        if (bounds.width <= 1) {
                            return `${name.textContent} numbered`;
                        }
                        const style = getComputedStyle(name);
                        measure.font = `${style.fontStyle} ${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
                        const clipped = name.scrollWidth > name.clientWidth + 1 || name.scrollHeight > name.clientHeight + 1;
                        const broken = name.textContent.split(' ').filter(word => measure.measureText(word).width > bounds.width + 1);
                        return `${name.textContent} ${clipped ? 'clipped' : broken.length > 0 ? `broken at ${broken.join(', ')}` : 'whole'}`;
                    })
                ];
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_the_current_name_whole_at_a_phones_narrowest_in_both_directions(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "stepper");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);

            // Act — once the steppers at a phone's narrowest have measured that their names don't fit
            var names = new List<string>();

            foreach (var box in new[] { "narrow", "long", "rtl" })
            {
                await Assertions.Expect(page.Locator($"#{box} .forma-stepper")).ToHaveClassAsync(IsCompact());
                names.AddRange(await page.EvaluateAsync<string[]>(ReadNames, box));
            }

            // Assert — the current step's name whole beside the others' numbers, the longest on the lines it needs
            Assert.Equal(
                [
                    "narrow: spill 0", "Find your event numbered", "Choose your photos whole", "Pay numbered", "Download numbered",
                    "long: spill 0", "Find Your Event numbered", "Choose Your Photos numbered", "Pay numbered", "Download Without the Watermark whole",
                    "rtl: spill 0", "מצאו את האירוע numbered", "בחרו את התמונות whole", "תשלום numbered", "הורדה בלי סימן המים numbered",
                ],
                names);
        }

        // How far a stepper's steps reach past it, and each step: its name, whether its name is drawn, how far its top stands from
        // the first step's, and whether it is the current step.
        private const string ReadSteps = """
            box => {
                const stepper = document.querySelector(`#${box} .forma-stepper-list`);
                const first = stepper.querySelector('.forma-stepper-marker').getBoundingClientRect();
                return [
                    `spill ${Math.round(stepper.scrollWidth - stepper.clientWidth)}`,
                    ...[...stepper.querySelectorAll('li')].map(step => {
                        const name = step.querySelector('.forma-stepper-label');
                        const marker = step.querySelector('.forma-stepper-marker').getBoundingClientRect();
                        const shown = name.getBoundingClientRect().width > 1 ? 'named' : 'numbered';
                        return `${name.textContent} ${shown} ${Math.round(marker.top - first.top)}${step.getAttribute('aria-current') === 'step' ? ' current' : ''}`;
                    })
                ];
            }
            """;

        [GeneratedRegex(@"\bis-compact\b")]
        private static partial Regex IsCompact();

        // Whether the narrow stepper's link to its completed step, shown by its number alone, takes the least size a target takes under the
        // page's pointer, a finger's where the pointer is coarse.
        private const string ReadNumberedLink = """
            () => {
                const box = document.querySelector('#narrow .forma-stepper-list a.forma-stepper-target').getBoundingClientRect();
                const least = matchMedia('(pointer: coarse)').matches ? 44 : 24;
                return `${box.width >= least && box.height >= least ? 'takes' : 'misses'} ${least}: ${Math.round(box.width)} by ${Math.round(box.height)}`;
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_name_every_step_where_its_names_fit_and_number_all_but_the_current_one_where_they_do_not(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "stepper");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);

            // Act — once the narrow stepper has measured that its names don't fit
            await Assertions.Expect(page.Locator("#narrow .forma-stepper")).ToHaveClassAsync(IsCompact());
            var wide = await page.EvaluateAsync<string[]>(ReadSteps, "wide");
            var narrow = await page.EvaluateAsync<string[]>(ReadSteps, "narrow");

            // Assert — one row in both, every name on a page's width and the current step's alone at a phone's narrowest
            Assert.Multiple(
                () => Assert.Equal(["spill 0", "Find your event named 0", "Choose your photos named 0 current", "Pay named 0", "Download named 0"], wide),
                () => Assert.Equal(["spill 0", "Find your event numbered 0", "Choose your photos named 0 current", "Pay numbered 0", "Download numbered 0"], narrow));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_name_every_step_again_once_given_the_room_and_number_them_again_once_it_is_taken_away(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "stepper");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var narrow = page.Locator("#narrow");
            var stepper = narrow.Locator(".forma-stepper");
            await Assertions.Expect(stepper).ToHaveClassAsync(IsCompact());

            // Act
            await narrow.EvaluateAsync("box => box.style.inlineSize = '60rem'");
            await Assertions.Expect(stepper).Not.ToHaveClassAsync(IsCompact());
            var widened = await page.EvaluateAsync<string[]>(ReadSteps, "narrow");
            await narrow.EvaluateAsync("box => box.style.inlineSize = '20rem'");

            // Assert
            Assert.Equal(["spill 0", "Find your event named 0", "Choose your photos named 0 current", "Pay named 0", "Download named 0"], widened);
            await Assertions.Expect(stepper).ToHaveClassAsync(IsCompact());
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_a_link_shown_by_its_number_alone_a_whole_target(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "stepper");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            await Assertions.Expect(page.Locator("#narrow .forma-stepper")).ToHaveClassAsync(IsCompact());

            // Act
            var target = await page.EvaluateAsync<string>(ReadNumberedLink);

            // Assert
            Assert.StartsWith("takes ", target, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_name_its_steps_and_link_a_completed_one_back(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "stepper");
            await using var _ = context;
            var stepper = page.GetByRole(AriaRole.List, new() { Name = "Buying photos", Exact = true });

            // Assert
            await Assertions.Expect(stepper.GetByRole(AriaRole.Listitem)).ToHaveCountAsync(4);
            await Assertions.Expect(stepper.Locator("[aria-current=step]")).ToContainTextAsync("Choose your photos");
            await Assertions.Expect(stepper.GetByRole(AriaRole.Link)).ToHaveAccessibleNameAsync("Find your event Completed");
            await Assertions.Expect(stepper.GetByRole(AriaRole.Link)).ToHaveCountAsync(1);
        }
    }

    public sealed class CommandPalette(BrowserHost host)
    {
        // Whether the palette fills the viewport, once its opening has settled, and whether the viewport is a phone's.
        private const string ReadFill = """
            () => {
                const box = document.querySelector('#palette').getBoundingClientRect();
                const isPhone = matchMedia('(max-width: 40rem)').matches;
                const fills = Math.round(box.width) >= innerWidth - 1 && Math.round(box.height) >= innerHeight - 1;
                return `${isPhone ? 'phone' : 'wider'} ${fills ? 'fills' : 'leaves room'}`;
            }
            """;

        private const string IsSettled = """
            () => ['none', 'matrix(1, 0, 0, 1, 0, 0)'].includes(getComputedStyle(document.querySelector('#palette')).transform)
            """;

        private static ILocator GetField(IPage page)
            => page.GetByRole(AriaRole.Combobox, new() { Name = "Search Commands", Exact = true });

        // Opens the palette from the keyboard, as a press focuses a button in some engines and not in WebKit, so the opener holds the
        // focus the palette hands back as it closes.
        private static async Task OpenFromAsync(IPage page, ILocator opener)
        {
            await ComponentChecks.FocusWhenEnabledAsync(opener);
            await page.Keyboard.PressAsync("Enter");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_search_move_and_run_an_action_closing_first_and_returning_the_focus_to_its_opener(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "command-palette");
            await using var _ = context;
            var opener = page.Locator("#open");
            var field = GetField(page);
            var options = page.GetByRole(AriaRole.Option);
            await OpenFromAsync(page, opener);
            await Assertions.Expect(field).ToBeFocusedAsync();
            await ComponentChecks.WaitForInteractionAsync(page, "#palette-search", "edits");

            // Act
            await field.PressSequentiallyAsync("ord");
            await Assertions.Expect(options).ToHaveCountAsync(2);
            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-activedescendant", (await options.Nth(1).GetAttributeAsync("id"))!);
            await page.Keyboard.PressAsync("Enter");

            // Assert — the name starting with the query first, the action run, the palette closed and the focus back on its opener
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("refreshed");
            await Assertions.Expect(page.Locator("#palette")).ToBeHiddenAsync();
            await Assertions.Expect(opener).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_a_name_starting_with_the_query_first_and_close_on_escape(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "command-palette");
            await using var _ = context;
            var opener = page.Locator("#open");
            var field = GetField(page);
            await OpenFromAsync(page, opener);
            await ComponentChecks.WaitForInteractionAsync(page, "#palette-search", "edits");
            await field.PressSequentiallyAsync("ord");

            await Assertions.Expect(page.Locator(".forma-command-palette-name")).ToHaveTextAsync(["Orders", "Refresh the Orders"]);

            // Act
            await page.Keyboard.PressAsync("Escape");

            // Assert
            await Assertions.Expect(page.Locator("#palette")).ToBeHiddenAsync();
            await Assertions.Expect(opener).ToBeFocusedAsync();
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("none");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_fill_the_viewport_where_it_is_a_phone_s_and_leave_room_around_it_elsewhere(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "command-palette");
            await using var _ = context;
            await page.Locator("#open").ClickAsync();
            await Assertions.Expect(GetField(page)).ToBeFocusedAsync();
            await ComponentChecks.WaitInPageAsync(page, IsSettled, "() => `the palette stands transformed by ${getComputedStyle(document.querySelector('#palette')).transform}`", null, "The palette's opening didn't settle");

            // Act
            var fill = await page.EvaluateAsync<string>(ReadFill);

            // Assert
            Assert.Contains(fill, (string[])["phone fills", "wider leaves room"]);
        }
    }

    public sealed class Pagination(BrowserHost host)
    {
        // Gives every pager the width, and names each row that reaches past it, by its spill in the row's direction.
        private const string ReadSpills = """
            width => [...document.querySelectorAll('nav.forma-pagination')].flatMap(pager => {
                pager.style.inlineSize = `${width}px`;
                const bounds = pager.getBoundingClientRect();
                const rtl = getComputedStyle(pager).direction === 'rtl';
                return [...pager.children].filter(row => getComputedStyle(row).display !== 'none').flatMap(row => {
                    const parts = [...row.querySelectorAll(':scope > *, :scope > * > *')]
                        .filter(part => getComputedStyle(part).position !== 'absolute' && part.getBoundingClientRect().width > 0);
                    const spill = Math.max(row.scrollWidth - pager.clientWidth, ...parts.map(part => {
                        const box = part.getBoundingClientRect();
                        return Math.round(rtl ? bounds.left - box.left : box.right - bounds.right);
                    }));
                    return spill > 0 ? [`#${pager.id}'s ${row.className.split(' ')[0]} spills ${spill}px`] : [];
                });
            })
            """;

        // Makes each word on the navigation buttons and the Go button half again as long, as a language's words can be.
        private const string LengthenWords = """
            () => {
                const lengthen = text => {
                    const word = text.textContent.trim();
                    text.textContent = word + word.slice(0, Math.ceil(word.length / 2));
                };
                for (const text of document.querySelectorAll('.forma-pagination-navigation-button-text')) lengthen(text);
                for (const go of document.querySelectorAll('.forma-pagination-go-button')) {
                    for (const node of go.childNodes) if (node.nodeType === Node.TEXT_NODE && node.textContent.trim()) lengthen(node);
                }
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_to_the_page_pressed_and_a_run_of_pages_on_next(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "pagination");
            await using var _ = context;
            var steps = page.Locator("#pagination .forma-pagination-navigation-steps");
            var result = page.Locator("#result");
            await Assertions.Expect(result).ToHaveTextAsync("1");

            // Act
            await steps.GetByRole(AriaRole.Button, new() { Name = "Page 3", Exact = true }).ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("3");
            await steps.Locator(".forma-pagination-navigation-button-next").ClickAsync();

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("7");
            await Assertions.Expect(steps.Locator("[aria-current=page]")).ToHaveTextAsync("7");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_page_forward_and_back_as_the_wheel_turns_over_it(string runtime)
        {
            // Arrange — the pointer over the pagination, whose wheel script routes a turn as a page
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "pagination");
            await using var _ = context;
            ComponentChecks.SkipGestureInEarlyRun(page);
            var result = page.Locator("#result");
            await ComponentChecks.WaitForInputRouteAsync(page, "#pagination", "pagination.page");
            await page.Locator("#pagination").HoverAsync();

            // Act
            await page.Mouse.WheelAsync(0, 100);
            await Assertions.Expect(result).ToHaveTextAsync("2");
            await page.Mouse.WheelAsync(0, -100);

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_its_entry_on_focus_and_go_to_the_page_typed_over_it(string runtime)
        {
            // Arrange — the entry focused, its whole text selected so the first key replaces it
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "pagination");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var entry = page.Locator("#entry .forma-pagination-navigation-input-box");
            await ComponentChecks.WaitForInputRouteAsync(page, "#entry .forma-pagination-navigation-input-box", "pagination.go");
            await ComponentChecks.FocusWhenEnabledAsync(entry);
            await ComponentChecks.WaitInPageAsync(page, "entry => entry.value.length > 0 && entry.selectionStart === 0 && entry.selectionEnd === entry.value.length", "entry => `the entry holds '${entry.value}', selected from ${entry.selectionStart} to ${entry.selectionEnd}`", await entry.ElementHandleAsync(), "The entry's text wasn't all selected as it took the focus");
            await ComponentChecks.WaitForInteractionAsync(page, "#entry .forma-pagination-navigation-input-box", "edits");

            // Act
            await entry.PressSequentiallyAsync("7");
            await ComponentChecks.PressWhenEnabledAsync(entry, "Enter");

            // Assert
            await Assertions.Expect(page.Locator("#entry-result")).ToHaveTextAsync("7");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_within_its_width_on_either_side_of_each_switch_and_with_longer_words(string runtime)
        {
            // Arrange — the widths on either side of where the steps give way to the input row (36.5rem), the words
            // to their glyphs (21.25rem) and the box to its content (17.75rem), and a width below them all
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "pagination");
            await using var _ = context;
            int[] widths = [260, 284, 285, 320, 340, 341, 400, 584, 585, 640];
            var spills = new List<string>();

            // Act — each pager given each width, with its own words and then with words half again as long
            foreach (var words in (string[])["its own words", "words half again as long"])
            {
                if (words != "its own words")
                {
                    await page.EvaluateAsync(LengthenWords);
                }

                foreach (var width in widths)
                {
                    spills.AddRange((await page.EvaluateAsync<string[]>(ReadSpills, width)).Select(spill => $"{spill} at {width}px with {words}"));
                }
            }

            // Assert
            Assert.Empty(spills);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_go_to_a_page_its_entry_holds_though_no_input_reported_it(string runtime)
        {
            // Arrange — the entry emptied, then given a page with no input event, as text typed before the runtime listens is
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "pagination");
            await using var _ = context;
            var entry = page.Locator("#entry .forma-pagination-navigation-input-box");
            await ComponentChecks.WaitForInputRouteAsync(page, "#entry .forma-pagination-navigation-input-box", "pagination.go");
            await ComponentChecks.WaitForInteractionAsync(page, "#entry .forma-pagination-navigation-input-box", "edits");
            await entry.FillAsync(string.Empty);
            await entry.EvaluateAsync("entry => entry.value = '9'");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(entry, "Enter");

            // Assert
            await Assertions.Expect(page.Locator("#entry-result")).ToHaveTextAsync("9");
        }
    }
}
