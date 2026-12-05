namespace Forma.Blazor.Browser.Tests.Components;

using System.Globalization;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The input scope's, the host's routes', the page title's and the page head's interactions, each in every runtime that renders it.</summary>
public sealed class InteractionTests
{
    public sealed class InputScope(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_route_the_key_pressed_inside_it_to_its_action(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "input-scope");
            await using var _ = context;
            var inside = page.Locator("#inside");
            await WaitForInputRouteAsync(page, "#scope", "check.next");
            await WaitForInputRouteAsync(page, "#scope", "check.end");

            // Act — Enter last, an action no earlier press makes, so the actions read in full only once every press was answered
            await PressWhenEnabledAsync(page.Locator("#outside"), "ArrowDown");
            await PressWhenEnabledAsync(inside, "ArrowDown");
            await PressWhenEnabledAsync(inside, "ArrowUp");
            await PressWhenEnabledAsync(inside, "ArrowDown");
            await PressWhenEnabledAsync(inside, "Enter");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check.next check.next check.end");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_route_the_keys_pressed_before_its_registration_answered_once_it_has(string runtime)
        {
            // Arrange — the scope's registration held in the page, as a busy page answers it late
            var (context, page) = await OpenAsync(host, runtime, "input-scope", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var inside = page.Locator("#inside");
            var result = page.Locator("#result");

            // Act — two keys while the registration waits, which the router holds, then the registration's release
            await PressWhenEnabledAsync(inside, "ArrowDown");
            await PressWhenEnabledAsync(inside, "Enter");
            await MakeRoundTripAsync(page);
            await Assertions.Expect(result).ToHaveTextAsync(string.Empty);
            await InteropHold.ReleaseAsync(page);

            // Assert — both keys routed, in their order
            await Assertions.Expect(result).ToHaveTextAsync("check.next check.end");
        }
    }

    public sealed class HostRoute(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_perform_the_host_s_own_shortcut_through_the_host_s_handler(string runtime)
        {
            // Arrange — the host's routes configured, as the first scope on the page does
            var (context, page) = await OpenAsync(host, runtime, "host-route");
            await using var _ = context;
            await WaitForInputRouteAsync(page, "html", "check.host");
            await FocusWhenEnabledAsync(page.Locator("#inside"));

            // Act
            await page.Keyboard.PressAsync("F2");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check.host");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_perform_the_host_s_own_shortcut_on_a_page_where_no_component_registers_with_the_router(string runtime)
        {
            // Arrange — the host's routes configured as the page's one Forma component first renders
            var (context, page) = await OpenAsync(host, runtime, "host-route-without-scope");
            await using var _ = context;
            await WaitForInputRouteAsync(page, "html", "check.host");
            await FocusWhenEnabledAsync(page.Locator("#anywhere"));

            // Act
            await page.Keyboard.PressAsync("F2");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check.host");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_perform_the_host_s_own_shortcut_pressed_as_the_page_shows_interactive(string runtime)
        {
            // Arrange — every call .NET makes once the page shows interactive held in the page, as a slow connection delivers it late
            var (context, page) = await OpenAsync(host, runtime, "host-route-without-scope", InteropHold.InstallOnceInteractiveAsync);
            await using var _ = context;
            await FocusWhenEnabledAsync(page.Locator("#anywhere"));

            // Act — the shortcut pressed while those calls wait, answered by the runtime, then their release
            await page.Keyboard.PressAsync("F2");
            await MakeRoundTripAsync(page);
            await InteropHold.ReleaseAsync(page);

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check.host");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_step_a_frame_by_the_key_the_host_binds_to_its_action_in_place_of_the_one_it_removes(string runtime)
        {
            // Arrange — a frame pulled back within the viewport by its script, whose step to the left the host binds to H in place of the arrow
            var (context, page) = await OpenAsync(host, runtime, "frame");
            await using var _ = context;
            await ReleaseScriptsAsync(page);
            var viewport = page.ViewportSize!;
            var dragRegion = page.Locator("#frame .forma-frame-drag-region");
            var result = page.Locator("#result");
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 320));
            await Assertions.Expect(dragRegion).ToHaveAttributeAsync("tabindex", "0");
            await WaitForInputRouteAsync(page, "#frame", "frame.move-left");

            // Act — the arrow the host removed, whose step the frame's box would show as the key is handled, then H
            await PressWhenEnabledAsync(dragRegion, "ArrowLeft");
            var leftAfterArrow = await page.Locator("#frame").EvaluateAsync<double>("frame => frame.getBoundingClientRect().left");
            await PressWhenEnabledAsync(dragRegion, "h");

            // Assert — the arrow left the frame where it stood and H stepped it to the left, its drag region naming the keys in force
            Assert.Equal(viewport.Width - 320, leftAfterArrow);
            await Assertions.Expect(result).ToHaveTextAsync(FormatPlacement(viewport.Width - 336));
            await Assertions.Expect(dragRegion).ToHaveAttributeAsync("aria-keyshortcuts", "ArrowUp ArrowDown H ArrowRight Shift+ArrowUp Shift+ArrowDown Shift+ArrowLeft Shift+ArrowRight");
            await Assertions.Expect(dragRegion).ToHaveAttributeAsync("aria-label", "Move Inspector with ArrowUp, ArrowDown, H, ArrowRight; resize it with Shift+ArrowUp, Shift+ArrowDown, Shift+ArrowLeft, Shift+ArrowRight");
        }

        // The frame check page's placement of its frame at the left given, at its first top and size.
        private static string FormatPlacement(int left)
            => string.Create(CultureInfo.InvariantCulture, $"{left},96,320,192");
    }

    public sealed class PageTitle(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_head_the_page_with_the_title_its_action_renames(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "page-title");
            await using var _ = context;
            var pageTitle = page.Locator("#page-title");
            var heading = pageTitle.GetByRole(AriaRole.Heading, new() { Level = 1 });
            await Assertions.Expect(heading).ToHaveTextAsync("Orders");
            await Assertions.Expect(pageTitle.GetByRole(AriaRole.Link, new() { Name = "Store", Exact = true })).ToBeVisibleAsync();

            // Act
            await pageTitle.GetByRole(AriaRole.Button, new() { Name = "Rename", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(heading).ToHaveTextAsync("Invoices");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Invoices");
        }
    }

    public sealed class PageHead(BrowserHost host)
    {
        // The title the components host's head gives a page that sets none.
        private const string HostTitle = "Forma Component Checks";

        /// <summary>The runtimes a Web App renders a page in: static rendering, the Server, WebAssembly, and Auto on the Server and on WebAssembly.</summary>
        public static TheoryData<string> WebAppRuntimes { get; } = [.. ((string[])["static", "server", "webassembly", "auto-server", "auto-webassembly"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

        /// <summary>The runtimes a Web App renders a page in interactively.</summary>
        public static TheoryData<string> InteractiveRuntimes { get; } = [.. ((string[])["server", "webassembly", "auto-server", "auto-webassembly"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

        [Theory]
        [MemberData(nameof(WebAppRuntimes))]
        public async Task Should_title_the_document_with_the_page_s_own_title_alone_and_with_the_host_s_where_a_page_sets_none(string runtime)
        {
            // Arrange — a page that sets its own title
            var (context, page) = await OpenInWebAppAsync(host, runtime, "page-title");
            await using var _ = context;
            var titles = page.Locator("title");
            await Assertions.Expect(page).ToHaveTitleAsync($"Orders · {HostTitle}");
            await Assertions.Expect(titles).ToHaveCountAsync(1);

            // Act — a navigation to a page that sets none
            await page.EvaluateAsync("path => Blazor.navigateTo(path)", $"{SegmentOf(runtime)}/field");
            await Assertions.Expect(page.Locator("#name")).ToBeVisibleAsync();

            // Assert
            await Assertions.Expect(page).ToHaveTitleAsync(HostTitle);
            await Assertions.Expect(titles).ToHaveCountAsync(1);
        }

        [Theory]
        [MemberData(nameof(InteractiveRuntimes))]
        public async Task Should_title_the_document_with_the_page_s_title_as_the_page_changes_it(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "page-title");
            await using var _ = context;
            await Assertions.Expect(page).ToHaveTitleAsync($"Orders · {HostTitle}");

            // Act
            await page.Locator("#rename").ClickAsync();

            // Assert
            await Assertions.Expect(page).ToHaveTitleAsync($"Invoices · {HostTitle}");
            await Assertions.Expect(page.Locator("title")).ToHaveCountAsync(1);
        }

        // Opens the check page at the path in the runtime; under static rendering, the page has no runtime to wait for, and closes with
        // its context where it fails to open.
        private static async Task<(IBrowserContext Context, IPage Page)> OpenInWebAppAsync(BrowserHost host, string runtime, string path)
        {
            if (runtime != "static")
            {
                return await OpenAsync(host, runtime, path);
            }

            var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());

            try
            {
                await PageNavigations.GotoAsync(page, $"static/{path}");

                return (context, page);
            }
            catch (Exception exception)
            {
                await CheckLifetime.EndAfterFailureAsync(() => context.CloseAsync(), exception);

                throw;
            }
        }

        // The address segment that names the runtime, which Auto's two runtimes share.
        private static string SegmentOf(string runtime)
            => runtime.StartsWith("auto-", StringComparison.Ordinal) ? "auto" : runtime;
    }
}
