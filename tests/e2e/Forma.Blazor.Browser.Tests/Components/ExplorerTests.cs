namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

/// <summary>The explorer's interactions, in every runtime.</summary>
public sealed class ExplorerTests
{
    public sealed class Explorer(BrowserHost host)
    {
        private static readonly string[] RootItemNames = ["Covers", "Races", "cover.txt", "lap-times.txt"];

        private static readonly string[] RacesItemNames = ["lap-times.txt"];

        private static readonly string[] CoversItemNames = ["cover.txt"];

        // Each card's own tab index, as its element carries it, and its box's.
        private const string TabIndexes = """
            () => [...document.querySelectorAll('#check .forma-data-card')]
                .map(card => `${card.getAttribute('tabindex')} ${card.querySelector('input[type=checkbox]')?.tabIndex}`)
                .join(', ')
            """;

        // Records each folder the sidebar's tree marks chosen from now on, in the order it does, in the page's formaChosenFolders.
        private const string RecordChosenFolders = """
            () => {
                const sidebar = document.querySelector('#check .forma-explorer-sidebar');
                globalThis.formaChosenFolders = [];
                new MutationObserver(() => {
                    const chosen = sidebar.querySelector('[role=treeitem][aria-selected=true] .forma-data-tree-node-name')?.textContent.trim();

                    if (chosen && globalThis.formaChosenFolders.at(-1) !== chosen) {
                        globalThis.formaChosenFolders.push(chosen);
                    }
                }).observe(sidebar, { subtree: true, childList: true, attributes: true, attributeFilter: ['aria-selected'] });
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_every_item_and_only_the_open_folder_s_once_one_is_opened(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            var names = page.Locator("#check .forma-data-card-name");
            var sidebar = page.Locator("#check .forma-explorer-sidebar");
            var races = sidebar.Locator("[role=treeitem]", new() { HasText = "Races" });
            await Assertions.Expect(names).ToHaveTextAsync(RootItemNames);
            await Assertions.Expect(races).ToHaveAttributeAsync("aria-selected", "false");
            await ComponentChecks.WaitForTreeAsync(page, "#check");

            // Act
            await races.Locator(".forma-data-tree-node-name").ClickAsync();

            // Assert
            await Assertions.Expect(names).ToHaveTextAsync(RacesItemNames);
            await Assertions.Expect(races).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(sidebar.Locator("[role=treeitem]", new() { HasText = "All Media" })).ToHaveAttributeAsync("aria-selected", "false");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Races");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_leave_a_folder_clicked_while_its_tree_attaches_unopened_once_the_tree_takes_input(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late, so the tree stays disabled
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var names = page.Locator("#check .forma-data-card-name");
            var sidebar = page.Locator("#check .forma-explorer-sidebar");
            var races = sidebar.Locator("[role=treeitem]", new() { HasText = "Races" });
            await Assertions.Expect(names).ToHaveTextAsync(RootItemNames);
            await Assertions.Expect(sidebar.Locator("[role=tree]")).ToHaveAttributeAsync("aria-disabled", "true");
            await page.EvaluateAsync(RecordChosenFolders);

            // Act — Races clicked while the tree is disabled, then the registrations answered and the focus moved on to Covers by the
            // tree's own keys, which opens Covers
            await races.Locator(".forma-data-tree-node-name").ClickAsync(new() { Force = true });
            await InteropHold.ReleaseAsync(page);
            await ComponentChecks.WaitForTreeAsync(page, "#check");
            await ComponentChecks.FocusWhenEnabledAsync(sidebar.Locator("[role=treeitem]", new() { HasText = "All Media" }));
            await page.Keyboard.PressAsync("ArrowDown");

            // Assert — Covers opened, which the tree does after anything the click could have sent it, and Races was never chosen
            await Assertions.Expect(sidebar.Locator("[role=treeitem]", new() { HasText = "Covers" })).ToBeFocusedAsync();
            await Assertions.Expect(names).ToHaveTextAsync(CoversItemNames);
            Assert.DoesNotContain("Races", await page.EvaluateAsync<string[]>("() => globalThis.formaChosenFolders"));
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_review_a_picker_s_choices_from_two_folders_remove_one_and_choose_a_folder(string runtime)
        {
            // Arrange — in a picker of files and folders, a file chosen in Covers and one in Races, each entered from the sidebar
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            var picker = page.Locator("#picker");
            var sidebar = picker.Locator(".forma-explorer-sidebar");
            var names = picker.Locator(".forma-data-card-name");
            var chosen = page.Locator("#chosen");
            var review = picker.Locator(".forma-explorer-review-button");
            await Assertions.Expect(names).ToHaveTextAsync(RootItemNames);
            await ComponentChecks.WaitForTreeAsync(page, "#picker");
            await ComponentChecks.WaitForDataViewAsync(page, "#picker");
            await sidebar.Locator("[role=treeitem]", new() { HasText = "Covers" }).Locator(".forma-data-tree-node-name").ClickAsync();
            await Assertions.Expect(names).ToHaveTextAsync(CoversItemNames);
            await names.GetByText("cover.txt", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(chosen).ToHaveTextAsync("cover.txt");
            await sidebar.Locator("[role=treeitem]", new() { HasText = "Races" }).Locator(".forma-data-tree-node-name").ClickAsync();
            await Assertions.Expect(names).ToHaveTextAsync(RacesItemNames);
            await names.GetByText("lap-times.txt", new() { Exact = true }).ClickAsync();
            await Assertions.Expect(chosen).ToHaveTextAsync("cover.txt, lap-times.txt");

            // Act — the review opened on both, each with its folder, cover.txt removed from it, the review closed, and Races chosen
            await review.ClickAsync();
            await ComponentChecks.WaitForLayerAsync(picker.Locator("[popover]").Filter(new() { Has = page.Locator(".forma-explorer-review") }));
            var reviewed = picker.Locator(".forma-explorer-review-item");
            await Assertions.Expect(reviewed).ToHaveTextAsync([new Regex(@"cover\.txt\s*Covers"), new Regex(@"lap-times\.txt\s*Races")]);
            await picker.GetByRole(AriaRole.Button, new() { Name = "Remove cover.txt" }).ClickAsync();
            await Assertions.Expect(reviewed).ToHaveCountAsync(1);
            await Assertions.Expect(chosen).ToHaveTextAsync("lap-times.txt");
            await Assertions.Expect(review).ToHaveTextAsync("1 Selected");
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(review).ToBeFocusedAsync();
            await picker.GetByRole(AriaRole.Button, new() { Name = "Choose This Folder" }).ClickAsync();

            // Assert
            await Assertions.Expect(chosen).ToHaveTextAsync("Races, lap-times.txt");
            await Assertions.Expect(picker.Locator(".forma-explorer-choose-folder-button")).ToHaveAttributeAsync("aria-pressed", "true");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_every_item_again_once_all_media_is_chosen_in_its_sidebar(string runtime)
        {
            // Arrange — Races opened from the sidebar
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            var names = page.Locator("#check .forma-data-card-name");
            var sidebar = page.Locator("#check .forma-explorer-sidebar");
            var allMedia = sidebar.Locator("[role=treeitem]", new() { HasText = "All Media" });
            await ComponentChecks.WaitForTreeAsync(page, "#check");
            await sidebar.Locator("[role=treeitem]", new() { HasText = "Races" }).Locator(".forma-data-tree-node-name").ClickAsync();
            await Assertions.Expect(names).ToHaveTextAsync(RacesItemNames);

            // Act
            await allMedia.Locator(".forma-data-tree-node-name").ClickAsync();

            // Assert
            await Assertions.Expect(names).ToHaveTextAsync(RootItemNames);
            await Assertions.Expect(allMedia).ToHaveAttributeAsync("aria-selected", "true");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(string.Empty);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_host_a_file_dragged_onto_a_folder(string runtime)
        {
            // Arrange — the folder tree taking drops once its script routes them
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            ComponentChecks.SkipGestureInEarlyRun(page);
            await ComponentChecks.WaitForInputRouteAsync(page, "#check .forma-explorer-folder-tree", "explorer.drop");
            var file = page.Locator("#check .forma-data-card", new() { HasText = "cover.txt" });

            // Act
            await file.DragToAsync(page.Locator("#check .forma-explorer-sidebar [data-drop-key='races']"));

            // Assert
            await Assertions.Expect(page.Locator("#dropped")).ToHaveTextAsync("cover.txt to Races");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_host_a_file_dragged_onto_a_crumb(string runtime)
        {
            // Arrange — Races open, its trail taking drops once its script routes them
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            ComponentChecks.SkipGestureInEarlyRun(page);
            var names = page.Locator("#check .forma-data-card-name");
            await ComponentChecks.WaitForTreeAsync(page, "#check");
            await page.Locator("#check .forma-explorer-sidebar [role=treeitem]", new() { HasText = "Races" }).Locator(".forma-data-tree-node-name").ClickAsync();
            await Assertions.Expect(names).ToHaveTextAsync(RacesItemNames);
            await ComponentChecks.WaitForInputRouteAsync(page, "#check .forma-explorer-header-wide .forma-breadcrumb", "breadcrumb.drop");
            var file = page.Locator("#check .forma-data-card", new() { HasText = "lap-times.txt" });

            // Act
            await file.DragToAsync(page.Locator("#check .forma-explorer-header-wide .forma-breadcrumb [data-drop-key='0']"));

            // Assert
            await Assertions.Expect(page.Locator("#dropped")).ToHaveTextAsync("lap-times.txt to All Media");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_a_focused_thumbnail_and_check_thumbnails_in_its_selection_mode(string runtime)
        {
            // Arrange — the thumbnails holding one tab stop, on the first
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            var cards = page.Locator("#check .forma-data-card");
            var boxes = cards.Locator("input[type=checkbox]");
            var select = page.Locator("#check .forma-explorer-header-wide").GetByRole(AriaRole.Button, new() { Name = "Select" });
            await Assertions.Expect(cards).ToHaveCountAsync(RootItemNames.Length);
            await ComponentChecks.WaitForDataViewAsync(page, "#check");
            await Assertions.Expect(cards.Nth(0)).ToHaveAttributeAsync("tabindex", "0");
            await Assertions.Expect(page.Locator("#check .forma-data-card[tabindex='0']")).ToHaveCountAsync(1);
            await ComponentChecks.FocusWhenEnabledAsync(cards.Nth(0));

            // Act — the focus moved on to Races, which opens nothing and selects nothing
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(cards.Nth(1)).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(string.Empty);
            await Assertions.Expect(page.Locator("#check .forma-data-card[aria-selected=true]")).ToHaveCountAsync(0);

            // Act — the selection mode on, the tab stop staying with Races on its box and the cards leaving the Tab sequence, then Covers
            // checked by a press and Races by Space
            await select.ClickAsync();
            await Assertions.Expect(boxes).ToHaveCountAsync(RootItemNames.Length);
            await ComponentChecks.WaitInPageAsync(page, $"expected => ({TabIndexes})() === expected", $"() => `the cards' tab indexes and their boxes' read ${{({TabIndexes})()}}`", "null -1, null 0, null -1, null -1", "The cards didn't leave the Tab sequence to their boxes");
            await cards.Nth(0).Locator(".forma-data-card-name").ClickAsync();
            await Assertions.Expect(boxes.Nth(0)).ToBeCheckedAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(string.Empty);
            await page.Keyboard.PressAsync("ArrowRight");
            await Assertions.Expect(boxes.Nth(1)).ToBeFocusedAsync();
            await page.Keyboard.PressAsync("Space");
            await Assertions.Expect(boxes.Nth(1)).ToBeCheckedAsync();
            await page.Keyboard.PressAsync("Enter");

            // Assert — Enter opened Races
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Races");
            await Assertions.Expect(page.Locator("#check .forma-data-card-name")).ToHaveTextAsync(RacesItemNames);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_fold_its_header_into_one_row_on_a_narrow_page_and_unfold_it_on_a_wide_one(string runtime)
        {
            // Arrange — the header laid out for a wide page
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize!;
            var wide = page.Locator("#check .forma-explorer-header-wide");
            var compact = page.Locator("#check .forma-explorer-header-compact");
            await Assertions.Expect(compact).ToHaveCountAsync(0);
            await Assertions.Expect(wide).ToHaveCountAsync(1);

            // Act
            await page.SetViewportSizeAsync(360, viewport.Height);
            await Assertions.Expect(wide).ToHaveCountAsync(0);
            await Assertions.Expect(compact).ToHaveCountAsync(1);
            await page.SetViewportSizeAsync(viewport.Width, viewport.Height);

            // Assert
            await Assertions.Expect(compact).ToHaveCountAsync(0);
            await Assertions.Expect(wide).ToHaveCountAsync(1);
        }
    }

    public sealed class ExplorerKeyboard(BrowserHost host)
    {
        // The name of the content's item the focus stands on itself, where it stands on one.
        private const string FocusedItem = """
            () => {
                const focused = document.activeElement;
                const root = focused?.closest('#check .forma-explorer-content-backdrop [data-item-root]');
                return root && focused === root
                    ? root.querySelector('.forma-data-card-name, .forma-explorer-details-name-text, .forma-data-list-item-name')?.textContent?.trim() ?? null
                    : null;
            }
            """;

        // Whether the focus stands within one of the content's items.
        private const string IsWithinItems = "() => document.activeElement?.closest('#check .forma-explorer-content-backdrop [data-item-root]') != null";


        // How many of the items' actions are drawn, and how many of them stand in the Tab sequence.
        private const string DescribeGathering = """
            () => {
                const actions = [...document.querySelectorAll('#check .forma-explorer-content-backdrop [data-item-root] [data-item-actions]')];
                return `${actions.length} items' actions are drawn, ${actions.filter(action => action.tabIndex >= 0).length} of them in the Tab sequence`;
            }
            """;

        // What each of the content's freeze panes carries, and where its frozen edge stands.
        private const string DescribePanes = "() => [...document.querySelectorAll('#check .forma-explorer-content-backdrop .forma-freeze-pane')].map(pane => { const edge = pane.querySelector(':scope > .forma-freeze-pane-edge'); return `a pane carrying ${pane.className}, ${edge === null ? 'no frozen edge drawn' : edge.tabIndex >= 0 ? 'its frozen edge in the Tab sequence' : 'its frozen edge drawn out of the Tab sequence'}`; }).join('; ') || 'no freeze pane is drawn'";

        // Whether the selection behavior has gathered the controls of every one of the top level's four items but the one at the tab stop
        // out of the Tab sequence, which it does once a view's items are drawn.
        private const string IsGathered = """
            () => {
                const actions = [...document.querySelectorAll('#check .forma-explorer-content-backdrop [data-item-root] [data-item-actions]')];
                return actions.length === 4 && actions.filter(action => action.tabIndex >= 0).length === 1;
            }
            """;

        // Whether every freeze pane among the content has been measured, which tells whether it freezes columns.
        private const string IsMeasured = "() => [...document.querySelectorAll('#check .forma-explorer-content-backdrop .forma-freeze-pane')].every(pane => pane.classList.contains('is-measured'))";

        // Whether every freeze pane among the content that freezes columns has drawn its frozen edge and the edge stands in the Tab
        // sequence, a tab stop after the items, which it joins once its keys and its drag have answered; Tab passes over an edge drawn
        // before then, and Shift+Tab back would come to it once it has joined.
        private const string IsEdgeInTabSequence = "() => [...document.querySelectorAll('#check .forma-explorer-content-backdrop .forma-freeze-pane.has-frozen')].every(pane => (pane.querySelector(':scope > .forma-freeze-pane-edge')?.tabIndex ?? -1) >= 0)";

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_enter_and_leave_the_thumbnails_at_one_tab_stop_and_run_an_item_s_actions_and_open_it_from_the_keyboard(string runtime)
            => CheckAsync(runtime, "Thumbnails", "ArrowRight");

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_enter_and_leave_the_details_at_one_tab_stop_and_run_an_item_s_actions_and_open_it_from_the_keyboard(string runtime)
            => CheckAsync(runtime, "Details", "ArrowDown");

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public Task Should_enter_and_leave_the_list_at_one_tab_stop_and_run_an_item_s_actions_and_open_it_from_the_keyboard(string runtime)
            => CheckAsync(runtime, "List", "ArrowDown");

        // Tab from the sidebar's splitter enters the items at the first, Covers, then reaches its actions and leaves the items; back in, the
        // key moving on reaches Races, whose Rename, run from its actions opened with Shift+F10, asks for its new name and hands the focus
        // back to it once dismissed, and Enter then opens it.
        private async Task CheckAsync(string runtime, string view, string next)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer");
            await using var _ = context;
            var items = page.Locator("#check .forma-explorer-content-backdrop [data-item-root]");
            await ComponentChecks.WaitForDataViewAsync(page, "#check");
            var viewButton = page.Locator("#check .forma-explorer-header-wide").GetByRole(AriaRole.Button, new() { Name = view, Exact = true });
            await viewButton.ClickAsync();
            await Assertions.Expect(viewButton).ToHaveAttributeAsync("aria-pressed", "true");
            await ComponentChecks.WaitInPageAsync(page, IsGathered, DescribeGathering, null, "The items' actions didn't leave the Tab sequence");
            await ComponentChecks.WaitInPageAsync(page, IsMeasured, DescribePanes, null, "The content's freeze panes weren't measured");
            await ComponentChecks.WaitInPageAsync(page, IsEdgeInTabSequence, DescribePanes, null, "The content's freeze panes' frozen edges didn't join the Tab sequence");

            // The first item's actions take their keys once their trigger is ready, neither disabled nor aria-disabled, which it is once its
            // registration with the input router has answered.
            await Assertions.Expect(items.Nth(0).Locator("[data-item-actions]")).ToBeEnabledAsync();
            await ComponentChecks.FocusWhenEnabledAsync(page.Locator("#check .forma-explorer-splitter"));

            // Act — into the items past what the view draws before them, through the first item's actions and out
            var first = await TabIntoItemsAsync(page);
            await page.Keyboard.PressAsync("Tab");
            await ComponentChecks.ExpectFocusedAsync(page, items.Nth(0).Locator("[data-item-actions]"));
            await page.Keyboard.PressAsync("Tab");
            await ComponentChecks.SettleAsync(page);
            var isLeft = !await page.EvaluateAsync<bool>(IsWithinItems);

            // Act — back in, on to Races, its Rename run from its actions and dismissed
            await page.Keyboard.PressAsync("Shift+Tab");
            await ComponentChecks.ExpectFocusedAsync(page, items.Nth(0).Locator("[data-item-actions]"));
            await page.Keyboard.PressAsync("Shift+Tab");
            await WaitForFocusedItemAsync(page, "Covers");
            await page.Keyboard.PressAsync(next);
            await WaitForFocusedItemAsync(page, "Races");
            await page.Keyboard.PressAsync("Shift+F10");
            var menu = page.GetByRole(AriaRole.Menu);
            await ComponentChecks.WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));
            await ComponentChecks.PressWhenEnabledAsync(menu.GetByRole(AriaRole.Menuitem, new() { Name = "Rename", Exact = true }), "Enter");
            var rename = page.Locator("dialog:has(#forma-explorer-rename-input)");
            await ComponentChecks.WaitForLayerAsync(rename);
            await Assertions.Expect(rename.Locator("#forma-explorer-rename-input")).ToHaveValueAsync("Races");
            await page.Keyboard.PressAsync("Escape");
            await ComponentChecks.ExpectRemovedAsync(page, rename);
            await WaitForFocusedItemAsync(page, "Races");
            await page.Keyboard.PressAsync("Enter");

            // Assert
            Assert.Equal("Covers", first);
            Assert.True(isLeft);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Races");
        }

        // Presses Tab until the focus stands on an item, a view drawing a few controls of its own before them.
        private static async Task<string?> TabIntoItemsAsync(IPage page)
        {
            for (var press = 0; press < 12; press++)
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
            => ComponentChecks.WaitInPageAsync(page, $"name => ({FocusedItem})() === name", ComponentChecks.DescribeFocus, name, $"The focus didn't come to {name}");
    }

    public sealed class ExplorerLoading(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_what_its_store_answers_on_its_next_turn_without_a_refresh(string runtime)
        {
            // Act — the store's first answer arrives before the page has taken the explorer's first render in
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-loading");
            await using var _ = context;
            var explorer = page.Locator("#answered");

            // Assert
            await Assertions.Expect(explorer.Locator(".forma-data-card-name", new() { HasText = "first.svg" })).ToBeVisibleAsync();
            await Assertions.Expect(explorer.Locator(".forma-explorer-scroll")).ToHaveAttributeAsync("aria-busy", "false");
            await Assertions.Expect(explorer).Not.ToContainTextAsync("Loading media");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_what_its_store_held_answers_once_it_is_released(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-loading");
            await using var _ = context;
            var explorer = page.Locator("#held");
            await Assertions.Expect(explorer.Locator(".forma-explorer-scroll")).ToHaveAttributeAsync("aria-busy", "true");
            await Assertions.Expect(explorer).ToContainTextAsync("Loading media");

            // Act
            await page.Locator("#release").ClickAsync();

            // Assert
            await Assertions.Expect(explorer.Locator(".forma-data-card-name", new() { HasText = "first.svg" })).ToBeVisibleAsync();
            await Assertions.Expect(explorer.Locator(".forma-explorer-scroll")).ToHaveAttributeAsync("aria-busy", "false");
            await Assertions.Expect(explorer).Not.ToContainTextAsync("Loading media");
        }
    }

    public sealed class ExplorerDetails(BrowserHost host)
    {
        private static readonly string[] ByName = ["Archive", "alpha.txt", "beta.txt", "gamma.txt"];

        private static readonly string[] BySize = ["Archive", "beta.txt", "gamma.txt", "alpha.txt"];

        private static readonly string[] BySizeDescending = ["Archive", "alpha.txt", "gamma.txt", "beta.txt"];

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_sort_by_a_column_s_header_and_by_the_toolbar_s_menu_alike(string runtime)
        {
            // Arrange — the details sorted by name, the folder first
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-details");
            await using var _ = context;
            var names = page.Locator("#check .forma-explorer-details-name-text");
            var nameHeader = page.Locator("#check th.forma-explorer-column-name");
            var sizeHeader = page.Locator("#check th.forma-explorer-column-size");
            var sortLabel = page.Locator("#check .forma-explorer-header-wide .forma-explorer-sort-trigger-text");
            await ComponentChecks.WaitForDataViewAsync(page, "#check");
            await Assertions.Expect(names).ToHaveTextAsync(ByName);
            await Assertions.Expect(nameHeader).ToHaveAttributeAsync("aria-sort", "ascending");

            // Act — the size header pressed, then pressed again
            await sizeHeader.GetByRole(AriaRole.Button).ClickAsync();
            await Assertions.Expect(names).ToHaveTextAsync(BySize);
            await Assertions.Expect(sizeHeader).ToHaveAttributeAsync("aria-sort", "ascending");
            await Assertions.Expect(nameHeader).ToHaveAttributeAsync("aria-sort", "none");
            await Assertions.Expect(sortLabel).ToHaveTextAsync("Size");
            await sizeHeader.GetByRole(AriaRole.Button).ClickAsync();
            await Assertions.Expect(names).ToHaveTextAsync(BySizeDescending);
            await Assertions.Expect(sizeHeader).ToHaveAttributeAsync("aria-sort", "descending");

            // Act — Name chosen from the toolbar's sort menu
            await page.Locator("#check .forma-explorer-header-wide .forma-explorer-sort-trigger").ClickAsync();
            await page.Locator("[data-sort-field='Name']").ClickAsync();

            // Assert — the header follows the menu
            await Assertions.Expect(names).ToHaveTextAsync(ByName);
            await Assertions.Expect(nameHeader).ToHaveAttributeAsync("aria-sort", "ascending");
            await Assertions.Expect(sizeHeader).ToHaveAttributeAsync("aria-sort", "none");
            await Assertions.Expect(sortLabel).ToHaveTextAsync("Name");
        }
    }

    public sealed class ExplorerHeader(BrowserHost host)
    {
        // How far the header's rows reach past the header, which clips what it can't hold.
        private const string HeaderOverflow = "() => { const header = document.querySelector('#check .forma-explorer-header-backdrop'); return header.scrollHeight - header.clientHeight; }";

        // Whether the explorer's media overflow the list that scrolls them.
        private const string MediaOverflow = "() => { const scroll = document.querySelector('#check .forma-explorer-scroll'); return scroll !== null && scroll.scrollHeight > scroll.clientHeight; }";

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_header_whole_while_its_media_overflow_it_on_a_wide_page_and_a_narrow_one(string runtime)
        {
            // Arrange — the explorer held shorter than its media, on a wide page
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-header");
            await using var _ = context;
            var viewport = page.ViewportSize!;
            await ComponentChecks.WaitInPageAsync(page, MediaOverflow, "() => { const scroll = document.querySelector('#check .forma-explorer-scroll'); return scroll === null ? 'the explorer draws no list' : `its list holds ${scroll.scrollHeight}px in ${scroll.clientHeight}px`; }", null, "The explorer's media didn't overflow its list");
            var wide = await page.EvaluateAsync<double>(HeaderOverflow);

            // Act — the page as narrow as a phone, which folds the header into one row
            await page.SetViewportSizeAsync(390, viewport.Height);
            await Assertions.Expect(page.Locator("#check .forma-explorer-header-compact")).ToHaveCountAsync(1);
            await ComponentChecks.WaitInPageAsync(page, MediaOverflow, "() => { const scroll = document.querySelector('#check .forma-explorer-scroll'); return scroll === null ? 'the explorer draws no list' : `its list holds ${scroll.scrollHeight}px in ${scroll.clientHeight}px`; }", null, "The explorer's media didn't overflow its list");
            var narrow = await page.EvaluateAsync<double>(HeaderOverflow);

            // Assert
            Assert.Multiple(
                () => Assert.True(wide <= 1, $"The explorer's header clips {wide}px of its rows on a wide page."),
                () => Assert.True(narrow <= 1, $"The explorer's header clips {narrow}px of its row on a narrow page."));
        }
    }

    public sealed class ExplorerThumbnails(BrowserHost host)
    {
        // Whether every still has loaded.
        private const string Loaded = "() => [...document.querySelectorAll('img.forma-explorer-thumbnail, .forma-explorer-thumbnail-marked img')].every(image => image.complete && image.naturalWidth > 0)";

        // Whether every frame the page draws has decoded and every still has loaded.
        private const string Drawn = $"() => [...document.querySelectorAll('.forma-explorer-thumbnail-marked video')].every(video => video.readyState >= 2 && video.videoWidth > 0) && ({Loaded})()";

        // How far each video has decoded and each still has loaded.
        private const string DescribeMedia = "() => [...document.querySelectorAll('.forma-explorer-thumbnail-marked video, img.forma-explorer-thumbnail, .forma-explorer-thumbnail-marked img')].map(media => media.localName === 'video' ? `a video ready to ${media.readyState}, ${media.videoWidth}px wide` : `an image ${media.complete ? 'loaded' : 'loading'}, ${media.naturalWidth}px wide`).join('; ')";

        // Whether every video stands over its kind's glyph, which shows wherever the browser draws no frame.
        private const string OverGlyph = "() => [...document.querySelectorAll('.forma-explorer-thumbnail-marked video')].every(video => video.previousElementSibling?.matches('.forma-explorer-thumbnail-glyph') && video.previousElementSibling.firstElementChild !== null)";

        // What each of an explorer's thumbnails draws, by the item's name, a frame, a still or a glyph, and how far its mark stands
        // inside the thumbnail's end and bottom edges.
        private const string Thumbnails = """
            explorer => [...document.querySelectorAll(`#${explorer} .forma-data-card, #${explorer} tr.forma-data-grid-row`)].map(item => {
                const thumbnail = item.querySelector('.forma-explorer-thumbnail');
                const box = thumbnail.getBoundingClientRect();
                const mark = thumbnail.querySelector('.forma-explorer-thumbnail-mark')?.getBoundingClientRect();
                const name = item.querySelector('.forma-data-card-name, .forma-explorer-details-name-text').textContent.trim();
                const draws = thumbnail.querySelector('video') ? 'frame' : thumbnail.matches('img') || thumbnail.querySelector('img') ? 'still' : 'glyph';
                return mark ? `${name} ${draws}, marked ${Math.round(box.right - mark.right)} ${Math.round(box.bottom - mark.bottom)}` : `${name} ${draws}`;
            })
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_a_video_s_first_frame_and_the_stills_its_host_gives_each_marked_in_its_end_corner(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-thumbnails");
            await using var _ = context;

            // Act — WebKit's Windows build decodes a clip through the machine's own media decoders, which a Windows server can
            // lack, so there the frame is awaited no further than the video drawn over its glyph
            await Assertions.Expect(page.Locator(".forma-explorer-thumbnail-marked video")).ToHaveCountAsync(2);
            await ComponentChecks.WaitInPageAsync(page, runtime == "webkit" && OperatingSystem.IsWindows() ? Loaded : Drawn, DescribeMedia, null, "The thumbnails' frames and stills weren't drawn");
            var isOverGlyph = await page.EvaluateAsync<bool>(OverGlyph);
            var tiles = await page.EvaluateAsync<string[]>(Thumbnails, "thumbnails");
            var cells = await page.EvaluateAsync<string[]>(Thumbnails, "details");

            // Assert — a tile's mark stands just inside its corner, and a cell's fills it
            Assert.Multiple(
                () => Assert.True(isOverGlyph, "A video doesn't stand over its kind's glyph, so a frame the browser can't draw leaves the thumbnail empty."),
                () => Assert.Equal(
                    ["clip.mp4 frame, marked 4 4", "document.pdf still, marked 4 4", "picture.svg still", "still.mp4 still, marked 4 4", "unviewed.mp4 glyph"],
                    tiles),
                () => Assert.Equal(
                    ["clip.mp4 frame, marked 0 0", "document.pdf still, marked 0 0", "picture.svg still", "still.mp4 still, marked 0 0", "unviewed.mp4 glyph"],
                    cells));
        }
    }

