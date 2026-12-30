namespace Forma.Blazor.Browser.Tests.Components;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The feedback components' interactions, in every runtime.</summary>
public sealed class FeedbackTests
{
    public sealed class CapacityIndicator(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_name_its_state_as_the_count_nears_and_reaches_the_limit(string runtime)
        {
            // Arrange — a first seat added brings the count near the limit
            var (context, page) = await OpenAsync(host, runtime, "capacity-indicator");
            await using var _ = context;
            var indicator = page.Locator("#capacity");
            var add = page.Locator("#add");
            await add.ClickAsync();
            await Assertions.Expect(indicator).ToHaveAccessibleNameAsync("Seats");
            await Assertions.Expect(indicator).ToHaveAttributeAsync("aria-valuenow", "8");
            await Assertions.Expect(indicator).ToHaveAttributeAsync("aria-valuetext", "8 of 10, nearly full");
            await Assertions.Expect(indicator).ToContainTextAsync("8 / 10");
            await Assertions.Expect(indicator.GetByText("Nearly Full", new() { Exact = true })).ToBeVisibleAsync();

            // Act
            await add.ClickAsync();
            await add.ClickAsync();

            // Assert
            await Assertions.Expect(indicator).ToHaveAttributeAsync("aria-valuenow", "10");
            await Assertions.Expect(indicator).ToHaveAttributeAsync("aria-valuetext", "10 of 10, full");
            await Assertions.Expect(indicator.GetByText("Full", new() { Exact = true })).ToBeVisibleAsync();
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_its_bar_in_forced_colors(string runtime)
        {
            // Arrange — forced colors paint every fill in the page's color
            var (context, page) = await OpenAsync(host, runtime, "capacity-indicator");
            await using var _ = context;
            var track = page.Locator("#capacity .forma-capacity-indicator-track");

            // Act
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

            // Assert — the track draws its edge, and the fill stands apart from it
            await Assertions.Expect(track).ToHaveCSSAsync("outline-style", "solid");
            var fills = await track.EvaluateAsync<string[]>("track => [track, track.firstElementChild].map(part => getComputedStyle(part).backgroundColor.match(/\\d+(\\.\\d+)?/g).slice(0, 3).join(', '))");
            Assert.NotEqual(fills[0], fills[1]);
        }
    }

    public sealed class ConfirmDialog(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_answer_the_confirm_service_with_the_button_chosen(string runtime)
        {
            // Arrange — a first confirmation answered by its confirm button
            var (context, page) = await OpenAsync(host, runtime, "confirm-dialog");
            await using var _ = context;
            var dialog = page.GetByRole(AriaRole.Dialog);
            var result = page.Locator("#result");
            await page.Locator("#ask").ClickAsync();
            await Assertions.Expect(dialog).ToContainTextAsync("Delete the draft?");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("Confirmed");
            await Assertions.Expect(dialog).ToBeHiddenAsync();

            // Act
            await page.Locator("#ask").ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Keep", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("Canceled");
            await Assertions.Expect(dialog).ToBeHiddenAsync();
        }
    }

    public sealed class Dialog(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_and_close_on_escape_and_by_its_close_button(string runtime)
        {
            // Arrange — the dialog opened and closed once on Escape
            var (context, page) = await OpenAsync(host, runtime, "dialog");
            await using var _ = context;
            var dialog = page.Locator("#dialog");
            var result = page.Locator("#result");
            await page.Locator("#open").ClickAsync();
            await WaitForLayerAsync(dialog);
            await Assertions.Expect(dialog).ToBeVisibleAsync();
            await Assertions.Expect(dialog).ToContainTextAsync("Shipped on Monday.");
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(dialog).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("1");

            // Act
            await page.Locator("#open").ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(dialog).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("2");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_its_edge_in_forced_colors(string runtime)
        {
            // Arrange — the dialog open, its edge drawn by its shadow alone
            var (context, page) = await OpenAsync(host, runtime, "dialog");
            await using var _ = context;
            var dialog = page.Locator("#dialog");
            await page.Locator("#open").ClickAsync();
            await WaitForLayerAsync(dialog);

            // Act — forced colors draw no shadow
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });

            // Assert
            await Assertions.Expect(dialog).ToHaveCSSAsync("border-top-style", "solid");
            await Assertions.Expect(dialog).ToHaveCSSAsync("border-top-width", "1px");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_focus_its_close_button_holds_in_it_while_it_turns_busy(string runtime)
        {
            // Arrange — the dialog opened, its close button holding the focus
            var (context, page) = await OpenAsync(host, runtime, "dialog");
            await using var _ = context;
            var dialog = page.Locator("#dialog");
            await page.Locator("#open").ClickAsync();
            await WaitForLayerAsync(dialog);
            var closeButton = dialog.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true });
            await FocusWhenEnabledAsync(closeButton);

            // Act — the dialog made busy by the switch beside it, pressed through an event of its own, so the focus stays where it is
            await page.Locator("#busy").DispatchEventAsync("click");
            await Assertions.Expect(dialog).ToHaveAttributeAsync("aria-busy", "true");
            var isFocusInDialog = await dialog.EvaluateAsync<bool>("dialog => dialog.contains(document.activeElement)");
            await page.Keyboard.PressAsync("Enter");
            await SettleAsync(page);
            var isOpenAfterPress = await dialog.EvaluateAsync<bool>("dialog => dialog.open");

            // Assert — the close button kept the focus, announced unavailable, and a press on it left the dialog open
            Assert.True(isFocusInDialog);
            await Assertions.Expect(closeButton).ToBeFocusedAsync();
            await Assertions.Expect(closeButton).ToHaveAttributeAsync("aria-disabled", "true");
            Assert.True(isOpenAfterPress);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_focus_its_body_as_it_opens_and_close_on_a_close_request_and_on_a_press_on_its_scrim(string runtime)
        {
            // Arrange — the dialog opened on the field in its body and closed once by the platform's own request, as a back gesture makes it
            var (context, page) = await OpenAsync(host, runtime, "dialog");
            await using var _ = context;
            var dialog = page.Locator("#dialog");
            var result = page.Locator("#result");
            await page.Locator("#open").ClickAsync();
            await WaitForLayerAsync(dialog);
            await Assertions.Expect(page.Locator("#note")).ToBeFocusedAsync();
            await dialog.EvaluateAsync("dialog => dialog.requestClose()");
            await Assertions.Expect(dialog).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("1");
            await page.Locator("#open").ClickAsync();
            await Assertions.Expect(page.Locator("#note")).ToBeFocusedAsync();

            // Act
            await page.Mouse.ClickAsync(4, 4);

            // Assert
            await Assertions.Expect(dialog).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("2");
        }
    }

