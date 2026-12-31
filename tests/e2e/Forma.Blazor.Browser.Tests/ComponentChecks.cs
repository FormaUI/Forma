namespace Forma.Blazor.Browser.Tests;

using Forma.Tests.Shared;

/// <summary>What a component's check does in each runtime: opens the component's check page on the components host, waits until the page's runtime is interactive, waits for the signals a component gives once its script answers input, and makes a round trip through the runtime before it reads that something didn't happen.</summary>
public static partial class ComponentChecks
{
    /// <summary>A script recording, in <c>window.formaCopied</c>, each text the page writes to the clipboard once the write lands, so a check reads its own copy rather than a clipboard every browser on the machine shares.</summary>
    public const string RecordingClipboard = "const writeText = Clipboard.prototype.writeText; Clipboard.prototype.writeText = function (text) { return writeText.call(this, text).then(() => { (window.formaCopied ??= []).push(text); }); };";

    /// <summary>The query a check page's address carries to give its type-ahead a pause of an hour, which no check outlasts, so the keys of a label build one prefix however far apart the page takes them, as WebKit, which stamps each key as it arrives, takes them on a busy machine.</summary>
    public const string LongTypeAheadPause = "type-ahead-pause=3600000";

    /// <summary>A script reading the elements a locator finds: how many there are, the narrowest one's width and the shortest one's height.</summary>
    public const string ReadSmallestTarget = "elements => [elements.length, Math.min(...elements.map(element => element.getBoundingClientRect().width)), Math.min(...elements.map(element => element.getBoundingClientRect().height))]";

    // A script declaring describe, which names an element by its tag, its id, and its role and label where it has them.
    private const string DescribeElement = "const describe = element => element === null ? 'nothing' : [element.localName, element.id ? `#${element.id}` : '', element.getAttribute('role') ? ` role=${element.getAttribute('role')}` : '', element.getAttribute('aria-label') ? ` \"${element.getAttribute('aria-label')}\"` : ''].join('');";

    // A script recording, from the keys typed next, each key the page takes, as it was pressed, as the page took it and where, and each move
    // of the focus, in the order they come, so a check's failure can tell how its keys reached the page.
    private const string RecordTyping = """
        () => {
            if (!globalThis.formaTyping) {
                const describe = element => element instanceof Element
                    ? `${element.localName}${element.getAttribute('role') ? ` role=${element.getAttribute('role')}` : ''} "${(element.textContent ?? '').trim().slice(0, 24)}"`
                    : 'nothing';
                addEventListener('keydown', event => globalThis.formaTyping.push({ event, line: `${event.key === ' ' ? 'Space' : event.key} pressed at ${event.timeStamp.toFixed(0)} ms, taken at ${performance.now().toFixed(0)} ms on ${describe(event.target)}` }), { capture: true });
                addEventListener('focusin', event => globalThis.formaTyping.push({ line: `the focus moved to ${describe(event.target)} at ${performance.now().toFixed(0)} ms` }), { capture: true });
            }

            globalThis.formaTyping = [];
        }
        """;

    // A script reading what RecordTyping recorded, a key's default prevented where a route took it, or null where nothing was typed.
    private const string ReadTyping = "() => globalThis.formaTyping ? globalThis.formaTyping.map(entry => entry.event ? `${entry.line}, ${entry.event.defaultPrevented ? 'its default prevented' : 'its default kept'}` : entry.line).join('; ') : null";

    // The time from one key's press to the next one's, a quick typist's.
    private static readonly TimeSpan KeyInterval = TimeSpan.FromMilliseconds(40);

    // How long one step of a check's end in a web view may take, past every wait of its own.
    private static readonly TimeSpan EndStepTimeout = TimeSpan.FromMinutes(1);

