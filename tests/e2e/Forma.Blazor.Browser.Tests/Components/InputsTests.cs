namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

/// <summary>The inputs' interactions, in every runtime.</summary>
public sealed partial class InputsTests
{
    public sealed class CheckBox(BrowserHost host)
    {
        // The height of the box's label, and how far the box's middle stands from the label's.
        private const string ReadLabel = """
            box => {
                const label = box.closest('label').getBoundingClientRect();
                const bounds = box.getBoundingClientRect();
                return [label.height, Math.abs((bounds.top + bounds.bottom) / 2 - (label.top + label.bottom) / 2)];
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_its_label_a_finger_s_target_tall_with_its_box_in_the_middle_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "check-box");
            await using var _ = context;

            // Act
            await TouchScreen.OpenAsync(page);
            var label = await page.Locator("#check").EvaluateAsync<double[]>(ReadLabel);

            // Assert — a touch target's 44 pixels, the box in its middle
            Assert.True(label[0] >= 44 - 0.5, $"The label stands {label[0]}px tall.");
            Assert.True(label[1] <= 0.5, $"The box's middle stands {label[1]}px from the label's.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_a_press_beside_a_box_no_label_encloses_within_a_finger_s_target_under_a_touch_screen(string runtime)
        {
            // Arrange — the box's middle, its 24 pixels the target of a fine pointer
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "check-box");
            await using var _ = context;
            var box = page.Locator("#bare");
            await Assertions.Expect(box).ToBeEnabledAsync();
            await TouchScreen.OpenAsync(page);
            var bounds = await box.BoundingBoxAsync() ?? throw new InvalidOperationException("The box isn't drawn.");
            var (middleX, middleY) = (bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));

            // Act — a press 20 pixels before its middle and one 20 pixels below, past the box and within a touch target's 44
            await page.Mouse.ClickAsync(middleX - 20, middleY);
            await Assertions.Expect(box).ToBeCheckedAsync();
            await page.Mouse.ClickAsync(middleX, middleY + 20);

            // Assert
            await Assertions.Expect(box).Not.ToBeCheckedAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_check_by_click_and_uncheck_by_space(string runtime)
        {
            // Arrange — the box checked by a click
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "check-box");
            await using var _ = context;
            var result = page.Locator("#result");
            var checkBox = page.Locator("#check");
            await checkBox.ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("True");
            await Assertions.Expect(checkBox).ToBeCheckedAsync();

            // Act
            await ComponentChecks.PressWhenEnabledAsync(checkBox, "Space");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("False");
            await Assertions.Expect(checkBox).Not.ToBeCheckedAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_the_mixed_state_its_host_sets_and_clear_it(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "check-box");
            await using var _ = context;
            var box = page.Locator("#check");
            var mix = page.Locator("#mix");

            // Act
            await mix.ClickAsync();

            // Assert
            await Assertions.Expect(box).ToHaveJSPropertyAsync("indeterminate", true);
            await mix.ClickAsync();
            await Assertions.Expect(box).ToHaveJSPropertyAsync("indeterminate", false);
        }
    }

    public sealed class ToggleSwitch(BrowserHost host)
    {
        // The track's outline style, then the knob's and the track's fill as red, green and blue, once the track's transitions end.
        private const string ReadTrack = """
            async track => {
                await Promise.all(track.getAnimations({ subtree: true }).map(animation => animation.finished));
                const fill = part => getComputedStyle(part).backgroundColor.match(/\d+(\.\d+)?/g).slice(0, 3).join(', ');
                return [getComputedStyle(track).outlineStyle, fill(track.querySelector('.forma-toggle-switch-knob')), fill(track)];
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_its_track_and_knob_off_and_on_in_forced_colors(string runtime)
        {
            // Arrange — forced colors paint every fill in the page's color
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "toggle-switch");
            await using var _ = context;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            var track = page.Locator("label.forma-toggle-switch .forma-toggle-switch-track");
            var off = await track.EvaluateAsync<string[]>(ReadTrack);

            // Act
            await page.Locator("label.forma-toggle-switch").ClickAsync();
            await Assertions.Expect(page.Locator("#check")).ToBeCheckedAsync();
            var on = await track.EvaluateAsync<string[]>(ReadTrack);

            // Assert — the track draws its edge, the knob stands apart from it either way, and on fills it
            Assert.Multiple(
                () => Assert.Equal("solid", off[0]),
                () => Assert.NotEqual(off[1], off[2]),
                () => Assert.NotEqual(on[1], on[2]),
                () => Assert.NotEqual(off[2], on[2]));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_turn_on_by_click_and_off_by_space(string runtime)
        {
            // Arrange — the switch turned on by a click on its track, which is what takes the pointer
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "toggle-switch");
            await using var _ = context;
            var result = page.Locator("#result");
            var toggleSwitch = page.Locator("#check");
            await page.Locator("label.forma-toggle-switch").ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("True");
            await Assertions.Expect(toggleSwitch).ToBeCheckedAsync();

            // Act
            await ComponentChecks.PressWhenEnabledAsync(toggleSwitch, "Space");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("False");
            await Assertions.Expect(toggleSwitch).Not.ToBeCheckedAsync();
        }

