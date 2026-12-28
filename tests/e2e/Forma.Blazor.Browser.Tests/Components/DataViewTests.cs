namespace Forma.Blazor.Browser.Tests.Components;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The data view's interactions through each of its views, in every runtime.</summary>
public sealed class DataViewTests
{
    // The name of the item the focus stands on, by its marker or itself, where the focus stands on neither an item's control nor outside.
    private const string FocusedItem = """
        () => {
            const focused = document.activeElement;
            const root = focused?.closest('[data-item-root]');
            const isStop = focused === root || focused?.matches('[data-row-key]');
            return root && isStop ? root.querySelector('.forma-data-list-item-name, .forma-data-card-name, .forma-data-tree-node-name, td:nth-child(2)')?.textContent?.trim() ?? null : null;
        }
        """;

    private static Task<string?> FocusedItemAsync(IPage page)
        => page.EvaluateAsync<string?>(FocusedItem);


    private static Task WaitForFocusedItemAsync(IPage page, string name)
        => WaitInPageAsync(page, $"name => ({FocusedItem})() === name", DescribeFocus, name, $"The focus didn't come to {name}");

    public sealed class DataGrid(BrowserHost host)
    {
        private static readonly string[] SortedNames = ["Alpha", "Beta", "Gamma"];

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_sort_its_rows_by_the_header_pressed_and_select_the_row_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-grid");
            await using var _ = context;
            var header = page.GetByRole(AriaRole.Columnheader, new() { Name = "Name", Exact = true });
            var rows = page.Locator("#check tbody tr");
            await WaitForDataViewAsync(page, "#check");
            await Assertions.Expect(header).ToHaveAttributeAsync("aria-sort", "none");

            // Act — the rows settle in their sorted order before one is pressed
            await header.GetByRole(AriaRole.Button).ClickAsync();
            await Assertions.Expect(rows).ToContainTextAsync(SortedNames);
            await page.Locator("#check td", new() { HasText = "Beta" }).ClickAsync();