    /// <summary>The runtimes every component is checked in: the Server, WebAssembly, Auto on a first visit, which runs on the Server, and once WebAssembly has downloaded, which runs there, the Server in WebKit, the engine of Safari and of Apple's web views, Blazor Hybrid's web view, WebView2's and Android's, and the early runs of the Server and WebAssembly.</summary>
    /// <remarks>Each row carries its runtime as the <c>Runtime</c> trait, which a run that enumerates theories selects or leaves out by the runner's trait filters. An early run, <c>server-early</c> or <c>webassembly-early</c>, holds the Forma scripts a component imports as it attaches while the check acts, as <see cref="ScriptHold"/> sets out, and runs where <c>FORMA_BROWSER_EARLY</c> asks for it.</remarks>
    public static TheoryData<string> Runtimes { get; } = [.. ((string[])["server", "webassembly", "auto-server", "auto-webassembly", "webkit", "webview", "android", "server-early", "webassembly-early"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes a check of what the browser's engine alone decides runs in: the Server in Chromium and in WebKit.</summary>
    public static TheoryData<string> EngineRuntimes { get; } = [.. ((string[])["server", "webkit"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes a finger's drag is checked in, through a <see cref="TouchScreen"/>: the Server in Chrome, its touch screen emulated.</summary>
    public static TheoryData<string> TouchRuntimes { get; } = [.. ((string[])["server"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes of Blazor Hybrid's web views, WebView2's and Android's, whose application draws its theme choice in their documents.</summary>
    public static TheoryData<string> HybridRuntimes { get; } = [.. ((string[])["webview", "android"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes a page's zoom is checked in, through Chrome's DevTools protocol: the Server in Chrome.</summary>
    public static TheoryData<string> ZoomRuntimes { get; } = [.. ((string[])["server"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes a check comparing a page with its static render runs in, whose run publishes the components' host beside it: every runtime but Android's.</summary>
    public static TheoryData<string> PublishedRuntimes { get; } = [.. ((string[])["server", "webassembly", "auto-server", "auto-webassembly", "webkit", "webview", "server-early", "webassembly-early"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes in which a route the page passes its requests through reaches the files it loads: every runtime but a web view's, whose application serves the page's files itself.</summary>
    public static TheoryData<string> RoutedRuntimes { get; } = [.. ((string[])["server", "webassembly", "auto-server", "auto-webassembly", "webkit"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The runtimes <see cref="TypeAsync"/> types into with each key stamped as it was pressed, however late the page takes it: every runtime but WebKit, the early runs among them.</summary>
    public static TheoryData<string> StampedTypingRuntimes { get; } = [.. ((string[])["server", "webassembly", "auto-server", "auto-webassembly", "webview", "android", "server-early", "webassembly-early"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    /// <summary>The address after its runtime segment of every check page under <paramref name="folder"/>, read from the pages' own routes.</summary>
    /// <param name="folder">The folder of the check pages' library the pages stand in.</param>
    /// <returns>The addresses, in order.</returns>
    public static IReadOnlyList<string> ReadPagePaths(string folder = "")
        => [.. Directory.EnumerateFiles(Path.Combine(RepositoryFolder.Find(), "tests", "e2e", "Components", "Forma.Blazor.Browser.Components.Checks", folder), "*.razor", SearchOption.AllDirectories)
            .SelectMany(file => PageRoute().Matches(File.ReadAllText(file)).Select(match => match.Groups["path"].Value))
            .Order(StringComparer.Ordinal)];

    /// <summary>Opens the check page at <paramref name="path"/> in <paramref name="runtime"/> and waits until it is interactive in the runtime the case names.</summary>
    /// <param name="host">The published hosts.</param>
    /// <param name="runtime">The runtime, <c>server</c>, <c>webassembly</c>, <c>auto-server</c>, <c>auto-webassembly</c>, <c>webkit</c>, <c>webview</c>, <c>android</c>, <c>server-early</c> or <c>webassembly-early</c>.</param>
    /// <param name="path">The component's check page, after the runtime.</param>
    /// <param name="prepare">Prepares the page before it opens the check: a script standing in for what a headless browser lacks, or a route its connections pass through.</param>
    /// <returns>The page and the context that owns it.</returns>
    public static async Task<(IBrowserContext Context, IPage Page)> OpenAsync(BrowserHost host, string runtime, string path, Func<IPage, Task>? prepare = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (runtime == "webview")
        {
            return await OpenInWebViewAsync(host, path, prepare).ConfigureAwait(false);
        }

        if (runtime == "android")
        {
            return await OpenOnAndroidAsync(host, path, prepare).ConfigureAwait(false);
        }

        var (mode, renderer) = runtime switch
        {
            "server" => ("server", "Server"),
            "webassembly" => ("webassembly", "WebAssembly"),
            "auto-server" => ("auto", "Server"),
            "auto-webassembly" => ("auto", "WebAssembly"),
            "webkit" => ("server", "Server"),
            "server-early" => ("server", "Server"),
            "webassembly-early" => ("webassembly", "WebAssembly"),
            _ => throw new ArgumentOutOfRangeException(nameof(runtime), runtime, "The runtime is server, webassembly, auto-server, auto-webassembly, webkit, webview, android, server-early or webassembly-early."),
        };
        var isEarly = runtime.EndsWith("-early", StringComparison.Ordinal);
        Assert.SkipWhen(isEarly && Environment.GetEnvironmentVariable("FORMA_BROWSER_EARLY") is null, "The early runs run where FORMA_BROWSER_EARLY asks for them, as browser.ps1 -Early does.");

        var address = await host.GetComponentsAddressAsync().ConfigureAwait(false);
        var (context, page) = runtime == "webkit"
            ? await host.OpenWebKitPageAsync(address).ConfigureAwait(false)
            : await host.OpenPageAsync(address).ConfigureAwait(false);

        // A page that fails to open closes with its context, so no circuit, runtime or held script of it runs on into later checks.
        try
        {
            var problems = WatchProblems(page);
            if (isEarly)
            {
                await ScriptHold.InstallAsync(page).ConfigureAwait(false);
            }

            if (prepare is not null)
            {
                await prepare(page).ConfigureAwait(false);
            }

            // Auto runs on WebAssembly once its resources downloaded, so a first visit on the Server downloads them.
            if (runtime == "auto-webassembly")
            {
                var downloads = new FrameworkDownloads(page);
                await PageNavigations.GotoAsync(page, $"{mode}/{path}").ConfigureAwait(false);
                await WaitForRendererAsync(page, "Server", problems).ConfigureAwait(false);
                await downloads.StopOnceDownloadedAsync().ConfigureAwait(false);
            }

            // WebKit holds the load event while a video it can't fetch anything for stays empty, so there the page is opened once parsed,
            // the wait for its renderer following either way.
            await PageNavigations.GotoAsync(page, $"{mode}/{path}", new() { WaitUntil = runtime == "webkit" ? WaitUntilState.DOMContentLoaded : WaitUntilState.Load }).ConfigureAwait(false);
            await WaitForRendererAsync(page, renderer, problems).ConfigureAwait(false);

            return (context, page);
        }
        catch (Exception exception)
        {
            await CheckLifetime.EndAfterFailureAsync(() => context.CloseAsync(), exception).ConfigureAwait(false);

            throw;
        }
    }

    /// <summary>Releases the Forma scripts an early run holds, where the check says it does: as it opens, in a check that acts on nothing, or after the last of several inputs that must all land while the scripts are held; in any other run it does nothing.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once every script held has gone on.</returns>
    /// <remarks>By default an early run's scripts are released once the check's first press, key or input has landed, as <see cref="ScriptHold"/> sets out.</remarks>
    public static Task ReleaseScriptsAsync(IPage page)
        => ScriptHold.ReleaseAsync(page);

    /// <summary>Keeps the Forma scripts an early run holds past the check's first input, until the check calls <see cref="ReleaseScriptsAsync"/>, as a check does whose several inputs must all land while the scripts are held; in any other run it does nothing.</summary>
    /// <param name="page">The page.</param>
    public static void HoldScriptsUntilReleased(IPage page)
        => ScriptHold.HoldUntilReleased(page);

    // Keeps each file the page offers for download, by the address the page offers it at, as the page makes it.
    private const string KeepOfferedFiles = """
        () => {
            if (window.formaOfferedFiles) {
                return;
            }

            window.formaOfferedFiles = new Map();
            const createObjectURL = URL.createObjectURL.bind(URL);
            URL.createObjectURL = file => {
                const address = createObjectURL(file);
                window.formaOfferedFiles.set(address, file);
                return address;
            };
        }
        """;

    /// <summary>Keeps every file the page offers for download from now on, which <see cref="ReadOfferedTextAsync"/> reads.</summary>
    /// <remarks>A check reads what the page offered from the page itself, since a browser's saving of a download is the browser's own, which a web view
    /// can leave waiting on a reader, and a page under its Content Security Policy fetches nothing from the blob address it offers.</remarks>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once the page keeps what it offers.</returns>
    public static Task KeepOfferedFilesAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync(KeepOfferedFiles);
    }

    /// <summary>The text of the file the page offered for <paramref name="download"/>, as the page made it.</summary>
    /// <param name="page">The page, keeping the files it offers since <see cref="KeepOfferedFilesAsync"/>.</param>
    /// <param name="download">The download the page started.</param>
    /// <returns>The file's text.</returns>
    public static Task<string> ReadOfferedTextAsync(IPage page, IDownload download)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(download);

        return page.EvaluateAsync<string>("address => window.formaOfferedFiles.get(address).text()", download.Url);
    }

    /// <summary>Lets the page write to the clipboard in <paramref name="runtime"/>, as a press asking for a copy may: Chromium's engine asks for the permission, and WebKit lets the press that asks write.</summary>
    /// <param name="context">The page's context.</param>
    /// <param name="runtime">The runtime the page runs in.</param>
    /// <returns>A task that completes once the page may write.</returns>
    public static Task AllowClipboardWriteAsync(IBrowserContext context, string runtime)
    {
        ArgumentNullException.ThrowIfNull(context);

        return runtime == "webkit" ? Task.CompletedTask : context.GrantPermissionsAsync(["clipboard-write"]);
    }

    /// <summary>Waits until <paramref name="item"/> stands in the page's viewport, which a script brings it into, as a list opening on it or scrolling to it does.</summary>
    /// <param name="item">The element.</param>
    /// <returns>A task that completes once the element is in view.</returns>
    /// <remarks>In an early run it releases the scripts held first, since what it waits for is theirs to draw.</remarks>
    public static async Task WaitForInViewportAsync(ILocator item)
    {
        ArgumentNullException.ThrowIfNull(item);

        await ScriptHold.ReleaseAsync(item.Page).ConfigureAwait(false);
        await Assertions.Expect(item).ToBeInViewportAsync().ConfigureAwait(false);
    }

    // What the input router holds for the element the selector finds: nothing on the page, no scope, or the actions its scope routes.
    private const string DescribeScope = """
        ([selector]) => {
            const element = document.querySelector(selector);
            const scope = element === null ? null : window.formaInputRouter.describe(element);
            return element === null ? 'nothing on the page matches it'
                : scope === null ? 'the input router holds no scope for it'
                : `its scope routes ${scope.routes.map(route => route.action).join(', ') || 'nothing'}`;
        }
        """;

    // What the DOM engine or the DOM watcher the module names has established on the element the selector finds.
    private const string DescribeCapabilities = """
        ([selector, , module]) => {
            const element = document.querySelector(selector);
            return element === null ? 'nothing on the page matches it' : `it holds ${window[module].describe(element).capabilities.join(', ') || 'nothing'}`;
        }
        """;

    /// <summary>Waits until the element <paramref name="selector"/> names stands whole within the view of the strip that scrolls it, to within the pixel a browser scrolling by whole pixels can leave past the strip's end.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The element's selector.</param>
    /// <returns>A task that completes once the element is in the strip's view.</returns>
    public static Task WaitForInStripViewAsync(IPage page, string selector)
        => WaitInPageAsync(
            page,
            """
            selector => {
                const element = document.querySelector(selector);
                const view = element?.closest('.forma-freeze-pane-viewport');
                if (!view) return false;
                const box = element.getBoundingClientRect();
                const bounds = view.getBoundingClientRect();
                return box.left >= bounds.left - 1 && box.right <= bounds.right + 1;
            }
            """,
            """
            selector => {
                const element = document.querySelector(selector);
                const view = element?.closest('.forma-freeze-pane-viewport');
                if (!view) return element === null ? 'nothing on the page matches it' : 'it stands in no strip';
                const box = element.getBoundingClientRect();
                const bounds = view.getBoundingClientRect();
                return `it spans ${box.left} to ${box.right} in a strip viewing ${bounds.left} to ${bounds.right}, scrolled ${view.scrollLeft}`;
            }
            """,
            selector,
            $"{selector} didn't come into its strip's view");

    /// <summary>Waits until the input router has registered the element <paramref name="selector"/> names, which a component's script does once it answers input.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The element's selector.</param>
    /// <returns>A task that completes once the router describes the element.</returns>
    /// <remarks>In an early run it returns at once while the page's scripts are held, since a reader doesn't wait for them either.</remarks>
    public static async Task WaitForInputScopeAsync(IPage page, string selector)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (ScriptHold.IsHolding(page))
        {
            return;
        }

        await ImportInputRouterAsync(page).ConfigureAwait(false);
        await WaitInPageAsync(page, "([selector]) => window.formaInputRouter.describe(document.querySelector(selector)) !== null", DescribeScope, new[] { selector }, $"The input router didn't register {selector}").ConfigureAwait(false);
    }

    /// <summary>Waits until the input router routes <paramref name="action"/> on the element <paramref name="selector"/> names, which the script that answers the action registers.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The element's selector.</param>
    /// <param name="action">The action's name.</param>
    /// <returns>A task that completes once the router describes the route.</returns>
    /// <remarks>In an early run it returns at once while the page's scripts are held, since a reader doesn't wait for them either.</remarks>
    public static async Task WaitForInputRouteAsync(IPage page, string selector, string action)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (ScriptHold.IsHolding(page))
        {
            return;
        }

        await ImportInputRouterAsync(page).ConfigureAwait(false);
        await WaitInPageAsync(page, "([selector, action]) => window.formaInputRouter.describe(document.querySelector(selector))?.routes.some(route => route.action === action) === true", DescribeScope, new[] { selector, action }, $"The input router didn't route {action} on {selector}").ConfigureAwait(false);
    }

    /// <summary>Waits until the input router holds no scope for the element <paramref name="selector"/> names, which a component's script lets go as it stops answering input.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The element's selector.</param>
    /// <returns>A task that completes once the router describes nothing for the element.</returns>
    public static async Task WaitForNoInputScopeAsync(IPage page, string selector)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ImportInputRouterAsync(page).ConfigureAwait(false);
        await WaitInPageAsync(page, "([selector]) => window.formaInputRouter.describe(document.querySelector(selector)) === null", DescribeScope, new[] { selector }, $"The input router kept {selector}'s scope").ConfigureAwait(false);
    }

    /// <summary>Waits until the input router no longer routes <paramref name="action"/> on the element <paramref name="selector"/> names, which the script that answered the action takes away.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The element's selector.</param>
    /// <param name="action">The action's name.</param>
    /// <returns>A task that completes once the router describes no such route.</returns>
    public static async Task WaitForNoInputRouteAsync(IPage page, string selector, string action)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ImportInputRouterAsync(page).ConfigureAwait(false);
        await WaitInPageAsync(page, "([selector, action]) => window.formaInputRouter.describe(document.querySelector(selector))?.routes.some(route => route.action === action) !== true", DescribeScope, new[] { selector, action }, $"The input router kept routing {action} on {selector}").ConfigureAwait(false);
    }

    /// <summary>Waits until the DOM engine has installed the interaction of <paramref name="capability"/> on the element <paramref name="selector"/> finds, its listeners in place, as a text field's edits are once they listen.</summary>
    /// <param name="page">The page.</param>
    /// <param name="selector">The element's selector.</param>
    /// <param name="capability">The capability, such as <c>edits</c>.</param>
    /// <returns>A task that completes once the interaction listens.</returns>
    /// <remarks>In an early run it returns at once while the page's scripts are held, since a reader doesn't wait for them either.</remarks>
    public static async Task WaitForInteractionAsync(IPage page, string selector, string capability)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (ScriptHold.IsHolding(page))
        {
            return;
        }

        await page.EvaluateAsync("async () => { window.formaDomEngine ??= await import(new URL('_content/forma/browser/scripts/DomEngine.js', document.baseURI).href); }").ConfigureAwait(false);
        await WaitInPageAsync(page, "([selector, capability]) => window.formaDomEngine.describe(document.querySelector(selector)).capabilities.includes(capability)", DescribeCapabilities, new[] { selector, capability, "formaDomEngine" }, $"The DOM engine didn't install {selector}'s {capability}").ConfigureAwait(false);
    }

    /// <summary>Waits until the DOM watcher observes <paramref name="capability"/> of the element <paramref name="selector"/> finds, delivering its changes, as a field watching whether the reader is within it does once it observes.</summary>
    /// <param name="page">The page.</param>
    /// <param name="selector">The element's selector.</param>
    /// <param name="capability">The capability, such as <c>focus</c>.</param>
    /// <returns>A task that completes once the observation delivers.</returns>
    /// <remarks>In an early run it returns at once while the page's scripts are held, since a reader doesn't wait for them either.</remarks>
    public static async Task WaitForObservationAsync(IPage page, string selector, string capability)
    {
        ArgumentNullException.ThrowIfNull(page);

        if (ScriptHold.IsHolding(page))
        {
            return;
        }

        await page.EvaluateAsync("async () => { window.formaDomWatcher ??= await import(new URL('_content/forma/browser/scripts/DomWatcher.js', document.baseURI).href); }").ConfigureAwait(false);
        await WaitInPageAsync(page, "([selector, capability]) => window.formaDomWatcher.describe(document.querySelector(selector)).capabilities.includes(capability)", DescribeCapabilities, new[] { selector, capability, "formaDomWatcher" }, $"The DOM watcher didn't observe {selector}'s {capability}").ConfigureAwait(false);
    }

    // Imports the input router into the page's window, where the waits on its scopes read it.
    private static async Task ImportInputRouterAsync(IPage page)
        => await page.EvaluateAsync("async () => { window.formaInputRouter ??= await import(new URL('_content/forma/input/scripts/InputRouter.js', document.baseURI).href); }").ConfigureAwait(false);

    // How long, in milliseconds, a page can go without settling before a wait for it counts it stopped: the deadline the run keeps for
    // a page that has stopped.
    private const int StallTimeout = 30000;

    // Where a data view stands on its way to ready: its region drawn, the script acting on its items attached, which the input router
    // then describes for the region, and the region no longer busy, which it is once the data view has the script's answer and its
    // source has answered; and what the region holds.
    private const string DataViewState = """
        selector => {
            const view = document.querySelector(selector);
            const region = view?.querySelector('.forma-data-view-region') ?? null;

            if (region === null) {
                return { isReached: false, description: view === null ? 'nothing on the page matches it' : 'its region isn\'t drawn' };
            }

            if (region.getAttribute('aria-busy') !== 'true') {
                return { isReached: true };
            }

            const items = region.querySelectorAll('[data-item-root]').length;
            const held = items > 0 ? `${items} items` : region.querySelector('[data-empty-state]') !== null ? 'its empty state' : 'no item yet';

            return {
                isReached: false,
                description: globalThis.formaInputRouter.describe(region) === null
                    ? `the script acting on its items didn't attach, its region busy holding ${held}`
                    : `the script acting on its items attached, but its region stayed busy holding ${held}`,
            };
        }
        """;

    // Where a tree stands on its way to taking input: its first node drawn, and enabled, by itself and by every element holding it.
    private const string TreeState = """
        selector => {
            const tree = document.querySelector(selector);
            const node = tree?.querySelector('[role=treeitem]') ?? null;

            if (node === null) {
                return { isReached: false, description: tree === null ? 'nothing on the page matches it' : 'it draws no node' };
            }

            return node.closest('[aria-disabled=true]') === null ? { isReached: true } : { isReached: false, description: 'its first node stayed disabled' };
        }
        """;

    /// <summary>Waits until the page reaches the state <paramref name="state"/> reads, for as long as the page goes on changing.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="state">A JavaScript function of <paramref name="argument"/> answering <c>{ isReached, description }</c>: whether the page has reached the state and, where it hasn't, the step the page didn't take and what it holds.</param>
    /// <param name="argument">What the function reads.</param>
    /// <param name="subject">What the wait is for, which its failure opens with.</param>
    /// <returns>A task that completes once the page reaches the state.</returns>
    /// <remarks>The wait is the one the browser checks share with the examples' smoke checks, <see cref="PageStates.WaitForAsync"/>, which bounds how long the page goes without changing rather than how long it takes.</remarks>
    public static Task WaitForPageStateAsync(IPage page, string state, object? argument, string subject)
        => PageStates.WaitForAsync(page, state, argument, subject);

    /// <summary>A description of where the focus stands, for <see cref="WaitInPageAsync"/>: the element holding it, its markup's start, or that nothing does.</summary>
    public const string DescribeFocus = "() => document.activeElement === null ? 'nothing holds the focus' : `the focus is on ${document.activeElement.outerHTML.slice(0, 200)}`";

    // How long the page may take to answer a description of what it holds once a wait on it has failed.
    private static readonly TimeSpan DescriptionTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Waits until <paramref name="predicate"/> holds of the page, for as long as the page goes on changing, failing with what <paramref name="describe"/> reads of it once it has stopped.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="predicate">A JavaScript function of <paramref name="argument"/> answering whether the page has reached the state.</param>
    /// <param name="describe">A JavaScript function of <paramref name="argument"/> answering, as text, what the page holds in its place.</param>
    /// <param name="argument">What both functions read.</param>
    /// <param name="subject">What the wait is for, which its failure opens with.</param>
    /// <returns>A task that completes once the page reaches the state.</returns>
    /// <remarks>The wait is <see cref="PageStates.WaitUntilAsync"/>, which reads the state in the page and bounds how long the page goes without changing or answering rather than how long it takes, so a page a busy machine slows passes and one that has stopped fails naming what it held.</remarks>
    public static Task WaitInPageAsync(IPage page, string predicate, string describe, object? argument, string subject)
        => PageStates.WaitUntilAsync(page, predicate, describe, argument, subject);

    // Reads what a description answers of the page, or why it couldn't: its main thread held, or the page gone.
    private static async Task<string> ReadDescriptionAsync(IPage page, string describe, object? argument)
    {
        try
        {
            return await page.EvaluateAsync<string>(describe, argument).WaitAsync(DescriptionTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return $"the page didn't answer a script within {DescriptionTimeout.TotalSeconds} seconds, its main thread held";
        }
        catch (PlaywrightException exception)
        {
            return $"the page couldn't be read: {exception.Message}";
        }
    }

    /// <summary>Waits until the data view <paramref name="selector"/> names stands ready for the reader, its region no longer busy: its source has answered and its script has attached.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The data view's selector.</param>
    /// <returns>A task that completes once the region is no longer busy.</returns>
    /// <remarks>
    /// In an early run it releases the scripts held first, since what it waits for is theirs to draw. It then waits on the page's
    /// progress, as <see cref="WaitForPageStateAsync"/> does, through each step the region takes: drawn, the script acting on its
    /// items attached, and no longer busy once the data view has the script's answer, so a page that stops short of ready fails
    /// naming the step it didn't take and what the region held.
    /// </remarks>
    public static async Task WaitForDataViewAsync(IPage page, string selector)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ScriptHold.ReleaseAsync(page).ConfigureAwait(false);
        await page.EvaluateAsync("async () => { window.formaInputRouter ??= await import(new URL('_content/forma/input/scripts/InputRouter.js', document.baseURI).href); }").ConfigureAwait(false);
        await WaitForPageStateAsync(page, DataViewState, selector, $"The data view {selector} didn't stand ready").ConfigureAwait(false);
    }

    /// <summary>Waits until the first node of the tree <paramref name="selector"/> names is enabled, which its nodes are once the tree's keys and its data view's script have attached.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The tree's selector.</param>
    /// <returns>A task that completes once the tree's first node is enabled.</returns>
    /// <remarks>
    /// In an early run it releases the scripts held first, since what it waits for is theirs to draw. It then waits on the page's
    /// progress, as <see cref="WaitForPageStateAsync"/> does, for a node disabled by itself or by any element holding it.
    /// </remarks>
    public static async Task WaitForTreeAsync(IPage page, string selector)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ScriptHold.ReleaseAsync(page).ConfigureAwait(false);
        await WaitForPageStateAsync(page, TreeState, selector, $"The tree {selector} didn't take input").ConfigureAwait(false);
    }

    /// <summary>Waits until the rich text canvas inside the element <paramref name="selector"/> names is enabled, which it is once its edits have attached.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The selector of the element holding the canvas.</param>
    /// <returns>A task that completes once the canvas is enabled.</returns>
    /// <remarks>In an early run it releases the scripts held first, since what it waits for is theirs to draw.</remarks>
    public static async Task WaitForCanvasAsync(IPage page, string selector)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ScriptHold.ReleaseAsync(page).ConfigureAwait(false);
        await Assertions.Expect(page.Locator(selector).Locator(".forma-composer-rich-text-canvas").First).ToBeEnabledAsync().ConfigureAwait(false);
    }

    /// <summary>Skips a check of a gesture in an early run.</summary>
    /// <param name="page">The page the gesture is made on.</param>
    /// <remarks>A gesture goes to the script listening as it begins, and an early run begins it while that script is held.</remarks>
    public static void SkipGestureInEarlyRun(IPage page)
        => Assert.SkipWhen(ScriptHold.IsInstalled(page), "A gesture goes to the script listening as it begins, and an early run begins it while that script is held.");

    /// <summary>Waits until <paramref name="element"/> holds the focus, failing with what holds it instead and, on a page <see cref="TypeAsync"/> typed into, how the keys reached it and where the focus moved since.</summary>
    /// <param name="page">The page.</param>
    /// <param name="element">The element expected to hold the focus.</param>
    /// <returns>A task that completes once the element holds the focus.</returns>
    public static async Task ExpectFocusedAsync(IPage page, ILocator element)
    {
        ArgumentNullException.ThrowIfNull(page);

        try
        {
            await Assertions.Expect(element).ToBeFocusedAsync().ConfigureAwait(false);
        }
        catch (PlaywrightException exception)
        {
            var focused = await page.EvaluateAsync<string>("() => document.activeElement === null ? 'nothing' : document.activeElement.outerHTML.slice(0, 300)").ConfigureAwait(false);
            var typing = await page.EvaluateAsync<string?>(ReadTyping).ConfigureAwait(false);
            Assert.Fail($"{exception.Message}{Environment.NewLine}The focus was on {focused}{(typing is null ? string.Empty : $"{Environment.NewLine}From the first key typed: {typing}.")}");
        }
    }

    /// <summary>Expects <paramref name="surface"/> to have left the page, describing, where it stays, whether it is open, its layer, the page's layers and where the focus is.</summary>
    /// <param name="page">The page.</param>
    /// <param name="surface">The surface expected gone.</param>
    /// <returns>A task that completes once the surface is gone.</returns>
    public static async Task ExpectRemovedAsync(IPage page, ILocator surface)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(surface);

        try
        {
            await Assertions.Expect(surface).ToHaveCountAsync(0).ConfigureAwait(false);
        }
        catch (PlaywrightException exception)
        {
            var staying = await surface.EvaluateAllAsync<string>("surfaces => surfaces.map(surface => `${surface.tagName.toLowerCase()}, ${surface.open === true ? 'open' : surface.open === false ? 'closed' : 'present'}, its layer ${surface.dataset.formaLayer ?? 'none'}`).join('; ')").ConfigureAwait(false);
            var layers = await page.EvaluateAsync<string>("() => [...document.querySelectorAll('[data-forma-layer]')].map(layer => `${layer.tagName.toLowerCase()} ${layer.dataset.formaLayer}`).join(', ') || 'none'").ConfigureAwait(false);
            var focused = await page.EvaluateAsync<string>("() => document.activeElement === null ? 'nothing' : document.activeElement.outerHTML.slice(0, 300)").ConfigureAwait(false);
            Assert.Fail($"{exception.Message}{Environment.NewLine}It stays: {staying}. The page's layers are {layers}, and the focus is on {focused}");
        }
    }

    /// <summary>Waits until the input router has placed <paramref name="scope"/> among the page's layers, which it does as an open surface registers.</summary>
    /// <param name="scope">The surface's element.</param>
    /// <returns>A task that completes once the surface carries its layer.</returns>
    /// <remarks>In an early run it releases the scripts held first, since what it waits for is theirs to draw.</remarks>
    public static async Task WaitForLayerAsync(ILocator scope)
    {
        ArgumentNullException.ThrowIfNull(scope);

        await ScriptHold.ReleaseAsync(scope.Page).ConfigureAwait(false);
        await Assertions.Expect(scope).ToHaveAttributeAsync("data-forma-layer", LayerPattern()).ConfigureAwait(false);
    }

    /// <summary>Waits until the popover or tooltip <paramref name="surface"/> stands where its placement put it, which it marks once it is placed at the size it was laid out at.</summary>
    /// <param name="surface">The popover's or the tooltip's element.</param>
    /// <returns>A task that completes once the surface is placed.</returns>
    public static async Task WaitForPlacedAsync(ILocator surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        await Assertions.Expect(surface).ToHaveAttributeAsync("data-forma-placed", string.Empty).ConfigureAwait(false);
    }

    /// <summary>Waits until an input inspector's listeners are attached to <paramref name="inspector"/>, which the inspector marks while they are.</summary>
    /// <param name="inspector">The inspector's element.</param>
    /// <returns>A task that completes once the inspector listens.</returns>
    /// <remarks>In an early run it releases the scripts held first, since what it waits for is theirs to draw.</remarks>
    public static async Task WaitForInspectingAsync(ILocator inspector)
    {
        ArgumentNullException.ThrowIfNull(inspector);

        await ScriptHold.ReleaseAsync(inspector.Page).ConfigureAwait(false);
        await Assertions.Expect(inspector).ToHaveAttributeAsync("data-forma-inspecting", string.Empty).ConfigureAwait(false);
    }

    // Waits in the page until the input router, the DOM engine and the DOM watcher have each had answered what it delivered to .NET, in
    // that order, so what an action the router delivered made the engine or the watcher deliver is answered too, noting which it waits
    // on. While an early run holds the page's scripts, the engine and the watcher have loaded nothing to deliver from.
    private const string SettleDeliveries = """
        async isHolding => {
            globalThis.formaSettling = 'input router';
            window.formaInputRouter ??= await import(new URL('_content/forma/input/scripts/InputRouter.js', document.baseURI).href);
            await window.formaInputRouter.delivered();

            if (!isHolding) {
                globalThis.formaSettling = 'DOM engine';
                window.formaDomEngine ??= await import(new URL('_content/forma/browser/scripts/DomEngine.js', document.baseURI).href);
                await window.formaDomEngine.delivered();
                globalThis.formaSettling = 'DOM watcher';
                window.formaDomWatcher ??= await import(new URL('_content/forma/browser/scripts/DomWatcher.js', document.baseURI).href);
                await window.formaDomWatcher.delivered();
            }

            globalThis.formaSettling = null;
        }
        """;

    /// <summary>Waits until whatever the page sent its runtime before it has been answered: its events, through a round trip, and the actions, edits and states the input router, the DOM engine and the DOM watcher delivered to .NET, so a check reads that something didn't happen only once nothing on its way can still make it happen.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once the page's deliveries have been answered.</returns>
    /// <remarks>A round trip orders the runtime's own events, but what a script delivers to .NET, a route's action, a field's edit or a watch's state, is a call of its own, which can still be on its way once the round trip renders. The three scripts are asked in turn, each settling once every delivery it made before it was asked has been answered. A page whose deliveries go unanswered for the run's deadline fails the check, naming the script it waited on.</remarks>
    public static async Task SettleAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        await MakeRoundTripAsync(page).ConfigureAwait(false);

        try
        {
            await page.EvaluateAsync(SettleDeliveries, ScriptHold.IsHolding(page)).WaitAsync(TimeSpan.FromMilliseconds(StallTimeout), TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            var waiting = await ReadDescriptionAsync(page, "() => `what the ${globalThis.formaSettling} delivered to .NET went unanswered`", null).ConfigureAwait(false);
            throw new TimeoutException($"The page didn't settle within {StallTimeout / 1000} seconds: {waiting}.", exception);
        }
    }

    /// <summary>Makes a round trip through the runtime rendering the page: a press on the page's round trip, which the runtime handles after every event the page sent before it, and the count it renders in answer.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once the runtime has rendered its answer.</returns>
    /// <remarks>The runtime handles the page's events in the order the page sent them, and renders what each handler changed before it takes the next, so once the answer renders, whatever an earlier event did at once has rendered too; a check reads that something did not happen after one. The press is dispatched to the round trip itself, out of sight, so it moves no focus and leaves the page's selection alone.</remarks>
    public static async Task MakeRoundTripAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        var roundTrips = page.Locator("#round-trips");
        var made = int.Parse(await roundTrips.TextContentAsync().ConfigureAwait(false) ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        await page.Locator("#round-trip").DispatchEventAsync("click").ConfigureAwait(false);
        await Assertions.Expect(roundTrips).ToHaveTextAsync((made + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    /// <summary>Holds the clock the page's components measure time on where it stands, so from then on its time passes only as the check advances it through <see cref="AdvanceClockAsync"/>.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once the runtime holds the clock.</returns>
    /// <remarks>A timer a component makes once the clock is held fires as the check advances the clock to its time; one made before goes on in the machine's time. The press is dispatched to the page's clock control, out of sight, so it moves no focus.</remarks>
    public static async Task HoldClockAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        await page.Locator("#hold-clock").DispatchEventAsync("click").ConfigureAwait(false);
        await Assertions.Expect(page.Locator("#clock")).ToHaveTextAsync("held 0").ConfigureAwait(false);
    }

    /// <summary>Advances the clock the check holds on the page by <paramref name="by"/>, firing the timers the page's components made whose time comes within it.</summary>
    /// <param name="page">The page.</param>
    /// <param name="by">The time advanced, in whole milliseconds.</param>
    /// <returns>A task that completes once the runtime has advanced the clock and rendered where it stands.</returns>
    /// <remarks>The milliseconds travel as the detail of a press dispatched to the page's clock control, which the runtime handles after every event the page sent before it, so whatever those events started is timed by the clock first.</remarks>
    public static async Task AdvanceClockAsync(IPage page, TimeSpan by)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentOutOfRangeException.ThrowIfLessThan(by, TimeSpan.Zero);

        var clock = page.Locator("#clock");
        var state = await clock.TextContentAsync().ConfigureAwait(false) ?? string.Empty;

        if (!state.StartsWith("held ", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The page's clock reads '{state}'; a check advances it once it holds it.");
        }

        var elapsed = double.Parse(state["held ".Length..], System.Globalization.CultureInfo.InvariantCulture) + Math.Round(by.TotalMilliseconds);
        await page.Locator("#advance-clock").DispatchEventAsync("click", new { detail = (long)Math.Round(by.TotalMilliseconds) }).ConfigureAwait(false);
        await Assertions.Expect(clock).ToHaveTextAsync($"held {elapsed.ToString(System.Globalization.CultureInfo.InvariantCulture)}").ConfigureAwait(false);
    }

    /// <summary>Types <paramref name="text"/> as a keyboard does, one key after another, each stamped as it was pressed.</summary>
    /// <remarks>
    /// A type-ahead measures its pause between the times its keys were pressed. Playwright sends a key once the page has taken the
    /// one before, and the browser stamps it as it arrives, so on a page busy with what a key did, as WebAssembly is while a list
    /// opens, the keys of one word stand further apart than the pause. In Chromium and WebView2 the keys go through the browser's
    /// own protocol instead, stamped a typist's interval apart from when typing starts, whenever the page takes them. Each key
    /// Playwright sends to Android's web view is a round trip through adb, so there the device's own input queues the keys at once,
    /// each stamped as it was pressed, as a hardware keyboard's are. WebKit's protocol takes no stamp, so there Playwright types. In an early
    /// run the whole text is one action, which releases the scripts held once all of it has landed.
    /// The page records each key it takes and each move of its focus from then on, which <see cref="ExpectFocusedAsync"/> tells
    /// where the focus doesn't land.
    /// </remarks>
    /// <param name="page">The page typed into.</param>
    /// <param name="runtime">The runtime the page runs in.</param>
    /// <param name="text">The text typed.</param>
    /// <returns>A task that completes once every key is pressed.</returns>
    public static async Task TypeAsync(IPage page, string runtime, string text)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(text);

        // Each character is typed as the one key that types it, and the device's shell reads the text before its input types it,
        // so the text carries letters, digits and spaces alone.
        if (!text.All(character => char.IsAsciiLetterOrDigit(character) || character == ' '))
        {
            throw new InvalidOperationException($"\"{text}\" holds a character a check doesn't type; a check types letters, digits and spaces.");
        }

        await page.EvaluateAsync(RecordTyping).ConfigureAwait(false);
        await ScriptHold.ActAsync(page, () => TypeKeysAsync(page, runtime, text)).ConfigureAwait(false);
    }

    // Types each key of the text in the runtime, as TypeAsync sets out.
    private static async Task TypeKeysAsync(IPage page, string runtime, string text)
    {
        switch (runtime)
        {
            case "android":
                await TypeOnDeviceAsync(page, text).ConfigureAwait(false);
                break;
            case "webkit":
                await page.Keyboard.TypeAsync(text).ConfigureAwait(false);
                break;
            default:
                await TypeStampedKeysAsync(page, text).ConfigureAwait(false);
                break;
        }
    }

    // The device's input types into the window holding the device's focus, and reports nothing where no window holds it, and the page
    // takes the keys on the element holding its own, so typing fails at once, naming what holds the focus and where it last moved, where
    // the check host's window doesn't hold the device's or no element holds the page's. The page records each key it takes, and typing goes
    // on once every key has reached it, or fails, once the page stops changing, with the keys that did, where both focuses stand and where
    // the device's last moved, so keys lost on their way fail as lost rather than as what they didn't do.
    private static async Task TypeOnDeviceAsync(IPage page, string text)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var window = await AndroidDevice.GetFocusedWindowAsync(cancellationToken).ConfigureAwait(false);

        if (!window.Contains($"{AndroidCheckApplication.PackageName}/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The device's input focus isn't on the check host's window, so the keys typed would reach another or none; the window manager names {window}, and the focus last moved:{Environment.NewLine}{await AndroidDevice.GetFocusMovesAsync(cancellationToken).ConfigureAwait(false)}");
        }

        var focused = await page.EvaluateAsync<string?>($"() => {{ {DescribeElement} return document.activeElement === null || document.activeElement === document.body ? null : describe(document.activeElement); }}").ConfigureAwait(false)
            ?? throw new InvalidOperationException("No element of the page holds its focus, so the keys typed would reach none.");
        await page.EvaluateAsync("() => { if (!globalThis.formaKeysTaken) { addEventListener('keydown', event => globalThis.formaKeysTaken.push(event.key), { capture: true }); } globalThis.formaKeysTaken = []; }").ConfigureAwait(false);

        // The device's input writes a space as its own %s.
        await AndroidDevice.RunAdbAsync(["shell", "input", "text", text.Replace(" ", "%s", StringComparison.Ordinal)], cancellationToken).ConfigureAwait(false);

        try
        {
            await WaitInPageAsync(
                page,
                "count => globalThis.formaKeysTaken.filter(key => key.length === 1).length >= count",
                $"count => {{ {DescribeElement} return `it took ${{globalThis.formaKeysTaken.length === 0 ? 'none' : globalThis.formaKeysTaken.join(', ')}} of the ${{count}} keys, its focus on ${{describe(document.activeElement)}}`; }}",
                text.Length,
                $"The keys of \"{text}\" the device typed into the page didn't all reach it, typed with the device's focus on {window} and the page's on {focused}").ConfigureAwait(false);
        }
        catch (PageStallException exception)
        {
            throw new PageStallException($"{exception.Message} The window manager names {await AndroidDevice.GetFocusedWindowAsync(cancellationToken).ConfigureAwait(false)} now, and the device's focus last moved:{Environment.NewLine}{await AndroidDevice.GetFocusMovesAsync(cancellationToken).ConfigureAwait(false)}", exception);
        }
    }

    /// <summary>Waits until Blazor's file input listens on the element <paramref name="selector"/> names.</summary>
    /// <param name="page">The page read.</param>
    /// <param name="selector">The file input's selector.</param>
    /// <returns>A task that completes once the input listens.</returns>
    public static Task WaitForFileInputAsync(IPage page, string selector)
        => WaitInPageAsync(
            page,
            "selector => document.querySelector(selector)?._blazorInputFileNextFileId !== undefined",
            "selector => document.querySelector(selector) === null ? 'nothing on the page matches it' : 'Blazor never attached its file input to it'",
            selector,
            $"Blazor's file input didn't listen on {selector}");

    // A check in a web view opens its page in a native window of its own, through the application's first web view, at the size a
    // check's page has in a browser. A page it prepares opens at the check host's blank page, which Blazor never starts on, and loads
    // the check's page once prepared, as a browser's page opens prepared, so Blazor starts once in the web view: a web view keeps the
    // renderer of the page it left until the next page attaches its own, and a render that renderer makes meanwhile reaches the next
    // page before that page can take it, which ends the check host. Every web view shares the application's context, so before the
    // check's page opens, what the pages stored and the application's theme choice are put back as the application started with them,
    // and the check's end takes back what it routed and granted, and closes its web view. The check takes its turn before it asks for
    // the application, which its turn finds answering or starts anew, and names the web view it opens, so it finds its own however late
    // another opens, and closes it by that name however far the check came; both presses go through the first web view, which takes
    // them in turn, so a close follows the open it closes. Each step of the end is bounded; an end that fails, or that finds the
    // application stopped, is reported beside whatever the check failed with and leaves the application to start anew at the next
    // check's turn. Whatever fails on the way, the turn passes on and no native window stays open, and a check past its limit is ended
    // the same way.
    private static async Task<(IBrowserContext Context, IPage Page)> OpenInWebViewAsync(BrowserHost host, string path, Func<IPage, Task>? prepare)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "WebView2 runs on Windows alone, so the web view's checks run in the Windows gate.");

        await host.WebViewTurn.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        WebViewApplication application;
        IPage control;

        try
        {
            (application, control) = await host.GetWebViewApplicationAsync().ConfigureAwait(false);
        }
        catch
        {
            host.WebViewTurn.Release();

            throw;
        }

        var name = $"check-{Guid.NewGuid().ToString("N", System.Globalization.CultureInfo.InvariantCulture)[..8]}";
        var hasEnded = 0;
        IPage? page = null;
        var turnFrom = application.LineCount;
        LibraryLog.DescribeOnFailure("the check host", () => application.GetLinesAfter(turnFrom));

        async Task CloseAsync()
        {
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            if (page is not null)
            {
                page.Close += (_, _) => closed.TrySetResult();
                await page.Context.UnrouteAllAsync().ConfigureAwait(false);
                await page.Context.ClearPermissionsAsync().ConfigureAwait(false);
            }

            await control.Locator("#other").FillAsync(name).ConfigureAwait(false);
            await control.Locator("#other").BlurAsync().ConfigureAwait(false);
            await control.Locator("#close-other").ClickAsync().ConfigureAwait(false);

            if (page is { IsClosed: false })
            {
                try
                {
                    await closed.Task.WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                }
                catch (TimeoutException exception)
                {
                    throw new TimeoutException($"The web view {name} didn't close within 30 seconds of its check's end.", exception);
                }
            }
        }

        async Task EndAsync()
        {
            if (Interlocked.Exchange(ref hasEnded, 1) == 1)
            {
                return;
            }

            try
            {
                var failures = new List<Exception>();

                if (!application.HasStopped)
                {
                    await RunEndStepAsync(() => page is null ? Task.CompletedTask : PolicyViolations.CollectAsync(page), failures).ConfigureAwait(false);
                    await RunEndStepAsync(() => CloseAsync().WaitAsync(EndStepTimeout), failures).ConfigureAwait(false);
                }

                if (application.HasStopped)
                {
                    failures.Add(new InvalidOperationException($"The check host stopped before the check in its web view {name} ended."));
                }

                if (failures.Count > 0)
                {
                    host.DiscardWebViewApplication(application);
                    CheckLifetime.RecordEndFailure(new AggregateException($"The check's end in its web view {name} failed, so the check host starts anew for the next check. It last wrote:{Environment.NewLine}{application.GetOutput(80)}", failures));
                }
            }
            finally
            {
                host.WebViewTurn.Release();
            }
        }

        var end = CheckLifetime.AddEnd($"its web view {name}", EndAsync, () => page is null ? [] : [page]);

        try
        {
            // What the application keeps from the check before, what its pages stored and its theme choice, goes before this one's page opens.
            await ClearStorageAsync(control).ConfigureAwait(false);
            await ResetApplicationAsync(control).ConfigureAwait(false);
            await control.Locator("#start-path").FillAsync(prepare is null ? $"/webview/{path}" : WebViewCheckHost.GetBlankPath(name)).ConfigureAwait(false);
            await control.Locator("#start-path").BlurAsync().ConfigureAwait(false);
            await control.Locator("#open-as").FillAsync(name).ConfigureAwait(false);
            await control.Locator("#open-as").BlurAsync().ConfigureAwait(false);
            await control.Locator("#open").ClickAsync().ConfigureAwait(false);
            page = prepare is null ? await application.GetWebViewAsync(name).ConfigureAwait(false) : await application.GetBlankWebViewAsync(name).ConfigureAwait(false);
            var problems = WatchProblems(page);
            await page.SetViewportSizeAsync(1280, 720).ConfigureAwait(false);

            if (prepare is not null)
            {
                await prepare(page).ConfigureAwait(false);
                await PageNavigations.GotoAsync(page, new Uri(new Uri(page.Url), $"/webview/{path}").ToString()).ConfigureAwait(false);
            }

            await WaitForRendererAsync(page, "WebView", problems, () => application.GetOutput(80)).ConfigureAwait(false);
        }
        catch
        {
            await end().ConfigureAwait(false);

            throw;
        }

        return (CheckContext.Create(page.Context, end), page);
    }

    // A check on Android opens its page in the check host's one web view, through a connection of its own, at the size a check's page
    // has in a browser, loading the page afresh at its address, which starts the web view's scope anew as a new web view's does. Checks
    // take the web view in turn, each taking its turn before it asks for the application, which its turn finds answering or starts
    // afresh. Before the check's page loads, what the pages stored, the application's theme choice and the pointer are put back as the
    // application started with them, the pointer off the page, and closing the connection at the check's end takes back what the check
    // added and the permissions it granted.
    // A build named that doesn't exist fails the check rather than skipping it. Each step of the end is bounded, and a failing one is reported beside whatever the check failed with and leaves the
    // application to start afresh at the next check's turn; the turn passes on however the end goes, and a check past its limit is
    // ended the same way.
    private static async Task<(IBrowserContext Context, IPage Page)> OpenOnAndroidAsync(BrowserHost host, string path, Func<IPage, Task>? prepare)
    {
        var build = AndroidDevice.GetBuild("FORMA_BROWSER_ANDROID_CHECKS");
        Assert.SkipWhen(build is null, "No Android build of the check host is named; the browser step builds one where -Android asks for it and names it in FORMA_BROWSER_ANDROID_CHECKS.");
        Assert.SkipUnless(await AndroidDevice.IsAttachedAsync(TestContext.Current.CancellationToken).ConfigureAwait(false), "No Android device or emulator is attached.");

        await host.AndroidTurn.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        AndroidCheckApplication application;

        try
        {
            application = await host.GetAndroidApplicationAsync(build).ConfigureAwait(false);
        }
        catch
        {
            host.AndroidTurn.Release();

            throw;
        }

        IBrowser? browser = null;
        IPage? checkPage = null;
        var hasEnded = 0;

        async Task EndAsync()
        {
            if (Interlocked.Exchange(ref hasEnded, 1) == 1)
            {
                return;
            }

            try
            {
                var failures = new List<Exception>();

                if (browser is not null)
                {
                    await RunEndStepAsync(() => checkPage is null ? Task.CompletedTask : PolicyViolations.CollectAsync(checkPage), failures).ConfigureAwait(false);
                    await RunEndStepAsync(() => checkPage is null ? Task.CompletedTask : checkPage.Context.ClearPermissionsAsync().WaitAsync(EndStepTimeout), failures).ConfigureAwait(false);
                    await RunEndStepAsync(() => browser.CloseAsync().WaitAsync(EndStepTimeout), failures).ConfigureAwait(false);
                }

                if (failures.Count > 0)
                {
                    host.DiscardAndroidApplication(application);
                    CheckLifetime.RecordEndFailure(new AggregateException("The check's end in the Android check host failed, so the check host starts afresh for the next check.", failures));
                }
            }
            finally
            {
                host.AndroidTurn.Release();
            }
        }

        var end = CheckLifetime.AddEnd("its page in the Android check host", EndAsync, () => checkPage is null ? [] : [checkPage]);

        try
        {
            (browser, var page) = await application.ConnectAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            checkPage = page;
            var problems = WatchProblems(page);
            await page.SetViewportSizeAsync(1280, 720).ConfigureAwait(false);

            // The last check's page moves in-app to the root, which no check page renders, so its renderer is quiet as the next page loads;
            // the first check of a run meets an application just started, whose web view may not have loaded Blazor yet.
            await PageStates.WaitUntilAsync(page, "() => typeof globalThis.Blazor?.navigateTo === 'function'", "() => `Blazor ${globalThis.Blazor ? 'stands without navigateTo' : 'is missing'} at ${location.href}`", null, "The web view's Blazor didn't load").ConfigureAwait(false);
            await page.EvaluateAsync("() => Blazor.navigateTo('/')").ConfigureAwait(false);
            await PageStates.WaitUntilAsync(page, "() => location.pathname === '/'", "() => `the web view stands at ${location.href}`", null, "The web view didn't move to its root").ConfigureAwait(false);
            await MakeRoundTripAsync(page).ConfigureAwait(false);

            // What the application keeps from the check before, what its pages stored, its theme choice and the pointer, goes before this
            // one's page loads. The web view keeps the pointer where the check before last moved it, even across a page's load, so the pointer
            // moves off the page, and nothing on this check's page starts under it.
            await ClearStorageAsync(page).ConfigureAwait(false);
            await ResetApplicationAsync(page).ConfigureAwait(false);
            await page.Mouse.MoveAsync(-1, -1).ConfigureAwait(false);

            if (prepare is not null)
            {
                await prepare(page).ConfigureAwait(false);
            }

            await PageNavigations.GotoAsync(page, new Uri(new Uri(page.Url), $"/android/{path}").ToString()).ConfigureAwait(false);
            await WaitForRendererAsync(page, "WebView", problems).ConfigureAwait(false);

            return (CheckContext.Create(page.Context, end), page);
        }
        catch
        {
            await end().ConfigureAwait(false);

            throw;
        }
    }

    // The page turns interactive however long a busy machine takes to download and start its runtime, and one that stops on its way fails
    // with what it reported, its errors and the requests that failed, and in a web view with what the check host last wrote, beside the
    // wait's own message.
    private static async Task WaitForRendererAsync(IPage page, string renderer, System.Collections.Concurrent.ConcurrentQueue<string> problems, Func<string>? readHostOutput = null)
    {
        try
        {
            await PageStates.WaitForRuntimeAsync(page, "#runtime", $"^{renderer} True$").ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException or PlaywrightException && (!problems.IsEmpty || readHostOutput is not null))
        {
            var reported = problems.IsEmpty ? string.Empty : $"{Environment.NewLine}The page reported:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}";
            var written = readHostOutput is null ? string.Empty : $"{Environment.NewLine}The check host last wrote:{Environment.NewLine}{readHostOutput()}";

            throw new TimeoutException($"{ex.Message}{reported}{written}", ex);
        }
    }

    // Clears what the pages of the page's origin stored, which every page of an application outliving a check shares from one check to the
    // next: its cookies, its local and session storage, its databases and its caches.
    private static async Task ClearStorageAsync(IPage page)
    {
        var session = await page.Context.NewCDPSessionAsync(page).ConfigureAwait(false);

        try
        {
            await session.SendAsync("Storage.clearDataForOrigin", new()
            {
                ["origin"] = new Uri(page.Url).GetLeftPart(UriPartial.Authority),
                ["storageTypes"] = "cookies,local_storage,indexeddb,websql,cache_storage,service_workers,file_systems",
            }).ConfigureAwait(false);
        }
        finally
        {
            await session.DetachAsync().ConfigureAwait(false);
        }

        await page.EvaluateAsync("() => sessionStorage.clear()").ConfigureAwait(false);
    }

    // Puts back the choices an application outliving a check keeps from one check to the next, its theme choice, through the page's
    // scaffolding, once the switch is applied and, where it changed the application's choice, the document the page shows draws it: the
    // application's coordinator has each web view's document follow a choice in the web view's own time, and in Android's one web view a
    // follow drawn late would land in the next check's page, over what that check set on its root.
    private static async Task ResetApplicationAsync(IPage page)
    {
        var resets = page.Locator("#application-resets");
        var made = int.Parse(await resets.TextContentAsync().ConfigureAwait(false) ?? "0", System.Globalization.CultureInfo.InvariantCulture);
        await page.Locator("#reset-application").DispatchEventAsync("click").ConfigureAwait(false);
        await Assertions.Expect(resets).ToHaveTextAsync((made + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
        await WaitForPageStateAsync(page, DefaultThemeFollowedState, null, "The web view's document didn't follow the application's switch to its default theme choice").ConfigureAwait(false);
    }

    // Whether the document's root draws the default theme choice the reset's scaffolding names as followed, which it names only where the
    // reset changed the application's choice.
    private const string DefaultThemeFollowedState = """
        () => {
            const resets = document.getElementById('application-resets');
            const root = document.documentElement;

            return resets.dataset.followedTheme === undefined
                || (root.dataset.formaTheme === resets.dataset.followedTheme && root.dataset.formaScheme === resets.dataset.followedScheme)
                ? { isReached: true }
                : { isReached: false, description: `its root draws ${root.dataset.formaTheme ?? 'no theme'} ${root.dataset.formaScheme ?? 'in no scheme'}, where the default is ${resets.dataset.followedTheme} ${resets.dataset.followedScheme}` };
        }
        """;

    // Runs one step of a check's end, adding what it failed with to the failures, so each step runs however the one before it went.
    private static async Task RunEndStepAsync(Func<Task> step, List<Exception> failures)
    {
        var running = step();
        await running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        if (running.Exception is { } exception)
        {
            failures.Add(exception.InnerExceptions is [var single] ? single : exception);
        }
        else if (running.IsCanceled)
        {
            failures.Add(new OperationCanceledException("A step of the check's end was cancelled."));
        }
    }

    // What a page reports going wrong: its console's errors, its uncaught errors and the requests that failed. Each is also written to
    // the check's output, which the runner prints with whatever failure the check ends in.
    private static System.Collections.Concurrent.ConcurrentQueue<string> WatchProblems(IPage page)
    {
        var problems = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var output = TestContext.Current.TestOutputHelper;

        void Report(string problem)
        {
            problems.Enqueue(problem);

            try
            {
                output?.WriteLine($"The page reported {problem}");
            }
            catch (InvalidOperationException)
            {
                // The check has ended, and its output with it.
            }
        }

        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                Report($"console: {message.Text}");
            }
        };
        page.PageError += (_, error) => Report($"error: {error}");
        page.RequestFailed += (_, request) => Report($"request: {request.Url} {request.Failure}");

        return problems;
    }

    // Types each key through Chromium's own protocol, which takes the time a key was pressed in seconds since the Unix epoch, each key
    // pressed a typist's interval after the one before.
    private static async Task TypeStampedKeysAsync(IPage page, string text)
    {
        var session = await page.Context.NewCDPSessionAsync(page).ConfigureAwait(false);
        var typedAt = DateTimeOffset.UtcNow;

        try
        {
            for (var index = 0; index < text.Length; index++)
            {
                var key = text[index].ToString();
                var (code, virtualKeyCode) = GetKeyCodes(text[index]);
                var pressedAt = typedAt + (KeyInterval * index);

                await session.SendAsync("Input.dispatchKeyEvent", new()
                {
                    ["type"] = "keyDown",
                    ["key"] = key,
                    ["code"] = code,
                    ["windowsVirtualKeyCode"] = virtualKeyCode,
                    ["text"] = key,
                    ["unmodifiedText"] = key,
                    ["timestamp"] = (pressedAt - DateTimeOffset.UnixEpoch).TotalSeconds,
                }).ConfigureAwait(false);
                await session.SendAsync("Input.dispatchKeyEvent", new()
                {
                    ["type"] = "keyUp",
                    ["key"] = key,
                    ["code"] = code,
                    ["windowsVirtualKeyCode"] = virtualKeyCode,
                    ["timestamp"] = (pressedAt + (KeyInterval / 2) - DateTimeOffset.UnixEpoch).TotalSeconds,
                }).ConfigureAwait(false);
            }
        }
        finally
        {
            await session.DetachAsync().ConfigureAwait(false);
        }
    }

    // The code and the Windows virtual key code of the key that types a letter, a digit or a space.
    private static (string Code, int VirtualKeyCode) GetKeyCodes(char character)
        => character switch
        {
            ' ' => ("Space", ' '),
            >= '0' and <= '9' => ($"Digit{character}", character),
            _ => ($"Key{char.ToUpperInvariant(character)}", char.ToUpperInvariant(character)),
        };

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d+$")]
    private static partial System.Text.RegularExpressions.Regex LayerPattern();

    [System.Text.RegularExpressions.GeneratedRegex("""@page "/\{Runtime\}/(?<path>[^"]+)"$""", System.Text.RegularExpressions.RegexOptions.Multiline)]
    private static partial System.Text.RegularExpressions.Regex PageRoute();
}
