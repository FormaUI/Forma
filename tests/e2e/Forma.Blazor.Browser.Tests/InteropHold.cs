namespace Forma.Blazor.Browser.Tests;

using System.Text.Json;

/// <summary>The hold a check keeps on the calls a page's runtime makes into a script function, as the input router's registration of a scope, on the calls the page's scripts make to a .NET method, as a field's edits, or on the transfer of a value past what a call holds: each such call waits in the page until the check releases the hold, as a busy page answers a component's attach late or a busy connection carries a script's report late.</summary>
/// <remarks>The page wraps the interop dispatcher Blazor attaches for its runtime, the Server's circuit's, WebAssembly's or a web view's, so a call to the function whose arguments match the hold's pattern goes on only once the check releases the hold, and every call after the release goes on at once. Another script's function of the same name, called with other arguments, as a coordinator's registration as the page starts, goes on unheld. A hold from the moment the page shows its runtime interactive holds every call the runtime makes from then on, whatever its function. A hold on a .NET method holds each call a script makes to it, in the order made, while every other call goes on, so a call made after a held one reaches .NET first; the page notes each call its scripts make to .NET and when .NET has answered it, so a check can wait for .NET to have taken one.</remarks>
public static class InteropHold
{
    /// <summary>The input router's registration of a scope on an element: the attachments module's <c>attach</c>, called with the router's key, generation and script, its <c>register</c>, and the element's reference.</summary>
    public static readonly (string Function, string ArgumentsPattern) ScopeRegistration = ("attach", """^\["[0-9a-f-]+",\d+,"[^"]*/InputRouter\.js","register",\{"__internalId":""");

    /// <summary>The rich text canvas's script giving the canvas the focus: <c>focus</c>, called with no arguments.</summary>
    public static readonly (string Function, string ArgumentsPattern) CanvasFocus = ("focus", """^\[\]$""");

    /// <summary>Blazor's focus of an element, which a component's context asks for: <c>Blazor._internal.domWrapper.focus</c>, called with the element's reference and a page that scrolls to it.</summary>
    public static readonly (string Function, string ArgumentsPattern) ElementFocus = ("Blazor._internal.domWrapper.focus", """^\[\{"__internalId":"[^"]+"\},false\]$""");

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

    /// <summary>Blazor's file input setting itself up on its input element: <c>Blazor._internal.InputFile.init</c>, called with the input's callbacks and the element.</summary>
    public static readonly (string Function, string ArgumentsPattern) FileInputSetUp = ("Blazor._internal.InputFile.init", "");