    public sealed class Popover(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_from_its_trigger_and_close_on_escape_and_on_a_press_away(string runtime)
        {
            // Arrange — the details popover opened and dismissed on Escape, leaving the press away to the filters popover so each dismissal comes on a first opening
            var (context, page) = await OpenAsync(host, runtime, "popover");
            await using var _ = context;
            var details = page.Locator("#details");
            var filters = page.Locator("#filters");
            var result = page.Locator("#result");
            await page.Locator("#details-trigger").ClickAsync();
            await WaitForLayerAsync(details);
            await Assertions.Expect(details).ToBeVisibleAsync();
            await Assertions.Expect(details).ToHaveTextAsync("Shipped on Monday.");
            await Assertions.Expect(result).ToHaveTextAsync("Details opened");
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(details).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("Details closed");

            // Act
            await page.Locator("#filters-trigger").ClickAsync();
            await WaitForLayerAsync(filters);
            await page.Locator("#outside").ClickAsync();

            // Assert
            await Assertions.Expect(filters).ToBeHiddenAsync();
            await Assertions.Expect(result).ToHaveTextAsync("Filters closed");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_below_its_anchor_at_the_anchor_s_start(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "popover");
            await using var _ = context;
            var details = page.Locator("#details");
            var trigger = page.Locator("#details-trigger");

            // Act — the layer is stamped as the popover registers, ahead of the call that shows and places it
            await trigger.ClickAsync();
            await WaitForLayerAsync(details);
            await Assertions.Expect(details).ToBeVisibleAsync();
            await WaitForPlacedAsync(details);

            // Assert — four pixels below the anchor, its start edge held four pixels within the viewport
            var anchor = (await page.Locator("span", new() { Has = trigger }).BoundingBoxAsync())!;
            var placed = (await details.BoundingBoxAsync())!;
            Assert.Equal(anchor.Y + anchor.Height + 4, placed.Y, 1.0);
            Assert.Equal(Math.Max(4, anchor.X), placed.X, 1.0);
        }
    }