    public sealed class ExplorerScroll(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_append_the_next_page_as_it_scrolls_to_its_end(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-scroll");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            var status = page.Locator("#check .forma-data-view-status");

            // The explorer loads its next page while its end lies within 200px of the list's, and how many pages that takes
            // depends on when its tiles reach their height, so the list is read once its end lies beyond that, no page loading.
            await ComponentChecks.WaitInPageAsync(
                page,
                "() => { const scroll = document.querySelector('#check .forma-explorer-scroll'); const more = scroll?.querySelector('.forma-data-view-more:not([hidden])'); return more !== null && more !== undefined && more.querySelector('[aria-busy=true]') === null && more.getBoundingClientRect().top - scroll.getBoundingClientRect().bottom > 200; }",
                "() => { const scroll = document.querySelector('#check .forma-explorer-scroll'); const more = scroll?.querySelector('.forma-data-view-more:not([hidden])'); return !more ? 'the list draws no more to load' : `its end stands ${more.getBoundingClientRect().top - scroll.getBoundingClientRect().bottom}px past the list's, ${more.querySelector('[aria-busy=true]') === null ? 'loading nothing' : 'loading a page'}`; }",
                null,
                "The explorer didn't stop loading pages with its end beyond the list's");
            await Assertions.Expect(status).Not.ToHaveTextAsync("Showing 12 of 12");

            // Act — the list scrolled to its end once each page has arrived, until the last has
            var scrolled = await ScrollToEndPageByPageAsync(page, "() => { const scroll = document.querySelector('#check .forma-explorer-scroll'); scroll.scrollTop = scroll.scrollHeight; return scroll.scrollTop; }", "Showing 12 of 12");
            var kept = await page.EvaluateAsync<double>("() => document.querySelector('#check .forma-explorer-scroll').scrollTop");

            // Assert — the last page arrives below the items the reader scrolled to, which stay where they stood
            await Assertions.Expect(status).ToHaveTextAsync("Showing 12 of 12");
            await Assertions.Expect(page.Locator("#check .forma-data-card-name")).ToHaveCountAsync(12);
            Assert.True(Math.Abs(kept - scrolled) <= 1, $"The list moved from {scrolled}px to {kept}px as its last page arrived.");
        }
    }

