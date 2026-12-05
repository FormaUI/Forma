namespace Forma.Blazor.Browser.Tests.Components;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The collections' interactions, in every runtime.</summary>
public sealed class CollectionsTests
{
    public sealed class SortableList(BrowserHost host)
    {
        private static readonly string[] ReorderedItems = ["Beta", "Alpha", "Gamma"];

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_its_first_item_down_by_its_handle_s_arrow_key(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "sortable-list");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var handle = page.Locator("#check .forma-sortable-list-handle").First;

            // Act — the handle takes its keys once it is enabled, as the reordering's script has attached
            await PressWhenEnabledAsync(handle, "ArrowDown");

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-sortable-list-content")).ToHaveTextAsync(ReorderedItems);
            await Assertions.Expect(page.Locator(".forma-sortable-list-container", new() { Has = page.Locator("#check") }).Locator(".forma-sortable-list-announcement")).ToContainTextAsync("Moved to position 2 of 3.");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Beta, Alpha, Gamma");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_its_first_item_below_the_second_by_a_drag_of_its_handle(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "sortable-list");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            await WaitForReorderingAsync(page, "#check");
            var items = page.Locator("#check .forma-sortable-list-item");

            // Act
            await DragAsync(page, page.Locator("#check .forma-sortable-list-handle").First, items.Nth(1));

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-sortable-list-content")).ToHaveTextAsync(ReorderedItems);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Beta, Alpha, Gamma");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_a_row_dragged_by_its_content_where_its_rows_are_dragged_whole(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "sortable-list");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            await WaitForReorderingAsync(page, "#rows");
            var rows = page.Locator("#rows .forma-sortable-list-item");

            // Act
            await DragAsync(page, page.Locator("#rows .forma-sortable-list-content").First, rows.Nth(1));

            // Assert
            await Assertions.Expect(page.Locator("#rows-result")).ToHaveTextAsync("Green, Red, Blue");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_move_only_a_nested_list_s_item_by_a_drag_of_its_handle(string runtime)
        {
            // Arrange — a list nested in the first section's item
            var (context, page) = await OpenAsync(host, runtime, "sortable-list");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            await WaitForReorderingAsync(page, "#sections");
            await WaitForReorderingAsync(page, "#fruit");
            var fruit = page.Locator("#fruit .forma-sortable-list-item");

            // Act
            await DragAsync(page, page.Locator("#fruit .forma-sortable-list-handle").First, fruit.Nth(1));

            // Assert
            await Assertions.Expect(page.Locator("#fruit-result")).ToHaveTextAsync("Pear, Apple");
            await Assertions.Expect(page.Locator("#sections-result")).ToHaveTextAsync("Fruit, Vegetables");
        }

        // A list's items take a drag once their handles are enabled, as the reordering's script has attached, a list whose rows are dragged
        // whole drawing handles too; its first item's handle stands ahead of any list nested in that item.
        private static Task WaitForReorderingAsync(IPage page, string selector)
            => Assertions.Expect(page.Locator($"{selector} .forma-sortable-list-handle").First).ToBeEnabledAsync();

        // A drag from the middle of what is held to the lower half of the item it lands after, each step of it shown before the next: the
        // held item dragging once the pointer moves, the item it lands after marked as the place it drops, and the drag over once let go.
        private static async Task DragAsync(IPage page, ILocator held, ILocator target)
        {
            var from = (await held.BoundingBoxAsync())!;
            var to = (await target.BoundingBoxAsync())!;
            var dragging = page.Locator(".forma-sortable-list-dragging");

            await page.Mouse.MoveAsync(from.X + (from.Width / 2), from.Y + (from.Height / 2));
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(from.X + (from.Width / 2), from.Y + (from.Height / 2) + 8);
            await Assertions.Expect(held.Locator("xpath=ancestor::li[contains(@class, 'forma-sortable-list-item')][1]")).ToContainClassAsync("forma-sortable-list-dragging");
            await page.Mouse.MoveAsync(to.X + (to.Width / 2), to.Y + (to.Height * 0.75f), new() { Steps = 8 });
            await Assertions.Expect(target).ToContainClassAsync("forma-sortable-list-drop-after");
            await page.Mouse.UpAsync();
            await Assertions.Expect(dragging).ToHaveCountAsync(0);
        }
    }

    public sealed class ItemRuns(BrowserHost host)
    {
        // The most items a run holds, which is the most siblings any one parent may hold in Blazor's logical tree.
        private const int MostSiblings = 192;

        // The most children any node under the element holds in the logical tree Blazor's browser renderer keeps beside the DOM, so a check
        // sees the parents its inserts walk; the renderer keeps a node's children as the one array it stores on the node under a symbol.
        private const string ReadMostLogicalChildren = """
            selector => {
                let most = 0;
                const visit = node => {
                    const children = Object.getOwnPropertySymbols(node).map(symbol => node[symbol]).find(Array.isArray);
                    if (children) {
                        most = Math.max(most, children.length);
                    }
                    for (const child of node.childNodes) {
                        visit(child);
                    }
                };
                visit(document.querySelector(selector));
                return most;
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_a_long_collection_a_run_at_a_time_and_give_the_reader_each_item_where_it_stood(string runtime)
        {
            // Arrange — a list, a grid and a tree each drawing a thousand items, and a menu whose host draws its thousand in runs
            var (context, page) = await OpenAsync(host, runtime, "item-runs");
            await using var _ = context;
            await WaitForDataViewAsync(page, "#list");
            await WaitForDataViewAsync(page, "#grid");
            await WaitForTreeAsync(page, "#tree");

            // Act
            await page.Locator("#menu").ClickAsync();
            var menu = page.GetByRole(AriaRole.Menu);
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = menu }));

            // Assert — no parent holds more than a run, and the items stand as one loop would draw them, each the reader's in its place
            var mostSiblings = new Dictionary<string, int>();

            foreach (var selector in (string[])["#list", "#grid", "#tree", "[popover]:has([role=menu])"])
            {
                mostSiblings[selector] = await page.EvaluateAsync<int>(ReadMostLogicalChildren, selector);
            }

            Assert.All(mostSiblings, entry => Assert.True(entry.Value is > 0 and <= MostSiblings, $"{entry.Key} holds {entry.Value} siblings in one parent"));
            await Assertions.Expect(page.Locator("#list .forma-data-list-flow > [role=listitem]")).ToHaveCountAsync(1000);
            await Assertions.Expect(page.Locator("#grid tbody > tr")).ToHaveCountAsync(1000);
            await Assertions.Expect(page.Locator("#tree [role=tree] > li")).ToHaveCountAsync(1000);
            await Assertions.Expect(menu.Locator(":scope > [role=menuitem]")).ToHaveCountAsync(1000);
            await Assertions.Expect(page.Locator("#list .forma-data-list-flow")).ToMatchAriaSnapshotAsync("""
                - list:
                  - listitem: Row 1
                  - listitem: Row 1000
                """);
            await Assertions.Expect(page.Locator("#grid tbody")).ToMatchAriaSnapshotAsync("""
                - rowgroup:
                  - row "Row 1"
                  - row "Row 1000"
                """);
            await Assertions.Expect(page.Locator("#tree [role=tree]")).ToMatchAriaSnapshotAsync("""
                - tree:
                  - treeitem "Row 1"
                  - treeitem "Row 1000"
                """);
            await Assertions.Expect(menu).ToMatchAriaSnapshotAsync("""
                - menu:
                  - menuitem "Item 1"
                  - menuitem "Item 1000"
                """);
        }
    }
}
