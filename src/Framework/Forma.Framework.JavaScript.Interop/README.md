# Forma.Framework.JavaScript.Interop

The bases Forma's C# wrappers over JavaScript modules are built from, and the scripts that Forma's
other scripts share. A wrapper built on them imports its module on first use, and again on the next
use after an import failed, logs a failed import or call under its owner's logger, and reports a
dropped circuit as a call that did not run. On the Server, what a dropped connection cut short is
made again over the connection that comes back, as [a dropped connection](#a-dropped-connection)
sets out.

The package comes with `formaui-net.Blazor`. Its scripts are served from
`_content/forma/core/scripts/`.

## Writing a wrapper

A wrapper takes the `IJSEnvironment` it runs in and names its module's path. A behavior, a module
that attaches to an element for a lifetime, derives from `JSInterop` and exposes a typed
`AttachAsync`:

```csharp
using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;

public sealed class PanGesture(IJSEnvironment js)
    : JSInterop(js, "./_content/forma/browser/scripts/behaviors/PanGesture.js")
{
    public ValueTask<bool> AttachAsync(ElementReference container, string action, string whileClass)
        => AttachCoreAsync(container, new AttachOptions { Action = action, WhileClass = whileClass });

    private sealed record AttachOptions
    {
        public required string Action { get; init; }

        public required string WhileClass { get; init; }
    }
}
```

An operation, a module of stateless calls, holds a `JSModule` and calls it through `TryInvoke*`:

```csharp
using Forma.Framework.JavaScript.Interop;

public sealed class Clipboard(IJSEnvironment js) : IAsyncDisposable
{
    private readonly JSModule _module = new(js, "./_content/forma/browser/scripts/operations/Clipboard.js");

    public ValueTask<bool> WriteAsync(string text)
        => _module.TryInvokeVoidAsync("write", text);

    public ValueTask DisposeAsync()
        => _module.DisposeAsync();
}
```

What an export answers is what the browser sent, which on the Server anyone can send, so a wrapper
reads a value through a JSON contract of its own, the `JsonTypeInfo<T>` a `JsonSerializerContext`
generates. An answer that isn't the value asked for is refused and logged at `Debug`, and the call
answers `default` as a call that did not run does. An export that only reads the page is called
with `TryReadAsync`, which a dropped connection never leaves unread:

```csharp
[JsonSerializable(typeof(bool))]
internal sealed partial class ShareJsonContext : JsonSerializerContext;

public ValueTask<bool> IsAvailableAsync()
    => _module.TryReadAsync("isAvailable", ShareJsonContext.Default.Boolean);
```

An export that answers a JS object is read with `TryInvokeReferenceAsync`, which answers the object's
reference.

An export that answers with content a reader can make large, a text or a list of every item, answers
through the transfer, `Transfer.of(value)`, and the wrapper reads it with `TryInvokeTextAsync` or
`TryInvokeJsonAsync`, naming the size it accepts in bytes:

```csharp
public ValueTask<string?> ComposeAsync(string html)
    => _module.TryInvokeTextAsync("compose", js.TransferOptions.MaximumLength, html);
```

The value travels inline while the call carrying it fits the transfer's budget, under Blazor Server's
default message limit, and as a stream past it, which Blazor sends in chunks under any limit. A value
larger than the wrapper accepts is refused before it is read, and the call answers `null` as a call
that did not run does. So is a value that can't be read: a text escaping half a surrogate pair, or a
value `JSTransfer.ReadJsonAsync` or `JSTransfer.Deserialize` reads as a type it doesn't fit, a number
past what a double holds or a number written as text among them.

A component builds a wrapper from its `Context.JS`, the environment carrying the component's logger
and `RuntimeId`, attaches it from `OnAfterRenderAsync`, and disposes it from `DisposeAsyncCore`. An
attach that a later attach, a detach or the disposal overtakes releases the instance it gets and
reports that it did not attach, so a component disposed mid-attach leaves nothing attached; a module
whose import is still under way is released once it completes, without the disposal waiting for it. A
call on the attached instance still in flight as a detach or the disposal releases it reports that it did
not run, so a teardown never waits behind a call a reloaded Blazor Hybrid page never answers. A service
builds its own environment from the runtime and logger it is given:

```csharp
_environment = new JSEnvironment(js, logger, Guid.CreateVersion7());
```

## A dropped connection

A call sent over a connection that drops is never answered. So every import, call and release a
wrapper makes is awaited while its runtime's `JSConnection` lasts, which the Server integration renews each time
the circuit's connection comes back. The call itself keeps the runtime's own timeout. Renewing the
connection ends its token, so whatever still waits on the connection that went ends at once:

- An import cut short is made again over the connection that came up.
- An attach cut short is made again. The browser holds each instance a module's exports make under
  its owner's key and generation, and an attach first releases what an earlier one under the key made.
  So an attach made again leaves one instance, whether or not the browser had run the first.
- A release cut short is sent again. The reference to what it released stays in the browser, since a
  reference is released once, and holds a module the browser keeps loaded or an instance already
  released.
- A read cut short, one made through `TryReadAsync`, is made again, since reading changes nothing.
- Any other call cut short is never sent again, since it may have run, and it reports that it did
  not run.

The Server integration marks the connection down as the circuit's connection drops. A call the
runtime's timeout ends while the connection is down counts as cut short as the next connection comes
up, so a drop longer than the timeout is made good as a shorter one is. The connection ends as its
circuit closes, which ends whatever still waits on it with `JSDisconnectedException`, so nothing
waiting on it is made again.

A service that registers through a module's exports, as the input router does its scopes, attaches
through `JSAttachments` to recover the same way. One that makes a call again itself asks
`IsCutShort` whether the connection the call crossed was cut short, which one its circuit closed
never is. A runtime that never reconnects, as WebAssembly's or
a web view's, keeps its first connection for its whole life.

| Type | What it is |
| --- | --- |
| `IJSEnvironment` | A JS runtime carrying the `RuntimeId` and `Logger` of the owner whose interop it runs, the `TransferOptions` that bound what the browser sends that owner through the transfer, and the `Connection` its calls cross. |
| `JSEnvironment` | An `IJSEnvironment` over an `IJSRuntime`. |
| `JSAttachments` | The instances an owner attaches through a module's exports, each held in the browser under the owner's key and generation, and made again where a dropped connection cut its attach short. |
| `JSConnection` | The connection a runtime's calls cross, whose `Token` ends as the circuit's next connection comes up. |
| `JSInterop` | The base of a wrapper whose module attaches to an element: `AttachCoreAsync`, `InvokeAsync` on the attached instance, reading what it answers through a contract, and `InvokeJsonAsync` for what it answers through the transfer, `InvokeModuleAsync` on the module's exports, `TryLoadCoreAsync` to import the module ahead of its first attach, for a wrapper to offer its callers, `DetachAsync`, `IsAttached`, and disposal as teardown. |
| `JSModule` | A lazily imported module: `InvokeAsync` and `InvokeVoidAsync` throw on failure, `TryInvokeAsync`, reading what an export answers through a contract, `TryReadAsync`, reading what an export that only reads the page answers, `TryInvokeReferenceAsync` and `TryInvokeVoidAsync` return `default` or `false`, and `TryInvokeTextAsync` and `TryInvokeJsonAsync` read what an export answered through the transfer; `TryLoadAsync` imports it ahead of its first call, answering whether it loaded. |
| `JSTransfer` | A value the browser sent .NET through the transfer, inline or streamed, which its receiver reads up to the size it accepts, as text, JSON or a type of its own, or discards; `Deserialize` reads JSON the browser sent otherwise as a type of its own. |
| `JSTransferException` | A value refused for its size or because it can't be read, or broken on its way. |
| `JSTransferOptions` | The size a value with no maximum of its own may reach, which a host registers; 16 MiB by default. |
| `UnavailableJSRuntime` | A runtime whose every call throws `JSRuntimeUnavailableException`, for a container with no runtime of its own. |
| `ServiceProviderExtensions.GetJSRuntime` | The JS runtime the platform registered, or `UnavailableJSRuntime.Instance` where it registered none, so a service built on the runtime resolves in any registration order. |
| `ServiceProviderExtensions.GetJSTransferOptions` | The transfer options the host registered, or `JSTransferOptions.Default`. |

## Shared scripts

A script in another assembly imports one of these by its path under `_content/forma/core/scripts/`,
as a behavior served from `_content/forma/browser/scripts/behaviors/` does:

```js
import { tell } from '../../../core/scripts/Owner.js';
```

| Script | What it is |
| --- | --- |
| `Attachments.js` | `attach`, `hold` and `release`, which hold the instances modules make under their owner's key, so one made again replaces the one before it. |
| `Controls.js` | The selectors of native controls: what Tab reaches and what handles its own press. |
| `Direction.js` | Whether an element lays out right to left. |
| `FrameScheduler.js` | One piece of work held to the next animation frame, however often it is requested before then. |
| `Owner.js` | `tell(owner, method, ...args)`, which reports to a script's .NET owner. |
| `Sanitizer.js` | `sanitize(html)`, which reduces untrusted markup to what a document may carry. |
| `Scrolling.js` | Which elements scroll, and the nearest ancestor of an element that does. |
| `Transfer.js` | `Transfer.of(value)`, which carries a value to .NET inline within the budget and as a stream past it. |

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
