namespace Forma.Blazor.Browser.Tests;

using System.Text.Json;

/// <summary>The hold a check keeps on the calls a page's runtime makes into a script function, as the input router's registration of a scope: each such call waits in the page until the check releases the hold, as a busy page answers a component's attach late.</summary>
/// <remarks>The page wraps the interop dispatcher Blazor attaches for its runtime, the Server's circuit's, WebAssembly's or a web view's, so a call to the function whose arguments match the hold's pattern goes on only once the check releases the hold, and every call after the release goes on at once. Another script's function of the same name, called with other arguments, as a coordinator's registration as the page starts, goes on unheld.</remarks>
public static class InteropHold
{
    /// <summary>The input router's registration of a scope on an element: <c>register</c>, called with the element's reference first.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeRegistration = ("register", """^\[\{"__internalId":""");

    /// <summary>The input router's update of a registered scope's profile: <c>update</c>, called with the profile and its routes.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeUpdate = ("update", "\"routes\":");

    // Wraps each dispatcher Blazor attaches as it publishes its interop module, holding the function's calls whose arguments, as the JSON
    // the runtime sends, match the pattern, until the release.
    private const string HoldingCalls = """
        ((name, argumentsPattern) => {
            const held = new RegExp(argumentsPattern);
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
                            return identifier === name && held.test(argsJson)
                                ? released.then(() => beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest))
                                : beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest);
                        };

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

        return page.AddInitScriptAsync($"{HoldingCalls}({JsonSerializer.Serialize(call.Function)}, {JsonSerializer.Serialize(call.ArgumentsPattern)});");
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