        [Fact]
        public async Task Should_mark_the_state_a_reader_toggles_it_to_on_a_static_page()
        {
            // Arrange — the switch off, its cross shown
            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var _ = context;
            await PageNavigations.GotoAsync(page, "static/toggle-switch");
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
            var onMark = page.Locator(".forma-toggle-switch-on-mark svg");
            var offMark = page.Locator(".forma-toggle-switch-off-mark svg");
            await Assertions.Expect(offMark).ToBeVisibleAsync();
            await Assertions.Expect(onMark).Not.ToBeVisibleAsync();

            // Act — no renderer runs the click, so the mark follows the input alone
            await page.Locator("label.forma-toggle-switch").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#check")).ToBeCheckedAsync();
            await Assertions.Expect(onMark).ToBeVisibleAsync();
            await Assertions.Expect(offMark).Not.ToBeVisibleAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_at_its_row_s_end_under_a_coarse_pointer_and_beside_its_label_under_a_fine_one(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "toggle-switch");
            await using var _ = context;

            // Act — where the track stands in its field's box, measured in the page
            var placement = await page.Locator(".forma-toggle-switch-track").First.EvaluateAsync<string>("""
                track => {
                    const box = track.closest('.forma-field-box').getBoundingClientRect();
                    const label = track.closest('.forma-field-box').querySelector('.forma-field-label').getBoundingClientRect();
                    const own = track.getBoundingClientRect();
                    const pointer = matchMedia('(pointer: coarse)').matches ? 'coarse' : 'fine';
                    const atEnd = Math.abs(own.right - box.right) <= 1;
                    const besideLabel = own.left - label.right <= 16;
                    return `${pointer} ${atEnd ? 'at its end' : besideLabel ? 'beside its label' : 'elsewhere'}`;
                }
                """);

            // Assert — a finger's settings line up at the row's end; a pointer's switch follows its label
            Assert.True(placement is "coarse at its end" or "fine beside its label", placement);
        }
    }

    public sealed class TextBox(BrowserHost host)
    {
        [Theory]
        [InlineData("server")]
        [InlineData("webassembly")]
        public async Task Should_take_the_text_typed_before_its_field_listened(string runtime)
        {
            // Arrange — the DOM engine's script held on its way, so the field is in the page and nothing listens to it
            var engine = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box", page => page.RouteAsync("**/scripts/DomEngine*.js", async route =>
            {
                await engine.Task;
                await route.ContinueAsync();
            }));
            await using var _ = context;
            var textBox = page.Locator("#check");
            await textBox.PressSequentiallyAsync("Ada Lovelace");
            await ComponentChecks.MakeRoundTripAsync(page);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(string.Empty);

            // Act
            engine.SetResult();

