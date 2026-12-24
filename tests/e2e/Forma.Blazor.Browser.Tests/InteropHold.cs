namespace Forma.Blazor.Browser.Tests;

using System.Text.Json;

/// <summary>The hold a check keeps on the calls a page's runtime makes into a script function, as the input router's registration of a scope, on the calls the page's scripts make to a .NET method, as a field's edits, or on the transfer of a value past what a call holds: each such call waits in the page until the check releases the hold, as a busy page answers a component's attach late or a busy connection carries a script's report late.</summary>
/// <remarks>The page wraps the interop dispatcher Blazor attaches for its runtime, the Server's circuit's, WebAssembly's or a web view's, so a call to the function whose arguments match the hold's pattern goes on only once the check releases the hold, and every call after the release goes on at once. Another script's function of the same name, called with other arguments, as a coordinator's registration as the page starts, goes on unheld. A hold from the moment the page shows its runtime interactive holds every call the runtime makes from then on, whatever its function. A hold on a .NET method holds each call a script makes to it, in the order made, while every other call goes on, so a call made after a held one reaches .NET first; the page notes each call its scripts make to .NET and when .NET has answered it, so a check can wait for .NET to have taken one.</remarks>
public static class InteropHold
{
    /// <summary>The input router's registration of a scope on an element: <c>register</c>, called with the element's reference first.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeRegistration = ("register", """^\[\{"__internalId":""");

    /// <summary>The rich text canvas's script giving the canvas the focus: <c>focus</c>, called with no arguments.</summary>
    public static readonly (string Function, string ArgumentsPattern) CanvasFocus = ("focus", """^\[\]$""");

    /// <summary>The rich text canvas's script putting a link dialog's link in: <c>exec</c>, called with <c>createLink</c> first.</summary>
    public static readonly (string Function, string ArgumentsPattern) CanvasLink = ("exec", """^\["createLink",""");

    /// <summary>The .NET method a text field's edits are delivered to, which the DOM engine calls as the field's text changes or commits.</summary>
    public const string EditDelivery = "EditAsync";

    /// <summary>The input router's update of a registered scope's profile: <c>update</c>, called with the profile and its routes.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeUpdate = ("update", "\"routes\":");

    /// <summary>A frame's script attaching to it: <c>attach</c>, called with the frame's options, its drag region's class among them.</summary>
    public static readonly (string Function, string ArgumentsPattern) FrameAttach = ("attach", "\"dragRegionClass\":");

    /// <summary>A virtualized list's script attaching to it: <c>attach</c>, called with the list's options, its spacers' attribute among them.</summary>
    public static readonly (string Function, string ArgumentsPattern) VirtualizeAttach = ("attach", "\"spacerAttribute\":");

    /// <summary>The DOM watcher's report to its owner in .NET that the reader left the element whose focus it watches: <c>NotifyAsync</c>, with a focus state that isn't within.</summary>
    public static readonly (string Method, string ArgumentsPattern) FocusLeaving = ("NotifyAsync", "\"isWithin\":false");

    // Wraps each dispatcher Blazor attaches as it publishes its interop module. Toward the page's scripts it holds until the release the
    // calls to the functions named whose arguments, as the JSON the runtime sends, match the pattern, or, where no function is named,
    // every call made once the check page's runtime marker reads interactive. Toward .NET it holds the calls to the method named, noting
    // each call the page's scripts make to .NET and whether .NET has answered it.
    private const string HoldingCalls = """
        ((direction, name, argumentsPattern) => {
            const held = new RegExp(argumentsPattern);
            const names = name === null ? null : [].concat(name);
            const isInteractive = () => / True$/.test(document.getElementById('runtime')?.textContent ?? '');
            const isScriptCallHeld = (identifier, argsJson) => direction === 'script' && (names === null ? isInteractive() : names.includes(identifier) && held.test(argsJson));
            const describe = args => {
                try {
                    return JSON.stringify(args) ?? '';
                } catch {
                    return '';
                }
            };
            let release;
            const released = new Promise(resolve => { release = resolve; });
            globalThis.formaReleaseInterop = () => release();
            const dotNetCalls = [];
            globalThis.formaCountDotNetCalls = () => dotNetCalls.length;
            globalThis.formaIsDotNetCallAnswered = (method, pattern, since) => {
                const expected = new RegExp(pattern);

                return dotNetCalls.slice(since).some(call => call.isAnswered && call.method === method && expected.test(describe(call.args)));
            };
            let dotNet;
            Object.defineProperty(globalThis, 'DotNet', {
                configurable: true,
                get: () => dotNet,
                set: value => {
                    dotNet = value;
                    const attachDispatcher = value.attachDispatcher;
                    value.attachDispatcher = function (...args) {
                        const dispatcher = attachDispatcher.apply(this, args);
                        const beginInvoke = dispatcher.beginInvokeJSFromDotNet;
                        dispatcher.beginInvokeJSFromDotNet = function (asyncHandle, identifier, argsJson, ...rest) {
                            return isScriptCallHeld(identifier, argsJson)
                                ? released.then(() => beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest))
                                : beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest);
                        };
                        const invokeDotNet = dispatcher.invokeDotNetMethodAsync;

                        if (direction === 'dotnet') {
                            dispatcher.invokeDotNetMethodAsync = function (assemblyName, method, objectId, callArgs) {
                                const call = { method, args: callArgs, isAnswered: false };
                                dotNetCalls.push(call);
                                const answer = method === name
                                    ? released.then(() => invokeDotNet.call(this, assemblyName, method, objectId, callArgs))
                                    : invokeDotNet.call(this, assemblyName, method, objectId, callArgs);
                                answer.then(() => { call.isAnswered = true; }, () => { call.isAnswered = true; });

                                return answer;
                            };
                        }

                        return dispatcher;
                    };
                },
            });
        })
        """;

