namespace Forma.Blazor.Browser.Tests.Components;

using System.Globalization;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The layout components' interactions, in every runtime.</summary>
public sealed class LayoutTests
{
    public sealed class Backdrop(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_render_its_content_in_the_variant_it_is_given(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "backdrop");
            await using var _ = context;
            var backdrop = page.Locator("#backdrop");
            await Assertions.Expect(backdrop).ToHaveTextAsync("Quarterly figures");
            await Assertions.Expect(backdrop).Not.ToContainClassAsync("forma-backdrop-raised");

            // Act
            await page.Locator("#raise").ClickAsync();

            // Assert
            await Assertions.Expect(backdrop).ToContainClassAsync("forma-backdrop-raised");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Raised");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_a_raised_backdrop_s_edge_in_forced_colors(string runtime)
        {
            // Arrange — forced colors drop a raised backdrop's shadow and paint its fill in the page's color
            var (context, page) = await OpenAsync(host, runtime, "backdrop");
            await using var _ = context;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            var backdrop = page.Locator("#backdrop");
            await Assertions.Expect(backdrop).ToHaveCSSAsync("outline-style", "none");

            // Act
            await page.Locator("#raise").ClickAsync();

            // Assert
            await Assertions.Expect(backdrop).ToHaveCSSAsync("outline-style", "solid");
        }
    }