            // Assert
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Ada Lovelace");
            await Assertions.Expect(textBox).ToHaveValueAsync("Ada Lovelace");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_text_as_it_is_typed(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;
            var textBox = page.Locator("#check");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");

            // Act
            await textBox.PressSequentiallyAsync("Ada Lovelace");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Ada Lovelace");
            await Assertions.Expect(textBox).ToHaveValueAsync("Ada Lovelace");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_text_only_as_its_edit_commits_and_save_it_from_a_button_pressed_straight_from_the_box_when_it_updates_on_change(string runtime)
        {
            // Arrange — text typed and not yet taken
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;
            await ComponentChecks.WaitForInteractionAsync(page, "#committed", "edits");
            await page.Locator("#committed").PressSequentiallyAsync("Quarterly");
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(page.Locator("#title")).ToHaveTextAsync(string.Empty);

            // Act
            await page.Locator("#save").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#saved")).ToHaveTextAsync("Quarterly");
            await Assertions.Expect(page.Locator("#title")).ToHaveTextAsync("Quarterly");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hold_its_label_above_a_value_the_browser_fills_until_the_browser_clears_it(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;

            // Act and assert
            await ExpectAutofillAsync(page, "#check");
        }
    }

    public sealed class TextArea(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_its_resize_grip_under_a_fine_pointer_alone(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;

            // Act
            var drawn = await page.Locator("#check").EvaluateAsync<string>("area => `${matchMedia('(pointer: coarse)').matches ? 'coarse' : 'fine'} ${getComputedStyle(area).resize}`");

            // Assert — a finger can't drag the grip, so a coarse pointer draws none
            Assert.True(drawn is "fine vertical" or "coarse none", drawn);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_lines_as_they_are_typed_and_count_their_characters(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            var textArea = page.Locator("#check");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");

            // Act
            await textArea.PressSequentiallyAsync("First line");
            await ComponentChecks.PressWhenEnabledAsync(textArea, "Enter");
            await textArea.PressSequentiallyAsync("Second line");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("First line\nSecond line");
            await Assertions.Expect(textArea).ToHaveValueAsync("First line\nSecond line");
            await Assertions.Expect(page.Locator("#check-count")).ToHaveTextAsync("22 of 100 characters");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_scroll_lines_past_its_rows_beneath_its_label(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            var textArea = page.Locator("#check");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");

            // Act — more lines than the area's rows show, which scrolls them as the caret follows the last
            foreach (var line in new[] { "One", "Two", "Three", "Four", "Five" })
            {
                await textArea.PressSequentiallyAsync(line);
                await ComponentChecks.PressWhenEnabledAsync(textArea, "Enter");
            }

            await textArea.PressSequentiallyAsync("Six");

            // Assert — the text scrolled, and what scrolls starts at or below the lower edge of the label's text, once it has floated
            var measures = await textArea.EvaluateAsync<double[]>("""
                async area => {
                    const label = document.querySelector(`label[for="${area.id}"]`);
                    await Promise.all(label.getAnimations({ subtree: true }).map(transition => transition.finished));
                    const text = label.querySelector('.forma-field-label-text');
                    return [area.scrollTop, area.getBoundingClientRect().top + area.clientTop - text.getBoundingClientRect().bottom];
                }
                """);
            var (scrolled, clearance) = (measures[0], measures[1]);
            Assert.True(scrolled > 0, $"The text area didn't scroll its lines: its scroll offset is {scrolled}px.");
            Assert.True(clearance >= -0.5, $"The text area's text scrolls {-clearance}px under its label.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_float_its_count_inside_its_end_corner_beneath_the_line_being_typed(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            var textArea = page.Locator("#check");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");

            // Act — more lines than the area's rows show, the caret on the last
            foreach (var line in new[] { "One", "Two", "Three", "Four" })
            {
                await textArea.PressSequentiallyAsync(line);
                await ComponentChecks.PressWhenEnabledAsync(textArea, "Enter");
            }

            await textArea.PressSequentiallyAsync("Five");

            // Assert — how far the count reaches past the area's top, bottom, left and right edges, and how far the line being typed, the
            // last of its one-word lines, reaches down behind the count
            var measures = await textArea.EvaluateAsync<double[]>("""
                area => {
                    const box = area.getBoundingClientRect();
                    const count = document.getElementById(`${area.id}-count-value`).getBoundingClientRect();
                    const style = getComputedStyle(area);
                    const lines = area.value.split(String.fromCharCode(10)).length;
                    const lineBottom = box.top + area.clientTop + parseFloat(style.paddingTop) + lines * parseFloat(style.lineHeight) - area.scrollTop;
                    return [box.top - count.top, count.bottom - box.bottom, box.left - count.left, count.right - box.right, lineBottom - count.top];
                }
                """);
            Assert.True(measures[..4].All(spill => spill <= 0.5), $"The text area's count reaches past its edges by {string.Join(", ", measures[..4])}px.");
            Assert.True(measures[4] <= 0.5, $"The line being typed reaches {measures[4]}px down behind the text area's count.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_count_the_text_as_it_is_typed_and_take_it_only_as_its_edit_commits_when_it_updates_on_change(string runtime)
        {
            // Arrange — text typed, counted in the browser and not yet taken
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            var textArea = page.Locator("#committed");
            await ComponentChecks.WaitForInteractionAsync(page, "#committed", "edits");
            await textArea.PressSequentiallyAsync("Draft");
            await Assertions.Expect(page.Locator("#committed-count-value")).ToHaveTextAsync("5 / 100");
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(page.Locator("#body")).ToHaveTextAsync(string.Empty);

            // Act
            await ComponentChecks.PressWhenEnabledAsync(textArea, "Tab");

            // Assert
            await Assertions.Expect(page.Locator("#body")).ToHaveTextAsync("Draft");
            await Assertions.Expect(page.Locator("#committed-count")).ToHaveTextAsync("5 of 100 characters");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_save_the_text_as_typed_from_a_button_pressed_straight_from_the_area_when_it_updates_on_change(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            await ComponentChecks.WaitForInteractionAsync(page, "#committed", "edits");
            await page.Locator("#committed").PressSequentiallyAsync("Pressed");

            // Act
            await page.Locator("#save").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#saved")).ToHaveTextAsync("Pressed");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_save_the_text_as_typed_from_a_shortcut_pressed_in_the_area_when_it_updates_on_change(string runtime)
        {
            // Arrange — the area holding the focus and the text typed, then the scope's shortcut routed, which a key with a modifier the
            // router holds for no scope needs before it is pressed
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            var textArea = page.Locator("#committed");
            await ComponentChecks.WaitForInteractionAsync(page, "#committed", "edits");
            await textArea.PressSequentiallyAsync("Shortcut");
            await ComponentChecks.WaitForInputRouteAsync(page, "#scope", "check.save");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(textArea, "Control+s");

            // Assert
            await Assertions.Expect(page.Locator("#saved")).ToHaveTextAsync("Shortcut");
            await Assertions.Expect(textArea).ToBeFocusedAsync();
        }
    }

    public sealed class PasswordBox(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_the_password_as_it_is_typed_and_reveal_it_by_its_toggle(string runtime)
        {
            // Arrange — the password bound as it is typed, before focus leaves the field
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "password-box");
            await using var _ = context;
            var passwordBox = page.Locator("#check");
            var toggle = page.Locator(".forma-password-box-toggle button");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");
            await passwordBox.PressSequentiallyAsync("Tr0ub4dor&3");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Tr0ub4dor&3");
            await Assertions.Expect(passwordBox).ToHaveAttributeAsync("type", "password");

            // Act
            await toggle.ClickAsync();

            // Assert
            await Assertions.Expect(passwordBox).ToHaveAttributeAsync("type", "text");
            await Assertions.Expect(passwordBox).ToHaveValueAsync("Tr0ub4dor&3");
            await Assertions.Expect(toggle).ToHaveAttributeAsync("aria-pressed", "true");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hold_its_label_above_a_value_the_browser_fills_until_the_browser_clears_it(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "password-box");
            await using var _ = context;

            // Act and assert
            await ExpectAutofillAsync(page, "#check");
        }
    }

    public sealed class SearchBox(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_report_the_search_as_it_is_typed_and_once_cleared(string runtime)
        {
            // Arrange — the search reported as it is typed
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "search-box");
            await using var _ = context;
            var result = page.Locator("#result");
            var searchBox = page.Locator("#check");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");
            await searchBox.PressSequentiallyAsync("forma");
            await Assertions.Expect(result).ToHaveTextAsync("forma");

            // Act
            await page.Locator(".forma-search-box-clear button").ClickAsync();

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync(string.Empty);
            await Assertions.Expect(searchBox).ToHaveValueAsync(string.Empty);
        }
    }

    public sealed class NumberInput(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_steps_pressed_before_its_keys_registered_once_they_have(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "number-input", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var field = page.Locator("#check");
            var result = page.Locator("#result");
            await ComponentChecks.FocusWhenEnabledAsync(field);

            // Act — two steps up while the registration waits, which the router holds, then the registration's release
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowUp");
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowUp");
            await ComponentChecks.MakeRoundTripAsync(page);
            await Assertions.Expect(result).ToHaveTextAsync("0");
            await InteropHold.ReleaseAsync(page);

            // Assert — both steps taken, in their order
            await Assertions.Expect(result).ToHaveTextAsync("2");
            await Assertions.Expect(field).ToHaveValueAsync("2");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_step_a_typed_number_with_the_vertical_arrows(string runtime)
        {
            // Arrange — a number typed and committed as focus leaves the field
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "number-input");
            await using var _ = context;
            var result = page.Locator("#result");
            var numberInput = page.Locator("#check");
            await ComponentChecks.WaitForInputRouteAsync(page, "#check", "number-input.increase");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");
            await numberInput.FillAsync("41");
            await ComponentChecks.PressWhenEnabledAsync(numberInput, "Tab");
            await Assertions.Expect(result).ToHaveTextAsync("41");

            // Act — each press answered before the next, so the last step's answer is the only way to the number expected
            await ComponentChecks.PressWhenEnabledAsync(numberInput, "ArrowUp");
            await Assertions.Expect(result).ToHaveTextAsync("42");
            await ComponentChecks.PressWhenEnabledAsync(numberInput, "ArrowUp");
            await Assertions.Expect(result).ToHaveTextAsync("43");
            await ComponentChecks.PressWhenEnabledAsync(numberInput, "ArrowDown");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("42");
            await Assertions.Expect(numberInput).ToHaveValueAsync("42");
            await Assertions.Expect(numberInput).ToHaveAttributeAsync("aria-valuenow", "42");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_step_from_the_number_typed_even_past_its_limit(string runtime)
        {
            // Arrange — a number above the limit typed and not yet committed
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "number-input");
            await using var _ = context;
            var numberInput = page.Locator("#check");
            await ComponentChecks.WaitForInputRouteAsync(page, "#check", "number-input.decrease");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");
            await numberInput.FillAsync("150");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(numberInput, "ArrowDown");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("100");
            await Assertions.Expect(numberInput).ToHaveValueAsync("100");
        }
    }

    public sealed class CurrencyInput(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_a_typed_amount_and_show_it_to_the_currency_s_minor_units(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "currency-input");
            await using var _ = context;
            var currencyInput = page.Locator("#check");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");

            // Act
            await currencyInput.FillAsync("12.5");
            await ComponentChecks.PressWhenEnabledAsync(currencyInput, "Tab");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("12.5");
            await Assertions.Expect(currencyInput).ToHaveValueAsync("12.50");
            await Assertions.Expect(currencyInput).ToHaveAttributeAsync("aria-valuenow", "12.5");
        }
    }

    public sealed class Slider(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_by_its_step_with_the_arrow_keys(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "slider");
            await using var _ = context;
            var slider = page.Locator("#check");
            var result = page.Locator("#result");

            // Act — each press answered before the next, so the last step's answer is the only way to the value expected
            await ComponentChecks.PressWhenEnabledAsync(slider, "ArrowRight");
            await Assertions.Expect(result).ToHaveTextAsync("60");
            await ComponentChecks.PressWhenEnabledAsync(slider, "ArrowRight");
            await Assertions.Expect(result).ToHaveTextAsync("70");
            await ComponentChecks.PressWhenEnabledAsync(slider, "ArrowLeft");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("60");
            await Assertions.Expect(slider).ToHaveValueAsync("60");
            await Assertions.Expect(slider).ToHaveAttributeAsync("aria-valuetext", "60%");
            await Assertions.Expect(page.Locator(".forma-slider-value")).ToHaveTextAsync("60%");
        }
    }

    public sealed class ColorPicker(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_a_color_typed_as_hex_and_one_chosen_through_its_swatch(string runtime)
        {
            // Arrange — a hex color typed and committed as focus leaves the field, which the swatch's color input takes in lowercase
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "color-picker");
            await using var _ = context;
            var result = page.Locator("#result");
            var hexInput = page.Locator("#check");
            var colorInput = page.Locator(".forma-color-picker-native");
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "edits");
            await hexInput.FillAsync("#FF8800");
            await ComponentChecks.PressWhenEnabledAsync(hexInput, "Tab");
            await Assertions.Expect(result).ToHaveTextAsync("#FF8800");
            await Assertions.Expect(colorInput).ToHaveValueAsync("#ff8800");

            // Act — the color the browser's picker reports once one is chosen
            await colorInput.FillAsync("#336699");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("#336699");
            await Assertions.Expect(hexInput).ToHaveValueAsync("#336699");
        }
    }

    // A headless browser fills no field, so the check starts the animations the stylesheet runs as one is filled and cleared.
    private static async Task ExpectAutofillAsync(IPage page, string selector)
    {
        Assert.SkipWhen(ScriptHold.IsInstalled(page), "A fill is stood in for by its animation's event, which only an observer listening hears; a fill the browser made earlier is read from the field's :autofill state.");
        var input = page.Locator(selector);

        // The stylesheet names its animations as the field's script reads them.
        await Assertions.Expect(input).ToHaveCSSAsync("animation-name", "forma-autofill-cancel");
        Assert.True(await page.EvaluateAsync<bool>("() => [...document.styleSheets].some(sheet => [...sheet.cssRules].some(rule => rule instanceof CSSKeyframesRule && rule.name === 'forma-autofill-start'))"));

        await ComponentChecks.WaitForObservationAsync(page, selector, "autofill");
        await input.EvaluateAsync("input => input.dispatchEvent(new AnimationEvent('animationstart', { animationName: 'forma-autofill-start' }))");
        await Assertions.Expect(input).ToHaveClassAsync(HasValuePattern());

        await input.EvaluateAsync("input => input.dispatchEvent(new AnimationEvent('animationstart', { animationName: 'forma-autofill-cancel' }))");
        await Assertions.Expect(input).Not.ToHaveClassAsync(HasValuePattern());
    }

    public sealed class InputFocus(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_focus_a_field_once_its_tab_is_shown_and_the_control_of_each_composite_input(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "input-focus");
            await using var _ = context;
            var asked = page.Locator("#asked");

            // Act — the summary, in a tab not shown
            await page.Locator("#focus-summary").ClickAsync();

            // Assert
            await Assertions.Expect(asked).ToHaveTextAsync("summary True");
            await Assertions.Expect(page.Locator("#tabs-tab-details")).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.Locator("#summary")).ToBeFocusedAsync();

            // Act — the date-time picker
            await page.Locator("#focus-publish").ClickAsync();

            // Assert
            await Assertions.Expect(asked).ToHaveTextAsync("publish True");
            await Assertions.Expect(page.Locator("#publish-date")).ToBeFocusedAsync();

            // Act — the composer
            await page.Locator("#focus-body").ClickAsync();

            // Assert
            await Assertions.Expect(asked).ToHaveTextAsync("body True");
            await Assertions.Expect(page.Locator("#body").GetByRole(AriaRole.Textbox)).ToBeFocusedAsync();
        }
    }