            // Assert
            await Assertions.Expect(header).ToHaveAttributeAsync("aria-sort", "ascending");
            await Assertions.Expect(rows).ToContainTextAsync(SortedNames);
            await Assertions.Expect(rows.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(rows.Nth(0)).ToHaveAttributeAsync("aria-selected", "false");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Beta");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hold_the_height_of_a_full_page_on_a_last_page_that_holds_fewer_rows(string runtime)
        {
            // Arrange — the first page of three rows, its height reserved for the pages after it
            var (context, page) = await OpenAsync(host, runtime, "data-grid-pages");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var region = page.Locator("#check .forma-data-view-region");
            await Assertions.Expect(page.Locator("#check tbody tr")).ToHaveCountAsync(3);
            await WaitInPageAsync(page, "region => region.style.minBlockSize !== ''", "region => `the region holds ${region.querySelectorAll('tbody tr').length} rows and reserves no height`", await region.ElementHandleAsync(), "The data view didn't reserve its later pages' height");
            var reserved = await region.EvaluateAsync<string>("region => region.style.minBlockSize");
            var height = (await region.BoundingBoxAsync())!.Height;

            // Act
            await page.Locator("#check").GetByRole(AriaRole.Button, new() { Name = "Page 2", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#check tbody tr")).ToHaveCountAsync(2);
            Assert.Equal(reserved, await region.EvaluateAsync<string>("region => region.style.minBlockSize"));
            Assert.Equal(height, (await region.BoundingBoxAsync())!.Height, 1.0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_drop_the_columns_a_narrow_width_has_no_room_for_and_bring_them_back_as_it_widens(string runtime)
        {
            // Arrange — every column shown on a wide page
            var (context, page) = await OpenAsync(host, runtime, "data-grid-fit");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize!;
            var notes = page.GetByRole(AriaRole.Columnheader, new() { Name = "Notes", Exact = true });
            var count = page.GetByRole(AriaRole.Columnheader, new() { Name = "Count", Exact = true });
            await Assertions.Expect(notes).ToBeVisibleAsync();
            await Assertions.Expect(count).ToBeVisibleAsync();

            // Act — each width the grid's script reports, which the check waits for as it waits for a script's answer
            await page.SetViewportSizeAsync(360, viewport.Height);
            await Assertions.Expect(notes).ToHaveCountAsync(0);
            await page.SetViewportSizeAsync(viewport.Width, viewport.Height);

            // Assert
            await Assertions.Expect(notes).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Columnheader, new() { Name = "Name", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(count).ToBeVisibleAsync();
        }
    }

    public sealed class DataViewNarrow(BrowserHost host)
    {
        // The actions of the selecting grid's rows, and of the list's items, one to an item.
        private const string RowActions = "#selecting-grid .forma-data-grid-narrow-actions";
        private const string ItemActions = "#narrow-list .forma-data-list-item-actions";

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stack_each_item_into_its_thumbnail_its_name_on_one_line_and_its_detail_on_two_inside_its_box_in_each_direction(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);

            // Act — the width the grid's script reports, which turns each grid narrow
            await Assertions.Expect(page.Locator("#ltr-box td.forma-data-grid-narrow-cell, #rtl-box td.forma-data-grid-narrow-cell")).ToHaveCountAsync(6);

            // Assert — in each direction, measured in the page
            foreach (var direction in new[] { "ltr", "rtl" })
            {
                var problems = await page.EvaluateAsync<string[]>("""
                    direction => {
                        const box = document.getElementById(`${direction}-box`);
                        const problems = [];
                        if (box.querySelector('table').getBoundingClientRect().width > box.clientWidth + 1) {
                            problems.push('the table is wider than its box');
                        }
                        for (const cell of box.querySelectorAll('td.forma-data-grid-narrow-cell')) {
                            const thumbnail = cell.querySelector('.forma-data-grid-narrow-thumbnail').getBoundingClientRect();
                            const name = cell.querySelector('.forma-data-grid-narrow-name');
                            const detail = cell.querySelector('.forma-data-grid-narrow-detail');
                            const lineHeight = parseFloat(getComputedStyle(name).lineHeight);
                            const detailLineHeight = parseFloat(getComputedStyle(detail).lineHeight);
                            const nameBox = name.getBoundingClientRect();
                            const leads = direction === 'ltr' ? thumbnail.right <= nameBox.left : thumbnail.left >= nameBox.right;
                            if (!leads) problems.push('the thumbnail stands after the name');
                            if (nameBox.height > lineHeight + 1) problems.push(`the name takes ${nameBox.height}px for a line of ${lineHeight}px`);
                            if (name.scrollWidth <= name.clientWidth) problems.push('the name is not cut short');
                            if (detail.getBoundingClientRect().height > 2 * detailLineHeight + 1) problems.push('the detail takes more than two lines');
                        }
                        return problems;
                    }
                    """, direction);

                Assert.True(problems.Length == 0, $"{direction}: {string.Join("; ", problems)}");
            }
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_columns_at_a_tablet_s_width_that_holds_them(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);

            // Act — the phone-width grids turned narrow, so the widths have been reported
            await Assertions.Expect(page.Locator("#ltr-box td.forma-data-grid-narrow-cell")).ToHaveCountAsync(3);

            // Assert
            await Assertions.Expect(page.Locator("#tablet-grid td.forma-data-grid-narrow-cell")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#tablet-grid").GetByRole(AriaRole.Columnheader, new() { Name = "Updated", Exact = true })).ToBeVisibleAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_way_by_priority_in_a_desktop_pane_too_narrow_for_its_columns_keeping_its_table(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var grid = page.Locator("#desktop-grid");

            // Act — the phone-width grids turned narrow, so the widths have been reported
            await Assertions.Expect(page.Locator("#ltr-box td.forma-data-grid-narrow-cell")).ToHaveCountAsync(3);

            // Assert — the detail left by its priority, the name kept as a column
            await Assertions.Expect(grid.Locator("td.forma-data-grid-narrow-cell")).ToHaveCountAsync(0);
            await Assertions.Expect(grid.GetByRole(AriaRole.Columnheader, new() { Name = "Name", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(grid.GetByRole(AriaRole.Columnheader, new() { Name = "Detail", Exact = true })).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_narrow_rows_at_a_phone_s_width_its_short_columns_fit_with_no_actions_column_each_a_target_tall(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var rows = page.Locator("#short-grid td.forma-data-grid-narrow-cell");

            // Act
            await Assertions.Expect(rows).ToHaveCountAsync(3);
            var heights = await page.EvaluateAsync<double[]>(
                "() => [matchMedia('(pointer: coarse)').matches ? 1 : 0, Math.min(...[...document.querySelectorAll('#short-grid td.forma-data-grid-narrow-cell')].map(cell => cell.getBoundingClientRect().height))]");
            var (isCoarse, shortest) = (heights[0] == 1, heights[1]);

            // Assert — a touch target's 44 pixels under a coarse pointer, the 24 of a fine one's floor otherwise
            await Assertions.Expect(page.Locator("#short-grid").GetByRole(AriaRole.Columnheader, new() { Name = "Order", Exact = true })).ToHaveCountAsync(0);
            Assert.True(shortest >= (isCoarse ? 44 : 24) - 0.5, $"A row stands {shortest}px tall under a {(isCoarse ? "coarse" : "fine")} pointer.");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_its_head_s_menu_at_the_head_s_end_in_each_direction(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);

            // Act
            await Assertions.Expect(page.Locator("#selecting-box th.forma-data-grid-narrow-head button, #short-box th.forma-data-grid-narrow-head button")).ToHaveCountAsync(2);
            var ends = await page.EvaluateAsync<string[]>(
                """
                () => [['ltr', 'selecting-box'], ['rtl', 'short-box']].map(([direction, box]) => {
                    const head = document.querySelector(`#${box} th.forma-data-grid-narrow-head`).getBoundingClientRect();
                    const menu = document.querySelector(`#${box} th.forma-data-grid-narrow-head button`).getBoundingClientRect();
                    const fromEnd = direction === 'ltr' ? head.right - menu.right : menu.left - head.left;
                    const fromStart = direction === 'ltr' ? menu.left - head.left : head.right - menu.right;
                    return fromEnd < fromStart ? '' : `${direction}: the menu stands ${Math.round(fromStart)}px from the head's start and ${Math.round(fromEnd)}px from its end`;
                }).filter(problem => problem !== '')
                """);

            // Assert
            Assert.Empty(ends);
        }

        // A finger's press at the middle of an element, and its travel by the pixels given.
        private static async Task TouchAsync(ILocator element, string type, double across = 0)
        {
            var box = (await element.BoundingBoxAsync())!;
            await element.DispatchEventAsync(type, new { pointerType = "touch", isPrimary = true, pointerId = 7, button = 0, bubbles = true, composed = true, cancelable = true, clientX = (double)box.X + (box.Width / 2) + across, clientY = (double)box.Y + (box.Height / 2) });
        }

        private static async Task<ILocator> OpenSelectingAsync(IPage page)
        {
            var rows = page.Locator("#selecting-grid td.forma-data-grid-narrow-cell");
            await Assertions.Expect(rows).ToHaveCountAsync(3);
            await WaitForDataViewAsync(page, "#selecting-grid");

            return rows;
        }

        // Read by the width an item's actions draw at, since out of sight they stand clipped to a pixel, which Playwright counts as visible.
        private static Task WaitForActionsShownAsync(IPage page, string actions, int item, bool isShown)
            => WaitInPageAsync(
                page,
                "([actions, item, isShown]) => (document.querySelectorAll(actions)[item].getBoundingClientRect().width > 1) === isShown",
                "([actions, item]) => `the item's actions stand ${document.querySelectorAll(actions)[item].getBoundingClientRect().width}px wide`",
                new object[] { actions, item, isShown },
                isShown ? "The item's actions didn't show" : "The item's actions didn't leave sight");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_check_the_row_a_finger_holds_and_draw_every_row_s_box_while_selecting(string runtime)
        {
            // Arrange — the long press's wait for the finger to rest held until the check lets it pass
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow", page => TimerHold.InstallAsync(page, "SelectionInteraction"));
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var rows = await OpenSelectingAsync(page);
            var name = rows.First.Locator(".forma-data-grid-narrow-name");

            // Act — the finger rests for the long press, until the view reads as selecting, then lifts
            await TouchAsync(name, "pointerdown");
            await TimerHold.RunAsync(page);
            await Assertions.Expect(page.Locator("#selecting-grid.forma-data-view-selecting")).ToHaveCountAsync(1);
            await TouchAsync(name, "pointerup");

            // Assert — the held row checked, and every row's box drawn at its start
            await Assertions.Expect(rows.First.Locator("input[type=checkbox]")).ToBeCheckedAsync();
            var widths = await rows.Locator("input[type=checkbox]").EvaluateAllAsync<double[]>("boxes => boxes.map(box => box.getBoundingClientRect().width)");
            Assert.All(widths, width => Assert.True(width > 4, $"a box stands {width}px wide"));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_a_row_s_own_actions_once_a_finger_swipes_it_toward_its_start_and_take_them_away_on_escape(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var rows = await OpenSelectingAsync(page);
            var row = page.Locator("#selecting-grid tbody tr").Nth(1);
            var name = rows.Nth(1).Locator(".forma-data-grid-narrow-name");
            await WaitForActionsShownAsync(page, RowActions, 1, isShown: false);

            // Act — a swipe leftward, toward the start of a left-to-right row
            await TouchAsync(name, "pointerdown");
            await TouchAsync(name, "pointermove", across: -60);
            await TouchAsync(name, "pointerup", across: -60);
            await Assertions.Expect(row).ToHaveAttributeAsync("data-swiped", string.Empty);
            await WaitForActionsShownAsync(page, RowActions, 1, isShown: true);
            await page.Keyboard.PressAsync("Escape");

            // Assert
            await Assertions.Expect(row).Not.ToHaveAttributeAsync("data-swiped", string.Empty);
            await WaitForActionsShownAsync(page, RowActions, 1, isShown: false);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_a_swiped_row_s_mark_away_as_escape_closes_the_menu_its_actions_opened(string runtime)
        {
            // Arrange — the second row swiped to its actions
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var rows = await OpenSelectingAsync(page);
            var row = page.Locator("#selecting-grid tbody tr").Nth(1);
            var name = rows.Nth(1).Locator(".forma-data-grid-narrow-name");
            var opener = page.GetByRole(AriaRole.Button, new() { Name = "Actions for document 2", Exact = true });
            await TouchAsync(name, "pointerdown");
            await TouchAsync(name, "pointermove", across: -60);
            await TouchAsync(name, "pointerup", across: -60);
            await Assertions.Expect(row).ToHaveAttributeAsync("data-swiped", string.Empty);

            // Act — the actions' menu opened from their opener, then closed by Escape
            await opener.ClickAsync();
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = page.GetByRole(AriaRole.Menu) }));
            await page.Keyboard.PressAsync("Escape");

            // Assert
            await Assertions.Expect(opener).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(row).Not.ToHaveAttributeAsync("data-swiped", string.Empty);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_a_narrow_row_s_and_a_list_item_s_own_actions_while_a_mouse_rests_on_them_where_the_pointer_hovers(string runtime)
        {
            // Arrange — a touch screen's web view can't hover, so its actions wait for a swipe or the keyboard's focus
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var rows = await OpenSelectingAsync(page);
            await WaitForDataViewAsync(page, "#narrow-list");
            await WaitForActionsShownAsync(page, RowActions, 1, isShown: false);
            await WaitForActionsShownAsync(page, ItemActions, 0, isShown: false);
            var hovers = await page.EvaluateAsync<bool>("() => matchMedia('(hover: hover)').matches");

            // Act — the mouse rests on the grid's second row, then moves on to the list's first item
            await rows.Nth(1).Locator(".forma-data-grid-narrow-name").HoverAsync();
            await WaitForActionsShownAsync(page, RowActions, 1, isShown: hovers);
            await page.Locator("#narrow-list .forma-data-list-item-name").First.HoverAsync();

            // Assert — the item's actions shown where the pointer hovers, and the row's out of sight again
            await WaitForActionsShownAsync(page, ItemActions, 0, isShown: hovers);
            await WaitForActionsShownAsync(page, RowActions, 1, isShown: false);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_Tab_from_a_row_on_to_the_row_s_own_actions_and_show_them(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            await OpenSelectingAsync(page);
            var actions = page.GetByRole(AriaRole.Button, new() { Name = "Actions for document 1", Exact = true });
            await FocusWhenEnabledAsync(page.Locator("#selecting-grid").GetByRole(AriaRole.Button, new() { Name = "View Actions", Exact = true }));

            // Act — Tab from the view's menu into the first row, then on from the row
            await page.Keyboard.PressAsync("Tab");
            await WaitInPageAsync(page, "() => document.querySelector('#selecting-grid tbody tr').contains(document.activeElement) && document.activeElement.closest('[data-item-actions]') === null", DescribeFocus, null, "The focus didn't come to the first row");
            await page.Keyboard.PressAsync("Tab");

            // Assert
            await Assertions.Expect(actions).ToBeFocusedAsync();
            await WaitForActionsShownAsync(page, RowActions, 0, isShown: true);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_Tab_from_a_narrow_list_s_item_on_to_the_item_s_own_actions_and_show_them(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            await WaitForDataViewAsync(page, "#narrow-list");
            var actions = page.GetByRole(AriaRole.Button, new() { Name = "Actions for item 1", Exact = true });
            await WaitForActionsShownAsync(page, ItemActions, 0, isShown: false);
            await FocusWhenEnabledAsync(page.Locator("#before-list"));

            // Act — Tab into the first item, then on from the item
            await page.Keyboard.PressAsync("Tab");
            await WaitInPageAsync(page, "() => document.activeElement === document.querySelector('#narrow-list [data-item-root]')", DescribeFocus, null, "The focus didn't come to the first item");
            await page.Keyboard.PressAsync("Tab");

            // Assert
            await Assertions.Expect(actions).ToBeFocusedAsync();
            await WaitForActionsShownAsync(page, ItemActions, 0, isShown: true);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_start_selecting_from_the_view_s_menu_and_run_a_command_on_the_rows_checked(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-narrow");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var rows = await OpenSelectingAsync(page);
            var menuButton = page.Locator("#selecting-grid").GetByRole(AriaRole.Button, new() { Name = "View Actions", Exact = true });

            // Act — Select from the menu, the first two rows' boxes checked, then Delete from the menu
            await menuButton.ClickAsync();
            await page.GetByRole(AriaRole.Menuitem, new() { Name = "Select", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("#selecting-grid.forma-data-view-selecting")).ToHaveCountAsync(1);
            await rows.Nth(0).Locator("input[type=checkbox]").ClickAsync();
            await rows.Nth(1).Locator("input[type=checkbox]").ClickAsync();
            await Assertions.Expect(rows.Nth(1).Locator("input[type=checkbox]")).ToBeCheckedAsync();
            await menuButton.ClickAsync();
            await page.GetByRole(AriaRole.Menuitem, new() { Name = "Delete", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#ran")).ToHaveTextAsync("Delete 1,2");
        }
    }

    public sealed class DataList(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_item_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-list");
            await using var _ = context;
            var item = page.Locator("#check [role=listitem]", new() { HasText = "Beta" });
            await WaitForDataViewAsync(page, "#check");

            // Act
            await item.Locator(".forma-data-list-item-name").ClickAsync();

            // Assert
            await Assertions.Expect(item).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.Locator("#check [role=listitem][aria-selected=true]")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Beta");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_add_the_item_pressed_with_control_and_take_in_those_between_on_a_press_with_shift(string runtime)
        {
            // Arrange — Alpha pressed, then Gamma added to it
            var (context, page) = await OpenAsync(host, runtime, "data-list");
            await using var _ = context;
            var result = page.Locator("#result");
            await WaitForDataViewAsync(page, "#check");
            await GetName(page, "Alpha").ClickAsync();
            await GetName(page, "Gamma").ClickAsync(new() { Modifiers = [KeyboardModifier.ControlOrMeta] });
            await Assertions.Expect(page.Locator("#check [role=listitem][aria-selected=true]")).ToHaveCountAsync(2);
            await Assertions.Expect(result).ToHaveTextAsync("Alpha, Gamma");
            await GetName(page, "Alpha").ClickAsync();

            // Act
            await GetName(page, "Gamma").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift] });

            // Assert
            await Assertions.Expect(page.Locator("#check [role=listitem][aria-selected=true]")).ToHaveCountAsync(3);
            await Assertions.Expect(result).ToHaveTextAsync("Alpha, Beta, Gamma");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_item_the_arrow_keys_reach_and_activate_it_on_enter(string runtime)
        {
            // Arrange — Alpha pressed, which focuses its marker; the items stand side by side on a wide page
            var (context, page) = await OpenAsync(host, runtime, "data-list");
            await using var _ = context;
            await WaitForDataViewAsync(page, "#check");
            await GetName(page, "Alpha").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Alpha");
            await Assertions.Expect(page.Locator("#check [role=listitem]", new() { HasText = "Alpha" }).Locator("[data-row-key]")).ToBeFocusedAsync();

            // Act
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Beta");
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(page.Locator("#check [role=listitem]", new() { HasText = "Beta" }).Locator("[data-row-key]")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#activated")).ToHaveTextAsync("Beta");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_by_position_and_seek_to_either_end_of_items_it_has_not_drawn(string runtime)
        {
            // Arrange — the first of two hundred items pressed, then two more taken in by Shift with the arrow
            var (context, page) = await OpenAsync(host, runtime, "data-list-long");
            await using var _ = context;
            var count = page.Locator("#count");
            await WaitForDataViewAsync(page, "#check");
            await GetName(page, "Item 0").ClickAsync();
            await page.Keyboard.PressAsync("Shift+ArrowDown");
            await page.Keyboard.PressAsync("Shift+ArrowDown");
            await Assertions.Expect(count).ToHaveTextAsync("3");

            // Act — to the last item, far past those drawn, then back to the first with Shift
            await page.Keyboard.PressAsync("End");
            await Assertions.Expect(page.Locator("#check [role=listitem]", new() { Has = GetNameWithin(page, "Item 199") }).Locator("[data-row-key]")).ToBeFocusedAsync();
            await Assertions.Expect(count).ToHaveTextAsync("1");
            await page.Keyboard.PressAsync("Shift+Home");

            // Assert
            await Assertions.Expect(count).ToHaveTextAsync("200");
            await Assertions.Expect(page.Locator("#check [role=listitem]", new() { Has = GetNameWithin(page, "Item 0") }).Locator("[data-row-key]")).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_switch_to_the_view_its_switch_names(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-list-long");
            await using var _ = context;
            await WaitForDataViewAsync(page, "#check");
            var grid = page.Locator("#switch").GetByRole(AriaRole.Button, new() { Name = "Grid", Exact = true });

            // Act
            await grid.ClickAsync();

            // Assert
            await Assertions.Expect(grid).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(page.Locator("#check table")).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Columnheader, new() { Name = "Name", Exact = true })).ToBeVisibleAsync();
        }

        private static ILocator GetName(IPage page, string name)
            => page.Locator("#check").Locator(GetNameWithin(page, name));

        // The name as an item holds it, which a locator filtering the items looks for within each.
        private static ILocator GetNameWithin(IPage page, string name)
            => page.Locator(".forma-data-list-item-name", new() { HasTextRegex = new System.Text.RegularExpressions.Regex($"^{name}$") });
    }

    public sealed class DataCards(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_the_card_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-cards");
            await using var _ = context;
            var card = page.Locator("#check [role=listitem]", new() { HasText = "Beta" });
            await WaitForDataViewAsync(page, "#check");

            // Act
            await card.Locator(".forma-data-card-name").ClickAsync();

            // Assert
            await Assertions.Expect(card).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.Locator("#check [role=listitem][aria-selected=true]")).ToHaveCountAsync(1);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Beta");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_lay_as_many_cards_to_a_row_as_its_width_holds(string runtime)
        {
            // Arrange — the cards laid out on a wide page, once their columns are measured
            var (context, page) = await OpenAsync(host, runtime, "data-cards-long");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var firstRow = page.Locator("#check .forma-data-cards-row").First;
            await Assertions.Expect(firstRow.Locator("[role=listitem]").First).ToBeVisibleAsync();
            var wide = await firstRow.Locator("[role=listitem]").CountAsync();
            Assert.True(wide > 2);

            // Act
            await page.SetViewportSizeAsync(360, page.ViewportSize!.Height);

            // Assert
            await WaitInPageAsync(page, "count => document.querySelector('#check .forma-data-cards-row').querySelectorAll('[role=listitem]').length < count", "() => `its first row holds ${document.querySelector('#check .forma-data-cards-row')?.querySelectorAll('[role=listitem]').length ?? 0} cards`", wide, $"The cards didn't fold to fewer than {wide} a row");
        }
    }

    public sealed class DataTree(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_the_node_whose_disclosure_is_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-tree");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var folder = page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true });
            var child = page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true });
            await Assertions.Expect(folder).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(child).ToHaveCountAsync(0);

            // Act
            await page.GetByRole(AriaRole.Button, new() { Name = "Open Documents", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(folder).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(child).ToBeVisibleAsync();
            await Assertions.Expect(child).ToHaveAttributeAsync("aria-level", "2");
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Close Documents", Exact = true })).ToBeVisibleAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_move_through_and_activate_its_nodes_by_the_keys_and_the_first_letters_typed(string runtime)
        {
            // Arrange — the folder focused once the tree's keys are routed
            var (context, page) = await OpenAsync(host, runtime, "data-tree");
            await using var _ = context;
            var folder = page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true });
            await WaitForTreeAsync(page, "#check");
            await FocusWhenEnabledAsync(folder);

            // Act
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(folder).ToHaveAttributeAsync("aria-expanded", "true");
            await page.Keyboard.PressAsync("ArrowDown");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true })).ToBeFocusedAsync();
            await page.Keyboard.TypeAsync("c");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Contracts", Exact = true })).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("End");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Readme.txt", Exact = true })).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(page.Locator("#activated")).ToHaveTextAsync("Readme.txt");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_focus_to_the_folder_whose_node_closes_over_it(string runtime)
        {
            // Arrange — a node inside the open folder focused
            var (context, page) = await OpenAsync(host, runtime, "data-tree");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var folder = page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true });
            await page.GetByRole(AriaRole.Button, new() { Name = "Open Documents", Exact = true }).ClickAsync();
            var reports = page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true });
            await FocusWhenEnabledAsync(reports);

            // Act — a press that leaves the focus where it was, as a pointer press on the disclosure does
            await page.GetByRole(AriaRole.Button, new() { Name = "Close Documents", Exact = true }).DispatchEventAsync("click");

            // Assert
            await Assertions.Expect(reports).ToHaveCountAsync(0);
            await Assertions.Expect(folder).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_tab_first_to_its_first_node_and_back_to_the_node_last_focused_in_it(string runtime)
        {
            // Arrange — the tree watching where the focus is
            var (context, page) = await OpenAsync(host, runtime, "data-tree");
            await using var _ = context;
            var after = page.Locator("#after");
            var reports = page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true });
            await WaitForTreeAsync(page, "#check");

            // Act — entered from the button after it
            await FocusWhenEnabledAsync(after);
            await page.Keyboard.PressAsync("Shift+Tab");

            // Assert
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true })).ToBeFocusedAsync();