    public sealed class Chrome(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_be_named_by_its_title_and_run_its_title_bar_command(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "chrome");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var chrome = page.Locator("#chrome");
            await Assertions.Expect(chrome).ToHaveRoleAsync(AriaRole.Region);
            await Assertions.Expect(chrome).ToHaveAccessibleNameAsync("Report");
            await Assertions.Expect(chrome).ToContainTextAsync("Quarterly figures");

            // Act
            await chrome.GetByRole(AriaRole.Button, new() { Name = "Refresh", Exact = true }).ClickAsync();
            await page.Locator("#rename").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("refresh");
            await Assertions.Expect(chrome).ToHaveAccessibleNameAsync("Summary");
        }
    }

    public sealed class CommandArea(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stack_the_command_bar_added_to_it(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "command-area");
            await using var _ = context;
            var area = page.Locator("#command-area");
            await Assertions.Expect(area.Locator(".forma-command-bar")).ToHaveCountAsync(1);

            // Act
            await page.Locator("#add").ClickAsync();

            // Assert
            await Assertions.Expect(area.Locator(".forma-command-bar")).ToHaveCountAsync(2);
            await Assertions.Expect(area.GetByRole(AriaRole.Toolbar, new() { Name = "Formatting", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("True");
        }
    }

    public sealed class CommandBar(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_run_the_command_pressed_on_it(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "command-bar");
            await using var _ = context;
            var bar = page.GetByRole(AriaRole.Toolbar, new() { Name = "Clipboard", Exact = true });

            // Act
            await bar.GetByRole(AriaRole.Button, new() { Name = "Copy", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("copy");
        }
    }

    public sealed class Frame(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_within_the_viewport_and_move_and_resize_by_keyboard(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "frame");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize;
            Assert.NotNull(viewport);
            var dragRegion = page.Locator("#frame .forma-frame-drag-region");
            var result = page.Locator("#result");

            // The frame's script, once attached, pulls the frame placed past the viewport's end back within it, and its drag region takes
            // the arrow keys, joining the tab order.
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 96, 320, 192));
            await Assertions.Expect(dragRegion).ToHaveAttributeAsync("tabindex", "0");

            // Act — the arrows the check host leaves the frame, which binds H in place of the arrow to the left
            await PressWhenEnabledAsync(dragRegion, "ArrowUp");
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 80, 320, 192));
            await PressWhenEnabledAsync(dragRegion, "ArrowDown");
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 96, 320, 192));
            await PressWhenEnabledAsync(dragRegion, "Shift+ArrowDown");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 96, 320, 208));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_out_of_the_tab_order_until_its_script_has_attached_and_move_by_its_arrows_once_it_has(string runtime)
        {
            // Arrange — the frame's attach held in the page, as a busy page answers it late
            var (context, page) = await OpenAsync(host, runtime, "frame", page => InteropHold.InstallAsync(page, InteropHold.FrameAttach));
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize!;
            var dragRegion = page.Locator("#frame .forma-frame-drag-region");
            await Assertions.Expect(dragRegion).ToBeVisibleAsync();
            await Assertions.Expect(dragRegion).Not.ToHaveAttributeAsync("tabindex", "0");
            await Assertions.Expect(dragRegion).Not.ToHaveAttributeAsync("aria-keyshortcuts", new System.Text.RegularExpressions.Regex("."));

            // Act
            await InteropHold.ReleaseAsync(page);
            await Assertions.Expect(dragRegion).ToHaveAttributeAsync("tabindex", "0");
            await PressWhenEnabledAsync(dragRegion, "ArrowUp");

            // Assert — the frame, pulled back within the viewport as its script attached, a step up
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 80, 320, 192));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_by_a_drag_of_its_title_and_resize_by_a_drag_of_its_edge(string runtime)
        {
            // Arrange — the frame pulled back within the viewport by its script
            var (context, page) = await OpenAsync(host, runtime, "frame");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize!;
            var result = page.Locator("#result");
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 96, 320, 192));

            // Act
            await DragAsync(page, page.Locator("#frame .forma-frame-drag-region"), -100, 40);
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 420, 136, 320, 192));
            await DragAsync(page, page.Locator("#frame .forma-frame-handle-s"), 0, 32);

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 420, 136, 320, 224));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_within_a_viewport_that_narrows(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "frame");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize!;
            var result = page.Locator("#result");
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320, 96, 320, 192));

            // Act
            await page.SetViewportSizeAsync(viewport.Width - 200, viewport.Height);

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 520, 96, 320, 192));
        }

        // A drag from the middle of the element by the distance given, the frame dragging once the pointer moves and no longer once let go.
        private static async Task DragAsync(IPage page, ILocator held, float x, float y)
        {
            var box = (await held.BoundingBoxAsync())!;
            var startX = box.X + (box.Width / 2);
            var startY = box.Y + (box.Height / 2);
            var frame = page.Locator("#frame");

            await page.Mouse.MoveAsync(startX, startY);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(startX + x, startY + y, new() { Steps = 4 });
            await Assertions.Expect(frame).ToContainClassAsync("is-dragging");
            await page.Mouse.UpAsync();
            await Assertions.Expect(frame).Not.ToContainClassAsync("is-dragging");
        }

        private static string FormatPlacement(int left, int top, int width, int height)
            => string.Create(CultureInfo.InvariantCulture, $"{left},{top},{width},{height}");
    }

    public sealed class FreezePane(BrowserHost host)
    {
        [Theory]
        [InlineData("server", "forma-freeze-pane-arrows")]
        [InlineData("webassembly", "forma-freeze-pane-arrows")]
        [InlineData("auto", "forma-freeze-pane-arrows")]
        [InlineData("static", "forma-freeze-pane-scrollbar")]
        public async Task Should_draw_its_arrows_in_an_interactive_pages_prerender_and_its_scrollbar_on_a_static_page(string runtime, string form)
        {
            // Arrange
            var cancellationToken = TestContext.Current.CancellationToken;
            using var client = new HttpClient { BaseAddress = await host.GetComponentsAddressAsync() };

            // Act — the page's HTML as the server sends it, before any runtime starts
            var html = await client.GetStringAsync(new Uri($"{runtime}/freeze-pane", UriKind.Relative), cancellationToken);

            // Assert — the pane's root, its id first, carries the form it takes
            var root = html.IndexOf("id=\"freeze-pane\"", StringComparison.Ordinal);
            Assert.True(root >= 0, html);
            var fromRoot = html.AsSpan(root);
            var rootTag = fromRoot[..fromRoot.IndexOf('>')].ToString();
            Assert.Contains(form, rootTag, StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_scroll_forward_and_hold_its_frozen_part_at_the_start(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "freeze-pane");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.Locator("#freeze-pane .forma-freeze-pane-viewport");
            await WaitForInputScopeAsync(page, "#freeze-pane .forma-freeze-pane-arrow-forward");
            var isCoarse = await page.EvaluateAsync<bool>("() => matchMedia('(pointer: coarse)').matches");

            // Act — a pointer presses the forward arrow; a finger, which has no arrows, drags the viewport toward its end
            if (isCoarse)
            {
                await (await TouchScreen.OpenAsync(page)).DragAsync(viewport, -200, 0);
            }
            else
            {
                await page.Locator("#freeze-pane .forma-freeze-pane-arrow-forward").ClickAsync();
            }

            // Assert
            await Assertions.Expect(viewport).Not.ToHaveJSPropertyAsync("scrollLeft", 0);
            var backArrow = page.Locator("#freeze-pane .forma-freeze-pane-arrow-back");
            await (isCoarse ? Assertions.Expect(backArrow).ToBeHiddenAsync() : Assertions.Expect(backArrow).ToBeVisibleAsync());
            var viewportBox = await viewport.BoundingBoxAsync();
            var frozenBox = await page.Locator("#frozen").BoundingBoxAsync();
            Assert.NotNull(viewportBox);
            Assert.NotNull(frozenBox);
            Assert.Equal(viewportBox.X, frozenBox.X, 1.0);
        }

        [Theory]
        [MemberData(nameof(TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_scroll_along_its_axis_under_a_finger_and_leave_a_pan_across_it_to_the_page(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "freeze-pane");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var touchScreen = await TouchScreen.OpenAsync(page);
            var viewport = page.Locator("#freeze-pane .forma-freeze-pane-viewport");
            var rightToLeftViewport = page.Locator("#rtl-freeze-pane .forma-freeze-pane-viewport");
            var blockViewport = page.Locator("#block-freeze-pane .forma-freeze-pane-viewport");

            // Act — a finger drags each pane toward its end, the row of months left, the right-to-left row right and the column up, and
            // then drags the row of months up, across its axis
            await touchScreen.DragAsync(viewport, -150, 0);
            await touchScreen.DragAsync(rightToLeftViewport, 150, 0);
            await touchScreen.DragAsync(blockViewport, 0, -60);
            await touchScreen.DragAsync(viewport, 0, -60);

            // Assert — each pane scrolled along its axis, and the page under the pan across the row
            await Assertions.Expect(viewport).Not.ToHaveJSPropertyAsync("scrollLeft", 0);
            await Assertions.Expect(rightToLeftViewport).Not.ToHaveJSPropertyAsync("scrollLeft", 0);
            await Assertions.Expect(blockViewport).Not.ToHaveJSPropertyAsync("scrollTop", 0);
            await Assertions.Expect(page.Locator("html")).Not.ToHaveJSPropertyAsync("scrollTop", 0);
        }

        [Theory]
        [InlineData("server")]
        [InlineData("auto-server")]
        public async Task Should_show_a_scroll_made_while_its_circuit_was_away_once_the_circuit_is_back(string runtime)
        {
            // Arrange — the circuit's connection carried through a route the check can drop
            var connections = new List<(IWebSocketRoute Page, IWebSocketRoute Server)>();
            var (context, page) = await OpenAsync(host, runtime, "freeze-pane", page => page.RouteWebSocketAsync("**/_blazor**", connection => connections.Add((connection, connection.ConnectToServer()))));
            await using var _ = context;
            const string Viewport = "#freeze-pane .forma-freeze-pane-viewport";
            var viewport = page.Locator(Viewport);
            var back = page.Locator("#freeze-pane .forma-freeze-pane-arrow-back");
            await WaitForInputScopeAsync(page, "#freeze-pane .forma-freeze-pane-arrow-forward");
            await WaitForObservationAsync(page, Viewport, "scroll");
            await Assertions.Expect(back).ToBeHiddenAsync();
            var (pageSide, serverSide) = connections[^1];

            // Act — the connection dropped and the pane scrolled while nothing can tell the circuit: the page's reconnection is held at its
            // negotiation until the pane's script has measured the scroll, the state the circuit can't take, then the page reconnects on its own
            var scrolled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await page.RouteAsync("**/_blazor/negotiate**", async route =>
            {
                await scrolled.Task;
                await route.ContinueAsync();
            });
            await serverSide.CloseAsync();
            await pageSide.CloseAsync();

            try
            {
                await viewport.EvaluateAsync("viewport => { viewport.scrollLeft = viewport.scrollWidth; }");
                await WaitInPageAsync(
                    page,
                    "selector => window.formaDomWatcher.describe(document.querySelector(selector)).states.scroll?.canScrollBack === true",
                    "selector => { const viewport = document.querySelector(selector); return `the pane's script last measured ${JSON.stringify(window.formaDomWatcher.describe(viewport).states.scroll ?? null)} of a viewport scrolled ${viewport.scrollLeft} of ${viewport.scrollWidth - viewport.clientWidth}`; }",
                    Viewport,
                    "The pane's script didn't measure the scroll made while its circuit was away");
            }
            finally
            {
                scrolled.SetResult();
            }

            // Assert
            await Assertions.Expect(back).ToBeVisibleAsync();
        }
    }

    public sealed class Splitter(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_resize_the_pane_by_its_arrow_keys(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "splitter");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var splitter = page.Locator("#splitter");

            // The bar takes its keys once it is in the tab order, as the registration carrying them has answered.
            await Assertions.Expect(splitter).ToHaveAttributeAsync("tabindex", "0");

            // Act — each press answered before the next, so the last step's answer is the only way to the size expected
            await PressWhenEnabledAsync(splitter, "ArrowRight");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "13");
            await PressWhenEnabledAsync(splitter, "ArrowRight");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "14");
            await PressWhenEnabledAsync(splitter, "ArrowRight");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "15");
            await PressWhenEnabledAsync(splitter, "ArrowLeft");

            // Assert
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "14");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("14");
            await Assertions.Expect(page.Locator("#pane")).ToHaveCSSAsync("width", "224px");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_follow_a_drag_and_end_it_where_the_pointer_is_let_go_off_the_bar(string runtime)
        {
            // Arrange — the drag's script routes the press once it has attached
            var (context, page) = await OpenAsync(host, runtime, "splitter");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var splitter = page.Locator("#splitter");
            await WaitForInputRouteAsync(page, "#splitter", "splitter.resize");
            var bar = (await splitter.BoundingBoxAsync())!;
            var x = bar.X + (bar.Width / 2);
            var y = bar.Y + (bar.Height / 2);

            // Act — 64 pixels along the inline axis, four units, then let go well below the bar
            await page.Mouse.MoveAsync(x, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x + 64, y, new() { Steps = 4 });
            await Assertions.Expect(splitter).ToContainClassAsync("is-resizing");
            await page.Mouse.MoveAsync(x + 64, y + 200);
            await page.Mouse.UpAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("16");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "16");
            await Assertions.Expect(splitter).Not.ToHaveClassAsync(new System.Text.RegularExpressions.Regex("is-resizing"));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_follow_a_drag_along_the_block_axis_where_it_lies_between_stacked_panes(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "splitter");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var splitter = page.Locator("#rows-splitter");
            await WaitForInputRouteAsync(page, "#rows-splitter", "splitter.resize");
            var bar = (await splitter.BoundingBoxAsync())!;
            var x = bar.X + (bar.Width / 2);
            var y = bar.Y + (bar.Height / 2);

            // Act — 64 pixels down, four units
            await page.Mouse.MoveAsync(x, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x, y + 64, new() { Steps = 4 });
            await Assertions.Expect(splitter).ToContainClassAsync("is-resizing");
            await page.Mouse.UpAsync();

            // Assert
            await Assertions.Expect(page.Locator("#rows-result")).ToHaveTextAsync("12");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "12");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-orientation", "horizontal");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_return_to_the_size_a_drag_started_from_on_escape(string runtime)
        {
            // Arrange — a drag of four units under way
            var (context, page) = await OpenAsync(host, runtime, "splitter");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var splitter = page.Locator("#splitter");
            await WaitForInputRouteAsync(page, "#splitter", "splitter.resize");
            var bar = (await splitter.BoundingBoxAsync())!;
            var x = bar.X + (bar.Width / 2);
            var y = bar.Y + (bar.Height / 2);
            await page.Mouse.MoveAsync(x, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x + 64, y, new() { Steps = 4 });
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("16");

            // Act
            await page.Keyboard.PressAsync("Escape");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("12");
            await page.Mouse.UpAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("12");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_focus_while_unavailable_until_its_arrows_are_registered_and_resize_by_them_once_they_are(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late
            var (context, page) = await OpenAsync(host, runtime, "splitter", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var splitter = page.Locator("#splitter");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-disabled", "true");
            await Assertions.Expect(splitter).ToHaveAttributeAsync("tabindex", "0");
            await FocusDisabledAsync(splitter);
            await Assertions.Expect(splitter).ToBeFocusedAsync();

            // Act
            await InteropHold.ReleaseAsync(page);
            await Assertions.Expect(splitter).Not.ToHaveAttributeAsync("aria-disabled", "true");
            await PressWhenEnabledAsync(splitter, "ArrowRight");

            // Assert — the pane a step wider
            await Assertions.Expect(splitter).ToHaveAttributeAsync("aria-valuenow", "13");
        }
    }

    public sealed class StackLayout(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_lay_out_its_content_along_the_axis_it_is_given(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "stack-layout");
            await using var _ = context;
            var stack = page.Locator("#stack");
            await Assertions.Expect(stack).ToContainClassAsync("forma-stack-layout-vertical");
            await Assertions.Expect(stack.Locator(".forma-backdrop")).ToHaveCountAsync(2);

            // Act
            await page.Locator("#turn").ClickAsync();

            // Assert
            await Assertions.Expect(stack).ToContainClassAsync("forma-stack-layout-horizontal");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Horizontal");
            var first = await page.Locator("#first").BoundingBoxAsync();
            var second = await page.Locator("#second").BoundingBoxAsync();
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.Equal(first.Y, second.Y, 1.0);
            Assert.True(second.X >= first.X + first.Width, "The second backdrop stands beside the first.");
        }
    }

    public sealed class Tabs(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bring_its_active_tab_into_a_strip_too_narrow_for_its_tabs(string runtime)
        {
            // Act
            var (context, page) = await OpenAsync(host, runtime, "tabs");
            await using var _ = context;
            await ReleaseScriptsAsync(page);

            // Assert — the strip scrolls rather than the tab standing past its end
            await WaitForInStripViewAsync(page, "#narrow-tabs-tab-audit");
            await Assertions.Expect(page.Locator("#narrow-tabs-tab-overview")).Not.ToBeInViewportAsync(new() { Ratio = 1 });
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_leave_its_arrows_to_a_fine_pointer_and_fade_the_end_its_tabs_continue_past_under_a_coarse_one(string runtime)
        {
            // Arrange — the narrow strip scrolled to its last tab, so its tabs continue past its start
            var (context, page) = await OpenAsync(host, runtime, "tabs");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            await WaitForInStripViewAsync(page, "#narrow-tabs-tab-audit");
            var strip = page.Locator("#narrow-tabs .forma-freeze-pane");
            await Assertions.Expect(page.Locator("#narrow-tabs .forma-freeze-pane.is-scrolled")).ToHaveCountAsync(1);

            // Act
            var drawn = await strip.EvaluateAsync<string>("""
                strip => {
                    const pointer = matchMedia('(pointer: coarse)').matches ? 'coarse' : 'fine';
                    const arrows = [...strip.querySelectorAll(':scope > .forma-freeze-pane-arrow')].filter(arrow => getComputedStyle(arrow).display !== 'none').length;
                    const mask = getComputedStyle(strip.querySelector(':scope > .forma-freeze-pane-viewport')).maskImage;
                    return `${pointer} ${arrows > 0 ? 'arrows' : 'no arrows'} ${mask.includes('gradient') ? 'faded' : 'unfaded'}`;
                }
                """);

            // Assert — a finger swipes the strip, whose cut end fades; a pointer has its arrows
            Assert.True(drawn is "fine arrows unfaded" or "coarse no arrows faded", drawn);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_tab_pressed_and_the_tab_the_arrow_keys_reach_without_submitting_its_form(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "tabs");
            await using var _ = context;
            var general = page.Locator("#tabs-tab-general");
            var privacy = page.Locator("#tabs-tab-privacy");
            var advanced = page.Locator("#tabs-tab-advanced");

            // The tabs take their arrows once they are enabled, as the registration carrying them has answered.
            await Assertions.Expect(privacy).ToBeEnabledAsync();

            // Act
            await privacy.ClickAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(advanced).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("privacy advanced");
            await page.Keyboard.PressAsync("Home");
            await Assertions.Expect(general).ToBeFocusedAsync();
            await page.Keyboard.PressAsync(" ");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("privacy advanced general");
            await Assertions.Expect(general).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(advanced).ToHaveAttributeAsync("aria-selected", "false");
            await Assertions.Expect(page.Locator("#tabs-panel-general")).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#tabs-panel-advanced")).ToBeHiddenAsync();
            await Assertions.Expect(page.Locator("#submits")).ToHaveTextAsync("0");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_tabs_disabled_until_their_arrows_are_registered_and_move_by_them_once_they_are(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late
            var (context, page) = await OpenAsync(host, runtime, "tabs", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var general = page.Locator("#tabs-tab-general");
            await Assertions.Expect(general).ToBeDisabledAsync();

            // Act
            await InteropHold.ReleaseAsync(page);
            await Assertions.Expect(general).ToBeEnabledAsync();
            await PressWhenEnabledAsync(general, "ArrowRight");

            // Assert — the focus on the next tab
            await Assertions.Expect(page.Locator("#tabs-tab-privacy")).ToBeFocusedAsync();
        }
    }
}