    public sealed class RadioGroup(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_each_option_a_touch_target_each_way_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "radio-group");
            await using var _ = context;

            // Act
            await TouchScreen.OpenAsync(page);
            var options = await page.Locator(".forma-radio-group-option").EvaluateAllAsync<double[]>(ComponentChecks.ReadSmallestTarget);

            // Assert — the three groups' nine options, those named by a single letter among them, a touch target's 44 pixels each way
            Assert.Equal(9, options[0]);
            Assert.True(options[1] >= 44 - 0.5, $"The narrowest option stands {options[1]}px wide.");
            Assert.True(options[2] >= 44 - 0.5, $"The shortest option stands {options[2]}px tall.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_choose_by_a_press_and_move_on_by_the_arrow_keys_past_an_option_it_refuses(string runtime)
        {
            // Arrange — Open chosen by a press on its name
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "radio-group");
            await using var _ = context;
            var result = page.Locator("#result");
            await page.GetByText("Open", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("1");

            // A press focuses no radio in WebKit, as in Safari, so the keys start from the option chosen, as a tab into the group does.
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#check-option-0"));

            // Act — on to Closed, then onto Archived, which refuses the key that would choose it, then on to Deleted
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(result).ToHaveTextAsync("2");
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(page.Locator("#check-option-2")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#check-option-2")).Not.ToBeCheckedAsync();
            await Assertions.Expect(result).ToHaveTextAsync("2");
            await page.Keyboard.PressAsync("ArrowRight");

            // Assert
            await Assertions.Expect(result).ToHaveTextAsync("4");
            await Assertions.Expect(page.Locator("#check-option-3")).ToBeCheckedAsync();
            await Assertions.Expect(page.Locator("#check-option-1")).Not.ToBeCheckedAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_leave_the_option_chosen_where_a_press_falls_on_an_option_it_refuses(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "radio-group");
            await using var _ = context;

            // Act — forced, since Playwright presses nothing it reads as disabled, as an option refused with aria-disabled is
            await page.GetByText("Archived", new() { Exact = true }).ClickAsync(new() { Force = true });

            // Assert — Closed still chosen, and the reason Archived is refused named by its radio
            await Assertions.Expect(page.Locator("#check-option-1")).ToBeCheckedAsync();
            await Assertions.Expect(page.Locator("#check-option-2")).Not.ToBeCheckedAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("2");
            await Assertions.Expect(page.Locator("#check-option-2")).ToHaveAccessibleDescriptionAsync("Only an owner archives a request.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_its_form_s_message_where_it_is_submitted_required_and_unchosen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "radio-group");
            await using var _ = context;
            var priority = page.Locator("#priority");

            // Act
            await page.Locator("#submit").ClickAsync();

            // Assert — the form's own message, which the browser's check of a required radio would have stopped the form before
            await Assertions.Expect(priority.Locator(".forma-field-messages")).ToHaveTextAsync("Choose a priority.");
            await Assertions.Expect(priority).ToHaveAttributeAsync("aria-required", "true");
            await Assertions.Expect(priority).ToHaveAttributeAsync("aria-invalid", "true");
            await Assertions.Expect(page.Locator("#priority-option-0")).ToHaveAccessibleDescriptionAsync("Choose a priority.");
        }
    }

    public sealed class FieldDescription(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_describe_each_input_by_the_instructions_beneath_it(string runtime)
        {
            // Act
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "field-description");
            await using var _ = context;

            // Assert
            await Assertions.Expect(page.Locator("#slug")).ToHaveAccessibleDescriptionAsync("Lowercase letters, digits and dashes.");
            await Assertions.Expect(page.Locator("#code")).ToHaveAccessibleDescriptionAsync("Six characters from the invitation.");
            await Assertions.Expect(page.Locator("#subscribe")).ToHaveAccessibleDescriptionAsync("One email a week, never more.");
            await Assertions.Expect(page.Locator("#status")).ToHaveAccessibleDescriptionAsync("Published articles appear at once.");
            await Assertions.Expect(page.Locator("#publish-date")).ToHaveAccessibleDescriptionAsync("In the newsroom's time zone.");
            await Assertions.Expect(page.Locator("#publish-time")).ToHaveAccessibleDescriptionAsync("In the newsroom's time zone.");
            await Assertions.Expect(page.Locator("#body").GetByRole(AriaRole.Textbox)).ToHaveAccessibleDescriptionAsync("Plain words only.");
            await Assertions.Expect(page.GetByText("Plain words only.")).ToBeVisibleAsync();
        }
    }

    [GeneratedRegex(@"\bhas-value\b")]
    private static partial Regex HasValuePattern();
}