            // Act — Reports focused, the focus taken out of the tree, and the tree entered again
            await page.GetByRole(AriaRole.Button, new() { Name = "Open Documents", Exact = true }).ClickAsync();
            await FocusWhenEnabledAsync(reports);
            await Assertions.Expect(reports).ToHaveAttributeAsync("tabindex", "0");
            await FocusWhenEnabledAsync(after);
            await page.Keyboard.PressAsync("Shift+Tab");

            // Assert
            await Assertions.Expect(reports).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#activated")).ToBeEmptyAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_leave_the_page_s_focus_where_it_is_and_take_tab_to_the_node_in_place_of_one_removed_while_the_focus_was_elsewhere(string runtime)
        {
            // Arrange — Contracts focused inside the open Documents
            var (context, page) = await OpenAsync(host, runtime, "data-tree");
            await using var _ = context;
            var remove = page.Locator("#remove-contracts");
            var contracts = page.GetByRole(AriaRole.Treeitem, new() { Name = "Contracts", Exact = true });
            await WaitForTreeAsync(page, "#check");
            await page.GetByRole(AriaRole.Button, new() { Name = "Open Documents", Exact = true }).ClickAsync();
            await FocusWhenEnabledAsync(contracts);
            await Assertions.Expect(contracts).ToHaveAttributeAsync("tabindex", "0");

            // Act — Contracts taken away by a button outside the tree, which holds the focus, pressed from the keyboard since a pointer's
            // press focuses a button in Chromium alone
            await FocusWhenEnabledAsync(remove);
            await PressWhenEnabledAsync(remove, "Enter");
            await Assertions.Expect(contracts).ToHaveCountAsync(0);

            // Assert — the page's focus where it was, and Tab back into the tree at Reports, the sibling before Contracts
            await Assertions.Expect(remove).ToBeFocusedAsync();
            await FocusWhenEnabledAsync(page.Locator("#after"));
            await page.Keyboard.PressAsync("Shift+Tab");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true })).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_leave_the_page_s_focus_where_it_is_and_take_tab_to_the_folder_closed_over_the_node_last_focused_while_the_focus_was_elsewhere(string runtime)
        {
            // Arrange — Reports focused inside the open Documents, then the focus taken out of the tree
            var (context, page) = await OpenAsync(host, runtime, "data-tree");
            await using var _ = context;
            var after = page.Locator("#after");
            var reports = page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true });
            await WaitForTreeAsync(page, "#check");
            await page.GetByRole(AriaRole.Button, new() { Name = "Open Documents", Exact = true }).ClickAsync();
            await FocusWhenEnabledAsync(reports);
            await Assertions.Expect(reports).ToHaveAttributeAsync("tabindex", "0");
            await FocusWhenEnabledAsync(after);

            // Act — Documents closed by a press that leaves the focus where it is, as a pointer press on the disclosure does
            await page.GetByRole(AriaRole.Button, new() { Name = "Close Documents", Exact = true }).DispatchEventAsync("click");
            await Assertions.Expect(reports).ToHaveCountAsync(0);

            // Assert — the page's focus where it was, and Tab back into the tree at Documents
            await Assertions.Expect(after).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Shift+Tab");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true })).ToBeFocusedAsync();
        }
    }

    public sealed class DataTreeSidebar(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_tab_back_to_its_current_node_whatever_was_focused_in_it(string runtime)
        {
            // Arrange — Readme.txt focused without being chosen, then the focus taken out of the sidebar
            var (context, page) = await OpenAsync(host, runtime, "data-tree-sidebar");
            await using var _ = context;
            var after = page.Locator("#after");
            await WaitForTreeAsync(page, "#check");
            await FocusWhenEnabledAsync(page.GetByRole(AriaRole.Treeitem, new() { Name = "Readme.txt", Exact = true }));
            await SettleAsync(page);
            await FocusWhenEnabledAsync(after);

            // Act
            await page.Keyboard.PressAsync("Shift+Tab");

            // Assert — Documents, still the current node
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true })).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#current")).ToHaveTextAsync("Documents");
        }
    }

    public sealed class DataTreeOpen(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_the_named_folder_on_load_over_the_current_node_and_keep_it_closed_through_a_refresh(string runtime)
        {
            // Arrange — Documents named open, and Reports, inside it, current
            var (context, page) = await OpenAsync(host, runtime, "data-tree-open");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var documents = page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true });
            await Assertions.Expect(documents).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Pictures", Exact = true })).ToHaveAttributeAsync("aria-expanded", "false");

            // Act
            await page.GetByRole(AriaRole.Button, new() { Name = "Close Documents", Exact = true }).ClickAsync();
            await Assertions.Expect(documents).ToHaveAttributeAsync("aria-expanded", "false");
            await page.Locator("#refresh").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#refreshes")).ToHaveTextAsync("1");
            await Assertions.Expect(documents).ToHaveAttributeAsync("aria-expanded", "false");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true })).ToHaveCountAsync(0);
        }
    }

    public sealed class DataTreeHost(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_current_folder_the_open_folders_the_selection_and_the_view_as_the_host_resizes_and_stacks_its_sidebar(string runtime)
        {
            // Arrange — Documents opened and Reports chosen in the sidebar, the list shown and Q1.pdf selected in it
            var (context, page) = await OpenAsync(host, runtime, "data-tree-host");
            await using var _ = context;
            await WaitForDataViewAsync(page, "#check");
            await WaitForTreeAsync(page, "#check");
            await page.GetByRole(AriaRole.Button, new() { Name = "Open Documents", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true }).Locator(".forma-data-tree-node-name").ClickAsync();
            await Assertions.Expect(page.Locator("#current")).ToHaveTextAsync("Reports");
            await page.Locator("#switch").GetByRole(AriaRole.Button, new() { Name = "List", Exact = true }).ClickAsync();
            await page.Locator("#check [role=listitem]", new() { HasText = "Q1.pdf" }).Locator(".forma-data-list-item-name").ClickAsync();
            await Assertions.Expect(page.Locator("#footer .forma-data-view-status")).ToHaveTextAsync("1 selected");

            // Act — the sidebar widened from the keyboard once the bar is in the tab order, as the registration carrying its keys has
            // answered, then stacked above the content
            await Assertions.Expect(page.Locator("#splitter")).ToHaveAttributeAsync("tabindex", "0");
            await PressWhenEnabledAsync(page.Locator("#splitter"), "ArrowRight");
            await Assertions.Expect(page.Locator("#width")).ToHaveTextAsync("13");
            await page.Locator("#stack").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#arrangement")).ToHaveCSSAsync("flex-direction", "column");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Documents", Exact = true })).ToHaveAttributeAsync("aria-expanded", "true");
            await Assertions.Expect(page.GetByRole(AriaRole.Treeitem, new() { Name = "Reports", Exact = true })).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.Locator("#switch").GetByRole(AriaRole.Button, new() { Name = "List", Exact = true })).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(page.Locator("#check [role=listitem]", new() { HasText = "Q1.pdf" })).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.Locator("#content > #footer .forma-data-view-status")).ToHaveTextAsync("1 selected");
        }
    }

    public sealed class DataViewReturn(BrowserHost host)
    {
        // The name of the row holding the focus, and whether it stands wholly inside what shows of the box id names, the page where null.
        private const string ReadFocusedRow = """
            id => {
                const row = document.activeElement;
                const bounds = id ? document.getElementById(id).getBoundingClientRect() : { top: 0, bottom: window.innerHeight };
                const box = row.getBoundingClientRect();
                const isInView = box.top >= bounds.top - 0.5 && box.bottom <= bounds.bottom + 0.5;
                return `${row.getAttribute('data-name') ?? row.tagName}, ${isInView ? 'in view' : 'out of view'}`;
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_focus_to_the_row_a_reader_comes_back_to_on_its_page(string runtime)
        {
            // Arrange — the page asks for the fifteenth row, on the second page, as it opens
            var (context, page) = await OpenAsync(host, runtime, "data-view-return");
            await using var _ = context;
            await ReleaseScriptsAsync(page);

            // Act
            await Assertions.Expect(page.Locator("#paged-result")).ToHaveTextAsync("True");

            // Assert
            await WaitForFocusedRowAsync(page, "Row 15, in view", null);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_focus_to_a_row_scrolled_to_in_a_virtualizing_view(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-return");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            await Assertions.Expect(page.Locator("#paged-result")).ToHaveTextAsync("True");

            // Act — the hundred and fiftieth row, far below what the box shows
            await page.Locator("#return").ClickAsync();
            await Assertions.Expect(page.Locator("#scrolled-result")).ToHaveTextAsync("True");

            // Assert
            await WaitForFocusedRowAsync(page, "Row 150, in view", "box");
        }

        // Waits until the row holding the focus reads as expected, standing in view once it is scrolled there after the focus landed.
        private static Task WaitForFocusedRowAsync(IPage page, string expected, string? box)
            => WaitInPageAsync(page, $"([id, expected]) => ({ReadFocusedRow})(id) === expected", $"([id]) => `the focus stands on ${{({ReadFocusedRow})(id)}}`", new[] { box, expected }, $"The focus didn't stand on {expected}");
    }

    public sealed class DataViewPage(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_let_the_wheel_over_its_rows_scroll_the_page_it_grows_with(string runtime)
        {
            // Arrange — the pointer over a row of a view as tall as its rows
            var (context, page) = await OpenAsync(host, runtime, "data-view-page");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            await WaitForDataViewAsync(page, "#check");
            await page.Locator("#check tbody tr").Nth(2).HoverAsync();

            // Act
            await page.Mouse.WheelAsync(0, 300);

            // Assert
            await WaitInPageAsync(page, "() => window.scrollY > 0", "() => `the page stands at ${window.scrollY}, ${document.documentElement.scrollHeight - window.innerHeight} from its end`", null, "The wheel didn't scroll the page");
        }
    }

    public sealed class DataViewTabOrder(BrowserHost host)
    {
        // Where the menu an item's actions open stands on its way to taking keys: drawn, shown as a popover, and placed among the page's layers.
        private const string MenuState = """
            () => {
                const surface = [...document.querySelectorAll('[popover]')].find(popover => popover.querySelector('[role=menu]') !== null) ?? null;

                if (surface === null) {
                    return { isReached: false, description: 'no menu is drawn' };
                }

                if (!surface.matches(':popover-open')) {
                    return { isReached: false, description: 'their menu is drawn but not shown' };
                }

                return /^\d+$/.test(surface.dataset.formaLayer ?? '') ? { isReached: true } : { isReached: false, description: 'their menu is shown outside the page\'s layers' };
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_leave_two_hundred_items_after_one_item_s_controls_and_run_an_item_s_commands_from_the_keyboard_in_the_list(string runtime)
            => CheckAsync(runtime, "list", "ArrowDown");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_leave_two_hundred_items_after_one_item_s_controls_and_run_an_item_s_commands_from_the_keyboard_in_the_cards(string runtime)
            => CheckAsync(runtime, "cards", "ArrowRight");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_leave_two_hundred_items_after_one_item_s_controls_and_run_an_item_s_commands_from_the_keyboard_in_the_grid(string runtime)
            => CheckAsync(runtime, "grid", "ArrowDown");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_leave_two_hundred_items_after_one_item_s_controls_and_run_an_item_s_commands_from_the_keyboard_in_the_tree(string runtime)
            => CheckAsync(runtime, "tree", "ArrowDown");

        // Tab enters the view's items at the first and leaves the view after that item's Open button and its actions; the key moving on reaches
        // the second item, whose Open button Tab then reaches and Enter runs, and Shift+F10 on it opens its actions, whose Rename runs
        // and hands the focus back to the item.
        private async Task CheckAsync(string runtime, string view, string next)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-tab-order");
            await using var _ = context;
            var items = page.Locator($"#{view} [data-item-root]");
            await WaitForItemCountAsync(page, $"#{view} [data-item-root]", 200);
            await WaitForDataViewAsync(page, $"#{view}");

            if (view == "tree")
            {
                await WaitForTreeAsync(page, "#tree");
            }

            await WaitForItemActionsAsync(page, $"#{view} [data-item-root]", 2);
            await FocusWhenEnabledAsync(page.Locator($"#before-{view}"));

            // Act — into the view past the controls a view draws before its items, a grid's header, then through the first item's and out
            var first = await TabIntoItemsAsync(page);
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(items.Nth(0).GetByRole(AriaRole.Button, new() { Name = "Open Item 1", Exact = true })).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(items.Nth(0).GetByRole(AriaRole.Button, new() { Name = "Actions for Item 1", Exact = true })).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(page.Locator($"#after-{view}")).ToBeFocusedAsync();

            // Act — back in, on to the second item, its Open button run from the keyboard
            await page.Keyboard.PressAsync("Shift+Tab");
            await page.Keyboard.PressAsync("Shift+Tab");
            await page.Keyboard.PressAsync("Shift+Tab");
            await page.Keyboard.PressAsync(next);
            await WaitForFocusedItemAsync(page, "Item 2");
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(items.Nth(1).GetByRole(AriaRole.Button, new() { Name = "Open Item 2", Exact = true })).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Enter");
            await WaitForCommandAsync(page, "Opened Item 2");

            // Act — the second item's actions opened with Shift+F10 and its Rename run
            await page.Keyboard.PressAsync("Shift+Tab");
            await page.Keyboard.PressAsync("Shift+F10");
            await WaitForPageStateAsync(page, MenuState, null, "The second item's actions didn't open");
            await PressWhenEnabledAsync(page.GetByRole(AriaRole.Menu).GetByRole(AriaRole.Menuitem, new() { Name = "Rename", Exact = true }), "Enter");

            // Assert
            Assert.Equal("Item 1", first);
            await WaitForCommandAsync(page, "Renamed Item 2");
            await WaitForFocusedItemAsync(page, "Item 2");
        }

        // Presses Tab until the focus stands on an item, a view drawing a few controls of its own before them.
        private static async Task<string?> TabIntoItemsAsync(IPage page)
        {
            for (var press = 0; press < 4; press++)
            {
                await page.Keyboard.PressAsync("Tab");

                if (await FocusedItemAsync(page) is { } item)
                {
                    return item;
                }
            }

            return null;
        }

        // Read in the page, since an assertion that finds another text describes the whole page, eight hundred items here, and holds it from drawing the answer it waits for.
        private static Task WaitForCommandAsync(IPage page, string command)
            => WaitInPageAsync(page, "command => document.getElementById('result')?.textContent === command", "() => `the page's last command reads '${document.getElementById('result')?.textContent}'`", command, $"The command {command} didn't run");

        // Counted in the page for the same reason, an assertion that finds another count describing the whole page as it draws, for as long as
        // the page goes on drawing.
        private static Task WaitForItemCountAsync(IPage page, string selector, int count)
            => WaitForPageStateAsync(page, "([selector, count]) => { const drawn = document.querySelectorAll(selector).length; return { isReached: drawn === count, description: `${drawn} are drawn` }; }", new object[] { selector, count }, $"The page didn't draw {count} of {selector}");

        // An item's actions show they can open once their menu's keys are registered, neither disabled nor aria-disabled, which the view being
        // ready doesn't wait for, so the first items' are waited for before the keys that reach them, in the page and for as long as the page
        // goes on drawing.
        private static Task WaitForItemActionsAsync(IPage page, string selector, int count)
            => WaitForPageStateAsync(page, "([selector, count]) => { const items = [...document.querySelectorAll(selector)].slice(0, count); const ready = items.filter(item => item.querySelector('[data-item-actions]:enabled:not([aria-disabled=true])') !== null).length; return { isReached: items.length === count && ready === count, description: `${ready} of the first ${count} items' actions can open` }; }", new object[] { selector, count }, $"The first {count} items' actions in {selector} didn't show they can open");
    }

    public sealed class DataViewRemoval(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_hand_the_focus_to_the_item_after_one_a_command_in_its_menu_removed(string runtime)
            => CheckAsync(runtime, "Delete Now", confirms: false);

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_hand_the_focus_to_the_item_after_one_a_command_in_its_menu_removed_once_a_dialog_confirmed_it(string runtime)
            => CheckAsync(runtime, "Delete", confirms: true);

        // The third item's actions opened from the keyboard and the command run from them, the dialog's Delete confirming it where it asks.
        private async Task CheckAsync(string runtime, string command, bool confirms)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-removal");
            await using var _ = context;
            await WaitForDataViewAsync(page, "#grid");
            var actions = page.GetByRole(AriaRole.Button, new() { Name = "Actions for Item 3", Exact = true });
            await FocusWhenEnabledAsync(actions);
            await PressWhenEnabledAsync(actions, "Enter");
            var menu = page.GetByRole(AriaRole.Menu);
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));

            // The menu focuses its first item once it has opened, as a reader meets it, so the command is pressed after that focus lands
            // rather than racing it.
            await Assertions.Expect(menu.GetByRole(AriaRole.Menuitem).First).ToBeFocusedAsync();

            // Act
            await PressWhenEnabledAsync(menu.GetByRole(AriaRole.Menuitem, new() { Name = command, Exact = true }), "Enter");

            if (confirms)
            {
                await PressWhenEnabledAsync(page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }), "Enter");
            }

            // Assert — four items left, the focus on the item after the one removed
            await WaitInPageAsync(page, "() => document.getElementById('count')?.textContent === '4'", "() => `${document.getElementById('count')?.textContent} items are left`", null, "The item wasn't removed");
            await WaitForFocusedItemAsync(page, "Item 4");
        }
    }

    public sealed class DataViewItemFocus(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_focus_open_and_check_the_list_s_items_apart_from_their_selection(string runtime)
            => CheckAsync(runtime, "list", "ArrowDown");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_focus_open_and_check_the_cards_apart_from_their_selection(string runtime)
            => CheckAsync(runtime, "cards", "ArrowRight");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_focus_open_and_check_the_grid_s_rows_apart_from_their_selection(string runtime)
            => CheckAsync(runtime, "grid", "ArrowDown");

        // The name of the item the focus stands on, by its own element or its box, where the focus stands on neither a control nor outside.
        private const string FocusedItem = """
            () => {
                const focused = document.activeElement;
                const root = focused?.closest('[data-item-root]');
                return root && (focused === root || focused.matches('[data-row-key]')) ? root.getAttribute('data-name') : null;
            }
            """;

        // With no selection on, each item a press opens takes the pointer, Tab enters at the first item and leaves after it, the key moving
        // on focuses the next alone, and Enter and a press open; the selection mode's switch keeps the focus on its item, a key moves among
        // the boxes, Space checks one, Enter still opens and a press checks; and the switch back hands the focus to the item again.
        private async Task CheckAsync(string runtime, string view, string next)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-view-item-focus");
            await using var _ = context;
            var items = page.Locator($"#{view} [data-item-root]");
            var opened = page.Locator($"#opened-{view}");
            var selected = page.Locator($"#selected-{view}");
            await Assertions.Expect(items).ToHaveCountAsync(20);
            await WaitForDataViewAsync(page, $"#{view}");
            await Assertions.Expect(items.First).ToHaveCSSAsync("cursor", "pointer");
            await FocusWhenEnabledAsync(page.Locator($"#before-{view}"));

            // Act — in past whatever a view draws before its items, then out
            Assert.Equal("Row 1", await TabIntoItemsAsync(page));
            await page.Keyboard.PressAsync("Tab");
            await Assertions.Expect(page.Locator($"#after-{view}")).ToBeFocusedAsync();

            // Act — back in, on to the second item, opened from the keyboard, and the third opened by a press
            await page.Keyboard.PressAsync("Shift+Tab");
            await WaitForFocusedItemAsync(page, "Row 1");
            await page.Keyboard.PressAsync(next);
            await WaitForFocusedItemAsync(page, "Row 2");
            await SettleAsync(page);
            await Assertions.Expect(opened).ToHaveTextAsync(string.Empty);
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(opened).ToHaveTextAsync("Row 2");
            await items.Nth(2).GetByText("Row 3", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(opened).ToHaveTextAsync("Row 3");
            await WaitForFocusedItemAsync(page, "Row 3");
            await SettleAsync(page);
            await Assertions.Expect(selected).ToHaveTextAsync("0");

            // Act — the selection mode on, the focus staying on the third item's box and the items leaving the Tab sequence to their boxes,
            // then the fourth's checked from the keyboard and opened
            await page.Locator($"#select-{view}").ClickAsync();
            await Assertions.Expect(items.Nth(2).Locator("input[type=checkbox]")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator($"#{view} [data-item-root][tabindex]")).ToHaveCountAsync(0);
            await page.Keyboard.PressAsync(next);
            await WaitForFocusedItemAsync(page, "Row 4");
            await page.Keyboard.PressAsync("Space");
            await Assertions.Expect(selected).ToHaveTextAsync("1");
            await Assertions.Expect(items.Nth(3).Locator("input[type=checkbox]")).ToBeCheckedAsync();
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(opened).ToHaveTextAsync("Row 4");

            // Act — the selection mode off and on again, the focus staying on the fourth item, then the fifth checked by a press
            await page.Locator($"#select-{view}").ClickAsync();
            await Assertions.Expect(items.Nth(3)).ToBeFocusedAsync();
            await page.Locator($"#select-{view}").ClickAsync();
            await Assertions.Expect(items.Nth(3).Locator("input[type=checkbox]")).ToBeFocusedAsync();
            await items.Nth(4).GetByText("Row 5", new() { Exact = true }).ClickAsync();

            // Assert — the press checked the fifth, its box drawn checked, and opened nothing
            await Assertions.Expect(selected).ToHaveTextAsync("2");
            await Assertions.Expect(items.Nth(4).Locator("input[type=checkbox]")).ToBeCheckedAsync();
            await SettleAsync(page);
            await Assertions.Expect(opened).ToHaveTextAsync("Row 4");
        }

        // Presses Tab until the focus stands on an item, a view drawing a few controls of its own before them.
        private static async Task<string?> TabIntoItemsAsync(IPage page)
        {
            for (var press = 0; press < 4; press++)
            {
                await page.Keyboard.PressAsync("Tab");

                if (await page.EvaluateAsync<string?>(FocusedItem) is { } item)
                {
                    return item;
                }
            }

            return null;
        }

        private static Task WaitForFocusedItemAsync(IPage page, string name)
            => WaitInPageAsync(page, $"name => ({FocusedItem})() === name", DescribeFocus, name, $"The focus didn't come to {name}");
    }

    public sealed class DataListAppend(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_append_the_next_page_from_its_action_until_none_is_left(string runtime)
        {
            // Arrange — twelve items, five at a time
            var (context, page) = await OpenAsync(host, runtime, "data-list-append");
            await using var _ = context;
            var manual = page.Locator("#manual");
            var names = manual.Locator(".forma-data-list-item-name");
            await Assertions.Expect(names).ToHaveCountAsync(5);

            // Act
            await manual.Locator(".forma-data-view-more button").ClickAsync();
            await Assertions.Expect(names).ToHaveCountAsync(10);
            await manual.Locator(".forma-data-view-more button").ClickAsync();

            // Assert
            await Assertions.Expect(names).ToHaveCountAsync(12);
            await Assertions.Expect(manual.Locator(".forma-data-view-more")).ToBeHiddenAsync();
            await Assertions.Expect(manual.Locator(".forma-data-view-status")).ToHaveTextAsync("Showing 12 of 12");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_focus_on_from_its_action_to_the_first_item_each_page_brings(string runtime)
        {
            // Arrange — twelve items, five at a time, which take no focus of their own
            var (context, page) = await OpenAsync(host, runtime, "data-list-append");
            await using var _ = context;
            var manual = page.Locator("#manual");
            var action = manual.Locator(".forma-data-view-more button");
            await Assertions.Expect(manual.Locator(".forma-data-list-item-name")).ToHaveCountAsync(5);

            // Act — a page from the keyboard, then the last, which hides the action
            await FocusWhenEnabledAsync(action);
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(manual.Locator(".forma-data-list-item", new() { HasText = "Item 6" })).ToBeFocusedAsync();
            await FocusWhenEnabledAsync(action);
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await Assertions.Expect(manual.Locator(".forma-data-list-item", new() { HasText = "Item 11" })).ToBeFocusedAsync();
            await Assertions.Expect(manual.Locator(".forma-data-view-more")).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_name_its_action_by_the_label_it_shows(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-list-append");
            await using var _ = context;
            var manual = page.Locator("#manual");

            // Act
            var action = manual.GetByRole(AriaRole.Button, new() { Name = "Load More", Exact = true });

            // Assert
            await Assertions.Expect(action).ToHaveCountAsync(1);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_append_the_next_page_as_its_box_scrolls_to_the_end_of_its_items(string runtime)
        {
            // Arrange — sixty rows, ten at a time, in a box showing a few, its end watched and every page asked for answered
            var (context, page) = await OpenAsync(host, runtime, "data-list-append");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var names = page.Locator("#automatic tbody tr.forma-data-grid-row");
            var more = page.Locator("#automatic .forma-data-view-more");
            await WaitForObservationAsync(page, "#automatic .forma-data-view-more", "intersection");
            await Assertions.Expect(more.Locator("button")).Not.ToHaveAttributeAsync("aria-busy", "true");
            var shown = await names.CountAsync();

            // Act — the end of the items scrolled into view, through whichever box holds it
            await more.ScrollIntoViewIfNeededAsync();

            // Assert — a page at least, and more where the end of the items stays in view after it
            await Assertions.Expect(names.Nth(shown + 9)).ToBeAttachedAsync();
        }

        // The element the reading grid's rows scroll in, the nearest that scrolls of those holding its action.
        private const string ReadingScroller = "(() => { for (let node = document.querySelector('#reading .forma-data-view-more').parentElement; node; node = node.parentElement) { const overflow = getComputedStyle(node).overflowY; if ((overflow === 'auto' || overflow === 'scroll') && node.scrollHeight > node.clientHeight) { return node; } } return document.scrollingElement; })()";

        // Where the reading grid's rows stand scrolled, once the frames after a change have drawn them.
        private const string ReadingScroll = $"async () => {{ for (let frame = 0; frame < 2; frame++) {{ await new Promise(requestAnimationFrame); }} return {ReadingScroller}.scrollTop; }}";

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_rows_read_where_they_stand_as_its_action_brings_a_page(string runtime)
        {
            // Arrange — sixty rows, twenty-five at a time, the page scrolled to their end, the action reached from the keyboard
            var (context, page) = await OpenAsync(host, runtime, "data-list-append");
            await using var _ = context;
            var reading = page.Locator("#reading");
            var rows = reading.Locator("tbody tr.forma-data-grid-row");
            await Assertions.Expect(rows).ToHaveCountAsync(25);
            await page.EvaluateAsync($"() => {{ const scroller = {ReadingScroller}; scroller.scrollTop = scroller.scrollHeight; }}");
            var scrolled = await page.EvaluateAsync<double>(ReadingScroll);
            Assert.True(scrolled > 0, "The rows didn't scroll to their end.");
            await FocusWhenEnabledAsync(reading.Locator(".forma-data-view-more button"));

            // Act
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(rows).ToHaveCountAsync(50);

            // Assert
            Assert.Equal(scrolled, await page.EvaluateAsync<double>(ReadingScroll), 1);
        }
    }

    public sealed class DataSortMenu(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_sort_the_list_ascending_by_a_choice_that_opens_ascending(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-sort-menu");
            await using var _ = context;
            var names = page.Locator("#check .forma-data-list-item-name");
            await Assertions.Expect(names).ToHaveTextAsync(["Hammer", "Atlas", "Wrench"]);

            // Act
            await ChooseAsync(page, "name");

            // Assert
            await Assertions.Expect(names).ToHaveTextAsync(["Atlas", "Hammer", "Wrench"]);
            await Assertions.Expect(page.Locator("#check .forma-data-sort-menu-text")).ToHaveTextAsync("Name");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_sort_the_list_descending_by_a_choice_that_opens_descending(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "data-sort-menu");
            await using var _ = context;
            var names = page.Locator("#check .forma-data-list-item-name");
            await Assertions.Expect(names).ToHaveTextAsync(["Hammer", "Atlas", "Wrench"]);

            // Act
            await ChooseAsync(page, "price");

            // Assert
            await Assertions.Expect(names).ToHaveTextAsync(["Wrench", "Hammer", "Atlas"]);
        }

        // Opens the menu and chooses the sort it names, once the menu stands in the top layer.
        private static async Task ChooseAsync(IPage page, string sort)
        {
            var trigger = page.Locator("#check .forma-data-sort-menu");
            await trigger.ClickAsync();
            await Assertions.Expect(trigger).ToHaveAttributeAsync("aria-expanded", "true");
            var choice = page.Locator($"[data-sort={sort}]");
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = choice }));
            await choice.ClickAsync();
        }
    }
}