    public sealed class Spinner(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_while_loading_and_hide_once_done(string runtime)
        {
            // Arrange — loading started, with the spinner announcing it
            var (context, page) = await OpenAsync(host, runtime, "spinner");
            await using var _ = context;
            var spinner = page.Locator("#spinner");
            await page.Locator("#load").ClickAsync();
            await Assertions.Expect(spinner).ToBeVisibleAsync();
            await Assertions.Expect(spinner).ToHaveAttributeAsync("role", "status");
            await Assertions.Expect(spinner).ToHaveTextAsync("Loading Orders");

            // Act
            await page.Locator("#load").ClickAsync();

            // Assert
            await Assertions.Expect(spinner).ToBeHiddenAsync();
        }
    }

    public sealed class StatusBadge(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_its_new_status_in_its_text_marker_and_color(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "status-badge");
            await using var _ = context;
            var badge = page.Locator("#badge");

            // Act
            await page.Locator("#publish").ClickAsync();

            // Assert
            await Assertions.Expect(badge).ToHaveTextAsync("Published");
            await Assertions.Expect(badge.Locator(".forma-status-badge-marker")).ToHaveCountAsync(1);
            await Assertions.Expect(badge).ToHaveAttributeAsync("style", "--forma-status-badge-fg-color: #198754;");
        }
    }

    public sealed class ToastContainer(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_the_container_again_above_a_modal_dialog_as_a_toast_arrives_from_it(string runtime)
        {
            // Arrange — a modal dialog open, and each time the container is shown or hidden from then on recorded on it
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            await page.Locator("#open-dialog").ClickAsync();
            await Assertions.Expect(page.Locator("#test-connection")).ToBeVisibleAsync();
            await page.EvaluateAsync("""
                () => {
                    const container = document.querySelector('.forma-toast-container');
                    container.toggles = [];
                    container.addEventListener('toggle', event => container.toggles.push(event.newState));
                }
                """);

            // Act — a toast raised from inside the dialog
            await page.Locator("#test-connection").ClickAsync();

            // Assert — the toast shown, and the container shown into the top layer since the dialog was, which stands it above the dialog
            await Assertions.Expect(page.Locator("#toasts").GetByText("Connection works.")).ToBeVisibleAsync();
            await PageStates.WaitUntilAsync(
                page,
                "() => { const container = document.querySelector('.forma-toast-container'); return container.matches(':popover-open') && container.toggles.at(-1) === 'open'; }",
                "() => { const container = document.querySelector('.forma-toast-container'); return `open: ${container.matches(':popover-open')}, toggles: ${container.toggles.join(', ') || 'none'}`; }",
                null,
                "the toast container shown again above the dialog");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_container_shown_as_a_toast_arrives(string runtime)
        {
            // Arrange — the container in the top layer, and whether it is shown once the code hiding it has run recorded each time it is hidden
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            await PageStates.WaitUntilAsync(
                page,
                "() => document.querySelector('.forma-toast-container').matches(':popover-open')",
                "() => `open: ${document.querySelector('.forma-toast-container').matches(':popover-open')}`",
                null,
                "the toast container in the top layer");
            await page.EvaluateAsync("""
                () => {
                    const container = document.querySelector('.forma-toast-container');
                    container.shownAfterHiding = [];
                    container.addEventListener('beforetoggle', event => {
                        if (event.newState === 'closed') {
                            queueMicrotask(() => container.shownAfterHiding.push(container.matches(':popover-open')));
                        }
                    });
                }
                """);

            // Act — a toast arriving, which shows the container again
            await page.Locator("#save").ClickAsync();
            await Assertions.Expect(page.Locator("#toasts").GetByText("Draft saved.")).ToBeVisibleAsync();
            await PageStates.WaitUntilAsync(
                page,
                "() => document.querySelector('.forma-toast-container').shownAfterHiding.length > 0",
                "() => `hidden ${document.querySelector('.forma-toast-container').shownAfterHiding.length} times`",
                null,
                "the toast container shown again");

            // Assert — shown again in the same run of code that hid it, so nothing after it finds the container hidden
            var shownAfterHiding = await page.EvaluateAsync<bool[]>("() => document.querySelector('.forma-toast-container').shownAfterHiding");
            Assert.Equal([true], shownAfterHiding);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_focus_on_a_toast_as_another_arrives(string runtime)
        {
            // Arrange — on the page's clock, held so the second toast stays, the focus on a toast's dismiss button
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            await HoldClockAsync(page);
            var toasts = page.Locator("#toasts");
            await page.Locator("#save").ClickAsync();
            var dismiss = toasts.Locator(".forma-toast", new() { HasText = "Draft saved." }).GetByRole(AriaRole.Button, new() { Name = "Dismiss" });
            await FocusWhenEnabledAsync(dismiss);

            // Act — a second toast raised by a click that takes no focus, showing the container again
            await page.Locator("#publish").DispatchEventAsync("click");
            await Assertions.Expect(toasts.GetByText("Published.")).ToBeVisibleAsync();

            // Assert
            await Assertions.Expect(dismiss).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_at_the_block_end_as_far_from_it_as_from_the_inline_end_where_the_host_sets_its_block_start_inset_to_auto(string runtime)
        {
            // Arrange — on the page's clock, held so the second toast stays, the host's hook setting the block-start inset to auto alone
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            await HoldClockAsync(page);
            await page.EvaluateAsync("() => document.documentElement.style.setProperty('--forma-toast-container-inset-block-start', 'auto')");

            // Act — two toasts raised, one after the other
            await page.Locator("#save").ClickAsync();
            await page.Locator("#publish").ClickAsync();

            // Assert — the container as far above the viewport's block-end as from its inline-end, both insets the default, the newer toast at its foot
            await WaitUntilAtTheBlockEndAsync(page, null);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_as_far_from_the_block_end_as_the_host_sets_with_the_newest_toast_nearest_it(string runtime)
        {
            // Arrange — on the page's clock, held so the second toast stays, the host's hooks setting the container 40 pixels from the block-end
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            await HoldClockAsync(page);
            await page.EvaluateAsync("""
                () => {
                    document.documentElement.style.setProperty('--forma-toast-container-inset-block-start', 'auto');
                    document.documentElement.style.setProperty('--forma-toast-container-inset-block-end', '40px');
                }
                """);

            // Act — two toasts raised, one after the other
            await page.Locator("#save").ClickAsync();
            await page.Locator("#publish").ClickAsync();

            // Assert — the container 40 pixels above the viewport's block-end, the newer toast at its foot beneath the older
            await WaitUntilAtTheBlockEndAsync(page, 40);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_break_a_word_longer_than_its_message_s_line_its_action_and_its_dismiss_control_inside_it_on_a_phone_with_its_text_enlarged(string runtime)
        {
            // Arrange — a phone's width, the text at twice its size
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            await page.SetViewportSizeAsync(320, page.ViewportSize!.Height);
            await page.EvaluateAsync("() => document.documentElement.style.fontSize = '200%'");

            // Act — a toast whose message is one word, a file's name, longer than its line
            await page.Locator("#upload").ClickAsync();

            // Assert — the word broken inside the message, and the message, the action and the dismiss control inside the toast, itself inside the viewport
            await PageStates.WaitUntilAsync(
                page,
                """
                () => {
                    const toast = [...document.querySelectorAll('.forma-toast')].find(toast => toast.textContent.includes('.pdf'));
                    if (!toast) {
                        return false;
                    }
                    const box = toast.getBoundingClientRect();
                    const message = toast.querySelector('.forma-toast-message');
                    const parts = [message, ...toast.querySelectorAll('button, a')];
                    return parts.length === 3
                        && box.left >= 0 && box.right <= document.documentElement.clientWidth
                        && message.scrollWidth <= message.clientWidth
                        && parts.every(part => { const area = part.getBoundingClientRect(); return area.width > 0 && area.left >= box.left - 0.5 && area.right <= box.right + 0.5; });
                }
                """,
                """
                () => {
                    const toast = [...document.querySelectorAll('.forma-toast')].find(toast => toast.textContent.includes('.pdf'));
                    if (!toast) {
                        return 'no toast';
                    }
                    const box = toast.getBoundingClientRect();
                    const message = toast.querySelector('.forma-toast-message');
                    const parts = [message, ...toast.querySelectorAll('button, a')].map(part => { const area = part.getBoundingClientRect(); return `${part.className || part.tagName} ${area.left}–${area.right}`; });
                    return `viewport ${document.documentElement.clientWidth}, toast ${box.left}–${box.right}, message ${message.scrollWidth} of ${message.clientWidth} wide, parts: ${parts.join('; ')}`;
                }
                """,
                null,
                "the toast's long word broken, its parts inside it");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_a_raised_toast_until_it_is_dismissed(string runtime)
        {
            // Arrange — a toast raised through the toast service
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            var toasts = page.Locator("#toasts");
            var toast = toasts.GetByText("Draft saved.");
            await page.Locator("#save").ClickAsync();
            await Assertions.Expect(toast).ToBeVisibleAsync();

            // Act
            await toasts.GetByRole(AriaRole.Button, new() { Name = "Dismiss" }).ClickAsync();

            // Assert
            await Assertions.Expect(toast).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_dismiss_a_toast_once_its_duration_passes(string runtime)
        {
            // Arrange — on the page's clock, held, a toast of two seconds shown, and the clock advanced to a moment short of its end
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            var toast = page.Locator("#toasts").GetByText("Published.");
            await HoldClockAsync(page);
            await page.Locator("#publish").ClickAsync();
            await Assertions.Expect(toast).ToBeVisibleAsync();
            await AdvanceClockAsync(page, TimeSpan.FromMilliseconds(1999));
            await MakeRoundTripAsync(page);
            await Assertions.Expect(toast).ToBeVisibleAsync();

            // Act — the last moment of its two seconds
            await AdvanceClockAsync(page, TimeSpan.FromMilliseconds(1));

            // Assert
            await Assertions.Expect(toast).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_reach_a_toast_s_action_from_the_keyboard_within_its_live_region_and_run_it_once_the_toast_is_gone(string runtime)
        {
            // Arrange — a toast offering an action, raised from the button before the container
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            var region = page.Locator("#toasts [role=status]");
            var action = region.GetByRole(AriaRole.Button, new() { Name = "View Request" });
            await page.Locator("#request").ClickAsync();
            await Assertions.Expect(region).ToContainTextAsync("Request sent.");

            // Act — on from the last button before the container to the toast's action, and Enter
            await FocusWhenEnabledAsync(page.Locator("#archive"));
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(action).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(page.Locator("#opened")).ToHaveTextAsync("opened");
            await Assertions.Expect(region.Locator(".forma-toast")).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_go_to_a_toast_s_action_address_from_its_link(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "toast-container");
            await using var _ = context;
            var link = page.Locator("#toasts [role=status]").GetByRole(AriaRole.Link, new() { Name = "Open Tooltips" });
            var tooltips = new Uri(page.Url).AbsolutePath.Replace("toast-container", "tooltip", StringComparison.Ordinal);
            await page.Locator("#archive").ClickAsync();
            await Assertions.Expect(link).ToBeVisibleAsync();

            // Act
            await link.ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#save-tip")).ToBeAttachedAsync();
            Assert.Equal(tooltips, new Uri(page.Url).AbsolutePath);
        }

        /// <summary>Waits until the toast container stands at the viewport's block-end with two toasts, the newer at its foot beneath the older.</summary>
        /// <param name="page">The page.</param>
        /// <param name="blockEndInset">The container's distance from the block-end, in pixels, or null for its distance from the inline-end.</param>
        /// <returns>A task that completes once the container stands there.</returns>
        private static Task WaitUntilAtTheBlockEndAsync(IPage page, double? blockEndInset)
            => PageStates.WaitUntilAsync(
                page,
                """
                ({ blockEndInset }) => {
                    const element = document.querySelector('.forma-toast-container');
                    const container = element.getBoundingClientRect();
                    const toasts = [...element.querySelectorAll('.forma-toast')];
                    if (toasts.length !== 2 || toasts[1].querySelector('.forma-toast-message').textContent !== 'Published.') {
                        return false;
                    }
                    const blockEndGap = document.documentElement.clientHeight - container.bottom;
                    const inlineEndGap = getComputedStyle(element).direction === 'rtl' ? container.left : document.documentElement.clientWidth - container.right;
                    const [older, newer] = toasts.map(toast => toast.getBoundingClientRect());
                    return blockEndGap > 0
                        && Math.abs(blockEndGap - (blockEndInset ?? inlineEndGap)) < 1
                        && Math.abs(newer.bottom - container.bottom) < 1
                        && older.bottom <= newer.top;
                }
                """,
                """
                () => {
                    const element = document.querySelector('.forma-toast-container');
                    const container = element.getBoundingClientRect();
                    const toasts = [...element.querySelectorAll('.forma-toast')].map(toast => `${toast.querySelector('.forma-toast-message').textContent} ${toast.getBoundingClientRect().top}–${toast.getBoundingClientRect().bottom}`);
                    return `viewport ${document.documentElement.clientWidth}×${document.documentElement.clientHeight}, container ${container.left}–${container.right} by ${container.top}–${container.bottom}, toasts: ${toasts.join('; ') || 'none'}`;
                }
                """,
                new { blockEndInset },
                "the container at the block-end with the newer toast nearest it");
    }

    public sealed class Tooltip(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_a_control_s_tooltip_as_the_keyboard_reaches_it_and_hide_it_on_escape_leaving_the_focus(string runtime)
        {
            // Arrange — the keyboard on the button before
            var (context, page) = await OpenAsync(host, runtime, "tooltip");
            await using var _ = context;
            var save = page.Locator("#save");
            var tooltip = page.Locator("#save-tip");
            await FocusWhenEnabledAsync(page.Locator("#before"));

            // Act — Tab to the button its tooltip describes, then Escape
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(save).ToBeFocusedAsync();
            await Assertions.Expect(tooltip).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Escape");

            // Assert
            await Assertions.Expect(tooltip).ToBeHiddenAsync();
            await Assertions.Expect(save).ToBeFocusedAsync();
            await Assertions.Expect(save).ToHaveAccessibleDescriptionAsync("Saved drafts are kept for thirty days.");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_a_control_s_tooltip_once_the_pointer_rests_on_it_and_keep_it_while_the_pointer_moves_onto_it(string runtime)
        {
            // Arrange — the tooltip's wait for the pointer to rest held until the check lets it pass
            var (context, page) = await OpenAsync(host, runtime, "tooltip", page => TimerHold.InstallAsync(page, "Tooltip"));
            await using var _ = context;
            var tooltip = page.Locator("#save-tip");

            // Act — the pointer on the button, the tooltip showing only once it has rested there, then the pointer moving onto the tooltip
            await page.Locator("#save").HoverAsync();
            await Assertions.Expect(tooltip).ToBeHiddenAsync();
            await TimerHold.RunAsync(page);
            await Assertions.Expect(tooltip).ToBeVisibleAsync();
            await tooltip.HoverAsync();
            await Assertions.Expect(tooltip).ToBeVisibleAsync();
            await page.Locator("#after").HoverAsync();

            // Assert — gone once the pointer has left both
            await Assertions.Expect(tooltip).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_a_control_s_tooltip_on_a_tap_and_hide_it_on_a_tap_elsewhere(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "tooltip");
            await using var _ = context;
            var tooltip = page.Locator("#save-tip");
            var tap = new { pointerType = "touch", isPrimary = true, bubbles = true, composed = true };

            // Act — a finger's press on the button, then on the button after
            await page.Locator("#save").DispatchEventAsync("pointerdown", tap);
            await Assertions.Expect(tooltip).ToBeVisibleAsync();
            await page.Locator("#after").DispatchEventAsync("pointerdown", tap);

            // Assert
            await Assertions.Expect(tooltip).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(RoutedRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_start_a_page_whose_host_refuses_the_tooltip_s_script_its_controls_still_described(string runtime)
        {
            // Arrange — a file server refusing the tooltip's script, which Blazor's start waits for
            var isRefused = false;

            // Act — the page opens once it is interactive
            var (context, page) = await OpenAsync(host, runtime, "tooltip", page => page.RouteAsync("**/scripts/components/Tooltip*.js", route =>
            {
                isRefused = true;

                return route.AbortAsync();
            }));
            await using var _ = context;

            // Assert
            Assert.True(isRefused);
            await Assertions.Expect(page.Locator("#save")).ToHaveAccessibleDescriptionAsync("Saved drafts are kept for thirty days.");
            await Assertions.Expect(page.Locator("#save-tip")).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hang_a_tooltip_centered_on_its_control_reading_right_to_left_in_a_right_to_left_region(string runtime)
        {
            // Arrange — the tooltip's wait for the pointer to rest held until the check lets it pass
            var (context, page) = await OpenAsync(host, runtime, "tooltip", page => TimerHold.InstallAsync(page, "Tooltip"));
            await using var _ = context;
            var control = page.Locator("#rtl-save");
            var tooltip = page.Locator("#rtl-save-tip");

            // Act — the pointer resting on the control
            await control.HoverAsync();
            await TimerHold.RunAsync(page);
            await Assertions.Expect(tooltip).ToBeVisibleAsync();
            await WaitForPlacedAsync(tooltip);

            // Assert — its middle over the control's, its text right to left
            var controlBox = (await control.BoundingBoxAsync())!;
            var tooltipBox = (await tooltip.BoundingBoxAsync())!;
            Assert.Equal(controlBox.X + (controlBox.Width / 2), tooltipBox.X + (tooltipBox.Width / 2), 1.0);
            Assert.Equal("rtl", await tooltip.EvaluateAsync<string>("tooltip => getComputedStyle(tooltip).direction"));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_a_button_disabled_with_a_reason_in_reach_and_inert_showing_its_reason(string runtime)
        {
            // Arrange — the keyboard on the button before
            var (context, page) = await OpenAsync(host, runtime, "tooltip");
            await using var _ = context;
            var publish = page.Locator("#publish");
            await FocusWhenEnabledAsync(page.Locator("#save"));

            // Act — Tab to Publish, press it from the keyboard and with the pointer
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(publish).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#publish-disabled-reason")).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Enter");
            await publish.ClickAsync(new() { Force = true });
            await SettleAsync(page);

            // Assert — nothing ran, and its reason describes it
            await Assertions.Expect(publish).ToHaveAttributeAsync("aria-disabled", "true");
            await Assertions.Expect(publish).ToHaveAccessibleDescriptionAsync("Give the draft a title before you publish it.");
            await Assertions.Expect(page.Locator("#result")).ToBeEmptyAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_each_input_s_reason_as_the_keyboard_reaches_it_and_keep_the_input_from_changing(string runtime)
        {
            // Arrange — the keyboard on the button disabled with a reason, before the inputs
            var (context, page) = await OpenAsync(host, runtime, "tooltip");
            await using var _ = context;
            await FocusDisabledAsync(page.Locator("#publish"));

            // Act — Tab to each input, its reason shown, then the keys that would change it pressed
            foreach (var id in (string[])["club-name", "plan", "newsletter", "seats"])
            {
                await page.Keyboard.PressAsync("Tab");
                await Assertions.Expect(page.Locator($"#{id}")).ToBeFocusedAsync();
                await Assertions.Expect(page.Locator($"#{id}-disabled-reason")).ToBeVisibleAsync();
            }

            await FocusDisabledAsync(page.Locator("#club-name"));
            await page.Keyboard.TypeAsync("x");
            await PressDisabledAsync(page.Locator("#plan"), "Enter");
            await PressDisabledAsync(page.Locator("#newsletter"), "Space");
            await PressDisabledAsync(page.Locator("#seats"), "ArrowRight");
            await SettleAsync(page);

            // Assert — each as it was, and the select's list never opened
            await Assertions.Expect(page.Locator("#club-name")).ToHaveValueAsync("Harbor FC");
            await Assertions.Expect(page.GetByRole(AriaRole.Listbox)).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#newsletter")).Not.ToBeCheckedAsync();
            await Assertions.Expect(page.Locator("#seats")).ToHaveValueAsync("4");
            await Assertions.Expect(page.Locator("#club-name")).ToHaveAccessibleDescriptionAsync("Club names are set by the federation.");
        }

        [Fact]
        public async Task Should_show_a_button_s_reason_for_being_disabled_as_the_keyboard_reaches_it_on_a_static_page()
        {
            // Arrange — the page rendered statically, the keyboard on the button before
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/tooltip");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");

            // The page's script that shows the reason no renderer draws is installed once the page says so.
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-forma-installed", string.Empty);
            var publish = page.Locator("#publish");
            await FocusWhenEnabledAsync(page.Locator("#save"));

            // Act — the page's script shows the reason no renderer draws
            await page.Keyboard.PressAsync("Tab");

            // Assert
            await Assertions.Expect(publish).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#publish-disabled-reason")).ToBeVisibleAsync();
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator("#publish-disabled-reason")).ToBeHiddenAsync();
        }
    }
}
