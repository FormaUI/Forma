namespace Forma.Blazor.Browser.Tests.Components;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The page components' interactions, in every runtime.</summary>
public sealed partial class PageTests
{
    public sealed class ReconnectNotice(BrowserHost host)
    {
        private const string Notice = ReconnectNotices.Selector;

        // The notice's message where the server can't bring the circuit back, in English.
        private const string RejectedMessage = "The server couldn't restore this session. Reload the page to go on, or try resuming it again.";

        // Marks the page, so a reload shows, and pauses its circuit, pressing Resume once as the paused state reaches the notice, while
        // Blazor is still pausing; window.formaPausing holds the pause, settled true once it ends.
        private const string PressResumeWhilePausing = """
            () => {
                window.formaKept = true;
                const notice = document.querySelector('#components-reconnect-modal');
                const pressResume = event => {
                    if (event.detail?.state === 'paused') {
                        notice.removeEventListener('components-reconnect-state-changed', pressResume);
                        notice.querySelector('[data-forma-reconnect-states~="paused"] [data-forma-reconnect-command="resume"]').click();
                    }
                };
                notice.addEventListener('components-reconnect-state-changed', pressResume);
                window.formaPausing = Blazor.pauseCircuit();
            }
            """;

        /// <summary>The runtimes a circuit drops in, each left to right in English and right to left in Hebrew.</summary>
        public static TheoryData<string, string> CircuitRuntimes { get; } =
        [
            .. ((string[])["server", "webkit"]).SelectMany(runtime => ((string[])["ltr", "rtl"]).Select(direction => new TheoryDataRow<string, string>(runtime, direction).WithTrait("Runtime", runtime))),
        ];

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_closed_while_the_page_runs(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "reconnect-notice");
            await using var _ = context;

