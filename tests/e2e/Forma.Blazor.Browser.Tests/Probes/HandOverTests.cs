namespace Forma.Blazor.Browser.Tests.Probes;

/// <summary>The static rendering plan's probes of what an interactive root's first interactive render does to what its prerender drew.</summary>
public sealed partial class HandOverTests
{
    /// <summary>Each runtime a prerendered page turns interactive in, in Chromium and in WebKit: the Server, WebAssembly, Auto on a first visit, which runs on the Server, and once WebAssembly has downloaded, which runs there.</summary>
    public static TheoryData<string> PrerenderedRuntimes { get; } = [.. ((string[])["server", "webassembly", "auto-server", "auto-webassembly", "webkit-server", "webkit-webassembly", "webkit-auto-server", "webkit-auto-webassembly"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    // Reads what the first interactive render left of what the page's script marked as the prerender parsed, the field's listener heard
    // through an input raised on the field the page holds now.
    private const string ReadHandOver = """
        () => {
            const probe = window.probeHandOver;
            const section = document.getElementById('probe-hand-over');
            const field = document.getElementById('probe-hand-over-field');
            const heardBefore = probe.heardInputs;
            field.dispatchEvent(new Event('input', { bubbles: true }));
            return [
                `script runs ${window.probeHandOverRuns}`,
                `section ${section === probe.section ? 'kept' : 'replaced'}`,
                `field ${field === probe.field ? 'kept' : 'replaced'}`,
                `prerendered field ${probe.field.isConnected ? 'connected' : 'disconnected'}`,
                `attribute ${field.hasAttribute('data-probe-written') ? 'kept' : 'gone'}`,
                `listener ${probe.heardInputs > heardBefore ? 'heard' : 'deaf'}`,
                `value ${field.value}`,
            ].join(', ');
        }
        """;

    /// <summary>Opens <paramref name="path"/> in <paramref name="runtime"/> with the runtime's start held, so what the check does first happens to the prerender alone, and answers the release of the start.</summary>
    /// <param name="host">The published hosts.</param>
    /// <param name="runtime">A row of <see cref="PrerenderedRuntimes"/>.</param>
    /// <param name="path">The probe page's address after its runtime.</param>
    /// <returns>The page, the context that owns it, the renderer the page turns interactive on, and the release of its start.</returns>
    internal static async Task<(IBrowserContext Context, IPage Page, string Renderer, Action Start)> OpenHeldAsync(BrowserHost host, string runtime, string path)
    {
        var isWebKit = runtime.StartsWith("webkit-", StringComparison.Ordinal);
        var (mode, renderer) = (isWebKit ? runtime["webkit-".Length..] : runtime) switch
        {
            "server" => ("server", "Server"),
            "webassembly" => ("webassembly", "WebAssembly"),
            "auto-server" => ("auto", "Server"),
            "auto-webassembly" => ("auto", "WebAssembly"),
            _ => throw new ArgumentOutOfRangeException(nameof(runtime), runtime, "The runtime is a row of the prerendered runtimes."),
        };
        var address = await host.GetComponentsAddressAsync();
        var (context, page) = isWebKit ? await host.OpenWebKitPageAsync(address) : await host.OpenPageAsync(address);
        try
        {
            // Auto runs on WebAssembly once its resources downloaded, so a first visit on the Server downloads them.
            if (renderer == "WebAssembly" && mode == "auto")
            {
                var downloads = new FrameworkDownloads(page);
                await PageNavigations.GotoAsync(page, $"{mode}/{path}", new() { WaitUntil = WaitUntilState.DOMContentLoaded });
                await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Server True");
                await downloads.StopOnceDownloadedAsync();
            }

            // Blazor's script is held, and with it the parser at the body's end, so the prerendered page stands parsed with no runtime.
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await page.RouteAsync("**/_framework/blazor.web*.js*", async route =>
            {
                await started.Task;
                await route.ContinueAsync();
            });
            await PageNavigations.GotoAsync(page, $"{mode}/{path}", new() { WaitUntil = WaitUntilState.Commit });

            return (context, page, renderer, () => started.TrySetResult());
        }
        catch (Exception exception)
        {
            await CheckLifetime.EndAfterFailureAsync(() => context.CloseAsync(), exception);

            throw;
        }
    }

    /// <summary>P1: whether the first interactive render replaces the prerendered elements of an interactive root, and what a script wrote, held and the reader typed survives it.</summary>
    public sealed class FirstInteractiveRender(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(PrerenderedRuntimes), MemberType = typeof(HandOverTests))]
        public async Task Should_replace_the_prerendered_elements_with_what_a_script_wrote_held_and_the_reader_typed(string runtime)
        {
            // Arrange — the prerendered field marked by the page's script and typed into, the runtime not yet started
            var (context, page, renderer, start) = await OpenHeldAsync(host, runtime, "probe-hand-over");
            await using var _ = context;
            await ComponentChecks.WaitInPageAsync(page, "() => window.probeHandOver !== undefined", "() => document.readyState", null, "the hand-over probe's script marking the prerendered field");
            var field = page.Locator("#probe-hand-over-field");
            await field.FillAsync("Typed");
            var prerendered = await page.EvaluateAsync<string>(ReadHandOver);

            // Act
            start();
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync($"{renderer} True");

            // The script element the interactive render inserts runs once it loads.
            await ComponentChecks.WaitInPageAsync(page, "() => window.probeHandOverRuns === 2", "() => `the script ran ${window.probeHandOverRuns} times`", null, "the hand-over probe's script running again");

            // Assert
            var interactive = await page.EvaluateAsync<string>(ReadHandOver);
            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: prerendered: {prerendered}; interactive: {interactive}");
            Assert.Multiple(
                () => Assert.Equal("script runs 1, section kept, field kept, prerendered field connected, attribute kept, listener heard, value Typed", prerendered),
                () => Assert.Equal("script runs 2, section replaced, field replaced, prerendered field disconnected, attribute gone, listener deaf, value Rendered", interactive));
        }
    }

    /// <summary>P8: whether an interactive owner hides and shows a popover the browser opened through popovertarget, on the same element, its input router scope taking over.</summary>
    public sealed class PopoverInPlace(BrowserHost host)
    {
        // Reads the popover the page holds against the one the prerender drew, and what its owner reports and the input router holds for it.
        private const string ReadPopover = """
            () => {
                const prerendered = window.probePopoverHandOver.popover;
                const popover = document.getElementById('probe-popover');
                const scope = window.formaInputRouter?.describe(popover) ?? null;
                return [
                    `script runs ${window.probePopoverHandOverRuns}`,
                    `popover ${popover === prerendered ? 'kept' : 'replaced'}`,
                    `trigger ${document.getElementById('probe-popover-trigger') === window.probePopoverHandOver.trigger ? 'kept' : 'replaced'}`,
                    `prerendered popover ${prerendered.isConnected ? 'connected' : 'disconnected'}`,
                    popover.matches(':popover-open') ? 'open' : 'closed',
                    `owner ${document.getElementById('probe-popover-state').textContent}`,
                    `content ${popover.querySelector('p') === null ? 'absent' : 'drawn'}`,
                    scope === null ? 'no scope' : 'scope',
                ].join(', ');
            }
            """;

        [Theory]
        [MemberData(nameof(PrerenderedRuntimes), MemberType = typeof(HandOverTests))]
        public async Task Should_replace_the_popover_the_browser_opened_and_share_the_new_trigger_with_its_owner(string runtime)
        {
            // Arrange — the prerendered popover opened by its trigger through popovertarget, the runtime not yet started
            var (context, page, renderer, start) = await OpenHeldAsync(host, runtime, "probe-popover-hand-over");
            await using var _ = context;
            await ComponentChecks.WaitInPageAsync(page, "() => window.probePopoverHandOver !== undefined", "() => document.readyState", null, "the popover hand-over probe's script keeping the prerendered popover");
            var trigger = page.Locator("#probe-popover-trigger");
            var state = page.Locator("#probe-popover-state");

            // A press dispatched, since WebKit draws no frame while the parser waits on Blazor's script, and a click waits on one.
            await trigger.DispatchEventAsync("click");
            var prerendered = await page.EvaluateAsync<string>(ReadPopover);

            // Act and assert — each step's state read once the owner reports it
            start();
            await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync($"{renderer} True");
            await ComponentChecks.SettleAsync(page);

            // The script element the interactive render inserts runs once it loads.
            await ComponentChecks.WaitInPageAsync(page, "() => window.probePopoverHandOverRuns === 2", "() => `the script ran ${window.probePopoverHandOverRuns} times`", null, "the popover hand-over probe's script running again");
            await page.EvaluateAsync("async () => { window.formaInputRouter ??= await import(new URL('_content/forma/input/scripts/InputRouter.js', document.baseURI).href); }");
            var interactive = await page.EvaluateAsync<string>(ReadPopover);

            await trigger.ClickAsync();
            await Assertions.Expect(state).ToHaveTextAsync("Open");
            await ComponentChecks.WaitForInputScopeAsync(page, "#probe-popover");
            await ComponentChecks.SettleAsync(page);
            var pressed = await page.EvaluateAsync<string>(ReadPopover);

            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(state).ToHaveTextAsync("Closed");
            await ComponentChecks.SettleAsync(page);
            var escaped = await page.EvaluateAsync<string>(ReadPopover);

            // A click alone, so no press of it lands away from the popover once it shows, which the router would take for a dismissal.
            await page.Locator("#probe-popover-show").DispatchEventAsync("click");
            await Assertions.Expect(state).ToHaveTextAsync("Open");
            await ComponentChecks.WaitForInputScopeAsync(page, "#probe-popover");
            await ComponentChecks.SettleAsync(page);

            // The popover shows once its scope is in place, through a call to the page of its own, which nothing above waits for.
            await ComponentChecks.WaitInPageAsync(page, "() => document.getElementById('probe-popover').matches(':popover-open')", "() => 'a closed popover'", null, "the popover its owner showed opening");
            var shown = await page.EvaluateAsync<string>(ReadPopover);

            await trigger.ClickAsync();
            await Assertions.Expect(state).ToHaveTextAsync("Closed");
            await ComponentChecks.SettleAsync(page);
            var pressedAgain = await page.EvaluateAsync<string>(ReadPopover);

            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: prerendered: {prerendered}; interactive: {interactive}; pressed: {pressed}; escaped: {escaped}; shown: {shown}; pressed again: {pressedAgain}");

            // The first interactive render drew a popover and a trigger of its own, running the page's script element again; on
            // WebAssembly the owner's toggle and the trigger's popovertarget both act on a press, so the two part ways, the popover
            // left open as the owner closes it, where on the Server the owner follows what the browser did.
            var replaced = "script runs 2, popover replaced, trigger replaced, prerendered popover disconnected";
            var isOnWebAssembly = renderer == "WebAssembly";
            Assert.Multiple(
                () => Assert.Equal("script runs 1, popover kept, trigger kept, prerendered popover connected, open, owner Closed, content absent, no scope", prerendered),
                () => Assert.Equal($"{replaced}, closed, owner Closed, content absent, no scope", interactive),
                () => Assert.EndsWith(isOnWebAssembly ? ", owner Open, content drawn, scope" : ", open, owner Open, content drawn, scope", pressed, StringComparison.Ordinal),
                () => Assert.Equal($"{replaced}, closed, owner Closed, content absent, no scope", escaped),
                () => Assert.Equal($"{replaced}, open, owner Open, content drawn, scope", shown),
                () => Assert.Equal($"{replaced}, {(isOnWebAssembly ? "open" : "closed")}, owner Closed, content absent, no scope", pressedAgain));
        }
    }
}
