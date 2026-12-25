namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

public sealed partial class InputsTests
{
    public sealed class Suggestions(BrowserHost host)
    {
        // How far the list's start edge stands from the start edge of the trigger the text before it puts in the field: from its left
        // edge in left-to-right text, from its right edge in right-to-left text, measured in the field's type set out from its longhands,
        // as the field's mirror takes it.
        private const string ReadStartOffset = """
            ([id, before]) => {
                const field = document.getElementById(id);
                const style = getComputedStyle(field);
                const measure = document.createElement('canvas').getContext('2d');
                measure.font = `${style.fontStyle} ${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
                const width = measure.measureText(before).width;
                const box = field.getBoundingClientRect();
                const list = document.getElementById(`${id}-suggestions`).getBoundingClientRect();

                return style.direction === 'rtl'
                    ? list.right - (box.right - parseFloat(style.borderRightWidth) - parseFloat(style.paddingRight) - width)
                    : list.left - (box.left + parseFloat(style.borderLeftWidth) + parseFloat(style.paddingLeft) + width - field.scrollLeft);
            }
            """;

        // The lines of the area the text up to its trigger takes, read from a hidden copy as wide as the area, and how far the list's top
        // stands from the bottom of the last of them, with the area's line height.
        private const string ReadLinePlacement = """
            area => {
                const style = getComputedStyle(area);
                const copy = area.cloneNode();
                copy.removeAttribute('id');
                Object.assign(copy.style, { position: 'absolute', visibility: 'hidden', blockSize: '0', minBlockSize: '0' });
                copy.value = area.value;
                area.after(copy);
                const lineHeight = parseFloat(style.lineHeight);
                const lines = Math.round((copy.scrollHeight - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom)) / lineHeight);
                copy.remove();
                const box = area.getBoundingClientRect();
                const lineBottom = box.top + area.clientTop + parseFloat(style.paddingTop) + lines * lineHeight - area.scrollTop;

                return [lines, document.getElementById(`${area.id}-suggestions`).getBoundingClientRect().top - lineBottom, lineHeight];
            }
            """;

        // How far apart the options' labels start, how far apart their descriptions start, how far the widest label reaches past the
        // descriptions' start, and how much of the list the widest label takes.
        private const string ReadColumns = """
            listbox => {
                const options = [...listbox.querySelectorAll('[role="option"]')];
                const labels = options.map(option => option.querySelector('.forma-suggestion-label').getBoundingClientRect());
                const descriptions = options.map(option => option.querySelector('.forma-suggestion-description').getBoundingClientRect());
                const spread = values => Math.max(...values) - Math.min(...values);

                return [
                    spread(labels.map(label => label.left)),
                    spread(descriptions.map(description => description.left)),
                    Math.max(...labels.map(label => label.right)) - Math.min(...descriptions.map(description => description.left)),
                    Math.max(...labels.map(label => label.width)) / listbox.clientWidth,
                ];
            }
            """;

        // How far the highest description reaches up past the bottom of its label, and how far apart labels and descriptions start.
        private const string ReadStacking = """
            listbox => {
                const options = [...listbox.querySelectorAll('[role="option"]')];
                const rows = options.map(option => [option.querySelector('.forma-suggestion-label').getBoundingClientRect(), option.querySelector('.forma-suggestion-description').getBoundingClientRect()]);

                return [
                    Math.max(...rows.map(([label, description]) => label.bottom - description.top)),
                    Math.max(...rows.map(([label, description]) => Math.abs(label.left - description.left))),
                ];
            }
            """;

        // The input types whose inputs take setRangeText over their text.
        private const string ReadSelectionTypes = """
            types => types.filter(type => {
                const input = document.createElement('input');
                input.type = type;
                input.value = 'ab';

                try {
                    input.setRangeText('c', 0, 1);
                    return input.value === 'cb';
                } catch {
                    return false;
                }
            })
            """;