    // Scrolls the explorer to its end, then waits until the page it loads arrives, which changes its status, again and again until its
    // status reads the last page's, and answers where its last scroll left what it scrolls.
    private static async Task<double> ScrollToEndPageByPageAsync(IPage page, string scrollToEnd, string last)
    {
        var status = page.Locator("#check .forma-data-view-status");
        var scrolled = 0d;

        for (var shown = (await status.TextContentAsync())?.Trim(); shown != last; shown = (await status.TextContentAsync())?.Trim())
        {
            scrolled = await page.EvaluateAsync<double>(scrollToEnd);
            await ComponentChecks.WaitInPageAsync(
                page,
                "shown => { const now = document.querySelector('#check .forma-data-view-status')?.textContent.trim(); return now !== shown && document.querySelector('#check .forma-data-view-more [aria-busy=true]') === null; }",
                "() => `its status reads '${document.querySelector('#check .forma-data-view-status')?.textContent.trim()}', ${document.querySelector('#check .forma-data-view-more [aria-busy=true]') === null ? 'loading nothing' : 'loading a page'}`",
                shown,
                $"The explorer, scrolled to its end at '{shown}', didn't load its next page");
        }

        return scrolled;
    }

    public sealed class ExplorerPage(BrowserHost host)
    {
        // Scrolls an item's actions button until its top stands just inside the stuck header's bottom edge, and names what stands
        // there over the header, which an item passing beneath it must not; reading where the button stands lays out the page as
        // scrolled, the stuck header among it, which CSS alone holds.
        private const string ReadOverHeader = """
            () => {
                const header = document.querySelector('#check .forma-explorer-header-backdrop');
                const actions = document.querySelectorAll('#check .forma-explorer-card-actions button')[4];
                const height = header.getBoundingClientRect().height;
                window.scrollTo({ top: actions.getBoundingClientRect().top + scrollY - height + 6, behavior: 'instant' });
                const button = actions.getBoundingClientRect();
                const element = document.elementFromPoint(button.left + (button.width / 2), header.getBoundingClientRect().bottom - 3);
                return element === null || header.contains(element) ? [] : [`${element.localName}.${[...element.classList].join('.')}`];
            }
            """;