    // Wraps each dispatcher Blazor attaches as it publishes its interop module. Toward the page's scripts it holds until the release the
    // calls to the functions named whose arguments, as the JSON the runtime sends, match the pattern, or, where no function is named,
    // every call made once the check page's runtime marker reads interactive; or it loses the first call to the function named whose
    // arguments match, running and answering it never. Toward .NET it holds the calls to the method named, noting
    // each call the page's scripts make to .NET and whether .NET has answered it.
    private const string HoldingCalls = """
        ((direction, name, argumentsPattern) => {
            const held = new RegExp(argumentsPattern);
            const names = name === null ? null : [].concat(name);
            const isInteractive = () => / True$/.test(document.getElementById('runtime')?.textContent ?? '');
            const isScriptCallHeld = (identifier, argsJson) => direction === 'script' && (names === null ? isInteractive() : names.includes(identifier) && held.test(argsJson));
            let lostScriptCallCount = 0;
            globalThis.formaCountLostScriptCalls = () => lostScriptCallCount;
            const isScriptCallLost = (identifier, argsJson) => direction === 'lose' && lostScriptCallCount === 0 && names.includes(identifier) && held.test(argsJson);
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
            let heldScriptCallCount = 0;
            globalThis.formaCountHeldScriptCalls = () => heldScriptCallCount;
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
                            if (isScriptCallLost(identifier, argsJson)) {
                                lostScriptCallCount++;

                                return undefined;
                            }

                            if (!isScriptCallHeld(identifier, argsJson)) {
                                return beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest);
                            }

                            heldScriptCallCount++;

                            return released.then(() => beginInvoke.call(this, asyncHandle, identifier, argsJson, ...rest));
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

    /// <summary>Loses the first call <paramref name="page"/>'s runtime makes to <paramref name="call"/>'s function with arguments its pattern matches, which the page never runs and never answers, as a connection that drops loses a call on its way, and lets every later call through.</summary>
    /// <param name="page">The page, before it opens the check.</param>
    /// <param name="call">The function and the pattern the JSON of its arguments matches, as <see cref="FileInputSetUp"/>.</param>
    /// <returns>A task that completes once the page loses the call.</returns>
    public static Task InstallLossAsync(IPage page, (string Function, string ArgumentsPattern) call)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.AddInitScriptAsync($"{HoldingCalls}('lose', {JsonSerializer.Serialize(call.Function)}, {JsonSerializer.Serialize(call.ArgumentsPattern)});");
    }

    /// <summary>The number of calls into a script <paramref name="page"/>'s runtime made that <see cref="InstallLossAsync"/> lost.</summary>
    /// <param name="page">The page, losing a call into its scripts.</param>
    /// <returns>A task whose result is the number lost.</returns>
    public static Task<int> CountLostScriptCallsAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync<int>("() => globalThis.formaCountLostScriptCalls()");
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

    // Wraps the page's sockets' send, so from now on each message the Blazor circuit's connection sends that invokes the circuit's
    // acknowledgement of a render waits until the release, and every other message, as a script's answer to a call, goes on at once.
    // The connection batches the messages queued together into one frame, each the binary protocol's prefixed by its length as a
    // variable-length integer, each the text protocol's ended by a record separator, so a frame is split into its messages and only an
    // acknowledgement among them is held. Another socket's frames, and a frame that isn't the connection's messages, go on untouched.
    // The release lets go of any hold the page held before this one, then sends what this one held, in order.
    private const string HoldingRenderAcknowledgements = """
        () => {
            const target = 'OnRenderCompleted';
            const invocation = 1;
            const recordSeparator = '\x1e';
            const decoder = new TextDecoder();

            // The target of a binary invocation, an array of its type, its headers, its invocation's id and its target, as MessagePack
            // writes them; null for any other message, or one whose headers aren't empty, which the circuit's connection never sends.
            const binaryTargetOf = (bytes, start) => {
                let offset = start;
                const head = bytes[offset++];
                const isArray = (head & 0xf0) === 0x90 || head === 0xdc || head === 0xdd;
                offset += head === 0xdc ? 2 : head === 0xdd ? 4 : 0;

                if (!isArray || bytes[offset++] !== invocation || bytes[offset++] !== 0x80) {
                    return null;
                }

                const readString = () => {
                    const kind = bytes[offset++];
                    const length = (kind & 0xe0) === 0xa0 ? kind & 0x1f : kind === 0xd9 ? bytes[offset++] : kind === 0xda ? (bytes[offset++] << 8) | bytes[offset++] : -1;

                    if (length < 0) {
                        return null;
                    }

                    offset += length;

                    return decoder.decode(bytes.subarray(offset - length, offset));
                };

                if (bytes[offset] === 0xc0) {
                    offset++;
                } else if (readString() === null) {
                    return null;
                }

                return readString();
            };
            const splitBinary = bytes => {
                const messages = [];
                let offset = 0;

                while (offset < bytes.length) {
                    const start = offset;
                    let length = 0;
                    let shift = 0;
                    let byte;

                    do {
                        byte = bytes[offset++];
                        length += (byte & 0x7f) * 2 ** shift;
                        shift += 7;
                    } while (byte & 0x80);

                    const payload = offset;
                    offset += length;
                    messages.push({ bytes: bytes.slice(start, offset), isAcknowledgement: binaryTargetOf(bytes, payload) === target });
                }

                return messages;
            };
            const textTargetOf = message => {
                try {
                    const parsed = JSON.parse(message.slice(0, -1));

                    return parsed?.type === invocation ? parsed.target : null;
                } catch {
                    return null;
                }
            };
            const joinBinary = messages => {
                const joined = new Uint8Array(messages.reduce((total, message) => total + message.length, 0));
                messages.reduce((offset, message) => { joined.set(message, offset); return offset + message.length; }, 0);

                return joined;
            };
            const send = WebSocket.prototype.send;
            const held = [];
            let heldCount = 0;
            let isHolding = true;
            WebSocket.prototype.send = function (data) {
                const isCircuit = new URL(this.url).pathname.endsWith('/_blazor');
                const isText = typeof data === 'string' && data.endsWith(recordSeparator);
                const isBinary = data instanceof ArrayBuffer || ArrayBuffer.isView(data);

                if (!isHolding || !isCircuit || !(isText || isBinary)) {
                    send.call(this, data);

                    return;
                }

                const messages = isText
                    ? data.split(recordSeparator).slice(0, -1).map(message => message + recordSeparator).map(message => ({ text: message, isAcknowledgement: textTargetOf(message) === target }))
                    : splitBinary(data instanceof ArrayBuffer ? new Uint8Array(data) : new Uint8Array(data.buffer, data.byteOffset, data.byteLength));
                const acknowledgements = messages.filter(message => message.isAcknowledgement);
                const passing = messages.filter(message => !message.isAcknowledgement);
                held.push(...acknowledgements.map(message => [this, message.text ?? message.bytes]));
                heldCount += acknowledgements.length;

                if (passing.length > 0) {
                    send.call(this, isText ? passing.map(message => message.text).join('') : joinBinary(passing.map(message => message.bytes)));
                }
            };
            globalThis.formaCountHeldRenderAcknowledgements = () => heldCount;
            const releaseBefore = globalThis.formaReleaseInterop;
            globalThis.formaReleaseInterop = () => {
                releaseBefore?.();
                isHolding = false;

                for (const [socket, message] of held.splice(0)) {
                    send.call(socket, message);
                }
            };
        }
        """;

    /// <summary>Holds from now on each acknowledgement <paramref name="page"/> makes to its Server circuit of a render it applied, until <see cref="ReleaseAsync"/>, as a slow connection carries it late, so the work a component does once it has rendered waits while the page goes on.</summary>
    /// <param name="page">The page, open on the check.</param>
    /// <returns>A task that completes once the page holds the acknowledgements.</returns>
    /// <remarks>The circuit runs a component's work after its render only once the page has acknowledged that render, and a script's answer to a call reaches .NET unheld, even one the connection sends in the same frame as an acknowledgement. A page rendering in WebAssembly or a web view acknowledges no render over a connection, so the hold holds nothing there, as <see cref="CountHeldRenderAcknowledgementsAsync"/> tells. The release lets go of a hold the page held before this one too.</remarks>
    public static Task HoldRenderAcknowledgementsAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync(HoldingRenderAcknowledgements);
    }

    /// <summary>The number of acknowledgements of a render <paramref name="page"/> has held since <see cref="HoldRenderAcknowledgementsAsync"/> started its hold.</summary>
    /// <param name="page">The page, holding its render acknowledgements.</param>
    /// <returns>A task whose result is the number held, released or not.</returns>
    public static Task<int> CountHeldRenderAcknowledgementsAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync<int>("() => globalThis.formaCountHeldRenderAcknowledgements()");
    }

    /// <summary>The number of calls into a script <paramref name="page"/>'s runtime made that <see cref="InstallAsync"/> or <see cref="InstallOnceInteractiveAsync"/> held, released or not.</summary>
    /// <param name="page">The page, holding calls into its scripts.</param>
    /// <returns>A task whose result is the number held.</returns>
    public static Task<int> CountHeldScriptCallsAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.EvaluateAsync<int>("() => globalThis.formaCountHeldScriptCalls()");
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