        // Whether the list of the field the argument names stands placed, and whole inside the part of the page the reader sees, which the
        // visual viewport sets.
        private const string IsListInView = """
            id => {
                const list = document.getElementById(`${id}-suggestions`);

                if (!list?.hasAttribute('data-forma-placed')) {
                    return false;
                }

                const box = list.getBoundingClientRect();
                const top = visualViewport.offsetTop;

                return box.height > 0 && box.top >= top - 1 && box.bottom <= top + visualViewport.height + 1;
            }
            """;

        private const string DescribeListInView = """
            id => {
                const box = document.getElementById(`${id}-suggestions`).getBoundingClientRect();

                return `the list stood from ${box.top} to ${box.bottom}, the reader seeing from ${visualViewport.offsetTop} to ${visualViewport.offsetTop + visualViewport.height}`;
            }
            """;

        // Each option's outline, its style and whether its color is the system's highlight, read against an element that forced colors
        // leave to draw the highlight as given.
        private const string ReadOutlines = """
            options => {
                const probe = document.createElement('span');
                probe.style.forcedColorAdjust = 'none';
                probe.style.color = 'Highlight';
                document.body.append(probe);
                const highlight = getComputedStyle(probe).color;
                probe.remove();

                return options.map(option => {
                    const style = getComputedStyle(option);

                    return style.outlineStyle === 'none' ? 'none' : `${style.outlineStyle} ${style.outlineColor === highlight ? 'Highlight' : style.outlineColor}`;
                });
            }
            """;

        // The field and the text before its trigger, in left-to-right and in right-to-left text.
        private static readonly string[] LeftToRightTrigger = ["check", "Hi "];
        private static readonly string[] RightToLeftTrigger = ["rtl", "שלום "];

        // The text box's input types, text, tel, url and email, and the search, password and number inputs beside them.
        private static readonly string[] InputTypes = ["text", "search", "tel", "url", "password", "email", "number"];

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_its_list_as_a_trigger_is_typed_and_narrow_it_as_the_search_text_grows(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");

            // Act
            await SearchAsync(page, "#check", "@a");

            // Assert — the members whose name or handle starts with the text, and the suggestion of no group after them, the field
            // controlling the list and naming it while no option is active
            await Assertions.Expect(Labels(page, "#check")).ToHaveTextAsync(["Ana Levi", "Ana Cohen", "Adam Berg", "Everyone"]);
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-controls", "check-suggestions-listbox");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-activedescendant", "check-suggestions-listbox");

            // Act
            await field.PressSequentiallyAsync("n");
            await RunSearchAsync(page, "#check");

