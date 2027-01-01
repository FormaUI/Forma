# Forma DOM Watcher and Engine Design

`DomEngine` and `DomWatcher` are the bridge between C# components and the browser. A component goes through them whenever it calls a browser function, asks how the document looks, listens for something that happened, or establishes behavior that runs on in the browser: it says "do this", "tell me the current state" or "let me know when this happens", whichever capability carries out the work. [DOMQL.NET](https://github.com/FormaUI/DOMQL.NET), DOMQL's own .NET host, sits beneath that one model with its connection, its owners and their handles, so no component repeats them.

The [implementation plan](dom-watcher-engine-implementation-plan.md) holds the delivery order, the measurements and the gates.

## Scope

| Decision | Contract |
| --- | --- |
| One bridge | Every browser need of a component, input routing and virtualization included, goes through the engine and the watcher; no capability keeps a component-facing interop wrapper of its own. |
| Five pillars | The watcher, the engine, DOMQL, the virtualizer and the input router are the foundation every component's browser work builds on. |
| Two entry points | `DomWatcher` reads, watches and listens; `DomEngine` acts and establishes behavior, and borrows the watcher. |
| One request model | A component names its targets and the facts it needs of them in one DOMQL query, and one snapshot answers, read once or watched. |
| Typed requests | Actions and behaviors are typed, and so are their results; a snapshot maps onto a type the component names, and no single method takes every request. |
| Loading by request | A consumer loads only the capabilities its requests require. Observation requests that do not name input load no input integration, and querying or subscribing to input loads the input integration it requires. Observation alone establishes no routing behavior, and watcher-only requests load no behavior's module. |
| Shared lifetime | Watches and behaviors reconcile requested state against successfully applied state. |
| One connection | DOMQL.NET's connection, one for each browser runtime, carries every request, snapshot, occurrence and failure, and each component's owner ends what the component started. |
| Managed ownership | Blazor keeps rendering, application state, collections, validation and workspace policy. |
| Packaging | DOMQL is a JavaScript library in the sibling [DOMQL](https://github.com/FormaUI/DOMQL) repository, published as the package `formaui-net.DOMQL`, which carries it as one bundled file served from `_content/domql/domql.js`, and references neither interop assembly. DOMQL.NET, DOMQL's own .NET host, is the sibling [DOMQL.NET](https://github.com/FormaUI/DOMQL.NET) repository's package `formaui-net.DOMQL.NET`, which serves its browser module from `_content/domql.net`. The API lives in `Forma.Framework.Browser.Interop`, served from `_content/forma/browser`; `Forma.Framework.Browser.Blazor.Server` connects a Server circuit's reconnection to it. |

The watcher and the engine provide concrete browser capabilities through that model. Each capability arrives with a consumer that needs it.

## Principles

The watcher and the engine hold to these principles.

- **At least as good as today.** A conversion preserves the existing behavior contract and takes directly related improvements: a missed edge case, a redundant listener, a needless crossing. Deliberate behavior corrections are documented and verified alongside the preserved behavior.
- **Fewest round trips.** Work that can finish in the browser finishes there, and each crossing carries the related work its timing and contract allow, as the section on crossing sets out.
- **Built to scale.** Resource use follows active targets and requested capabilities. Compatible native observers are pooled, document listeners are shared where event semantics allow delegation, and unused capabilities install nothing. Pooling reduces observer instances; each active target still requires bookkeeping.
- **Current platform, current language.** The code targets the repository's supported evergreen browsers and .NET version, using ES modules, classes with `#private` members and `AbortSignal` lifetimes, Forma's own scripts served as written, without a polyfill, a bundling or a transpilation step. Optional browser facilities report capability availability. Hot paths avoid redundant allocations, and allocation measurements include serialization and immutable notification records.
- **Measured performance.** Execution time, allocations, interop round trips and transferred data are kept to a minimum from the start: compatible observations are reused, parsed and prepared queries and other reusable resources are cached, and unchanged work is not repeated. Every cache states what keeps an entry valid and when it is released, and every performance improvement is shown by measurement. Parsed definitions and prepared execution state depend on different things and are cached apart, so sharing a parsed definition never shares an owner's bindings, subscriptions or resources. Queries that resolve the same members can share that resolution, and each keeps the field spelling it requested, as `Width: rect.width` and `width: rect.width` do.
- **Diagnosable at low cost.** Logging makes failures and lifecycle problems diagnosable while costing little on frequently executed paths. Detailed diagnostics are configurable; with them disabled, frequent paths do no diagnostic formatting, construct no diagnostic payloads and make no diagnostic allocations, behind a cheap check of whether they are enabled. Failures stay diagnosable with their owner, capability, registration and operation, and disabling detailed diagnostics never suppresses required failure reporting.
- **Small modules, one concept each.** Every concept is a class in a module of its own, taking its collaborators once, and entry modules compose them. No module becomes the place concerns accumulate.

## Responsibilities and dependencies

A **target** is a live element, the document or the browser window. A **fact** is one piece of browser state about a target, such as an element's scroll boundaries or whether the reader is within it. A **query** is a [DOMQL](https://github.com/FormaUI/DOMQL/blob/main/spec/README.md) query naming targets and the facts it needs of each, and a **snapshot** is the browser's answer, its facts read in one evaluation. A **watch** keeps a query running, delivering a first snapshot and each changed one after it. An **occurrence** is something that happened, such as an input action or an accepted drop. An **action** is a request the browser carries out once, returning its result, and a **behavior** is one that runs on in the browser until it changes or is released. A **capability** is an area, such as scrolling or focus, contributing its facts, occurrences, actions and behaviors to the one model.

`DomWatcher` reads and reports: queries, watches and occurrence subscriptions. `DomEngine` moves focus, writes the DOM properties its capabilities own through explicit contracts, runs actions and establishes behaviors. Browser work that needs immediate handling, such as routing input, canceling a native event or moving during a gesture, stays in the browser, and C# hears only the results, snapshots and occurrences it asked for. The engine consumes watcher state directly in JavaScript where no managed report is needed.

`InputRouter` remains the browser's authority over input ownership, as the [input router design](input-router-design.md) defines it. Components establish routes through the engine and receive the actions they asked for as occurrences through the watcher, and the router's component-facing registration moves behind them. The virtualizer keeps its measurement, rendered-range, pinning and scrolling algorithms, as the [virtualization design](virtualization-design.md) states them; components configure its browser work through the engine, and read and watch what it measures through the watcher.

### The pillars

The browser foundation stands on five pillars, each one architectural responsibility, and each composed of as many focused modules as its work needs, its entry composing them:

| Pillar | Responsibility |
| --- | --- |
| `DomWatcher` | Reads, watches and listens: makes a component's queries, watches and subscriptions through its DOMQL.NET owner, and hands it their snapshots and occurrences |
| `DomEngine` | Runs actions and establishes behaviors, through the same owner |
| `domql.js` | Defines requests, queries, actions and behaviors: parsing, definitions, validation and evaluation, over the vocabulary and the modules that extend it; and the connection DOMQL.NET opens, which carries them across |
| `Virtualizer.js` | Virtualization's browser measurement, rendered range, pinning and scrolling |
| `InputRouter.js` | Input ownership, route matching, and the actions and dismissals routes report |

C# reaches the foundation through the engine and the watcher, and JavaScript uses DOMQL directly. Every component's browser interop and C#–JavaScript communication goes through it, reusing DOMQL.NET's transport, subscriptions, resource management and failure handling rather than a mechanism of its own. A component can still own scripts for its own algorithms, as the composer's rich-text editor does; they build on the pillars wherever they apply, and contribute an extension where they need a capability the foundation does not yet offer. The pillars grow as requirements arrive, and a new pillar takes a distinct responsibility that fits none of the existing ones.

The input router and the virtualizer stay independently usable, each with its own API and its own algorithms, and take full part in the unified interface through a DOMQL module that exposes them: `InputRouterDomqlModule` and `VirtualizerDomqlModule`, registered with `Domql.registerModule`. A module exposes four kinds of capability:

| Capability | Exposes |
| --- | --- |
| State | What DOMQL can query and the watcher can observe |
| Occurrences | What the watcher can subscribe to |
| Actions | What the engine can run |
| Behaviors | The configurations and registrations the engine can establish, update and release |

DOMQL describes these requests and validates them against the module's declarations, the watcher and the engine carry them out through the module, and the router and the virtualizer keep ownership of their algorithms. A module lives beside the capability it exposes, or in an integration package for it, and depends on DOMQL's extension contracts alone, so neither DOMQL nor the watcher needs the input assembly to discover or query input. A C# consumer naming input-specific types references the package that declares them. The composer, the explorer and other libraries contribute their capabilities through modules the same way, without the foundation knowing their implementations in advance.

### DOMQL's package

`formaui-net.DOMQL` holds DOMQL itself, a JavaScript library in a repository of its own, which [the repository's structure](../repository-structure.md) says how this one references: parsing, fluent construction and the shared definition; vocabulary registration and validation; the contracts for state, occurrences, actions and behaviors; the abstract execution context those contracts take; and the connection a host across a boundary speaks. Browser-specific implementations, component ownership and the concrete watcher and engine stay outside it, and its contracts name none of them, so every dependency points toward it.

`formaui-net.DOMQL.NET` holds DOMQL.NET, DOMQL's own host of that connection in .NET, in a repository of its own: one `DomqlConnection` for each browser runtime, registered by `AddDomql`; owners, whose disposal ends every operation they started; watches keeping a typed copy of their result; subscriptions; executions; and failures carrying DOMQL's codes. It depends on `formaui-net.DOMQL` alone, for the bundle its browser module imports, and names nothing of Forma's.

| Project | References |
| --- | --- |
| `Forma.DOMQL`, the package `formaui-net.DOMQL` | Neither interop assembly |
| `Forma.DOMQL.NET`, the package `formaui-net.DOMQL.NET` | `formaui-net.DOMQL` |
| `Forma.Framework.Input.Interop` | `formaui-net.DOMQL` |
| `Forma.Framework.Browser` | Neither interop assembly |
| `Forma.Framework.Browser.Interop` | `formaui-net.DOMQL.NET`, `Forma.Framework.Browser` and `Forma.Framework.Input.Interop` |
| A product's integration | `formaui-net.DOMQL` and the capabilities it uses |

`InputRouterDomqlModule` lives beside the router in the input assembly and implements DOMQL's contracts without referencing the browser interop assembly. The assembly graph and the import graph are separate: the module is a JavaScript module of its own, so using the router alone never loads DOMQL. The registry holds definitions alone; component instances, circuit references and subscriptions stay with the connection and the owners that hold them. A library that should carry no DOMQL dependency at all exposes its capabilities through an integration package instead, and one such package can serve several capabilities.

## Public object model

### Targets and facts

A target is an element, the document or the browser window. A fact is a member of DOMQL's vocabulary, something a component needs to know about a target, with the arguments that shape it, such as the axis scroll boundaries are measured along. Each capability contributes its facts as a DOMQL extension, and a component composes any of them, across capabilities and targets, into one query. Composing a query makes no crossing and installs nothing.

An element target refers to that exact element; a watch moves to a replacement element only through an explicit synchronization. Targets belong to the current document, and a cross-document target is rejected. Shadow-root internals are reached only through a target given explicitly.

### Reading and watching

The same query is read once or watched. A read makes one crossing and returns one snapshot. A watch returns its first snapshot with its establishment and delivers each changed snapshot after it. A snapshot answers each fact the query named with its value, or with null where it is unavailable, so a missing value is never mistaken for zero, false or an empty string.

A query is written in [DOMQL](https://github.com/FormaUI/DOMQL/blob/main/spec/README.md), with its targets as parameters, and the browser evaluates it for C# and JavaScript alike, so both get one meaning.

A component writes its query as DOMQL text and names the snapshot's type, through DOMQL.NET's `DomqlQuery`, so reading and watching name no type again:

```csharp
private sealed record ViewportState(double? Width, bool? HasFocus);

private static readonly DomqlQuery<ViewportState> Viewport = DomqlQuery.Create(
    "viewport { width = it.layoutSize?.inline, hasFocus = it.focusWithin }",
    ComponentJsonContext.Default.ViewportState);

// Read it once.
ViewportState state = await Context.DomWatcher.ReadAsync(Viewport, new Dictionary<string, object?> { ["viewport"] = _viewport });

// Or watch it: the first snapshot, then each change.
_watch = await Context.DomWatcher.WatchAsync(Viewport, new Dictionary<string, object?> { ["viewport"] = _viewport }, HandleStateAsync);
```

A query made without a type keeps its result's JSON, as DOMQL.NET defines. The text is checked in the browser by the first request that carries it, and an element target is bound as an `ElementReference`, beside the text and never inside it.

DOMQL.NET keeps each watch's copy, applies every change set the browser sends to it, and maps the copy onto a new snapshot, so `Current` never changes under its holder. A typed query maps its snapshot onto `T` through the source-generated type information the component names: its fields onto constructor parameters by name regardless of case, a nested shape onto a nested type, a list onto a read-only list, and an unavailable fact onto a nullable member. A mapping that does not fit is a failure, DOMQL.NET's `DOMQL5028`, reported through the watcher's failure path while the current snapshot stands, and never filled with a default value. The serializer options Forma's type information carries make each of these one:

- Two fields whose names differ only in case, which a mapping that matches names regardless of case cannot tell apart.
- A field with no constructor parameter of its name, or a constructor parameter with no field.
- A null, whether a fact, a list item, a nested shape or the whole answer, meeting a destination that cannot hold null.
- A number meeting an integral destination it does not fit exactly.


A script reads, watches and listens to a query through DOMQL directly, with no managed bridge and no callback reference:

```js
const viewportQuery = domql.query('viewport { width = it.layoutSize?.inline, hasFocus = it.focusWithin }', { viewport });

const snapshot = await viewportQuery.evaluateAsync();
const watch = viewportQuery.watch({ signal });

watch.subscribe("change", (sender, args) => update(args.value), { signal });
```

`WatchAsync` registers its handler before browser establishment begins, and the handler reads its immutable snapshot, so it works before the field receiving the watch is assigned. A watch has a nullable `Current`, `IsActive`, `IsDisposed`, `SyncAsync`, `RefreshAsync` and `DisposeAsync`. `IsActive` means an established watch with an accepted first snapshot. `Current` is the last accepted snapshot, so a snapshot whose answer is null is distinct from a `Current` of null; it is absent before establishment and is cleared on disabling, retargeting or known loss of reporting. A watch lasts until its owner disables or disposes it, or until a lifetime anchor the owner names leaves the document. An element the query reads leaving the document changes the snapshot, as DOMQL defines, and the watch runs on. These are local facts; they make no synchronous claim about the connection's health.

`SyncAsync` records the latest desired query and whether it should run, and behaviors follow the same pattern. Call and await it after each relevant render, with the current targets. The registration handles overlapping calls and reconciles the latest request; the component needs no synchronization guard. Disabling releases native resources, and enabling again delivers a fresh first snapshot. A watch's options belong to the watch call, `{ acceptPartialObservation: true }` in JavaScript and `DomWatchOptions` in C#, and carry its schedule and whether it accepts partial observation, which a query over a partly observable fact requires, as DOMQL defines. An unavailable establishment leaves the watch inactive and retryable on the next synchronization; invalid requests and unexpected failures are surfaced.

### Occurrences

An occurrence answers what happened, and stays meaningful when the state before and after it is the same, so no snapshot replaces it. A component subscribes to the occurrences it wants, and a subscription receives only occurrences after it began. An occurrence source a behavior offers reports the owner's own behavior on that target: an owner holds one behavior of each kind on a target, so establishing that kind again replaces the one it held, and a subscription outlives the behavior's replacement and release, hearing occurrences whenever the owner's behavior is established. A subscription is a DOMQL query ending in an occurrence source. The browser evaluates its shape as the source delivers each occurrence, at the moment the source's contract defines, such as before or after the browser action it reports, and queues the evaluated answer, immutable data, for the subscriber, so a handler that runs later still reads what the shape read then. The subscription owns the leases its shapes acquire, as DOMQL defines, and releasing it releases them.

Occurrences keep their order and are never coalesced the way a watch's snapshots are, as the section on delivery sets out.

DOMQL's native events observe what reaches an element. A component that needs the input router's decisions, its ownership, cancellation and matched actions, listens to its routes' occurrences instead.

### Actions and behaviors

Actions and behavior requests are DOMQL requests of their own kinds, which the engine carries out through the module declaring them, and a typed C# action or behavior is one underneath. An action is a typed request the browser carries out once, with a typed result whose meaning its contract defines. A behavior is established on a target with typed options and runs on in the browser until it is synchronized to new options or released: a focus interaction, input routes, anchored placement, the virtualizer's browser work. A behavior can offer occurrences, as input routes offer the actions they matched.

```csharp
// An action and its result.
var started = await Context.DomEngine.RunAsync(_viewport, ScrollActions.Step(ScrollDirection.Forward, steps));

// A behavior, and the occurrences it offers, listened to through a query naming its target.
_routes = await Context.DomEngine.EstablishAsync(RootElement, new InputRoutes(bindings));
_actions = await Context.DomWatcher.ListenAsync(
    Domql.Parse<InputAction>("@scope.input.actions { action, key: input.key }", ("scope", RootElement)),
    HandleActionAsync);
```

Handlers return `Task`. Snapshot and occurrence handlers share the one notification mechanism, and adding a listener returns a disposable subscription whose lifetime is separate from its watch's or behavior's. Browser-wide facilities, such as the clipboard and downloads, are engine actions that take no element target.

The engine and the watcher each describe what they have established on an element, by capability, as the input router describes a scope's routes: the engine a behavior once its listeners are in place, the watcher a watch once it delivers the element's changes, and the state each watch last measured of the element, whether or not its owner has taken it. A browser check waits on that description before it acts on the element, a field's edits before it types and its focus watch before the reader leaves it, rather than acting until the browser answers, and on a watch's measured state where the owner can't take it, as while a circuit is away.

Each also tells when what it delivered has been answered: `delivered()` on either settles once every report an interaction made, or every state a watch measured, before it has been answered by its owner, or, for a watch, once its delivery waits for a refresh. What either delivers is a call of its own, which can still be on its way once the runtime has answered the page's later events, so a browser check reads that something didn't happen only once the router, the engine and the watcher have each settled.

## Facts and occurrences by capability

A capability installs listeners only while a read or a watch asks for its facts or a subscription for its occurrences.

| Capability | Facts and occurrences | Observation and boundaries |
| --- | --- | --- |
| Document | Visibility, document focus, readiness | Native document and browser events; visibility and focus are separate facts. |
| Browser window | Layout viewport dimensions, scroll, device pixel ratio when requested | Resize, scroll and media-query invalidation. The visual viewport's data is a fact of its own. |
| Element attachment | Attached or detached, including through a shadow root | Removal checks and scoped mutation observation. A hidden element remains attached. |
| Geometry | Size, or a rectangle in a declared coordinate space | Resize observations plus the invalidation sources position requires. |
| Intersection | Intersection with a declared root and margin | Intersection observer semantics; intersecting does not mean unobscured. |
| Scroll | Logical offset, available extent, viewport extent, start and end boundaries | Scroll, size and relevant content changes. Numeric offsets are optional where the consumer needs only boundaries. |
| Focus | Focus within a surface and the relevant focus transitions | Browser-local focus identity and event sequence; a document blur is distinct from leaving the surface. |
| Text entry | Requested value, selection and supported autofill signals | Input and selection events and explicit refresh. Unrelated property assignments are not universally observable; explicit refresh supplies a fresh read when no supported signal occurs. |
| Presentation | Native dialog and popover open state, and close and toggle occurrences | Native events plus direct reads after engine actions. Workspace activation remains managed state. |
| Media | Requested playback state | Native media events and property reads. |
| Attributes or structure | An explicitly named attribute set or subtree change | Narrow mutation observations, each scoped to what its consumer names. |
| Input | The actions and dismissals an owner's routes matched, as occurrences | The input router's ownership and matching rules, decided in the browser. |
| Virtualization | The rendered range and the measurements its owner needs | The virtualizer's own measurement of what scrolls it and what it draws. |

### Forma's needs as queries

| Need | Query |
| --- | --- |
| A freeze pane's scroll state | `@viewport.scroll(axis: "inline") { canScrollBack, canScrollForward, frozen: frozenExtent(".forma-freeze-pane-frozen"), viewportExtent }` |
| A date-time picker's focus | `@picker.focus.within` |
| A sentinel near the end of a scrolling panel | `@sentinel.intersects(root: @panel, margin: 200)` |
| The explorer header's layout tier | `@header.computedstyle-of "--forma-explorer-header-layout"` |
| The data cards' column count | `@ruler.grid.columns.count` |
| A table's tallest row | `@table.all("tbody tr").max(rect.height)` |
| The virtualizer's viewport | `@spacer.virtualizer { offset, viewport, itemSize }` |
| A text field's selection | `@field.selection { start, end }` |
| Whether sharing is available | `@window.supports("share")` |
| Input actions and wheel turns | `@scope.input.actions { action, key: input.key }` |
| Dismissal | `@scope.input.dismissals { action, reason }` |
| The key of a drop's target | `@zone.input.drops { key: target.closest("[data-drop-target]").attribute-of("data-drop-key") }` |
| A frame's placement | `@frame.placement.changes { rect }` |
| A reorder | `@list.reorder.moves { from, to, after }` |
| A data view's selection | `@view.dataView.selects { item: target.attribute-of("data-key"), additive }` |
| Rich text's selection and content | `@canvas.richText.selection { start, end, collapsed, blockType, styles }` and `@canvas.richText.changes { revision, start, removed, inserted, selection { start, end }, previousSelection { start, end } }`, the edits of its serialized HTML the [browser transfer](browser-transfer-design.md) carries |

**Each edit a text source sends carries the caret the source holds after it, and the one it held as the edit's first input began,** as offsets in the text the source counts: a field's `selectionStart` and `selectionEnd` in its value, and the rich text canvas's own selection in the characters of the text it shows, its pending-format markers left out, the offsets it reports its selection to the composer in. The caret after an edit stands in the text the edit leaves. The one before it is the selection before the first input that changed the source's text since its last edit, on every way in: typing, a paste and a drop alike. It is read as the input is announced, by the browser's `beforeinput` or by a paste or a drop, which a script owning the text may make in the browser's place, and it is good for the next `input` alone, which takes it where that input changed the text and drops it otherwise, so an input announced and cancelled, or one that changed nothing, leaves none, whether the source sends as it is typed or on commit. A send the script makes while the announcing event is still dispatched takes it too, as the canvas's own paste does. Once that event is dispatched, only a `beforeinput` nothing cancelled still announces the input, and only an `input` of its own type: the browser announces a paste or a drop it makes by a `beforeinput` of its own, so a paste its script made nothing of, a cancelled `beforeinput`, or one no input followed gives a later `input` no start. The latest announcement of each type waits for the next `input`, which takes its own type's, so a drag within a field that the browser announces as both its inputs before either arrives still starts where the drag began. A drop's start is where its content lands: a field's own drop moves its selection there before the `beforeinput` that follows it, which announces it again, and the rich text canvas, which makes its drop itself, puts its caret where the drop lands as the drop passes the document on its way down, ahead of any listener on the canvas. It stands in the text the last edit left, and an edit no input began, as a commit of a text the source changed in script, carries none. A source holding no selection sends none, a whole text sent in place of the edits carries none, and .NET refuses one that falls outside its text. .NET's `TextChange` hands them on as its `Selection` and `PreviousSelection`, each a `TextRange`, so the owner of a commit knows where the typing it commits began and where it ended, and no later edit overtakes them. Every state the canvas commits carries a caret, a state a toolbar command made in the canvas among them. An editor records the state a commit makes with the caret after it and the caret its typing began at, as [the suggestions design](suggestions-design.md#history) sets out, so undo puts the caret where the undone typing was, redo the caret as it stood when the redone state was committed, and either gives the editor the focus, as they do for a state a command recorded.


A data grid's column fit measures at intrinsic widths under a temporary class, so it is an engine action returning its measurement, or a behavior keeping one that `@table.columnFit { available, columns { key, width } }` reads.

### Meaning of a snapshot

A snapshot is what the browser measured when it answered, delivered asynchronously; it is no live DOM object and no promise that the browser has not changed since. A query evaluates without yielding, and each fact is a fresh read, a maintained sample or a captured one, as DOMQL defines; facts that must describe one measurement come from one structured value. An unavailable fact is reported as unavailable, never as a fabricated zero, empty string or false.

Each fact has a documented unit and meaning. Geometry uses CSS pixels; text offsets use the native text-entry selection units. Client rectangles are relative to the layout viewport; document coordinates and visual viewport offsets are separate values. Logical scrolling normalizes direction, while geometry keeps explicitly physical coordinates. The existing `ScrollAxis` and start and end vocabulary carry over.

A watch reports a snapshot when one of its facts changes. Scroll boundaries compare their boundary values, so movement through the middle alone reports nothing; geometry compares its measurements within an explicit tolerance; document and Boolean facts compare exactly. JavaScript evaluates only the facts a query names.

### Observation and position

Size observation covers size, and position has more causes than size: an anchor moves when an ancestor scrolls, when surrounding content changes, or when an animation transforms it ([ResizeObserver](https://developer.mozilla.org/en-US/docs/Web/API/ResizeObserver), [client rectangles](https://developer.mozilla.org/en-US/docs/Web/API/Element/getBoundingClientRect)). Each position observation therefore declares its invalidation coverage: the relevant scrolling ancestors, size changes, owner-supplied layout invalidation, and optional continuous measurement while a live interaction or animation needs it.

`RefreshAsync` requests a new read, and JavaScript consumers can invalidate an observation locally. Continuous measurement is opt-in and ends with its registration.

Autofill is observed through CSS autofill animations, as a named browser adapter where needed; the watcher reports the signal the browser supports.

### Sharing observations

Where several consumers observe the same thing, sharing is keyed by the actual target, capability and normalized options, so different intersection roots or thresholds stay separate requests. Observer pools share compatible browser primitives while keeping each subscription distinct. A resize observer can cover several targets with target-specific options; an intersection observer shares only compatible roots, margins and thresholds. Mutation observation uses the coverage its source needs. Event listeners delegate only where the event's phase, bubbling and cancellation semantics permit it.

DOMQL keeps document-level infrastructure only while subscribers need it. Native elements may be indexed internally with a `WeakMap`, and active subscriptions are explicitly reference-counted. Live registrations, listeners and callback references are still released by disposal.

## Crossing between C# and the browser

A managed-to-browser invocation on Blazor Server normally waits for a network response. Browser-to-managed notifications and module fetches are counted separately, so optimizing one does not hide the cost of another.

- **One connection per runtime scope.** DOMQL.NET's connection opens as its first request crosses, importing its browser module, which loads DOMQL. The scope is a circuit on Server, the client application's service lifetime on WebAssembly and a web view's in Blazor Hybrid. Loading a Forma module is a separate network fetch.
- **One call per turn.** Every request a turn of the renderer makes crosses in one call as the turn ends: the watches, subscriptions and executions it starts. Required input-policy configuration remains visible in the crossing count.
- **A module's load first.** A query importing a Forma module crosses once the module's load, asked for through the same connection, has answered, since the browser carries out a batch's requests before a load in it completes: one crossing for each module in each document.
- **The first snapshot in the answer.** A read is one invocation returning its snapshot. A watch's request answers with its first snapshot, which the watcher delivers as its first notification, saving a separate initial callback.
- **One call for each browser task's deliveries.** A watch's changes, a subscription's events and late answers that arise in one browser task cross together.
- **No call for an unchanged, applied request.** `SyncAsync` compares target and options against successfully applied state. An equal request still retries inactive or known-invalid state. `RefreshAsync` explicitly requests a browser read even when options are equal; local equality cannot prove browser health.
- **One snapshot per query.** The facts a component needs together travel together, as one query's snapshot.
- **Large values within any message limit.** A batch of deliveries, and a request's answers, cross as data within DOMQL.NET's 16 KB budget and as a stream beyond it, which Blazor sends in chunks under any limit.
- **Local interaction.** Input routes, gestures, panning, wheel movement, button-requested actions such as a scroll step, and placement run in the browser, and C# hears only the outcomes it requested. A local action makes no round trip of its own; a state change it causes still reaches C# as a notification.
- **One request in ordinary teardown.** Disposing a component's owner ends every watch, subscription and execution it started, in one request. An individual watch, subscription or behavior still supports independent release.

DOMQL.NET's handles identify browser-owned objects under the owner; a managed JavaScript object reference per registration is unnecessary. Its dispatch surface remains private and finite, and the public API remains typed requests.

Interop crossings are counted per scenario by the opt-in diagnostics. Counts distinguish cold initialization, warmed-root registration, input-policy setup, ordinary synchronization, notifications and teardown.

## Notification and timing

### Initial state and ordering

After capability loading, establishment evaluates the query for its baseline, waiting for its maintained facts' first samples as a DOMQL read does. The managed watch exists before that work starts, so its handler is in place before the first snapshot. The watch's request answers with the baseline, or answers pending and delivers it whole once its maintained facts have arrived. A delivery that overtakes the answer waits for it, so `Current` is the baseline before any later change applies. Establishment completes once the baseline is accepted, independently of callback completion.

Each watch, subscription and behavior is a DOMQL.NET handle with a generation. Retargeting or updating it starts a new generation, and what an earlier one delivered is dropped. A handle disposed before its request is answered ends in the browser too.

DOMQL.NET takes deliveries in the order they cross, across every handle of the connection, and none waits for a handler to complete. So a handler finds every delivery before its event applied, and none after it, until it first awaits. A watch that waits for its acknowledgment joins the changes that arise while one is in flight, so facts that must agree belong to one query, and an occurrence carries the snapshot it needs. Focus's watch waits for no acknowledgment, as the section on delivery sets out.

### Timing each capability preserves

| Timing | Use | Rule |
| --- | --- | --- |
| Synchronous browser handling | Input ownership, cancellation, capture, action preconditions | Runs in the browser handler without waiting for C#. |
| Mutation-time browser handling | Recovery after a focused node is removed | Runs at mutation delivery, before deferred reporting, in the browser. |
| Scheduled state | Geometry and scroll measurements | Coalesces invalidations and reports changed requested facts. |
| Ordered occurrences | Close, accepted drop, completed reorder | Preserves accepted occurrences and their order while delivery is healthy. |

These are constraints on each capability's implementation. Invalidation, evaluation and delivery keep separate schedules: a local watch evaluates immediately where its timing requires, as focus recovery does at mutation delivery, while ordinary watches evaluate once a frame and managed delivery stays asynchronous and coalesced, but for focus's, which sends every state.

### Bounded delivery and visible failure

The connection has one receiver for its runtime, which hands each delivery to the handle it names. Subscriptions dispatch independently, and no lock is held across application code.

Every watch but focus's waits for its acknowledgment: it keeps one change in flight and joins those that arise meanwhile into one change set, with the first snapshot a complete baseline; after the baseline, a notification carries only what changed. DOMQL.NET applies a change set to the watch's copy before it acknowledges the batch, and calls the watch's handler after, one call at a time, with the latest snapshot. So a slow handler never holds the next change, and never sees a copy partly applied. A change set that doesn't apply leaves the copy uncertain, and the watch asks for its snapshot whole, skipping change sets until it arrives.

Focus is the exception: a press or a key acts on where the focus went, so focus's watch evaluates under the `immediate` schedule and waits for no acknowledgment. Each of its changes crosses with the browser task it happened in, in order with the events after it, so a handler acting on an event reads the focus as it stood when the event happened.

A handler's failure, and every failure an operation reports, reaches the handle's failure handler, which the watcher and the engine report with the owner, capability and registration identity. A batch that can't be read leaves every copy uncertain until a refresh brings its snapshot whole. Every failure is reported: a shared helper never swallows a rejection the way `.catch(() => {})` does, and failure reporting never runs through the channel that failed.

Occurrences are delivered in order and never coalesced into state. Each event crosses with its browser task, never once .NET has acknowledged the one before it, since a click the browser dispatches next reaches .NET by Blazor's own route and would overtake a blur's flush held behind an earlier one. Each handler starts as its event is taken, whatever handler before it still awaits, and its event is acknowledged once it completes. A host that leaves 4,096 deliveries unacknowledged has its connection closed, an explicit failure rather than an unbounded queue. An action that must see what an occurrence carries waits for it to be applied, as the [edit boundary](browser-transfer-design.md#the-edit-boundary) does. Ordering applies while delivery is healthy; an occurrence whose delivery becomes uncertain on disconnection is not automatically replayed. State recovery uses a new snapshot, while occurrence recovery follows the capability's contract.

### Actions and snapshots

An action can invalidate a watch, and the watcher publishes the measured resulting snapshot with its normal comparisons. An action never fabricates a snapshot.

## Actions and behaviors by capability

The engine runs each capability's actions and establishes its behaviors through concern-specific objects, each composing ordinary classes with typed options and collaborators.

| Capability | Actions and behaviors |
| --- | --- |
| Input routing | Routes, the input policy they follow, and dismissal |
| Virtualization | The rendered range's browser work, and scrolling to an offset or an item |
| Scrolling | Step, reveal, offsets, wheel movement, panning, edge scrolling |
| Focus | Focus, memory, restoration, roving traversal, wrapping, mutation-time recovery |
| Placement | Anchoring, bounds, movement, resizing |
| Presentation | Native dialogs, manual popovers, scrim pairing, top-layer order |
| Pointer | Capture and release, and reusable gesture mechanics |
| Text and controls | Selection, read and clear, checkbox indeterminate state, autofill adapter |
| Events | Supported native dispatch and custom events with typed options |
| Files | Drops, previews, temporary resource ownership |
| Media and browser facilities | Playback, clipboard, downloads, printing, sharing, assets |

Composition lives in classes: anchored presentation combines placement and focus, and panning combines gestures and scrolling. A combination is expressed as a class with typed options, never as a serialized description of actions.

Scrolling shows the model whole: its boundaries and frozen extents are facts, a step is an action, and its wheel route, its step buttons and the current element it keeps in view are a behavior. Input policy is configured lazily before a qualified route attaches, movement stays local, and the component receives only the facts it asked for.

A component reaches the browser only through the engine and the watcher; a component's own script is the implementation of the actions and behaviors its component requests. Inside the browser, a capability's implementation composes its area's classes, and code implementing another capability may compose them too, owning and disposing the listeners and observers it creates. Capability loading is awaited before synchronous input handlers are installed, so such handlers call already-loaded local methods.

Event dispatch distinguishes native event constructors from custom JSON detail. It reports synchronous cancellation, which is complete when dispatch returns; asynchronous managed handlers run later. Synthetic dispatch creates no trusted input and grants no user activation ([dispatch semantics](https://developer.mozilla.org/en-US/docs/Web/API/EventTarget/dispatchEvent), [user activation](https://developer.mozilla.org/en-US/docs/Web/Security/Defenses/User_activation)). Setting a property and dispatching an event are separate actions: the file-drop composition assigns the accepted files and then raises its one change event.

## Component browser mechanics

The browser mechanics of dialogs, frames and windows are compositions of the shared objects, while their Blazor components keep the domain decisions.

### Native dialogs

A native dialog element uses the engine's native dialog presentation object and the watcher's close and open observation. Native modality and the dialog element remain intact. Input dismissal arrives as an occurrence of the dialog's input routes.

The component owns its `Opened` parameter, its confirmation and cancellation callbacks, and its close policy. A browser close can originate from a routed request, a dialog form or native behavior; these paths converge on one component close transition, so `OnClose` is raised once. The engine never interprets a native close as approval of an application-level confirmation.

A dialog that closes hands the focus back to what held it as the dialog opened, as the browser does. An owner that knows where the reader goes on names that element instead, through `FormaDialog.CloseAsync(ElementReference focusTarget)`:

- **The dialog's script closes the dialog and focuses `focusTarget` in one step**, so no element outside the dialog takes the focus first, the opener included. The script takes the dialog out of the top layer before it closes it, since the browser's own close hands the focus to the opener first.
- **The owner closed it, so `OnClose` isn't raised.**
- **A target that can't take the focus,** as a disabled one, has the focus handed back to what held it as the dialog opened, and the dialog closes whatever the target does. A reference that names no element is refused.
- **The dialog leaves without its exit transition,** since a dialog fading out of the top layer would draw under the page's content and without its scrim.
- **An owner taking the dialog away calls it first**, before the render that removes the dialog, so the dialog's content still holds the focus until the step that moves it.
- **An owner that names nothing keeps the hand-back** to what held the focus as the dialog opened, on a cancel, Escape and every other close.

An owner sets `FormaDialog.Busy` while it does work the dialog asked for that a dismissal mustn't cut short, as an editor taking a dialog's insertion. While it's set, the dialog takes no dismissal:

- **Escape and a close request**, which the input router consumes and hands .NET, are dropped there, so the dialog stays open for them, except for a close request the browser doesn't let the page cancel. Chrome makes a close request's `cancel` uncancelable where the page has had no user activation since the last one, as with Android's back gesture, and the dialog then closes though busy.
- **Its close button and its cancel action are unavailable,** announced through `aria-disabled` with the reason the dialog waits, and their handlers do nothing. They stay reachable, as a button disabled with a reason does, so a focus either holds stays in the dialog.
- **A click on its scrim leaves it open.** The dialog carries `aria-busy="true"`, which tells a screen reader its content is changing, and which its script reads to leave the click alone.
- **Its owner still closes it,** through `CloseAsync` or by setting `Opened` to false.
- **A close the browser made anyway**, before the busy state reached it or for a close request it doesn't let the page cancel, still raises `OnClose`, since the dialog has gone; its owner takes it as a cancel, so an insertion the editor already holds lands once, as a body's own cancel does.

Closing on a scrim click is an opt-in presentation behavior, `scrimClose`, which the component establishes only where its close policy asks for it. A dialog's scrim is the dialog element's own box around its content:

- A click whose original target is the dialog element itself closes the dialog during that click, and the close converges on the component's one close transition.
- A click on a descendant leaves the dialog open, including a click on empty space inside a content wrapper.
- The original target is the node the browser dispatched the click to. An input router that delegates the click compares that node with the registered dialog element, never the scope it matched the click to, since every click on the dialog's content lies within that scope.

### Frames

A frame uses a placement registration over an explicitly designated box, which may be its own element or its presenter's element. Options supply the drag region, resize handles, bounds, limits, keyboard actions and visual markers, so the framework names no Forma component class.

Movement and resizing stay local through a gesture, with a placement result at completion. A bounds change can also report a corrected placement, and a registration centers an unplaced box that has bounds as it starts, reporting that placement too. Gesture cancellation retains and reports the position reached; a rollback policy is a separate API decision.

A component subscribes to its frame's placement results before it establishes the registration. A subscription receives only occurrences after it began, so one made later loses the placement the start reports.

A completed gesture hands the box's geometry from the engine's writes to the component's render. Releasing a drag's writes exposes the placement Forma accepted for that drag, whether Forma took the placement the drag proposed, adjusted it, or kept the one before. The engine holds the box's `left`, `top`, `width` and `height` against the render while the gesture moves the box, and goes on holding them after the placement result until the hand-over, so a render arriving in between shows no frame of an older geometry. A placement the engine makes itself, centering a box as it starts or clamping one as its bounds resize, is held and handed over as a drag's is.

The hand-over carries the accepted placement:

- **Its moment.** The component whose render writes the box's geometry hands it over from `OnAfterRenderAsync` of the render that carries the accepted placement: the frame for its own box, the presenter for the presenter's box. Blazor calls it only once that render is applied in the browser: on Server and in a web view once the browser has acknowledged the render's batch, and under WebAssembly once the batch has been applied.
- **Its registration.** A hand-over reaches only the registration of the owner that established it, on its element, so the presenter hands over through its frame, which owns the registration, or with the frame's owner.
- **Its placement.** The engine writes the accepted placement into its holdings, then ends them, writing nothing back. A placement Forma keeps unchanged renders nothing new. Merely ending the holdings would then leave the drag's geometry in place of the accepted one, and restoring the earlier values would undo a placement the render already shows; writing the hand-over's own placement settles both.
- **Its render.** Blazor builds a later render without waiting for an earlier one to be applied, so the component pairs each hand-over with the render that carries its placement, in render order, never with whichever render completes next.
- **Its drag.** A hand-over names its drag, which the placement result carries; a placement the engine makes itself carries an identity of its own. A drag that starts while an earlier drag's hand-over is pending takes the holdings over, so the earlier hand-over releases and writes nothing, and no order of arrival brings an earlier drag's geometry back.
- **Its absence.** While the connection is down the render stays unapplied, and the holdings keep the geometry where the reader left it. Disposal ends the holdings with the component.

While the frame is maximized, the engine fills its bounds and reports no placement. It holds that geometry only while the frame is maximized, and ends the holding as the marker goes, since a holding kept past it would undo the render that writes the placement back.

The component retains `Placement`, `Maximized`, `Locked`, its disabled state, handles, labels and callbacks. Frame geometry carries no workspace identity or stacking policy. Its arrow keys are input routes established through the engine.

### Windows

A window composes manual-popover presentation, optional scrim pairing, focus memory, and the frame's placement registration. `WindowManager` remains the authority over activation, ordering, parentage, minimization, blocking and close approval, as the [window design](window-design.md) states.

The engine reflects the order the manager supplies; activation and the logical window stack remain the manager's. Raising a surface preserves pointer capture: a hide-and-show that would interrupt a press is deferred until release, cancellation or browser-window blur. Raising a surface leaves the focus where it is.

Native dialogs and manual popovers are separate presentation modes, each with its own contract.

### Focus continuity

Focus recovery uses the watcher locally at mutation time. The owner chooses the successor and marks it in the same render that removes the focused node. Recovery proceeds only when the old node has disappeared and focus has fallen away, so focus the reader moved elsewhere stays where they put it.

Focus memory, Tab wrapping, arranged regions, roving traversal and recovery remain distinct options of the focus interaction, each selectable alone or with the others. Native controls, nested scopes, disabled elements, reading direction and the router's ownership rules keep their behavior. Recovery stays in the browser, because a focus-change callback sent to C# would lose the timing it needs.

Focus's within fact reports whether the reader is within a surface. Focus inside the surface's DOM subtree is within, a popover rendered inside it included, and so is focus that goes away with an element a render removes, that leaves the browser window, or that a press inside the surface drops to the page. Focus leaving is a reported change from within to not within; a first state of not within is no leave. Snapshots coalesce as every watch's do: a leave and a return before the next report produce no reported change, while a return after not within was reported is a change of its own.

## Identity, ownership and lifetime

### Ownership

An owner has one watcher and an optional engine, sharing target identity, diagnostics and one `DomqlOwner`. The engine borrows the watcher: disposing the engine leaves the watcher, and disposing the watcher first ends dependent engine use. Each lifetime belongs to whoever created the object.

DOMQL.NET's connection is registered through `AddDomql`, which the browser interop registrar calls, so a host that registered its own first still wins. Its lifetime follows the interactive `IJSRuntime`: a circuit on Server, the application's service scope on WebAssembly and a web view's in Blazor Hybrid, as described by [Blazor dependency injection](https://learn.microsoft.com/en-us/aspnet/core/blazor/fundamentals/dependency-injection). A component's owner is the connection's `DomqlOwner`, named by the component's runtime identity, and owns its handles; its diagnostics stay the component's own.

Prerendering makes no request, so the connection doesn't open. Requests made while it opens cross with its first batch. Owners never dispose the connection. The connection, its owners and the components using them share one interactive runtime scope; process-wide state never captures a Server circuit's `IJSRuntime`. Independent use constructs a watcher from an `IJSEnvironment` and a connection; the caller owns it and any engine it creates.

Targets are cheap managed views. Watches, subscriptions and behaviors own resource leases and release them independently. Private identifiers are DOMQL.NET's handles, never HTML ids.

### Component context

`IComponentContext` exposes lazy `DomWatcher` and `DomEngine` properties. `ComponentContext` owns the objects it creates, using its existing JavaScript environment, runtime identity and logger, and creates the component's `DomqlOwner` with the first of them. Constructing the engine configures no input; routed capabilities resolve the existing input collaborator when they first need it.

`FormaComponentBase.DisposeAsync` runs derived cleanup, then disposes an already-created context in a `finally` block, creating no context during teardown. Cleanup is idempotent, attempts every owned release even when one fails, and creates nothing after disposal. The context disposes its owner, which ends every watch, subscription and execution the component started in one request. Late setup results are invalidated and released as they arrive. The connection outlives every component's owner.

### Synchronization and racing renders

Every watch and behavior separates desired state from successfully applied state. `SyncAsync` records the latest target and value-compared options, and one settling loop applies changes until the latest request is settled, following the discipline `InputRegistration` established.

A request arriving during an interop call remains pending. A late attachment made obsolete by replacement or disposal is released. Failed setup is never recorded as applied. Every caller joins the active settling task. Completion means the loop has processed the latest request known at settlement; intermediate requests can be superseded without being applied. A Boolean establishment result, where one is needed, describes current application, not proof that each caller's original configuration ran. A later call can begin a new settlement. `InputRegistration`'s callers join its settle in the same way; the helper itself serves the DOM registrations.

Configuration is latest-wins; actions are each kept. Two explicit dispatches or downloads remain two requests, invocation order within a capability is preserved, and asynchronous completion is documented separately. Cancellation or supersession happens only where a method's contract defines it.

Generation invalidation guards every registration, because setup, parameter changes and disposal race: DOMQL.NET drops what an earlier generation of a handle delivered. Disposal invalidates queued work immediately, and a disposed registration never comes back.

An engine interaction's next generation replaces the one before it in one step. The browser loads the next interaction first, then releases the one before it as replaced and makes the next from it, so nothing between them finds the registration with neither in place. An interaction released as replaced may leave in place what its successor takes over, as the top layer leaves its element shown.

### Cleanup and reconnection

Registrations release their listeners, observers, scheduled frames, gestures, temporary URLs and helper frames. Disposal and retargeting release registrations. Browser-side removal detection provides additional cleanup when a resize notification exposes that a target has left the document, following [Blazor's DOM cleanup guidance](https://learn.microsoft.com/en-us/aspnet/core/blazor/javascript-interoperability/#dom-cleanup-tasks-during-component-disposal): the target is checked a frame after the notification, so an element moved within the document is still the same target. It does not guarantee detection of every removal; a target whose observed box was already zero-sized reports no change as it leaves. A later attachment comes through synchronization. A watch is the exception: an element its query reads leaving the document releases what observes that element and changes the snapshot, the watch runs on, and whether it is attached is observed through the document's structure while the watch reads it.

A document or browser-window subscription is released by explicit owner disposal, since no element removal marks its owner's end. A cleanup anchor beyond that is an explicit lifetime option. DOM cleanup cannot detect every disconnected or abandoned circuit.

A batch that can't be read leaves every watch's copy uncertain until a refresh brings its snapshot whole. A connection interruption alone leaves the current page's JavaScript objects in place ([Blazor SignalR and reconnection](https://learn.microsoft.com/en-us/aspnet/core/blazor/fundamentals/signalr)): a resumed circuit refreshes the same watches, and a new circuit creates new component owners. On Server, when a circuit's connection is restored, the Server integration's hook starts the connection's `RefreshAsync`, which has every watch the connection established deliver its snapshot whole in one request. A state delivered while the connection was down is replaced by a complete baseline, even where the new measurement equals it, and a released or replaced watch is not revived. The hook starts the refresh and never awaits the browser: a circuit handles one invocation from the browser at a time, so a reply awaited while the connection is coming up would queue behind the very invocation awaiting it. A watcher on a connection of its own recovers through `RefreshAsync`. Non-idempotent actions are never repeated on reconnect.

A dropped connection never leaves a component broken, and a host writes nothing for it. A drop can lose a message either way: a registration on its way to the browser, its answer on its way back, or a state or an edit the browser sends while the connection is down. So the refresh that starts as the connection comes up also establishes again, under a new generation, every registration whose establishment the drop left unanswered, and the browser sends again what it couldn't deliver. A registration is idempotent by contract, so establishing it again is safe. A component that waits on its first answer before it enables itself is never left waiting on one the drop lost. A circuit the server can't bring back is the reconnect notice's to handle, by Reload.

What a component reaches outside the watcher and the engine recovers the same way. Every import, call and release is awaited while its runtime's connection lasts, which the Server integration renews as the circuit's connection comes back, so nothing waits on a connection that went, and the call itself keeps the runtime's own timeout. A call that timeout ends while the connection is down counts as cut short, so a drop longer than the timeout is made good as a shorter one is. The connection ends as its circuit closes, ending whatever waits on it as the circuit's disconnection, so nothing waiting on it is made again. An import, an attach or a registration the drop cut short is made again. A reference whose release it cut short stays in the browser, since a reference is released once. The browser holds each instance an attach or a registration makes under its owner's key and generation, and an attach first releases what an earlier one under the key made, so one made again leaves one instance whether or not the browser had run the first. A read the drop cut short is made again, since reading changes nothing, and any other call it cut short is never sent again.

Disposal from inside a notification invalidates the registration immediately and schedules the remaining release after dispatch unwinds, never awaiting the notification's own completion. A handle whose connection is gone has ended already; local target cleanup remains effective.

## Action outcomes and freshness

An action documents what its completion means. Focusing can confirm where focus landed. Starting smooth scrolling does not establish that the scroll finished. A download confirms that the request was issued, not that a file reached disk. Printing cannot confirm that the reader printed anything.

Each action returns the smallest typed result its consumer needs. A Boolean expresses applied or unavailable where that distinction suffices; event dispatch returns its cancellation, and sharing can report that the user canceled. Existing wrappers keep their contracts until their consumers move.

Invalid arguments and incompatible options fail validation before any mutation. Expected unavailability, browser rejection and unexpected script failure stay distinguishable wherever they change a caller's behavior or diagnosis. An unexpected failure is never turned into a successful no-op or an empty observation.

An action needing current geometry reads it in JavaScript. A managed `Current` is informational and never a precondition for a browser action. Stop-aware scrolling measures the frozen region when it executes.

Cancellation stops queued work where it can; canceling a managed wait leaves an issued action issued. A result lost to disconnection is uncertain, and an action whose result was lost is never automatically replayed.

## Rendering and DOM ownership

Blazor owns rendered structure, domain state and ordinary markup. The engine owns only the browser properties and resources its capability contracts assign to it. A capability declares its DOM writes, how they are updated, and how its ownership ends.

The engine owns, for example, native focus, scroll offsets, pointer capture, a checkbox's `indeterminate` property, object URLs for engine-owned preview sources, and a placement surface's geometry. Blazor-rendered content stays Blazor's: the engine offers no general `innerHTML` replacement or reordering of rendered children.

Continuous visual updates need a deliberate ownership boundary. A placement surface uses an engine-owned property or layer, or an explicit transient-write and managed-commit protocol, and the component renders no competing value into the same property. A managed render takes a committed placement over before the transient state is released, through the hand-over [frames](#frames) set out, and an external placement update during a gesture follows an explicit cancel-and-apply policy.

Separating individual CSS properties is not enough on its own, because Blazor can replace an entire rendered `style` attribute. Each component whose style the engine writes establishes an exclusive style owner or an isolated presentation layer, and keeps the host's ordinary `Style` and `Class` working.

Observers read after the DOM changes, and engine writes invalidate the observations they affect. Measurements and writes are scheduled to avoid needless layout work, with focus recovery keeping its mutation-time timing. Equality checks and bounded resampling keep a change notification from causing an endless cycle of render, measure and write.

## Implementation boundaries

The API builds on DOMQL.NET, beside the existing `JSInterop` wrappers. DOMQL.NET's receiver dispatches every delivery, and public callers make typed requests, so a component declares no `[JSInvokable]` method and holds no callback reference.

Browser.Interop's shared code keeps its foundation at the root and gives each capability area a folder of its own, with matching managed and browser implementation areas. A folder exists for an area a reader recognizes, never for a mechanism the root's types share:

| Area | Contents |
| --- | --- |
| Root | `DomWatcher`, `DomEngine`, targets, queries, snapshots and occurrence subscriptions, the owner and registrations they share, Forma's modules' loaders, and the clipboard, downloads, printing and sharing |
| Input | Input routes and the occurrences they offer, over the input router |
| Scrolling | Scroll state, intersection with a root and margin, frozen geometry, stepping, wheel movement and panning |
| Virtualization | The virtualizer's measurement, rendered range and scrolling contract |
| Focus | Focus facts, actions and behaviors |
| Geometry | An element's size, and its rectangle in a declared coordinate space |
| Placement | Anchors, bounds, movement and resizing |
| Presentation | Native dialogs and manual popovers |
| DragDrop | Drag gestures, drops and reordering |
| Pointer | Pointer capture and release |
| Files | File previews and the temporary resources they own |
| Forms | The native state of form controls, such as a checkbox's indeterminate state |
| Text | Text entry: its selection, reading and clearing it, autofill, and a running count of its characters kept in the browser |
| Events | Native and custom event dispatch |
| Media | Playback |
| Assets | Modules, scripts, stylesheets and sprites, each loaded once per page |
| Integrations | Third-party SDK adapters, such as embedding |

This organization governs all of Browser.Interop; the rest of the repository keeps the scripting guide's behavior, operation, component and service taxonomy.

The abstractions a caller names hold no script and live apart from it, in `Forma.Framework.Browser`, one namespace whatever their area: the observation interfaces and `IDomObservation<TOptions, TState>`, the options and states the watcher and the engine take and report, the registrations an owner holds and the entries they are made through, and the native operations a host stands in with. Browser.Interop implements them.

### Module structure

The composer's rich-text editor is the model. Its entry class composes concept classes, each in a module of its own, each taking its collaborators once in its constructor and keeping its mechanics `#private`, with listeners grouped under an `AbortController` for each owning lifetime. Observers, frames and other resources retain their own explicit cleanup. Forma's DOMQL modules are built the same way:

- Each module's entry declares what it offers DOMQL and composes its concept classes, holding no capability's mechanics of its own.
- Each concern folder holds one concept per module, as a class: a scroll container, the observer of its state, the buttons that step it. A calculation belongs to the concept whose state it reads, as a member, rather than to a class of its own; the class boundary follows responsibility rather than the count of API methods.
- What one document needs once, such as the measure-then-write frame scheduler, the shared native observer pools and the delegated document listeners, is a small service module with module-level state, installed on first use and removed with its last user.
- Each module is loaded on request, through the loader Forma registers for it with DOMQL, once a query imports it, and a module's classes are in place before it installs any synchronous handler. Getting a managed capability property remains local.
- Imports stay shallow and are declared statically within a loaded module where they are always needed. Nothing imports every module eagerly. Shallow dependency graphs limit discovery delays.

The input router shows both sides. What it does well carries over: document listeners installed on the first registration and removed after the last, decisions made in the browser with no crossing, and constant tables naming its rules. Its single file, holding binding matching, native-control claims, scopes, ambient dismissal and click suppression together, is the shape these modules avoid.

Behavioral concepts are testable through their constructor's collaborators; script tests cover their contracts, and integration tests cover composition. Every module is a `.js` file, which every host's file server serves with a JavaScript MIME type from the published static assets, MAUI's on Windows among them, which serves a `.mjs` file as a download. The input router's and the virtualizer's browser implementations keep their algorithms, and their component-facing contracts sit behind the engine and the watcher. Product-owned editor and data-view scripts keep their ownership, and third-party embedding adapters stay outside the generic DOM contracts in the Integrations area. Browser.Interop can depend on Input.Interop and never the reverse, and a query that imports no input module loads none.

Diagnostics identify the owner's `RuntimeId`, the capability, the registration generation and the operation. Small opt-in counters measure registrations, notifications and crossings, and record no text, clipboard or file contents.