        // How the explorer stands in the page: how far its media overflow the list inside it, how far the page scrolls past its
        // viewport, where its header stands in the viewport, and how far the page is scrolled.
        private const string ReadPlacement = """
            () => {
                const explorer = document.getElementById('check');
                const scroll = explorer.querySelector('.forma-explorer-scroll');
                return [
                    scroll.scrollHeight - scroll.clientHeight,
                    document.scrollingElement.scrollHeight - window.innerHeight,
                    explorer.querySelector('.forma-explorer-header-backdrop').getBoundingClientRect().top,
                    window.scrollY,
                ];
            }
            """;

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_its_items_in_the_page_on_a_phone_appending_each_page_as_the_page_nears_its_end_beneath_a_header_kept_in_view(string runtime)
        {
            // Arrange
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-page");
            await using var _ = context;
            await ComponentChecks.ReleaseScriptsAsync(page);
            await page.SetViewportSizeAsync(360, 640);
            var status = page.Locator("#check .forma-data-view-status");

            // The explorer loads its next page while its end lies within 200px of the viewport's, so the list is read once its end
            // lies beyond that, no page loading
            await ComponentChecks.WaitInPageAsync(
                page,
                "() => { const more = document.querySelector('#check .forma-data-view-more:not([hidden])'); return more !== null && more.querySelector('[aria-busy=true]') === null && more.getBoundingClientRect().top - window.innerHeight > 200; }",
                "() => { const more = document.querySelector('#check .forma-data-view-more:not([hidden])'); return !more ? 'the list draws no more to load' : `its end stands ${more.getBoundingClientRect().top - window.innerHeight}px past the viewport's, ${more.querySelector('[aria-busy=true]') === null ? 'loading nothing' : 'loading a page'}`; }",
                null,
                "The explorer didn't stop loading pages with its end beyond the viewport's");
            await Assertions.Expect(status).Not.ToHaveTextAsync("Showing 200 of 200");
            var before = await page.EvaluateAsync<double[]>(ReadPlacement);

            // Act — the page scrolled to its end once each page has arrived, until the last has
            var scrolled = await ScrollToEndPageByPageAsync(page, "() => { window.scrollTo({ top: document.scrollingElement.scrollHeight, behavior: 'instant' }); return window.scrollY; }", "Showing 200 of 200");
            var after = await page.EvaluateAsync<double[]>(ReadPlacement);
            var overHeader = await page.EvaluateAsync<string[]>(ReadOverHeader);

            // Assert — the page scrolls the items, not the explorer, the last page arrives below the items the reader scrolled to, which
            // stay where they stood, and the header stands at the viewport's top once the page has scrolled past it
            Assert.Multiple(
                () => Assert.True(before[0] <= 1 && after[0] <= 1, $"The explorer's media scroll {before[0]}px and then {after[0]}px inside it."),
                () => Assert.True(before[1] > 640, $"The page scrolls {before[1]}px past its viewport on its first page."),
                () => Assert.True(Math.Abs(after[3] - scrolled) <= 1, $"The page moved from {scrolled}px to {after[3]}px as its last page arrived."),
                () => Assert.True(Math.Abs(after[2]) <= 1, $"The explorer's header stands {after[2]}px from the viewport's top."),
                () => Assert.True(overHeader.Length == 0, $"Standing over the header's bottom edge: {string.Join(", ", overHeader)}"));
            await Assertions.Expect(page.Locator("#check .forma-data-card-name")).ToHaveCountAsync(200);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_let_the_wheel_over_its_items_scroll_the_page_on_a_phone(string runtime)
        {
            // Arrange — the pointer over an item of the explorer flowing in a phone's page
            var (context, page) = await ComponentChecks.OpenAsync(host, runtime, "explorer-page");
            await using var _ = context;
            ComponentChecks.SkipGestureInEarlyRun(page);
            await page.SetViewportSizeAsync(360, 640);
            await ComponentChecks.WaitForDataViewAsync(page, "#check");
            await page.Locator("#check .forma-data-card-name").First.HoverAsync();

            // Act
            await page.Mouse.WheelAsync(0, 300);

            // Assert
            await ComponentChecks.WaitInPageAsync(page, "() => window.scrollY > 0", "() => `the page stands at ${window.scrollY}, ${document.documentElement.scrollHeight - window.innerHeight} from its end`", null, "The wheel didn't scroll the page");
        }
    }
}