            // Assert — the narrower answer, the field still marked open with no option active
            await Assertions.Expect(Labels(page, "#check")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-activedescendant", "check-suggestions-listbox");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_the_active_option_on_enter_with_the_caret_after_it_its_value_and_form_hearing_it_once(string runtime)
        {
            // Arrange — the second option active, and what the value and the form had heard
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "Hi @an");
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-activedescendant", "check-suggestions-option-1");
            await ComponentChecks.SettleAsync(page);
            var changes = await ReadCountAsync(page, "#changes");
            var fieldChanges = await ReadCountAsync(page, "#field-changes");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(field, "Enter");

            // Assert — the stretch replaced, the caret after the text written, the list closed, and one change heard of each
            await Assertions.Expect(field).ToHaveValueAsync("Hi @ana.cohen");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Hi @ana.cohen");
            await Assertions.Expect(page.Locator("#check-suggestions")).ToBeHiddenAsync();
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(field).Not.ToHaveAttributeAsync("aria-activedescendant", new Regex(".*"));
            var selection = await field.EvaluateAsync<int[]>("field => [field.selectionStart, field.selectionEnd]");
            Assert.Equal([13, 13], selection);
            await ComponentChecks.SettleAsync(page);
            Assert.Equal(changes + 1, await ReadCountAsync(page, "#changes"));
            Assert.Equal(fieldChanges + 1, await ReadCountAsync(page, "#field-changes"));
            await Assertions.Expect(page.Locator("#submitted")).ToHaveTextAsync(string.Empty);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_an_option_clicked_and_keep_the_focus_in_its_field(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "@an");

            // Act
            await Options(page, "#check").Nth(1).ClickAsync();

            // Assert
            await Assertions.Expect(field).ToHaveValueAsync("@ana.cohen");
            await Assertions.Expect(page.Locator("#check-suggestions")).ToBeHiddenAsync();
            await ComponentChecks.ExpectFocusedAsync(page, field);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("@ana.cohen");
            var selection = await field.EvaluateAsync<int[]>("field => [field.selectionStart, field.selectionEnd]");
            Assert.Equal([10, 10], selection);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_submit_its_form_on_the_enter_after_the_one_that_wrote_a_suggestion(string runtime)
        {
            // Arrange — a suggestion written by an Enter
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "@an");
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await ComponentChecks.PressWhenEnabledAsync(field, "Enter");
            await Assertions.Expect(field).ToHaveValueAsync("@ana.levi");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(field, "Enter");

            // Assert
            await Assertions.Expect(page.Locator("#submitted")).ToHaveTextAsync("@ana.levi");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_its_list_on_escape_and_open_none_as_typing_goes_on_in_the_stretch_until_another_starts(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "@an");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(field, "Escape");
            await field.PressSequentiallyAsync("a");

            // Assert — the list closed, saying nothing more of what it held, and the stretch typed on in searches nothing
            await Assertions.Expect(page.Locator("#check-suggestions")).ToBeHiddenAsync();
            await Assertions.Expect(Status(page, "#check")).ToHaveTextAsync(string.Empty);
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "false");
            Assert.Equal(0, await RunHeldSearchesAsync(page));

            // Act
            await field.PressSequentiallyAsync(" @ad");
            await RunSearchAsync(page, "#check");