            // Act
            await page.Locator("#count").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(CircuitRuntimes))]
        public async Task Should_open_as_the_circuit_drops_count_down_to_the_next_attempt_and_close_once_the_circuit_is_back(string runtime, string direction)
        {
            // Arrange — the circuit's connection carried through a route the check can drop, Blazor's waits between its attempts held
            // until the check ends them, and a press the circuit counted, the focus then on what was pressed, which a click in WebKit
            // leaves where it was
            var (context, page, server) = await OpenDroppableAsync(runtime, direction, holdsBlazorTimers: true);
            await using var _ = context;
            var notice = page.Locator(Notice);
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
            await FocusWhenEnabledAsync(page.Locator("#count"));

            // Act — the connection dropped, and every attempt refused until the server is back
            await server.DropAsync();

            // Assert — the notice opens as a modal dialog, the page behind out of reach
            await WaitInPageAsync(
                page,
                "selector => document.querySelector(selector).matches(':modal')",
                "selector => `the notice stood ${document.querySelector(selector).outerHTML.slice(0, 200)}`",
                Notice,
                "The notice didn't open as a modal dialog as the circuit dropped");
            await Assertions.Expect(notice.Locator(".forma-spinner")).ToBeVisibleAsync();
            Assert.False(await page.Locator("#count").EvaluateAsync<bool>("count => { const box = count.getBoundingClientRect(); return document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2) === count; }"));

            // Assert — the notice reconnects in the page's culture, its texts, the two seconds Blazor waits for its first attempt and its
            // direction alike
            var texts = await ReconnectNotices.ExpectReconnectingInOneCultureAsync(page);
            Assert.Equal(ReconnectNotices.InDirection(direction), texts);

            // Assert — the state current as the notice opens describes it, so it is read with the notice's name
            await Assertions.Expect(notice).ToHaveAccessibleDescriptionAsync(texts.Reconnecting);

            // Act — the server back, and Blazor's wait for its attempt ended as a page shown again ends it
            server.Restore();
            await page.EvaluateAsync("() => document.dispatchEvent(new Event('visibilitychange'))");

            // Assert — the notice closes, the focus back on the press that held it, and the same circuit counts the next press
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
            await ExpectFocusedAsync(page, page.Locator("#count"));
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("2");
        }

        [Theory]
        [MemberData(nameof(CircuitRuntimes))]
        public async Task Should_offer_retry_once_blazor_gives_up_and_close_once_retry_reconnects(string runtime, string direction)
        {
            // Arrange
            var (context, page, server) = await OpenDroppableAsync(runtime, direction);
            await using var _ = context;
            var notice = page.Locator(Notice);
            var texts = ReconnectNotices.InDirection(direction);
            var retry = notice.GetByRole(AriaRole.Button, new() { Name = texts.Retry });

            // Act — the connection dropped, and each of Blazor's attempts refused
            await server.DropAsync();

            // Assert — Blazor gives up, and Retry takes the focus
            await Assertions.Expect(notice.GetByText(texts.Failed)).ToBeVisibleAsync();
            await ExpectFocusedAsync(page, retry);
            await Assertions.Expect(notice.Locator(".forma-spinner")).ToBeHiddenAsync();

            // Act — the server back, and the reader retries
            server.Restore();
            await retry.ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_open_as_a_modal_dialog_as_escape_is_pressed_twice(string runtime)
        {
            // Arrange — the circuit dropped, Blazor's wait for its first attempt held, so the notice stays reconnecting
            var (context, page, server) = await OpenDroppableAsync(runtime, "ltr", holdsBlazorTimers: true);
            await using var _ = context;
            await server.DropAsync();
            await Assertions.Expect(page.Locator($"{Notice} .forma-reconnect-notice-time")).ToBeVisibleAsync();

            // Act — a browser closes a dialog whose cancel it was refused twice without the reader acting between
            await page.Keyboard.PressAsync("Escape");
            await page.Keyboard.PressAsync("Escape");

            // Assert
            await WaitInPageAsync(
                page,
                "selector => document.querySelector(selector).matches(':modal')",
                "selector => `the notice stood ${document.querySelector(selector).outerHTML.slice(0, 200)}`",
                Notice,
                "The notice didn't stay a modal dialog as Escape was pressed twice");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_retry_by_a_pointer_while_an_input_scope_active_as_the_circuit_dropped_stays_foremost_beneath(string runtime)
        {
            // Arrange — an input scope active as the circuit drops, whose press away is a dismissal its circuit can't hear while it's down,
            // so it stays the foremost registration beneath the notice
            var (context, page, server) = await OpenDroppableAsync(runtime, "ltr");
            await using var _ = context;
            var notice = page.Locator(Notice);
            await page.Locator("#activate").ClickAsync();
            await WaitForLayerAsync(page.Locator("#scope"));
            await server.DropAsync();
            await Assertions.Expect(notice.GetByText(ReconnectNotices.English.Failed)).ToBeVisibleAsync();

            // Act — the server back, and Retry pressed with the mouse
            server.Restore();
            await notice.GetByRole(AriaRole.Button, new() { Name = ReconnectNotices.English.Retry }).ClickAsync();

            // Assert — the press is Retry's, never a press away from the scope beneath, so the notice closes over a circuit that's back
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_closed_as_a_retry_loop_let_go_of_gives_up_after_the_circuit_is_back(string runtime)
        {
            // Arrange — the page hears every state Blazor dispatches on the notice, and the circuit dropped, Blazor's wait for its first
            // attempt held
            var (context, page, server) = await OpenDroppableAsync(runtime, "ltr", holdsBlazorTimers: true);
            await using var _ = context;
            await page.Locator(Notice).EvaluateAsync("notice => { window.checkReconnectStates = []; notice.addEventListener('components-reconnect-state-changed', event => window.checkReconnectStates.push(event.detail.state)); }");
            await server.DropAsync();
            await Assertions.Expect(page.Locator($"{Notice} .forma-reconnect-notice-time")).ToBeVisibleAsync();

            // Act — the circuit reconnected from outside Blazor's loop while the loop waits for its attempt, which lets the loop go, and the
            // loop gives up after it once its wait ends, as a page shown again ends it; running the timers held would run SignalR's too,
            // which blazor.web.js carries
            server.Restore();
            Assert.True(await page.EvaluateAsync<bool>("() => Blazor.reconnect()"));
            await page.EvaluateAsync("() => document.dispatchEvent(new Event('visibilitychange'))");
            await WaitInPageAsync(
                page,
                "() => window.checkReconnectStates.lastIndexOf('failed') > window.checkReconnectStates.lastIndexOf('hide') && window.checkReconnectStates.includes('hide')",
                "() => `Blazor dispatched ${JSON.stringify(window.checkReconnectStates)}`",
                null,
                "Blazor's retry loop didn't give up after the circuit reconnected past it");

            // Assert
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_offer_resume_while_the_server_pauses_the_circuit_and_close_once_resume_resumes_it(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "reconnect-notice");
            await using var _ = context;
            var notice = page.Locator(Notice);
            var resume = notice.GetByRole(AriaRole.Button, new() { Name = "Resume" });

            // Act
            Assert.True(await page.EvaluateAsync<bool>("() => Blazor.pauseCircuit()"));

            // Assert — the notice says the server paused the session, and Resume takes the focus
            await Assertions.Expect(notice.GetByText("The server paused this session. Resume it to go on.")).ToBeVisibleAsync();
            await ExpectFocusedAsync(page, resume);
            var instance = await page.Locator("#instance").TextContentAsync();

            // Act
            await resume.ClickAsync();

            // Assert — the notice closes, and the resumed circuit, once it has drawn the page anew, counts the next press; a press before
            // that names the event handlers of the circuit paused, which the server no longer holds
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#instance")).Not.ToHaveTextAsync(instance!);
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_offer_reload_beside_resume_where_a_resume_finds_nothing_and_resume_once_the_pause_ends(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "reconnect-notice");
            await using var _ = context;
            var notice = page.Locator(Notice);
            var resume = notice.GetByRole(AriaRole.Button, new() { Name = "Resume" });
            var instance = await page.Locator("#instance").TextContentAsync();

            // Act — Resume pressed as the paused state arrives, while Blazor is still pausing the circuit, which Blazor answers as a resume
            // that finds nothing
            await page.EvaluateAsync(PressResumeWhilePausing);

            // Assert — the notice offers Reload with Resume beside it, Resume taking the focus, and the page stays as it was
            await Assertions.Expect(notice.GetByText(RejectedMessage)).ToBeVisibleAsync();
            await Assertions.Expect(notice.GetByRole(AriaRole.Button, new() { Name = "Reload" })).ToBeVisibleAsync();
            await ExpectFocusedAsync(page, resume);
            Assert.True(await page.EvaluateAsync<bool>("() => window.formaPausing"));
            Assert.True(await page.EvaluateAsync<bool>("() => window.formaKept === true"));

            // Act — the pause over, the reader presses Resume again
            await resume.ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#instance")).Not.ToHaveTextAsync(instance!);
            Assert.True(await page.EvaluateAsync<bool>("() => window.formaKept === true"));
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_reload_the_page_as_reload_is_pressed(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "reconnect-notice");
            await using var _ = context;
            var notice = page.Locator(Notice);
            var instance = await page.Locator("#instance").TextContentAsync();
            await page.EvaluateAsync(PressResumeWhilePausing);
            await Assertions.Expect(notice.GetByText(RejectedMessage)).ToBeVisibleAsync();

            // Act
            await notice.GetByRole(AriaRole.Button, new() { Name = "Reload" }).ClickAsync();

            // Assert — the page loads anew, with a circuit of its own and the notice closed
            await Assertions.Expect(page.Locator("#instance")).Not.ToHaveTextAsync(instance!);
            Assert.False(await page.EvaluateAsync<bool>("() => window.formaKept === true"));
            await Assertions.Expect(page.Locator($"{Notice}[open]")).ToHaveCountAsync(0);
            await page.Locator("#count").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("1");
        }

        // Opens the notice's check page with its circuit's connection carried through a route the check drops, in English left to right or
        // Hebrew right to left, and Blazor's own waits held where the check ends them itself.
        private async Task<(IBrowserContext Context, IPage Page, DroppableServer Server)> OpenDroppableAsync(string runtime, string direction, bool holdsBlazorTimers = false)
        {
            var server = new DroppableServer();
            var (context, page) = await OpenAsync(host, runtime, direction == "rtl" ? "reconnect-notice?culture=he&ui-culture=he" : "reconnect-notice", async page =>
            {
                if (holdsBlazorTimers)
                {
                    await TimerHold.InstallAsync(page, "blazor.web");
                }

                await server.CarryAsync(page);
            });
            await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-forma-installed", string.Empty);
            await Assertions.Expect(page.Locator(ReconnectNotices.ShownTexts)).ToHaveAttributeAsync("dir", direction);

            return (context, page, server);
        }
    }
}