    /// <summary>Holds every call <paramref name="page"/>'s runtime makes to <paramref name="call"/>'s function with arguments its pattern matches, from the page's start until <see cref="ReleaseAsync"/>.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <param name="call">The function held and the pattern the JSON of its arguments matches, as <see cref="ScopeRegistration"/>.</param>
    /// <returns>A task that completes once the page holds the calls.</returns>
    public static Task InstallAsync(IPage page, (string Function, string ArgumentsPattern) call)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.AddInitScriptAsync($"{HoldingCalls}('script', {JsonSerializer.Serialize(call.Function)}, {JsonSerializer.Serialize(call.ArgumentsPattern)});");
    }

    /// <summary>Holds every call <paramref name="page"/>'s runtime makes into a script from the moment the check page shows the runtime interactive, its runtime marker reading true, until <see cref="ReleaseAsync"/>, as a slow connection delivers late whatever .NET sends after the render that made the page interactive.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <returns>A task that completes once the page holds the calls.</returns>
    public static Task InstallOnceInteractiveAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.AddInitScriptAsync($"{HoldingCalls}('script', null, '');");
    }

    /// <summary>Holds every call <paramref name="page"/>'s scripts make to the .NET method <paramref name="method"/>, from the page's start until <see cref="ReleaseAsync"/>.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <param name="method">The .NET method held, as <see cref="EditDelivery"/>.</param>
    /// <returns>A task that completes once the page holds the calls.</returns>
    public static Task InstallDeliveryAsync(IPage page, string method)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);

        return page.AddInitScriptAsync($"{HoldingCalls}('dotnet', {JsonSerializer.Serialize(method)}, '');");
    }

    /// <summary>Holds every transfer to .NET of a value <paramref name="page"/>'s scripts hand it past what a call holds, from the page's start until <see cref="ReleaseAsync"/>, as a slow connection delivers a text of megabytes late: the call that sends the value's chunks, the Server's, and each call reading a chunk, WebAssembly's and a web view's.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <returns>A task that completes once the page holds the transfers.</returns>
    /// <remarks>The call carrying the value reaches .NET at once, so .NET knows the value is on its way while its chunks are held.</remarks>
    public static Task InstallOnTransfersAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.AddInitScriptAsync($"{HoldingCalls}('script', ['Blazor._internal.sendJSDataStream', 'Blazor._internal.getJSDataStreamChunk'], '');");
    }

    /// <summary>Makes <paramref name="act"/>, then waits until .NET has answered a call <paramref name="page"/>'s scripts made from its start on to <paramref name="call"/>'s method with arguments its pattern matches, which .NET does once the method has done its work.</summary>
    /// <param name="page">The page, which holds a .NET method's calls through <see cref="InstallDeliveryAsync"/>.</param>
    /// <param name="call">The method and the pattern the JSON of its arguments matches, as <see cref="FocusLeaving"/>.</param>
    /// <param name="act">What the check does that makes the page call the method.</param>
    /// <returns>A task that completes once .NET has answered such a call.</returns>
    public static async Task ActUntilAnsweredAsync(IPage page, (string Method, string ArgumentsPattern) call, Func<Task> act)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(act);

        var since = await page.EvaluateAsync<int>("() => globalThis.formaCountDotNetCalls()").ConfigureAwait(false);
        await act().ConfigureAwait(false);
        await ComponentChecks.WaitForPageStateAsync(
            page,
            "([method, pattern, since]) => ({ isReached: globalThis.formaIsDotNetCallAnswered(method, pattern, since), description: `no call to ${method} matching ${pattern} was answered` })",
            new object[] { call.Method, call.ArgumentsPattern, since },
            $".NET didn't answer a call to {call.Method}").ConfigureAwait(false);
    }

    /// <summary>Releases the calls <paramref name="page"/> holds, and every call after them.</summary>
    /// <param name="page">The page.</param>
    /// <returns>A task that completes once the page has released them.</returns>
    public static Task ReleaseAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync("() => globalThis.formaReleaseInterop()");
    }
}