            // Assert
            await Assertions.Expect(Labels(page, "#check")).ToHaveTextAsync(["Adam Berg"]);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_its_list_as_the_caret_leaves_the_stretch_or_tab_moves_on_and_open_none_as_the_caret_comes_back(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            var list = page.Locator("#check-suggestions");
            await SearchAsync(page, "#check", "@an");

            // Act — the caret off the end of the stretch, heard before it comes back, as a reader's next key is
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowLeft");

            // Assert — the caret moved alone, which closes the list
            await Assertions.Expect(list).ToBeHiddenAsync();

            // Act
            await ComponentChecks.PressWhenEnabledAsync(field, "End");

            // Assert — and opens none as it comes back
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(list).ToBeHiddenAsync();
            Assert.Equal(0, await RunHeldSearchesAsync(page));

            // Act
            await field.PressSequentiallyAsync(" @a");
            await RunSearchAsync(page, "#check");
            await ComponentChecks.PressWhenEnabledAsync(field, "Tab");

            // Assert — the focus went on to the next field, writing nothing
            await Assertions.Expect(list).ToBeHiddenAsync();
            await Assertions.Expect(Status(page, "#check")).ToHaveTextAsync(string.Empty);
            await ComponentChecks.ExpectFocusedAsync(page, page.Locator("#area"));
            await Assertions.Expect(field).ToHaveValueAsync("@an @a");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_its_list_as_its_provider_changes_and_search_the_new_one_as_typing_goes_on(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "@an");

            // Act — the host swaps the provider, through an event of its own, so the focus stays in the field
            await page.Locator("#swap").DispatchEventAsync("click");

            // Assert
            await Assertions.Expect(page.Locator("#check-suggestions")).ToBeHiddenAsync();
            await Assertions.Expect(Status(page, "#check")).ToHaveTextAsync(string.Empty);
            await ComponentChecks.ExpectFocusedAsync(page, field);

            // Act
            await field.PressSequentiallyAsync("i");
            await RunSearchAsync(page, "#check");

            // Assert
            await Assertions.Expect(Labels(page, "#check")).ToHaveTextAsync(["Anika Patel"]);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_its_list_and_say_nothing_more_of_it_as_it_becomes_read_only(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "@an");

            // Act — the host makes the field read-only, through an event of its own, so the focus stays in the field
            await page.Locator("#lock").DispatchEventAsync("click");

            // Assert
            await Assertions.Expect(field).ToHaveAttributeAsync("readonly", string.Empty);
            await Assertions.Expect(page.Locator("#check-suggestions")).ToBeHiddenAsync();
            await Assertions.Expect(Status(page, "#check")).ToHaveTextAsync(string.Empty);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_no_list_in_a_field_of_a_disabled_fieldset(string runtime)
        {
            // Arrange — the same input written in a field that takes edits, which searches once the pause passes
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "suggestions");
            await ComponentChecks.WaitForInteractionAsync(page, "#fenced", "suggestions");
            await WriteInputAsync(page.Locator("#check"), "@an");
            Assert.Equal(1, await RunHeldSearchesAsync(page));

            // Act — the input a script or the browser's autofill writes in the field the fieldset disables
            await WriteInputAsync(page.Locator("#fenced"), "@an");

            // Assert
            Assert.Equal(0, await RunHeldSearchesAsync(page));
            await Assertions.Expect(page.Locator("#fenced-suggestions")).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_refuse_an_option_too_long_for_its_area_and_count_the_one_it_writes(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var area = page.Locator("#area");
            await SearchAsync(page, "#area", "Hi @");
            var tooLong = Options(page, "#area").Filter(new() { HasText = "Bartholomew Featherstonehaugh" });
            await Assertions.Expect(tooLong).ToHaveAttributeAsync("aria-disabled", "true");

            // Act — forced, since Playwright presses nothing it reads as disabled, as an option refused with aria-disabled is
            await tooLong.ClickAsync(new() { Force = true });

            // Assert — nothing written, and the list still open
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(area).ToHaveValueAsync("Hi @");
            await Assertions.Expect(page.Locator("#area-suggestions")).ToBeVisibleAsync();

            // Act
            await Options(page, "#area").Filter(new() { HasText = "Ana Levi" }).ClickAsync();

            // Assert
            await Assertions.Expect(area).ToHaveValueAsync("Hi @ana.levi");
            await Assertions.Expect(page.Locator("#message")).ToHaveTextAsync("Hi @ana.levi");
            await Assertions.Expect(page.Locator("#area-count")).ToHaveTextAsync("12 of 24 characters");
            await Assertions.Expect(area).Not.ToHaveAttributeAsync("aria-expanded", new Regex(".*"));
        }

        [Theory]
        [InlineData("server")]
        [InlineData("webassembly")]
        public async Task Should_open_its_list_on_a_stretch_typed_before_its_suggestions_listened(string runtime)
        {
            // Arrange — the DOM engine's script held on its way, so the field is in the page and nothing listens to it
            var engine = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var (context, page) = await OpenAsync(host, runtime, page => page.RouteAsync("**/scripts/DomEngine*.js", async route =>
            {
                await engine.Task;
                await route.ContinueAsync();
            }));
            await using var _ = context;
            await page.Locator("#check").PressSequentiallyAsync("@an");

            // Act
            engine.SetResult();
            await ComponentChecks.WaitForInteractionAsync(page, "#check", "suggestions");
            await RunSearchAsync(page, "#check");

            // Assert
            await Assertions.Expect(Labels(page, "#check")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hang_its_list_from_the_trigger_s_start_edge_in_either_direction(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;

            // Act
            await SearchAsync(page, "#check", "Hi @");
            var leftToRight = await page.EvaluateAsync<double>(ReadStartOffset, LeftToRightTrigger);
            await ComponentChecks.PressWhenEnabledAsync(page.Locator("#check"), "Escape");
            await SearchAsync(page, "#rtl", "שלום @");
            var rightToLeft = await page.EvaluateAsync<double>(ReadStartOffset, RightToLeftTrigger);

            // Assert
            Assert.True(Math.Abs(leftToRight) <= 2, $"The list stands {leftToRight}px from the left edge of a trigger in left-to-right text.");
            Assert.True(Math.Abs(rightToLeft) <= 2, $"The list stands {rightToLeft}px from the right edge of a trigger in right-to-left text.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_place_its_list_below_the_line_a_wrapping_text_puts_its_trigger_on(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;

            // Act — a text wider than the area, which wraps before its trigger
            await SearchAsync(page, "#notes", "The quarterly figures are ready for @");

            // Assert
            var measures = await page.Locator("#notes").EvaluateAsync<double[]>(ReadLinePlacement);
            var (lines, offset, lineHeight) = (measures[0], measures[1], measures[2]);
            Assert.True(lines >= 2, $"The text didn't wrap before its trigger: it takes {lines} line.");
            Assert.True(Math.Abs(offset) < lineHeight / 2, $"The list stands {offset}px from the bottom of line {lines}, the trigger's, of {lineHeight}px lines.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_align_its_labels_and_descriptions_across_its_groups_and_set_a_suggestion_of_no_group_apart(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;

            // Act — every suggestion, under the trigger alone
            await SearchAsync(page, "#check", "@");

            // Assert — each group under its heading, a separator before the suggestion of no group, and two columns across the list
            var listbox = page.Locator("#check-suggestions-listbox");
            await Assertions.Expect(listbox.Locator("[role=group] > .forma-suggestion-heading")).ToHaveTextAsync(["Members", "Dynamic Tags"]);
            await Assertions.Expect(listbox.Locator(".forma-suggestion-separator + [role=option] .forma-suggestion-label")).ToHaveTextAsync(["Everyone"]);
            var columns = await listbox.EvaluateAsync<double[]>(ReadColumns);
            Assert.True(columns[0] <= 0.5, $"The labels start {columns[0]}px apart.");
            Assert.True(columns[1] <= 0.5, $"The descriptions start {columns[1]}px apart.");
            Assert.True(columns[2] <= 0, $"The widest label reaches {columns[2]}px past where the descriptions start.");
            Assert.True(columns[3] <= 0.5, $"The widest label takes {columns[3]:P0} of the list.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_each_description_under_its_label_in_a_list_too_narrow_for_both(string runtime)
        {
            // Arrange — a window narrower than the list's two columns need
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            await page.SetViewportSizeAsync(280, page.ViewportSize!.Height);

            // Act
            await SearchAsync(page, "#check", "@");

            // Assert
            var stacking = await page.Locator("#check-suggestions-listbox").EvaluateAsync<double[]>(ReadStacking);
            Assert.True(stacking[0] <= 0.5, $"A description reaches {stacking[0]}px up beside its label.");
            Assert.True(stacking[1] <= 0.5, $"A label and its description start {stacking[1]}px apart.");
        }

        [Theory]
        [InlineData("server")]
        public async Task Should_search_the_text_an_input_method_commits_and_nothing_while_it_composes(string runtime)
        {
            // Arrange — every suggestion listed, and a composition under way after the trigger
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            await SearchAsync(page, "#check", "@");
            var session = await page.Context.NewCDPSessionAsync(page);
            await session.SendAsync("Input.imeSetComposition", new Dictionary<string, object> { ["text"] = "あな", ["selectionStart"] = 2, ["selectionEnd"] = 2 });
            await Assertions.Expect(page.Locator("#check")).ToHaveValueAsync("@あな");
            Assert.Equal(0, await RunHeldSearchesAsync(page));

            // Act
            await session.SendAsync("Input.insertText", new Dictionary<string, object> { ["text"] = "あな" });
            await RunSearchAsync(page, "#check");

            // Assert
            await Assertions.Expect(Labels(page, "#check")).ToHaveTextAsync(["あなた"]);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_find_the_selection_its_text_box_writes_through_in_the_input_types_that_offer_suggestions(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;

            // Act
            var types = await page.EvaluateAsync<string[]>(ReadSelectionTypes, InputTypes);

            // Assert — an email box refuses a provider, since its input has no selection to write through
            Assert.Equal(["text", "search", "tel", "url", "password"], types);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_text_an_acceptance_wrote_through_an_undo_right_after_it_as_the_readme_says(string runtime)
        {
            // Arrange — a suggestion written after text typed
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "Hi @an");
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await ComponentChecks.PressWhenEnabledAsync(field, "Enter");
            await Assertions.Expect(field).ToHaveValueAsync("Hi @ana.levi");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(field, "Control+z");

            // Assert — Chromium's undo and WebKit's take nothing back
            await ComponentChecks.SettleAsync(page);
            Assert.Equal("Hi @ana.levi", await field.InputValueAsync());
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_its_provider_a_host_s_syntax_as_typed_and_write_the_text_the_provider_gives(string runtime)
        {
            // Arrange — a provider that reads a search text after `@@` as a handle, and one after `@member:` as a member's
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#mention");
            await SearchAsync(page, "#mention", "@@an");
            await Assertions.Expect(Labels(page, "#mention")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await ComponentChecks.PressWhenEnabledAsync(field, "Enter");
            await Assertions.Expect(field).ToHaveValueAsync("@@ana.levi");

            // Act
            await field.PressSequentiallyAsync(" @member:an");
            await RunSearchAsync(page, "#mention");
            await Assertions.Expect(Labels(page, "#mention")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await ComponentChecks.PressWhenEnabledAsync(field, "Enter");

            // Assert — each stretch written in the syntax it was typed in
            await Assertions.Expect(field).ToHaveValueAsync("@@ana.levi @member:ana.cohen");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_say_it_is_searching_until_a_slow_provider_answers_and_leave_an_earlier_search_s_late_answer_unshown(string runtime)
        {
            // Arrange — a search the provider holds, its list shown with the field marked closed, and a narrower one typed while it
            // waits, which reaches the provider too
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#slow");
            await SendHeldSearchAsync(page, "#slow", "@a", 1);
            await Assertions.Expect(Status(page, "#slow")).ToHaveTextAsync("Searching…");
            await Assertions.Expect(page.Locator("#slow-suggestions")).ToBeVisibleAsync();
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(field).Not.ToHaveAttributeAsync("aria-controls", new Regex(".*"));
            await Assertions.Expect(field).Not.ToHaveAttributeAsync("aria-activedescendant", new Regex(".*"));
            await field.PressSequentiallyAsync("n");
            await TimerHold.RunAsync(page);
            await Assertions.Expect(page.Locator("#held-searches")).ToHaveTextAsync("2");

            // Act — the narrower search answered first
            await AnswerAsync(page);

            // Assert — the field marked open once its list holds the answer
            await Assertions.Expect(page.Locator("#slow-suggestions-listbox")).ToHaveAttributeAsync("aria-busy", "false");
            await Assertions.Expect(Labels(page, "#slow")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await Assertions.Expect(Status(page, "#slow")).ToHaveTextAsync("2 suggestions");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-controls", "slow-suggestions-listbox");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-activedescendant", "slow-suggestions-listbox");

            // Act — the earlier search answered late, with a member the narrower one left out
            await AnswerAsync(page);

            // Assert — the list still shows the narrower search's answer
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(Labels(page, "#slow")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await Assertions.Expect(Status(page, "#slow")).ToHaveTextAsync("2 suggestions");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_closed_once_dismissed_while_its_provider_was_still_searching(string runtime)
        {
            // Arrange — a search the provider holds
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var field = page.Locator("#slow");
            await SendHeldSearchAsync(page, "#slow", "@an", 1);
            await ComponentChecks.PressWhenEnabledAsync(field, "Escape");
            await Assertions.Expect(page.Locator("#slow-suggestions")).ToBeHiddenAsync();

            // Act — the dismissed search answered
            await AnswerAsync(page);

            // Assert — nothing of the answer shown, and the field still holding the focus
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(page.Locator("#slow-suggestions")).ToBeHiddenAsync();
            await Assertions.Expect(Status(page, "#slow")).ToHaveTextAsync(string.Empty);
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-expanded", "false");
            await ComponentChecks.ExpectFocusedAsync(page, field);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.ZoomRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_place_its_list_inside_the_part_of_the_page_a_zoom_leaves_in_view(string runtime)
        {
            // Arrange — the field moved down to stand a fifth of the window from its top, its list open below it
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            await page.Locator("#check").EvaluateAsync(
                "field => { const form = field.closest('form'); form.style.marginBlockStart = `${parseFloat(getComputedStyle(form).marginBlockStart) + innerHeight / 5 - field.getBoundingClientRect().top}px`; }");
            await SearchAsync(page, "#check", "@a");
            var list = (await page.Locator("#check-suggestions").BoundingBoxAsync())!;
            var session = await page.Context.NewCDPSessionAsync(page);

            // Act — the page zoomed to three times its size, which leaves the reader the window's top left third, its bottom edge across
            // the list
            await session.SendAsync("Emulation.setPageScaleFactor", new Dictionary<string, object> { ["pageScaleFactor"] = 3 });
            await ComponentChecks.WaitInPageAsync(
                page,
                "bottom => visualViewport.scale === 3 && visualViewport.offsetTop + visualViewport.height < bottom",
                "bottom => `the page is zoomed ${visualViewport.scale} times, the reader seeing from ${visualViewport.offsetTop} to ${visualViewport.offsetTop + visualViewport.height} of a list that stood to ${bottom}`",
                (double)(list.Y + list.Height),
                "The zoom didn't leave the list's bottom out of view");

            // Assert
            await ComponentChecks.WaitInPageAsync(page, IsListInView, DescribeListInView, "check", "The list didn't stand inside the zoomed part of the page");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_outline_its_active_option_in_the_system_s_highlight_in_forced_colors(string runtime)
        {
            // Arrange — forced colors paint every fill in the page's color, so the active option's tint is gone
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            await page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active });
            var field = page.Locator("#check");
            await SearchAsync(page, "#check", "@an");

            // Act
            await ComponentChecks.PressWhenEnabledAsync(field, "ArrowDown");
            await Assertions.Expect(field).ToHaveAttributeAsync("aria-activedescendant", "check-suggestions-option-0");

            // Assert — the active option outlined in the highlight, and the other drawn without an outline
            Assert.Equal(["solid Highlight", "none"], await Options(page, "#check").EvaluateAllAsync<string[]>(ReadOutlines));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.TouchRuntimes), MemberType = typeof(ComponentChecks))]
        [MemberData(nameof(ComponentChecks.HybridRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_scroll_its_list_under_a_finger_s_drag_and_accept_nothing(string runtime)
        {
            // Arrange — a touch screen, and a list of more suggestions than it shows at once
            var (context, page) = await OpenAsync(host, runtime);
            await using var _ = context;
            var touchScreen = await TouchScreen.OpenAsync(page);
            var field = page.Locator("#many");
            await SearchAsync(page, "#many", "@m");

            // Act — a finger dragged up the list from its second option
            await touchScreen.DragAsync(Options(page, "#many").Nth(1), 0, -120);

            // Assert — the list scrolled and stays open, and the field holds its text as typed
            await ComponentChecks.WaitInPageAsync(
                page,
                "() => document.querySelector('#many-suggestions-listbox').scrollTop > 0",
                "() => `the list stood scrolled ${document.querySelector('#many-suggestions-listbox').scrollTop}px`",
                null,
                "The list didn't scroll under the finger's drag");
            await ComponentChecks.SettleAsync(page);
            await Assertions.Expect(page.Locator("#many-suggestions")).ToBeVisibleAsync();
            await Assertions.Expect(field).ToHaveValueAsync("@m");
        }

        // Opens the check page with the suggestions' pause held, so each search goes once the check runs it.
        private static Task<(IBrowserContext Context, IPage Page)> OpenAsync(BrowserHost host, string runtime, Func<IPage, Task>? prepare = null)
            => ComponentChecks.OpenAsync(host, runtime, "suggestions", async page =>
            {
                await TimerHold.InstallAsync(page, "TextSuggestions");

                if (prepare is not null)
                {
                    await prepare(page);
                }
            });

        // Types the text in the field once its suggestions listen, or in an early run before they do, all of it landing before the
        // scripts are released, and runs the search the text starts.
        private static async Task SearchAsync(IPage page, string selector, string text)
        {
            await ComponentChecks.WaitForInteractionAsync(page, selector, "suggestions");
            await ScriptHold.ActAsync(page, () => page.Locator(selector).PressSequentiallyAsync(text));
            await ComponentChecks.WaitForInteractionAsync(page, selector, "suggestions");
            await RunSearchAsync(page, selector);
        }

        // Runs the pause the typing started, which sends the search, and waits until the list stands placed with its answer actionable.
        private static async Task RunSearchAsync(IPage page, string selector)
        {
            await TimerHold.RunAsync(page);
            await Assertions.Expect(page.Locator($"{selector}-suggestions-listbox")).ToHaveAttributeAsync("aria-busy", "false");
            await Assertions.Expect(page.Locator($"{selector}-suggestions")).ToHaveAttributeAsync("data-forma-placed", string.Empty);
        }

        // Types the text in the field whose provider holds its answers, and runs the search the text starts, until that many searches have
        // reached the provider.
        private static async Task SendHeldSearchAsync(IPage page, string selector, string text, int searches)
        {
            await ComponentChecks.WaitForInteractionAsync(page, selector, "suggestions");
            await ScriptHold.ActAsync(page, () => page.Locator(selector).PressSequentiallyAsync(text));
            await ComponentChecks.WaitForInteractionAsync(page, selector, "suggestions");
            await TimerHold.RunAsync(page);
            await Assertions.Expect(page.Locator("#held-searches")).ToHaveTextAsync(searches.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // Answers the latest search the held provider is still waiting on, pressing Answer through the page so the field keeps the focus.
        private static async Task AnswerAsync(IPage page)
            => await page.Locator("#answer").EvaluateAsync("button => button.click()");

        // Runs every pause the page holds, answering how many there were, each a search that was to go.
        private static Task<int> RunHeldSearchesAsync(IPage page)
            => page.EvaluateAsync<int>("() => globalThis.formaRunHeldTimers()");

        // Writes the text in the field with the caret after it, and the input event that follows, as a script or the browser's autofill does.
        private static async Task WriteInputAsync(ILocator field, string text)
            => await field.EvaluateAsync("(field, text) => { field.value = text; field.setSelectionRange(text.length, text.length); field.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: text })); }", text);

        private static async Task<int> ReadCountAsync(IPage page, string selector)
            => int.Parse(await page.Locator(selector).TextContentAsync() ?? "0", System.Globalization.CultureInfo.InvariantCulture);

        private static ILocator Options(IPage page, string selector)
            => page.Locator($"{selector}-suggestions-listbox [role=option]");

        private static ILocator Labels(IPage page, string selector)
            => page.Locator($"{selector}-suggestions-listbox [role=option] .forma-suggestion-label");

        // The status that says what the field's list holds.
        private static ILocator Status(IPage page, string selector)
            => page.Locator($"{selector}-suggestions + .forma-suggestion-status");
    }
}
