# Forma.Framework.Input.Interop

The input router: the script that resolves every key, press, wheel turn and drop on the page to one
owner, and the C# a component registers its elements through. It carries the policy and routes
described in `Forma.Framework.Input` to each circuit's document and delivers the actions and
dismissals it resolves back to their owners.

The package comes with `formaui-net.Blazor`, and `AddFormaUIServices` registers the router through
`AddFormaInputRouter(options)`: the policy as a singleton `InputRouterOptions` and `InputRouter` as a
scoped service, one per user scope, a circuit or a WebAssembly runtime. Its scripts are served from `_content/forma/input/scripts/`.

## Registering a component's element

A component injects `InputRouter`, keeps an `InputRegistration` for the element it owns, syncs it
after every render and disposes it with the component. A search box that runs its search on Enter:

```csharp
using Forma.Framework.Input;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;

public sealed partial class FormaSearchBox : FormaElementBase
{
    private const string SearchAction = "search-box.search";

    private static readonly InputProfile SearchProfile = new()
    {
        InputRoutes = [new InputRoute(SearchAction, new KeyBinding("Enter"))],
    };

    private InputRegistration _inputRegistration = default!;

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    protected override void OnInitialized()
        => _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);

    protected override Task OnAfterRenderAsync(bool firstRender)
        => _inputRegistration.SyncAsync(RootElement, SearchProfile);

    private Task HandleActionAsync(string action, InputInfo input)
        => action == SearchAction ? SearchAsync() : Task.CompletedTask;

    protected override async ValueTask DisposeAsyncCore()
    {
        await _inputRegistration.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
```

A surface that opens and closes passes its state on each sync, so the element is registered and
held foremost only while it is open:

```csharp
await _inputRegistration.SyncAsync(RootElement, _inputProfile, shouldRegister: IsOpen, isActive: IsOpen, within: [_trigger]);
```

Markup that needs routes around content it renders composes `FormaInputScope`, a component that
registers its own element the same way.

A text field takes what the reader types from the start, so the keys its routes take in are held
from the page's start until its registration answers: the field names them in its
`data-forma-route-keys` attribute while it is drawn interactive, and the router raises them on
their targets again once the field registers. A component that looks ready before it registers
names its routes' keys the same way, and the buttons of their clicks in its
`data-forma-route-clicks` attribute: `FormaInputScope` for the host's content it routes, and
`FormaWorldMap` for its countries. A key or a click a native control or a registered scope inside it
takes stays theirs, and a drag is never raised as a click.

```razor
<input @ref="RootElement" data-forma-route-keys="@(RendererInfo.IsInteractive ? RouteKeys : null)" />
```

```csharp
private static readonly string? RouteKeys = InputRegistration.GetRouteKeys(SearchProfile);
```

The package's startup module installs the router as Blazor starts: the hold, and the entry it
publishes to the page, `Forma.InputRouter`, its `configure` and `registerHost`. `InputRouter`
sends the host's policy and routes through that entry as the first Forma component is given its
parameters in an interactive render, so the router has them before that component's render reaches
the page, the Server's circuit sending the call ahead of the render's batch, and WebAssembly and a
web view running it before the render goes on.

## The surface

| Member | What it is |
| --- | --- |
| `InputRegistration(router, js, onAction, onDismiss)` | A registration a component holds on one of its elements, performing actions and dismissals through the functions it is given, and logging what it refuses of what the browser sends under the component's environment, `js`. |
| `InputRegistration.SyncAsync(element, profile, shouldRegister, isActive, parent, within)` | Brings the registration in step: the element registered with the profile while `shouldRegister`, held foremost while `isActive`, inside `parent`, with the `within` elements, such as the trigger that opened it, counted as inside it. |
| `InputRegistration.IsRegistered`, `IsActive` | Whether the element is registered, and whether it is held active. |
| `InputRegistration.GetRouteKeys(profile)` | The keys a profile's routes take in, as a text field or an input scope names them in its `data-forma-route-keys` attribute. |
| `InputRegistration.GetRouteClicks(profile)` | The buttons of the clicks a profile's routes take in, as an input scope or a world map names them in its `data-forma-route-clicks` attribute. |
| `InputRouter.ConfigureAsync()` | Sends the host's policy and routes to the page's entry once for the user scope, before it returns, and answers whether the router has them; a Forma component's first interactive parameters call it. |
| `InputRouter.TryLoadAsync()` | Imports the router's script ahead of a first registration, so the registration waits on no import, and answers whether it loaded. |
| `InputRouter.RegisterAsync(element, profile, owner, parent, within, isActive)` | Registers an element directly, held active from the start while `isActive`, and returns its `InputScope`. Its `ActivateAsync`, `ReleaseAsync`, `UpdateAsync(profile)` and `DisposeAsync` drive it by hand. |
| `InputRouter.GetKeyShortcutsAsync(element, actions)` | The keys each action is bound to on an element's scope, a host's remapping included, as `aria-keyshortcuts` writes them, which a component names its keys by once its registration has answered. |
| `InputInspector.AttachAsync(element, owner)` | A behavior built from `Context.JS` that reports how the router resolves each key, press and wheel turn to the owner's `ReportAsync`, for a debugging surface. |

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
