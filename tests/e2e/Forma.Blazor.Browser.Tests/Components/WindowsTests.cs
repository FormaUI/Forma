namespace Forma.Blazor.Browser.Tests.Components;

/// <summary>The windows' interactions, in every runtime.</summary>
public sealed class WindowsTests
{
    public sealed class Window(BrowserHost host)
    {
        // Whether the window named by its id is the topmost element at a point where Alpha and Beta overlap.
        private const string IsInFrontAtOverlap = "id => document.elementFromPoint(320, 280)?.closest('[role=dialog]')?.id === id";

        // The window topmost where Alpha and Beta overlap.
        private const string DescribeFrontAtOverlap = "() => `${document.elementFromPoint(320, 280)?.closest('[role=dialog]')?.id ?? 'no window'} stands in front where they overlap`";

        // Whether the focus stands within the element the id names.
        private const string IsFocusWithin = "id => document.getElementById(id)?.contains(document.activeElement) === true";

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bring_the_window_pressed_to_the_front_and_fall_back_to_the_other_once_it_closes(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "window");
            await using var _ = context;
            var alpha = page.Locator("#alpha");
            var beta = page.Locator("#beta");
            var result = page.Locator("#result");
            await page.Locator("#open-alpha").ClickAsync();
            await Assertions.Expect(alpha).ToBeVisibleAsync();
            await ComponentChecks.WaitForInputScopeAsync(page, "#alpha");
            await Assertions.Expect(result).ToHaveTextAsync("Alpha");
            await page.Locator("#open-beta").ClickAsync();
            await Assertions.Expect(beta).ToBeVisibleAsync();
            await ComponentChecks.WaitForInputScopeAsync(page, "#beta");
            await Assertions.Expect(result).ToHaveTextAsync("Beta");
            await ComponentChecks.WaitInPageAsync(page, IsInFrontAtOverlap, DescribeFrontAtOverlap, "beta", "Beta didn't come to the front");

            // Act
            await alpha.ClickAsync(new() { Position = new() { X = 60, Y = 180 } });
            await Assertions.Expect(result).ToHaveTextAsync("Alpha");
            await ComponentChecks.WaitInPageAsync(page, IsInFrontAtOverlap, DescribeFrontAtOverlap, "alpha", "Alpha didn't come to the front");
            await alpha.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(alpha).ToHaveCountAsync(0);
            await Assertions.Expect(result).ToHaveTextAsync("Beta");
            await Assertions.Expect(beta).ToContainClassAsync("is-active");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_focus_as_it_opens_and_move_by_a_drag_of_its_title(string runtime)
        {
            // Arrange — Alpha opened, its script handing it the focus
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "window");
            await using var _ = context;
            var alpha = page.Locator("#alpha");
            await page.Locator("#open-alpha").ClickAsync();
            await ComponentChecks.WaitInPageAsync(page, IsFocusWithin, ComponentChecks.DescribeFocus, "alpha", "Alpha didn't take the focus as it opened");

            // The frame takes hold of a drag as its own script attaches, apart from the window's, which can hand the focus first.
            await ComponentChecks.WaitForInputScopeAsync(page, "#alpha .forma-frame");
            var title = (await alpha.Locator(".forma-frame-drag-region").BoundingBoxAsync())!;
            var x = title.X + (title.Width / 2);
            var y = title.Y + (title.Height / 2);

            // Act — the frame dragging once the pointer moves, and no longer once let go
            await page.Mouse.MoveAsync(x, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x + 60, y + 40, new() { Steps = 4 });
            await Assertions.Expect(alpha.Locator(".forma-frame")).ToContainClassAsync("is-dragging");
            await page.Mouse.UpAsync();
            await Assertions.Expect(alpha.Locator(".forma-frame")).Not.ToContainClassAsync("is-dragging");

            // Assert
            await Assertions.Expect(page.Locator("#placement")).ToHaveTextAsync("100,160,360,240");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_over_a_scrim_and_hold_the_focus_within_itself_while_modal(string runtime)
        {
            // Arrange — the modal window opened on its scrim, the focus on its last control
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "window");
            await using var _ = context;
            var modal = page.Locator("#modal");
            await page.Locator("#open-modal").ClickAsync();
            await Assertions.Expect(modal).ToHaveAttributeAsync("aria-modal", "true");
            await ComponentChecks.WaitInPageAsync(page, "() => document.querySelector('.forma-window-scrim')?.matches(':popover-open') === true", "() => document.querySelector('.forma-window-scrim') === null ? 'no scrim is drawn' : 'its scrim is drawn but not shown'", null, "The modal window didn't stand on its scrim");
            await ComponentChecks.WaitInPageAsync(page, IsFocusWithin, ComponentChecks.DescribeFocus, "modal", "The modal window didn't take the focus");
            await ComponentChecks.WaitForInputRouteAsync(page, "#modal", "focus.next");

            // The title bar, the window's first control, joins the tab order once the frame's script has attached.
            await Assertions.Expect(modal.Locator(".forma-frame-drag-region")).ToHaveAttributeAsync("tabindex", "0");
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#modal-last"));

            // Act
            await page.Keyboard.PressAsync("Tab");

            // Assert — on from the last control to the first, within the window
            await ComponentChecks.ExpectFocusedAsync(page, modal.Locator(".forma-frame-drag-region"));
        }
    }

    public sealed class RestArea(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_restore_a_minimized_window_from_its_handle(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "rest-area");
            await using var _ = context;
            var notes = page.Locator("#notes");
            var handle = page.Locator("#rest-area").GetByRole(AriaRole.Button, new() { Name = "Notes", Exact = true });
            var result = page.Locator("#result");
            await page.Locator("#open").ClickAsync();
            await Assertions.Expect(notes).ToBeVisibleAsync();
            await notes.GetByRole(AriaRole.Button, new() { Name = "Minimize", Exact = true }).ClickAsync();
            await Assertions.Expect(notes).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("minimized");
            await Assertions.Expect(handle).ToContainClassAsync("is-minimized");

            // Act
            await handle.ClickAsync();

            // Assert
            await Assertions.Expect(notes).ToBeVisibleAsync();
            await Assertions.Expect(result).ToHaveTextAsync("restored");
            await Assertions.Expect(handle).Not.ToContainClassAsync("is-minimized");
            await Assertions.Expect(handle).ToHaveAttributeAsync("aria-pressed", "true");
        }
    }
}
