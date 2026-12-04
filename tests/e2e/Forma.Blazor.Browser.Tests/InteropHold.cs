namespace Forma.Blazor.Browser.Tests;

using System.Text.Json;

/// <summary>The hold a check keeps on the calls a page's runtime makes into a script function, as the input router's registration of a scope, or on the calls the page's scripts make to a .NET method, as a field's edits: each such call waits in the page until the check releases the hold, as a busy page answers a component's attach late or a busy connection carries a script's report late.</summary>
/// <remarks>The page wraps the interop dispatcher Blazor attaches for its runtime, the Server's circuit's, WebAssembly's or a web view's, so a call to the function whose arguments match the hold's pattern goes on only once the check releases the hold, and every call after the release goes on at once. Another script's function of the same name, called with other arguments, as a coordinator's registration as the page starts, goes on unheld. A hold from the moment the page shows its runtime interactive holds every call the runtime makes from then on, whatever its function. A hold on a .NET method holds each call a script makes to it, in the order made, while every other call goes on, so a call made after a held one reaches .NET first.</remarks>
public static class InteropHold
{
    /// <summary>The input router's registration of a scope on an element: <c>register</c>, called with the element's reference first.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeRegistration = ("register", """^\[\{"__internalId":""");

    /// <summary>The .NET method a text field's edits are delivered to, which the DOM engine calls as the field's text changes or commits.</summary>
    public const string EditDelivery = "EditAsync";

    /// <summary>The input router's update of a registered scope's profile: <c>update</c>, called with the profile and its routes.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeUpdate = ("update", "\"routes\":");

    /// <summary>A frame's script attaching to it: <c>attach</c>, called with the frame's options, its drag region's class among them.</summary>
    public static readonly (string Function, string ArgumentsPattern) FrameAttach = ("attach", "\"dragRegionClass\":");

    /// <summary>A virtualized list's script attaching to it: <c>attach</c>, called with the list's options, its spacers' attribute among them.</summary>
    public static readonly (string Function, string ArgumentsPattern) VirtualizeAttach = ("attach", "\"spacerAttribute\":");

    // Wraps each dispatcher Blazor attaches as it publishes its interop module, holding until the release the function's calls whose
    // arguments, as the JSON the runtime sends, match the pattern, or, where no function is named, every call made once the check page's
    // runtime marker reads interactive.
    private const string HoldingCalls = """
        ((name, argumentsPattern) => {
            const held = new RegExp(argumentsPattern);
            const isInteractive = () => / True$/.test(document.getElementById('runtime')?.textContent ?? '');
            const isHeld = (identifier, argsJson) => name === null ? isInteractive() : identifier === name && held.test(argsJson);
            let release;
            const released = new Promise(resolve => { release = resolve; });
            globalThis.formaReleaseInterop = () => release();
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
                            return isHeld(identifier, argsJson)
                                ? released.then(() => beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest))
                                : beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest);
                        };

                        return dispatcher;
                    };
                },
            });
        })
        """;

    // Wraps what each dispatcher Blazor attaches calls .NET through, holding until the release each call the page's scripts make to the
    // .NET method named.
    private const string HoldingDeliveries = """
        (method => {
            let release;
            const released = new Promise(resolve => { release = resolve; });
            globalThis.formaReleaseInterop = () => release();
            let dotNet;
            Object.defineProperty(globalThis, 'DotNet', {
                configurable: true,
                get: () => dotNet,
                set: value => {
                    dotNet = value;
                    const attachDispatcher = value.attachDispatcher;
                    value.attachDispatcher = function (target, ...args) {
                        const beginInvoke = target.beginInvokeDotNetFromJS;
                        target.beginInvokeDotNetFromJS = function (callId, assemblyName, methodIdentifier, ...rest) {
                            if (methodIdentifier !== method) {
                                return beginInvoke.call(this, callId, assemblyName, methodIdentifier, ...rest);
                            }

                            released.then(() => beginInvoke.call(this, callId, assemblyName, methodIdentifier, ...rest));
                        };

                        return attachDispatcher.call(this, target, ...args);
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

        return page.AddInitScriptAsync($"{HoldingCalls}({JsonSerializer.Serialize(call.Function)}, {JsonSerializer.Serialize(call.ArgumentsPattern)});");
    }

    /// <summary>Holds every call <paramref name="page"/>'s runtime makes into a script from the moment the check page shows the runtime interactive, its runtime marker reading true, until <see cref="ReleaseAsync"/>, as a slow connection delivers late whatever .NET sends after the render that made the page interactive.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <returns>A task that completes once the page holds the calls.</returns>
    public static Task InstallOnceInteractiveAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.AddInitScriptAsync($"{HoldingCalls}(null, '');");
    }

    /// <summary>Holds every call <paramref name="page"/>'s scripts make to the .NET method <paramref name="method"/>, from the page's start until <see cref="ReleaseAsync"/>.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <param name="method">The .NET method held, as <see cref="EditDelivery"/>.</param>
    /// <returns>A task that completes once the page holds the calls.</returns>
    public static Task InstallDeliveryAsync(IPage page, string method)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);

        return page.AddInitScriptAsync($"{HoldingDeliveries}({JsonSerializer.Serialize(method)});");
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
