namespace Forma.Blazor.Browser.Tests.Probes;

/// <summary>The static rendering plan's probes of what an enhanced update does on a statically rendered page: the events Blazor raises for it and what its merge keeps.</summary>
public sealed partial class EnhancedUpdateTests
{
    /// <summary>A statically rendered page in Chromium and in WebKit.</summary>
    public static TheoryData<string> StaticRuntimes { get; } = [.. ((string[])["static", "webkit-static"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    // Marks the document, which an enhanced update keeps and a full load replaces.
    private const string MarkDocument = "() => { window.probeDocumentMark = true; }";

    // Whether the document is the one marked.
    private const string ReadDocumentMark = "() => window.probeDocumentMark === true";

    /// <summary>Opens <paramref name="path"/>, statically rendered, in the engine <paramref name="runtime"/> names.</summary>
    /// <param name="host">The published hosts.</param>
    /// <param name="runtime">A row of <see cref="StaticRuntimes"/>.</param>
    /// <param name="path">The probe page's address after its runtime.</param>
    /// <param name="waitUntil">The navigation's end the opening waits for.</param>
    /// <returns>The page and the context that owns it.</returns>
    internal static async Task<(IBrowserContext Context, IPage Page)> OpenStaticAsync(BrowserHost host, string runtime, string path, WaitUntilState waitUntil = WaitUntilState.Load)
    {
        var address = await host.GetComponentsAddressAsync();
        var (context, page) = runtime == "webkit-static" ? await host.OpenWebKitPageAsync(address) : await host.OpenPageAsync(address);
        try
        {
            await PageNavigations.GotoAsync(page, $"static/{path}", new() { WaitUntil = waitUntil });

            return (context, page);
        }
        catch (Exception exception)
        {
            await CheckLifetime.EndAfterFailureAsync(() => context.CloseAsync(), exception);

            throw;
        }
    }

    // Waits until Blazor has started on the static page, which the Forma initializer marks the document's root for once it has run after
    // the start.
    private static Task WaitForStartAsync(IPage page)
        => Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-forma-installed", string.Empty);

    /// <summary>P2: whether enhancedload fires after each streamed update, and after an enhanced form post's response.</summary>
    public sealed class EnhancedLoad(BrowserHost host)
    {
        // What the page's script recorded at each enhancedload, the state the page showed.
        private const string ReadStates = "() => window.probeEnhancedLoad.states.join(', ')";

        // Waits until the page's script has recorded at least count events, since Blazor may raise one after the update it follows shows.
        private static Task WaitForStatesAsync(IPage page, int count)
            => ComponentChecks.WaitInPageAsync(page, "count => window.probeEnhancedLoad.states.length >= count", ReadStates, count, $"{count} enhancedload events recorded");

        [Theory]
        [MemberData(nameof(StaticRuntimes), MemberType = typeof(EnhancedUpdateTests))]
        public async Task Should_fire_after_each_update_a_full_load_streams(string runtime)
        {
            // Arrange — the page streaming as it loads, its first step's gate shut until the page's script listens
            var cancellationToken = TestContext.Current.CancellationToken;
            var gate = Guid.NewGuid().ToString("N");
            var address = await host.GetComponentsAddressAsync();
            using var client = new HttpClient { BaseAddress = address };
            var (context, page) = await OpenStaticAsync(host, runtime, $"probe-enhanced-load?gate={gate}&stream=true", WaitUntilState.Commit);
            await using var _ = context;
            await ComponentChecks.WaitInPageAsync(page, "() => window.probeEnhancedLoad?.isListening === true", "() => document.readyState", null, "the enhanced load probe's script listening");
            var state = page.Locator("#probe-enhanced-load-state");
            await Assertions.Expect(state).ToHaveTextAsync("Waiting");
            var beforeSteps = await page.EvaluateAsync<string>(ReadStates);

            // Act — each step streamed once its gate opens
            for (var step = 1; step <= 3; step++)
            {
                using var opened = await client.PostAsync(new Uri($"_check/authorization-gates/{gate}-{step}", UriKind.Relative), content: null, cancellationToken);
                await Assertions.Expect(state).ToHaveTextAsync($"Step {step}");
            }

            await PageNavigations.WaitForLoadStateAsync(page, LoadState.Load);
            await WaitForStatesAsync(page, 3);

            // Assert — an event after each update, which shows the update
            var states = await page.EvaluateAsync<string>(ReadStates);
            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: before the steps: [{beforeSteps}]; after them: [{states}]");
            Assert.Multiple(
                () => Assert.Equal(string.Empty, beforeSteps),
                () => Assert.Equal("Step 1, Step 2, Step 3", states));
        }

        [Theory]
        [MemberData(nameof(StaticRuntimes), MemberType = typeof(EnhancedUpdateTests))]
        public async Task Should_fire_after_an_enhanced_navigation_and_each_update_it_streams(string runtime)
        {
            // Arrange — the page loaded whole, its link to its streaming self carrying the check's gate
            var cancellationToken = TestContext.Current.CancellationToken;
            var gate = Guid.NewGuid().ToString("N");
            var address = await host.GetComponentsAddressAsync();
            using var client = new HttpClient { BaseAddress = address };
            var (context, page) = await OpenStaticAsync(host, runtime, $"probe-enhanced-load?gate={gate}");
            await using var _ = context;
            await WaitForStartAsync(page);
            await ComponentChecks.WaitInPageAsync(page, "() => window.probeEnhancedLoad?.isListening === true", "() => document.readyState", null, "the enhanced load probe's script listening");
            await page.EvaluateAsync(MarkDocument);
            var state = page.Locator("#probe-enhanced-load-state");

            // Act — the navigation, then each step streamed once its gate opens
            await page.Locator("#probe-enhanced-load-streaming").ClickAsync();
            await Assertions.Expect(state).ToHaveTextAsync("Waiting");
            await WaitForStatesAsync(page, 1);
            var beforeSteps = await page.EvaluateAsync<string>(ReadStates);
            for (var step = 1; step <= 3; step++)
            {
                using var opened = await client.PostAsync(new Uri($"_check/authorization-gates/{gate}-{step}", UriKind.Relative), content: null, cancellationToken);
                await Assertions.Expect(state).ToHaveTextAsync($"Step {step}");
            }

            await ComponentChecks.WaitInPageAsync(page, "() => window.probeEnhancedLoad.endedNavigations === 1", "() => `${window.probeEnhancedLoad.endedNavigations} navigations ended`", null, "the enhanced navigation reading its response whole");
            await WaitForStatesAsync(page, 4);

            // Assert — an event after the navigation's first response and after each update, the document kept throughout
            var states = await page.EvaluateAsync<string>(ReadStates);
            var isKept = await page.EvaluateAsync<bool>(ReadDocumentMark);
            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: before the steps: [{beforeSteps}]; after them: [{states}]; document kept: {isKept}");
            Assert.Multiple(
                () => Assert.True(isKept, "The navigation loaded a new document rather than merging the response into the page."),
                () => Assert.Equal("Waiting", beforeSteps),
                () => Assert.Equal("Waiting, Step 1, Step 2, Step 3", states));
        }

        [Theory]
        [MemberData(nameof(StaticRuntimes), MemberType = typeof(EnhancedUpdateTests))]
        public async Task Should_fire_after_an_enhanced_form_posts_response(string runtime)
        {
            // Arrange
            var (context, page) = await OpenStaticAsync(host, runtime, "probe-enhanced-load");
            await using var _ = context;
            await WaitForStartAsync(page);
            await ComponentChecks.WaitInPageAsync(page, "() => window.probeEnhancedLoad?.isListening === true", "() => document.readyState", null, "the enhanced load probe's script listening");
            await page.EvaluateAsync(MarkDocument);
            await page.Locator("#probe-enhanced-load-text").FillAsync("Hello");

            // Act
            await page.GetByRole(AriaRole.Button, new() { Name = "Post", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("#probe-enhanced-load-state")).ToHaveTextAsync("Posted Hello");
            await WaitForStatesAsync(page, 1);

            // Assert — one event, once the response shows
            var states = await page.EvaluateAsync<string>(ReadStates);
            var isKept = await page.EvaluateAsync<bool>(ReadDocumentMark);
            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: [{states}]; document kept: {isKept}");
            Assert.Multiple(
                () => Assert.True(isKept, "The post loaded a new document rather than merging the response into the page."),
                () => Assert.Equal("Posted Hello", states));
        }
    }

    /// <summary>P3: what an enhanced update's merge keeps of a field's live value, an attribute a script wrote, a popover the browser opened and a modal dialog.</summary>
    public sealed class Merge(BrowserHost host)
    {
        // Reads what the merge left of what the page's script kept as the page first parsed.
        private const string ReadMerge = """
            () => {
                const kept = window.probeEnhancedMerge;
                const same = document.getElementById('probe-enhanced-merge-same');
                const changed = document.getElementById('probe-enhanced-merge-changed');
                const written = document.getElementById('probe-enhanced-merge-written');
                const popover = document.getElementById('probe-enhanced-merge-popover');
                const dialog = document.getElementById('probe-enhanced-merge-dialog');
                const keptOrReplaced = (element, original) => element === original ? 'kept' : 'replaced';
                return [
                    `same field ${keptOrReplaced(same, kept.same)} holding "${same.value}" over "${same.getAttribute('value')}"`,
                    `changed field ${keptOrReplaced(changed, kept.changed)} holding "${changed.value}" over "${changed.getAttribute('value')}"`,
                    `written ${keptOrReplaced(written, kept.written)} ${written.hasAttribute('data-probe-written') ? 'with' : 'without'} its attribute`,
                    `popover ${keptOrReplaced(popover, kept.popover)} ${popover.matches(':popover-open') ? 'open' : 'closed'}`,
                    `dialog ${keptOrReplaced(dialog, kept.dialog)} ${dialog.open ? 'open' : 'closed'}${dialog.matches(':modal') ? ' modally' : ''}`,
                ].join('; ');
            }
            """;

        [Theory]
        [MemberData(nameof(StaticRuntimes), MemberType = typeof(EnhancedUpdateTests))]
        public async Task Should_reset_the_values_typed_and_remove_the_attribute_a_script_wrote_keeping_the_popover_open(string runtime)
        {
            // Arrange — both fields typed into and the popover opened by its button
            var (context, page) = await OpenStaticAsync(host, runtime, "probe-enhanced-merge");
            await using var _ = context;
            await WaitForStartAsync(page);
            await page.EvaluateAsync(MarkDocument);
            await page.Locator("#probe-enhanced-merge-same").FillAsync("Typed same");
            await page.Locator("#probe-enhanced-merge-changed").FillAsync("Typed changed");
            var popover = page.Locator("#probe-enhanced-merge-popover");
            await page.Locator("#probe-enhanced-merge-opener").ClickAsync();
            await Assertions.Expect(popover).ToBeVisibleAsync();
            var before = await page.EvaluateAsync<string>(ReadMerge);

            // Act — the next revision, through the link the popover holds
            await popover.GetByRole(AriaRole.Link, new() { Name = "Next", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("#probe-enhanced-merge-revision")).ToHaveTextAsync("Revision 2");

            // Assert — each field shows what the server rendered, the reader's text gone, and the attribute the script wrote is gone
            var after = await page.EvaluateAsync<string>(ReadMerge);
            var isKept = await page.EvaluateAsync<bool>(ReadDocumentMark);
            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: before: {before}; after: {after}; document kept: {isKept}");
            Assert.Multiple(
                () => Assert.True(isKept, "The navigation loaded a new document rather than merging the response into the page."),
                () => Assert.Equal("same field kept holding \"Typed same\" over \"Rendered\"; changed field kept holding \"Typed changed\" over \"Rendered 1\"; written kept with its attribute; popover kept open; dialog kept closed", before),
                () => Assert.Equal("same field kept holding \"Rendered\" over \"Rendered\"; changed field kept holding \"Rendered 2\" over \"Rendered 2\"; written kept without its attribute; popover kept open; dialog kept closed", after));
        }

        [Theory]
        [MemberData(nameof(StaticRuntimes), MemberType = typeof(EnhancedUpdateTests))]
        public async Task Should_leave_a_modal_dialog_closed_yet_modal(string runtime)
        {
            // Arrange — the dialog opened modally, as a declared dialog's behavior opens it
            var (context, page) = await OpenStaticAsync(host, runtime, "probe-enhanced-merge");
            await using var _ = context;
            await WaitForStartAsync(page);
            await page.EvaluateAsync(MarkDocument);
            var dialog = page.Locator("#probe-enhanced-merge-dialog");
            await dialog.EvaluateAsync("dialog => dialog.showModal()");
            await Assertions.Expect(dialog).ToBeVisibleAsync();

            // Act — the next revision, through the link the dialog holds
            await dialog.GetByRole(AriaRole.Link, new() { Name = "Next", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("#probe-enhanced-merge-revision")).ToHaveTextAsync("Revision 2");

            // Assert — the merge took the open attribute away, which leaves the dialog closed and still modal
            var after = await page.EvaluateAsync<string>(ReadMerge);
            var isKept = await page.EvaluateAsync<bool>(ReadDocumentMark);
            TestContext.Current.TestOutputHelper?.WriteLine($"{runtime}: after: {after}; document kept: {isKept}");
            Assert.Multiple(
                () => Assert.True(isKept, "The navigation loaded a new document rather than merging the response into the page."),
                () => Assert.EndsWith("; dialog kept closed modally", after, StringComparison.Ordinal));
        }
    }
}
