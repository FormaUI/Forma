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
        // A subject longer than any box's line on the page.
        private const string LongSubject = "Quarterly figures for every region and product line, tagged for review by the finance team before the board meets";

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

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_the_content_at_its_line_s_end_clear_of_its_text_and_label_in_either_direction(string runtime)
        {
            // Arrange — a labeled box and a bare one in each direction, a button at each one's end, and content wider than a button,
            // beside a password box and a search box
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;

            // Act
            var problems = await ReadEndContentProblemsAsync(page, LongSubject, "ended-ltr", "wide-ltr", "bare-ltr", "ended-rtl", "wide-rtl", "bare-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_the_content_a_finger_s_target_at_its_line_s_end_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;
            await TouchScreen.OpenAsync(page);

            // Act
            var problems = await ReadEndContentProblemsAsync(page, LongSubject, "ended-ltr", "wide-ltr", "bare-ltr", "ended-rtl", "wide-rtl", "bare-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_the_focus_from_the_box_to_the_content_at_its_end_in_either_direction(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;

            // Act and assert
            await ExpectTabToEndContentAsync(page, "ended-ltr", "wide-ltr", "bare-ltr", "ended-rtl", "bare-rtl");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_focus_the_box_from_a_press_on_its_label_or_beside_the_content_at_its_end_in_either_direction(string runtime)
        {
            // Arrange — a labeled box in each direction with a button at its end, and one with content wider than a button
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;

            // Act
            var problems = await ReadLabelPressProblemsAsync(page, LongSubject, "ended-ltr", "wide-ltr", "ended-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_focus_the_box_from_a_press_on_its_label_or_beside_the_content_at_its_end_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;
            await TouchScreen.OpenAsync(page);

            // Act
            var problems = await ReadLabelPressProblemsAsync(page, LongSubject, "ended-ltr", "wide-ltr", "ended-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_fill_its_row_as_a_bare_box_does_with_content_at_its_end_and_keep_the_width_it_is_given(string runtime)
        {
            // Arrange — rows each holding a box and a button: a bare box with a button at its end, a bare box holding none, and a
            // bare box given a width, with a button at its end
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;

            // Act — the width of each box's frame: the wrapper drawing one with content, the box itself drawing one without
            var widths = await page.EvaluateAsync<double[]>("""
                () => ['row-ended', 'row-plain', 'row-sized'].map(id => {
                    const box = document.getElementById(id);
                    return (box.closest('.forma-text-box-wrapper') ?? box).getBoundingClientRect().width;
                })
                """);
            var givenWidth = await page.EvaluateAsync<double>("() => 12 * parseFloat(getComputedStyle(document.documentElement).fontSize)");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(widths[1], widths[0], 0.5),
                () => Assert.Equal(givenWidth, widths[2], 0.5));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_one_focus_ring_around_a_bare_box_and_the_content_at_its_end_in_forced_colors(string runtime)
        {
            // Arrange — forced colors draw focus as an outline, which the box and its wrapper could each draw
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-box");
            await using var _ = context;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            var box = page.Locator("#bare-ltr");

            // Act
            await box.ClickAsync();
            await ComponentChecks.ExpectFocusedAsync(page, box);
            var outlines = await box.EvaluateAsync<string[]>("box => [getComputedStyle(box.parentElement).outlineStyle, getComputedStyle(box).outlineStyle]");

            // Assert — the wrapper draws the ring around the box and its content, and the box draws none inside it
            Assert.Multiple(
                () => Assert.Equal("solid", outlines[0]),
                () => Assert.Equal("none", outlines[1]));
        }
    }

    public sealed class TextArea(BrowserHost host)
    {
        // A message wrapping onto several of an area's lines on the page.
        private const string LongMessage = "The figures for every region and product line are in, tagged for review by the finance team. The board meets on Thursday, so send any change before then.";

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_the_content_after_its_count_at_the_end_of_the_strip_along_its_bottom_clear_of_its_lines_in_either_direction(string runtime)
        {
            // Arrange — an area in each direction with a button in its strip, and content wider than a button, with a count and without
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;

            // Act
            var problems = await ReadStripProblemsAsync(page, LongMessage, "wide-ltr", "ended-ltr", "wide-rtl", "ended-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_the_content_a_finger_s_target_in_the_strip_along_its_bottom_clear_of_its_lines_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            await TouchScreen.OpenAsync(page);

            // Act
            var problems = await ReadStripProblemsAsync(page, LongMessage, "wide-ltr", "ended-ltr", "wide-rtl", "ended-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_resize_grip_and_scroll_bar_inside_its_box_with_a_strip_or_without_in_either_direction(string runtime)
        {
            // Arrange — areas with a count alone, with neither, and with content in their strip, a count among them, in each direction
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;

            // Act
            var problems = await ReadCornerProblemsAsync(page, "check", "committed", "wide-ltr", "ended-ltr", "wide-rtl", "ended-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_scroll_bar_inside_its_box_with_a_strip_or_without_under_a_touch_screen(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;
            await TouchScreen.OpenAsync(page);

            // Act
            var problems = await ReadCornerProblemsAsync(page, "check", "committed", "wide-ltr", "ended-ltr", "wide-rtl", "ended-rtl");

            // Assert
            Assert.Empty(problems);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_label_s_full_width_whatever_its_strip_holds_in_either_direction(string runtime)
        {
            // Arrange — an area with a count alone, and areas with a button in their strip and with content wider than a button
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;

            // Act — the room each area's label, resting and floated, keeps clear at its end
            var rooms = await page.EvaluateAsync<string[]>("""
                () => ['check', 'wide-ltr', 'ended-ltr', 'wide-rtl', 'ended-rtl'].map(id => {
                    const box = document.getElementById(id).closest('.forma-field-box');
                    const room = part => getComputedStyle(box.querySelector(`:scope > ${part}`)).paddingInlineEnd;
                    return `${room('.forma-field-label')} ${room('.forma-field-label-room')}`;
                })
                """);

            // Assert — each keeps the room an area with no strip keeps
            Assert.All(rooms[1..], room => Assert.Equal(rooms[0], room));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_the_focus_from_the_area_to_the_content_in_its_strip_in_either_direction(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "text-area");
            await using var _ = context;

            // Act and assert
            await ExpectTabToEndContentAsync(page, "ended-ltr", "wide-rtl", "ended-rtl");
        }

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

    // What keeps the content at the end of the text box id names from standing where it should, read once its label has settled:
    // the content lying over the box, whose border box holds its text and its placeholder, or beneath a line of its label;
    // reaching past the frame drawing the box's look across it, or under a fine pointer up or down past it; standing more than a
    // step clear of the box or off the middle of the frame; a button `${id}-tag` among it smaller than the page's pointer takes,
    // a finger's where it's coarse, or standing in from the frame's end other than the reveal of the password box in the same
    // direction stands in its field, `password-${direction}`, or a bare box's other than the clear of the search box
    // `search-${direction}`; and its line taller or shorter than that field's, or than the bare box `plain-${direction}` holding
    // no content.
    private const string ReadEndContentProblems = """
        async id => {
            const box = document.getElementById(id);
            const label = document.querySelector(`label[for="${id}"]`);
            await Promise.all((label?.getAnimations({ subtree: true }) ?? []).map(transition => transition.finished));
            const inner = element => {
                const bounds = element.getBoundingClientRect();
                return {
                    left: bounds.left + element.clientLeft,
                    right: bounds.left + element.clientLeft + element.clientWidth,
                    top: bounds.top + element.clientTop,
                    bottom: bounds.top + element.clientTop + element.clientHeight,
                };
            };
            const isLabeled = box.closest('.forma-field-box-floating-label') !== null;
            const frameElement = box.closest('.forma-field-box-floating-label') ?? box.closest('.forma-text-box-wrapper');
            const frame = frameElement.getBoundingClientRect();
            const range = document.createRange();
            range.selectNodeContents(box.nextElementSibling);
            const content = range.getBoundingClientRect();
            const bounds = box.getBoundingClientRect();
            const isRightToLeft = getComputedStyle(box).direction === 'rtl';
            const isCoarse = matchMedia('(pointer: coarse)').matches;
            const isOverContent = rect => rect.right - rect.left > 0 && rect.bottom - rect.top > 0
                && rect.left < content.right - 0.5 && content.left < rect.right - 0.5 && rect.top < content.bottom - 0.5 && content.top < rect.bottom - 0.5;
            const labelRange = document.createRange();
            if (label) {
                labelRange.selectNodeContents(label.querySelector('.forma-field-label-text'));
            }
            const labelLines = label ? [...labelRange.getClientRects()] : [];
            const gap = isRightToLeft ? bounds.left - content.right : content.left - bounds.right;
            const offMiddle = (content.top + content.bottom) / 2 - (frame.top + frame.bottom) / 2;
            const target = document.getElementById(`${id}-tag`)?.getBoundingClientRect();
            const least = isCoarse ? 44 : 24;
            const direction = isRightToLeft ? 'rtl' : 'ltr';
            const reference = document.getElementById(`${isLabeled ? 'password' : 'search'}-${direction}`);
            const referenceFrame = (isLabeled ? reference.closest('.forma-field-box-floating-label') : reference).getBoundingClientRect();
            const referenceButton = reference.closest(isLabeled ? '.forma-field-box' : '.forma-search-box-wrapper').querySelector('button').getBoundingClientRect();
            const insetOf = (button, of) => isRightToLeft ? button.left - of.left : of.right - button.right;
            const insetEnd = target ? insetOf(target, frame) : 0;
            const referenceInsetEnd = insetOf(referenceButton, referenceFrame);
            const frameInner = inner(frameElement);
            const rowHeight = isLabeled ? frame.bottom - bounds.top : frame.height;
            const unendedRowHeight = isLabeled
                ? referenceFrame.bottom - reference.getBoundingClientRect().top
                : document.getElementById(`plain-${direction}`).getBoundingClientRect().height;
            return [
                ...(isOverContent(bounds) ? [`the content lies ${-gap}px over the box, holding its text and its placeholder`] : []),
                ...labelLines.filter(isOverContent).map(rect => `a line of its label, ${rect.left} to ${rect.right}, lies beneath the content, ${content.left} to ${content.right}`),
                ...(content.left < frameInner.left - 0.5 || content.right > frameInner.right + 0.5 ? ["the content reaches past the frame drawing the box's look across it"] : []),
                ...(!isCoarse && (content.top < frameInner.top - 0.5 || content.bottom > frameInner.bottom + 0.5) ? ["the content reaches up or down past the frame drawing the box's look"] : []),
                ...(gap > 8.5 ? [`the content stands ${gap}px clear of the box, more than the step between them`] : []),
                ...(Math.abs(offMiddle) > 1 ? [`the content stands ${offMiddle}px off the middle of the frame drawing the box's look`] : []),
                ...(target && (target.width < least - 0.5 || target.height < least - 0.5) ? [`its button's target is ${target.width} by ${target.height}, less than ${least}`] : []),
                ...(Math.abs(rowHeight - unendedRowHeight) > 0.5 ? [`its line is ${rowHeight}px tall, where ${isLabeled ? reference.id : `plain-${direction}`}'s is ${unendedRowHeight}px`] : []),
                ...(target && Math.abs(insetEnd - referenceInsetEnd) > 0.5
                    ? [`its button stands ${insetEnd}px in from the frame's end, where ${reference.id}'s stands ${referenceInsetEnd}px in`] : []),
            ];
        }
        """;

    // What keeps the content of the text area id names from standing in the strip along its bottom, read once its label has
    // settled: the area narrower than the box holding it; a line of its text, or a scrolled area's last line, reaching into the
    // strip, or the content letting a line scrolled past show through it; the content lying beneath a line of its label, over the
    // area's scroll bar or its count, reaching past the box, standing anywhere but at the strip's end, before its count or less
    // than a step after it, or off the count's middle; a button `${id}-tag` among it smaller than the page's pointer takes, a
    // finger's where it's coarse; and the area's lines cut off less than a step beneath its label's room.
    private const string ReadStripProblems = """
        async id => {
            const area = document.getElementById(id);
            const label = document.querySelector(`label[for="${id}"]`);
            await Promise.all((label?.getAnimations({ subtree: true }) ?? []).map(transition => transition.finished));
            const frameElement = area.closest('.forma-field-box');
            const frame = {
                left: frameElement.getBoundingClientRect().left + frameElement.clientLeft,
                top: frameElement.getBoundingClientRect().top + frameElement.clientTop,
            };
            frame.right = frame.left + frameElement.clientWidth;
            frame.bottom = frame.top + frameElement.clientHeight;
            const strip = frameElement.querySelector(':scope > .forma-textarea-strip');
            const range = document.createRange();
            range.selectNodeContents(strip.querySelector('.forma-textarea-end'));
            const content = range.getBoundingClientRect();
            const bounds = area.getBoundingClientRect();
            const style = getComputedStyle(area);
            const isRightToLeft = style.direction === 'rtl';
            const isOverContent = rect => rect.right - rect.left > 0 && rect.bottom - rect.top > 0
                && rect.left < content.right - 0.5 && content.left < rect.right - 0.5 && rect.top < content.bottom - 0.5 && content.top < rect.bottom - 0.5;
            const textRects = element => {
                if (!element) {
                    return [];
                }
                const textRange = document.createRange();
                textRange.selectNodeContents(element);
                return [...textRange.getClientRects()];
            };
            const labelLines = textRects(label?.querySelector('.forma-field-label-text'));
            const count = strip.querySelector('.forma-textarea-count bdi')?.getBoundingClientRect();
            const borderStart = parseFloat(isRightToLeft ? style.borderRightWidth : style.borderLeftWidth);
            const scrollBarSize = area.offsetWidth - area.clientWidth - parseFloat(style.borderLeftWidth) - parseFloat(style.borderRightWidth);
            const scrollBar = {
                left: isRightToLeft ? bounds.left + borderStart : bounds.right - borderStart - scrollBarSize,
                right: isRightToLeft ? bounds.left + borderStart + scrollBarSize : bounds.right - borderStart,
                top: bounds.top + area.clientTop,
                bottom: bounds.top + area.clientTop + area.clientHeight,
            };
            const stripTop = strip.getBoundingClientRect().top;
            const textBottom = bounds.top + area.clientTop + area.clientHeight - parseFloat(style.paddingBottom);
            const isScrolledToEnd = area.scrollHeight > area.clientHeight && area.scrollTop + area.clientHeight >= area.scrollHeight - 1;
            const lines = area.value.split(String.fromCharCode(10)).length;
            const lastLineBottom = bounds.top + area.clientTop + parseFloat(style.paddingTop) + lines * parseFloat(style.lineHeight) - area.scrollTop;
            const fromEnd = isRightToLeft ? content.left - frame.left : frame.right - content.right;
            const afterCount = count ? (isRightToLeft ? count.left - content.right : content.left - count.right) : Infinity;
            const target = document.getElementById(`${id}-tag`)?.getBoundingClientRect();
            const least = matchMedia('(pointer: coarse)').matches ? 44 : 24;
            const labelRoom = frameElement.querySelector(':scope > .forma-field-label-room')?.getBoundingClientRect();
            const belowLabelRoom = labelRoom ? bounds.top + area.clientTop - labelRoom.bottom : Infinity;
            const contentBackground = getComputedStyle(strip.querySelector('.forma-textarea-end')).backgroundColor;
            return [
                ...(Math.abs(bounds.width - (frame.right - frame.left)) > 0.5 ? [`its lines are ${bounds.width}px wide, narrower than the box's ${frame.right - frame.left}px`] : []),
                ...(textBottom > stripTop + 0.5 ? [`its text runs ${textBottom - stripTop}px into the strip`] : []),
                ...(isScrolledToEnd && lastLineBottom > stripTop + 0.5 ? [`its last line, scrolled to, runs ${lastLineBottom - stripTop}px into the strip`] : []),
                ...(contentBackground === 'transparent' || contentBackground === 'rgba(0, 0, 0, 0)' ? ["the content lets a line scrolled past show through it"] : []),
                ...labelLines.filter(isOverContent).map(() => "a line of its label lies beneath the content"),
                ...(scrollBarSize > 0 && isOverContent(scrollBar) ? ["the content lies over the area's scroll bar"] : []),
                ...(count && isOverContent(count) ? ["the content lies over its count"] : []),
                ...(content.left < frame.left - 0.5 || content.right > frame.right + 0.5 || content.top < frame.top - 0.5 || content.bottom > frame.bottom + 0.5
                    ? ["the content reaches past the box drawing the area's look"] : []),
                ...(fromEnd < -0.5 || fromEnd > 20.5 ? [`the content stands ${fromEnd}px in from the strip's end`] : []),
                ...(afterCount < 3.5 ? [`the content stands ${afterCount}px after its count`] : []),
                ...(count && Math.abs((content.top + content.bottom) / 2 - (count.top + count.bottom) / 2) > 1 ? ["the content stands off the middle of the count's line"] : []),
                ...(target && (target.width < least - 0.5 || target.height < least - 0.5) ? [`its button's target is ${target.width} by ${target.height}, less than ${least}`] : []),
                ...(belowLabelRoom < 3.5 ? [`its lines are cut off ${belowLabelRoom}px beneath its label's room`] : []),
            ];
        }
        """;

    // The problems each box ids names shows with its content at its end, resting empty and then holding a text longer than its line,
    // the search boxes it's compared with holding a text, once they show their clear.
    private static async Task<List<string>> ReadEndContentProblemsAsync(IPage page, string text, params string[] ids)
    {
        await page.Locator("#search-ltr").FillAsync("figures");
        await page.Locator("#search-rtl").FillAsync("נתונים");
        await Assertions.Expect(page.Locator(".forma-search-box-clear button")).ToHaveCountAsync(2);
        var problems = new List<string>();

        foreach (var id in ids)
        {
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadEndContentProblems, id, "empty"));
            await page.Locator($"#{id}").FillAsync(text);
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadEndContentProblems, id, "holding text"));
        }

        return problems;
    }

    // The problems each area ids names shows with content in its strip, resting empty, holding a text of several lines, holding more
    // lines than it shows, scrolled to its end and then to its start, taller than its lines, and shorter than it rests, scrolled
    // to its end again.
    private static async Task<List<string>> ReadStripProblemsAsync(IPage page, string text, params string[] ids)
    {
        var problems = new List<string>();
        var lines = string.Join('\n', Enumerable.Range(1, 24).Select(line => $"Line {line}"));

        foreach (var id in ids)
        {
            var area = page.Locator($"#{id}");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadStripProblems, id, "empty"));
            await area.FillAsync(text);
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadStripProblems, id, "holding text"));
            await area.FillAsync(lines);
            await area.EvaluateAsync("area => area.scrollTop = area.scrollHeight");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadStripProblems, id, "scrolled to its end"));
            await area.EvaluateAsync("area => area.scrollTop = 0");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadStripProblems, id, "scrolled to its start"));
            await area.EvaluateAsync("area => area.style.blockSize = '40rem'");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadStripProblems, id, "resized taller"));
            await area.EvaluateAsync("area => { area.style.blockSize = '5rem'; area.scrollTop = area.scrollHeight; }");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadStripProblems, id, "resized shorter and scrolled"));
        }

        return problems;
    }

    // How far each edge of the text area id names, its border box holding the resize grip in its end corner and the scroll bar
    // along its end, stands past the inside of its field's box, whose border and rounded corners it must stay within.
    private const string ReadCornerProblems = """
        id => {
            const area = document.getElementById(id);
            const box = area.closest('.forma-field-box');
            const outer = box.getBoundingClientRect();
            const inside = {
                left: outer.left + box.clientLeft,
                right: outer.left + box.clientLeft + box.clientWidth,
                top: outer.top + box.clientTop,
                bottom: outer.top + box.clientTop + box.clientHeight,
            };
            const bounds = area.getBoundingClientRect();
            const past = {
                start: getComputedStyle(area).direction === 'rtl' ? bounds.right - inside.right : inside.left - bounds.left,
                end: getComputedStyle(area).direction === 'rtl' ? inside.left - bounds.left : bounds.right - inside.right,
                top: inside.top - bounds.top,
                bottom: bounds.bottom - inside.bottom,
            };
            return Object.entries(past).filter(([, distance]) => distance > 0.5).map(([edge, distance]) => `its ${edge} edge stands ${distance}px past the inside of its box`);
        }
        """;

    // The problems each area ids names shows with its corners, resting empty and then holding more lines than it shows, scrolled to
    // its end.
    private static async Task<List<string>> ReadCornerProblemsAsync(IPage page, params string[] ids)
    {
        var problems = new List<string>();
        var lines = string.Join('\n', Enumerable.Range(1, 24).Select(line => $"Line {line}"));

        foreach (var id in ids)
        {
            var area = page.Locator($"#{id}");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadCornerProblems, id, "empty"));
            await area.FillAsync(lines);
            await area.EvaluateAsync("area => area.scrollTop = area.scrollHeight");
            problems.AddRange(await ReadProblemsInStateAsync(page, ReadCornerProblems, id, "scrolled"));
        }

        return problems;
    }

    private static async Task<IEnumerable<string>> ReadProblemsInStateAsync(IPage page, string script, string id, string state)
        => (await page.EvaluateAsync<string[]>(script, id)).Select(problem => $"{id} {state}: {problem}");

    // The point a press lands on in the labeled box id names: the top of its label's text, where it rests above the value, or the
    // middle of that text, where it floats, or the middle of the room between the box's top and the button `${id}-tag` at its end,
    // none where the button's target reaches the box's top, as a finger's can.
    private const string ReadPressPoint = """
        ([id, part]) => {
            const box = document.getElementById(id).closest('.forma-field-box');
            const top = box.getBoundingClientRect().top + box.clientTop;
            const text = box.querySelector(':scope > .forma-field-label > .forma-field-label-text').getBoundingClientRect();
            const button = document.getElementById(`${id}-tag`).getBoundingClientRect();
            if (part === 'beside the content') {
                return button.top - top >= 2 ? [(button.left + button.right) / 2, (top + button.top) / 2] : null;
            }
            return [(text.left + text.right) / 2, part === 'on its resting label' ? text.top + 2 : (text.top + text.bottom) / 2];
        }
        """;

    // The presses on each labeled box ids names that leave the focus anywhere but on the box: one on its resting label and one
    // beside the content at its end, each with the box empty, and one on its floated label, the box holding text.
    private static async Task<List<string>> ReadLabelPressProblemsAsync(IPage page, string text, params string[] ids)
    {
        var problems = new List<string>();

        foreach (var id in ids)
        {
            foreach (var part in new[] { "on its resting label", "beside the content", "on its floated label" })
            {
                if (part == "on its floated label")
                {
                    await page.Locator($"#{id}").FillAsync(text);
                }

                await page.EvaluateAsync("() => document.activeElement?.blur()");
                await page.Locator($"#{id}").ScrollIntoViewIfNeededAsync();
                var point = await page.EvaluateAsync<double[]?>(ReadPressPoint, new[] { id, part });

                if (point is null)
                {
                    continue;
                }

                await page.Mouse.ClickAsync((float)point[0], (float)point[1]);
                var focused = await page.EvaluateAsync<string>("() => document.activeElement?.id || document.activeElement?.tagName");

                if (focused != id)
                {
                    problems.Add($"{id}: a press {part} leaves the focus on {focused}");
                }
            }
        }

        return problems;
    }

    // Tab from each box ids names reaches the button `${id}-tag` at its end.
    private static async Task ExpectTabToEndContentAsync(IPage page, params string[] ids)
    {
        foreach (var id in ids)
        {
            await ComponentChecks.PressWhenEnabledAsync(page.Locator($"#{id}"), "Tab");
            await ComponentChecks.ExpectFocusedAsync(page, page.Locator($"#{id}-tag"));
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

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_answer_a_focus_a_dropped_connection_cut_short_once_it_comes_back_and_focus_again_after(string runtime)
        {
            // Arrange — the circuit's connection carried through a route the check drops, and the browser's focus of an element held, as
            // a busy page answers it late
            var server = new DroppableServer();
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "input-focus", async page =>
            {
                await InteropHold.InstallAsync(page, InteropHold.ElementFocus);
                await server.CarryAsync(page);
            });
            await using var _ = context;
            var asked = page.Locator("#asked");
            var reconnection = page.Locator("#components-reconnect-modal");
            await page.Locator("#focus-publish").ClickAsync();
            await ComponentChecks.WaitForPageStateAsync(
                page,
                "() => ({ isReached: globalThis.formaCountHeldScriptCalls() === 1, description: `${globalThis.formaCountHeldScriptCalls()} focus calls were held` })",
                null,
                "The page held no focus call");

            // Act — the connection dropped while the focus is on its way, and back
            await server.DropAsync();
            await Assertions.Expect(reconnection).ToHaveClassAsync(new Regex("components-reconnect-(show|retrying|failed)"));
            server.Restore();
            await Assertions.Expect(reconnection).ToHaveClassAsync(new Regex("components-reconnect-hide"));

            // Assert — the picker answers that the focus wasn't confirmed, and asks it no second time
            await Assertions.Expect(asked).ToHaveTextAsync("publish False");
            Assert.Equal(1, await InteropHold.CountHeldScriptCallsAsync(page));

            // Act — the page answering again, the picker asked for the focus once more
            await InteropHold.ReleaseAsync(page);
            await page.Locator("#focus-publish").ClickAsync();

            // Assert
            await Assertions.Expect(asked).ToHaveTextAsync("publish True");
            await Assertions.Expect(page.Locator("#publish-date")).ToBeFocusedAsync();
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
