# Forma DOM Watcher and Engine Implementation Plan

The plan for building what [the DOM watcher and engine design](dom-watcher-engine-design.md) states, through complete consumer slices, and the record of what has landed. The capability mapping below is a destination; each capability is built with the consumer that first needs it. What replacing every script with DOMQL needs of DOMQL, and what each script becomes, is in [replacing Forma's JavaScript with DOMQL](../forma-javascripts-domql-replacement.md).

## Status

Steps 0 to 4 have landed the shared machinery the request model stands on, and the first capabilities in a shape organized by capability: `FormaFreezePane` runs on the watcher and the engine, with its crossings measured before and after under the first slice; the explorer's and the emoji picker's sentinels are intersection observations; the browser session owns what an owner's watcher and engine share; and focus runs on the watcher and the engine. Step 5, the request model the design now sets out, is next, and the later conversions follow it.

## Measure of success

The first measure of success is removing `FormaFreezePane`'s custom synchronization loop and component-owned callback plumbing while preserving its behavior. Existing scroll, wheel and frame scripts already do substantial work locally and suppress redundant reports, so performance improvements are established by measurement, and the goal is less repeated component infrastructure, never more scripts or a larger framework for their own sake.

## Steps

Each step is independently reviewable. The context-lifetime change stands alone; a larger consumer slice can use several cohesive commits, with its gate met before that slice is declared complete.

0. **Context lifetime.** ✅ `ComponentContext` becomes asynchronously disposable, and `FormaComponentBase` teardown disposes an already-created context after derived cleanup, as the design's component context section states. The step is confined to context ownership and disposal, with no DOM capability and no input dependency. Gate: teardown creates no context; repeated disposal is safe; a failing derived cleanup still releases the context; each with its own tests. The checks that need resources the context owns, the watcher and the engine, are the deferred context checks of step 1. Landed: `ComponentContext` is asynchronously disposable and says whether it has been disposed, and both component bases release an already-created context after their own cleanup, in a `finally` so a failing cleanup still releases it; the input base also runs the framework's own cleanup when the component's fails. Tests cover the three checks for both bases and the context's repeated disposal.
1. **The freeze pane slice.** ✅ The runtime-scoped shared-import bridge, the lazy watcher and engine roots, the shared target views, the common reconciliation, one receiver, the scroll boundary and frozen-geometry observation, the step command and the wheel interaction, with `FormaFreezePane` converted in the same step. The design's crossing rules hold from this step: one cached import per used root and runtime scope, creating and attaching together after import, the baseline in the result, no call for an unchanged applied request, and one owner-resource release. Cold imports, input configuration and framework reference releases are counted separately. The arrows step in the browser through the input router's click handling, as the first slice's scope states. Gate: the quality bar, the first slice's measurements and verification below, the deferred context checks below, and no foundation subsystem the slice does not use. Landed: the bridge, the watcher and engine with their element views, the shared registration with its generations and establishment barrier, the receiver, the scroll observation, the scroll interaction with its wheel route and step buttons, the step command and the context's single release, with `FormaFreezePane` converted and its callback reference, `[JSInvokable]` method, synchronization loop and arrow click handler gone. The script inventory moved with it: the boundary measurement, the frozen-region measurement, stop stepping and wheel movement are now the scroll container's, observed by its state observer and moved by its interaction, and `Scroll.js` and `Wheel.js` keep only the sentinel, centering and the wheel direction their remaining consumers use. Improvements taken: a pane reports its viewport extent only while its frozen edge is drawn, and draws the edge once that extent has arrived; one resize observer serves every observation in the document; each watcher keeps one element per native element its owner registers on, and a rendered element that leaves the document releases the registrations held on it, leaving their tokens free for a later generation; and `FormaButton` renders no click handler while it has no `OnClick`, so a click nothing handles stays in the browser. Departures from the design:
   - An observation is `DomObservation<TOptions, TState>` and an interaction `DomInteraction<TOptions>`, so `SyncAsync` takes its capability's options typed.
   - The router resolves a click on a native button as the button's own activation before any enclosing scope sees it, so each arrow is its own router scope. The engine finds the arrows among the pane's children by selector and follows them as they are rendered and removed, with no crossing.
   - `DomBridge` and `DomReceiver` are public types with internal surfaces: dependency injection constructs the bridge, which also releases its managed state synchronously for a scope disposed that way, and the receiver's notification is the browser's entry point. `JSModule` exposes its shared import for the bridge to hold one per entry.
   - A disposed context refuses its watcher and engine with `ObjectDisposedException`, so nothing is made after disposal.
   - The engine runs a capability's commands through one entry, which loads the concern and calls the named command.

   Breaking changes, while unreleased: `ScrollAxis` moved from `Behaviors` to `Scrolling`; `ScrollBoundary`, `ScrollBoundaryReport` and `ScrollStops` were removed, with `Scroll.StepAsync`, the boundary a `Scroll` attachment could watch, a `ScrollWheel` that moves a track, and attaching a `Wheel` without an owner.

   Settled in review: a .NET call the browser makes while the circuit is down is never answered, so the notification it carried stayed in flight and every later state waited behind it. Resuming an observation's delivery now gives up on such a send, and on Server a restored connection refreshes the established observations of the circuit's bridge in one call, through `Forma.Framework.Browser.Blazor.Server`, a project of its own so the circuit hook has an explicit home. The browser check found that a hook awaiting that call stalls it, so the refresh is started, not awaited. Target cleanup became the contract the design's cleanup section states, since an element whose observed box is already zero-sized reports no change as it leaves; observing the document's child list waits for a consumer and a measured cost.
2. **An observation-only consumer.** ✅ The scroll sentinel, the `SentinelObserver` over `Scroll.js` that `FormaExplorerContentArea` and `FormaEmojiPicker` used, becomes an intersection observation in the Scrolling area, validating the observation interfaces, module independence, and sharing where it is actually needed. Native intersection observers are shared by subscribers with a compatible root, margin and thresholds, which script tests demonstrate, since the two consumers observe different roots. The sentinel's implementation and wrappers are removed, and `Scroll.js` and its wrapper keep centering alone until their last consumer converts. Gate: no engine or input imports and no routes; disposing one subscriber leaves another running; no second callback or lifetime implementation. Landed: the intersection observation, whose browser side reads its first state from the element's and the root's boxes and then reports only changes, over one pool of intersection observers keyed by root, margin and threshold, with `FormaExplorerContentArea` and `FormaEmojiPicker` converted and their `SentinelObserver`, `[JSInvokable]` method and disposal gone. Each owner observes its sentinel only while it has more to load, and refreshes the observation after a load, since a sentinel still in view after the new content renders reports no change. The sentinel imports the watcher alone. Against the sentinel it replaced, measured with the same probe on the same pages: opening the emoji picker page makes a refresh for each sheet loaded once its sentinel is watched, five in all, and receives four notifications, where it made four `Scroll.js` imports and received seven reached calls; each page of the explorer's automatic infinite scroll makes one refresh and receives two notifications, where it released and reattached its sentinel, released its reference and received thirteen to fifteen reached calls. The loaded items match the old version's at each step. Departures from the design:
   - Watching a scroll state or an intersection takes whether to observe, as an interaction's attach does. The sentinels' owners create their observations inactive and start them with their first sync, so the field holding an observation is set before its first state arrives, and the load that state starts can measure it afresh.

   Breaking changes, while unreleased: `SentinelObserver`, `ScrollBehaviors`, `ScrollSentinel` and `Scroll.AttachAsync` were removed, and `Scroll` keeps `ToCenterAsync` alone.
3. **The browser session's ownership.** ✅ The browser side of an owner's session owns what its watcher and engine share. `DomSession` keeps the owner's elements and makes its watcher, and takes its engine's class from the engine's entry, so an owner that only observes loads no engine; the watcher and the engine receive the elements through their constructors, the engine no longer reaches them through the watcher, and nothing outside the session assigns its parts. `DomWatcher.js` and `DomEngine.js` keep the surface their C# calls and route it to the session, with the classes in modules of their own. The registration counts only tests read are removed, and those tests assert on notifications and the platform's observers instead. `refreshAll` keeps naming each owner, token and generation, since only .NET knows which owners a reconnected circuit holds. Gate: releasing an observation leaves an interaction on the same element running and its element's removal still detected; releasing a session releases its engine, its watcher and then its elements; the watcher's import graph excludes the engine; no test reads a registration count or a session's parts. Landed: `DomSession` keeps the owner's elements in a `DomElements` collection, makes its watcher, and makes its engine from the class the engine's entry hands it; the `DomWatcher` and `DomEngine` classes live in modules of their own, and the entries route each call to the session. The counts the registration table, the watcher, the engine, the session registry and both observer pools kept for tests are gone, with the registration table's unread `isDisposed`. Script tests show an interaction kept running, and its element's leaving noticed, once an observation on the same element is released, and the reverse for an engine released alone.
4. **Focus.** ✅ Focus moves onto a focus capability in its own area, preserving the existing behavior while its algorithms are extracted into concept modules and its tests adapted. Tab wrapping, arranged regions, roving traversal and recovery stay separately selectable options of one interaction, and whether the reader is within a surface is a watcher observation, as the design's focus continuity section states. `FormaToolbar`, `FormaComposer`, `FormaDataTree` and `FormaDateTimePicker` convert; the dialog, window, anchored popover and composer selection scripts use the area's classes directly; and the focus behavior and its wrapper are retired. Gate: mutation-time recovery, deliberate departure, nested scopes, native editing, wrapping, RTL, a press inside a surface not counting as leaving it, the picker's popups counting as within, and no leave for a first state outside. Landed: the focus area's concept classes, a surface with its controls and arranged order, Tab order, roving, recovery, the interaction composing them from its options and the observer of whether the reader is within; the element's focus capability, with options compared by their region selectors' contents so an unchanged request makes no call; and `FormaToolbar`, `FormaComposer`, `FormaDataTree` and `FormaDateTimePicker` converted, the picker acting only on a change from within to outside. The dialog, window, anchored popover and composer selection scripts use the area's classes and dispose them with their own lifetimes. The behavior's tests moved to the area unchanged in what they check, beside the observer's own, and a browser check found the toolbar's stop, the composer's order, the picker's leave and the popover's and modal window's wrapping as before. Departures from the design:
   - The focus observation takes options with no members, so it keeps the shape every observation shares.

   Breaking changes, while unreleased: the `Focus` behavior was removed, `FocusOrientation` moved to the focus area, and `FormaDateTimePicker.HandleFocusLeaveAsync` was removed.
5. **The request model.** Open. The public model the design's opening sets out: queries read once or watched, snapshots, occurrence subscriptions with their ordering and capacity, actions and behaviors. One slice proves it with all four: `FormaFreezePane` and `FormaDateTimePicker` read and watch scroll and focus facts through queries, the toolbar's roving is a behavior, and one input-routing consumer establishes its routes through the engine and receives its actions as occurrences. The slice settles whether C# checks the type a snapshot maps onto before the first snapshot or at it, which serializer options make each mapping failure the design lists one, and how a watch's query takes the targets of a new render. DOMQL takes a repository and a package of its own, `formaui-net.DOMQL` in the sibling Forma.DOMQL repository, as the design's section on it sets out, referenced by the input interop assembly and referencing neither. DOMQL.NET, DOMQL's own .NET host, takes the sibling DOMQL.NET repository and its package `formaui-net.DOMQL.NET`, which the browser interop assembly references, and carries every request, snapshot and occurrence between C# and the browser; Forma's host layer over it is what [replacing Forma's JavaScript with DOMQL](../forma-javascripts-domql-replacement.md) names in F1. The scroll, intersection and focus capabilities then move onto the model, and their per-capability observation and interaction API is retired; an intersection's first state comes from the browser's intersection observation, as DOMQL's `intersects` defines, rather than from comparing boxes, and whether an element is attached is observed through the document's structure while a watch reads it, with that observation's cost measured. Gate: an unavailable fact distinct from zero or false; `@table.all("tbody tr").max(rect.height)` following rows added and removed, a row's height changing, an empty table and the watch's disposal while its dependencies change; an element leaving and returning to the document changing the snapshot while the watch runs on; a watch over a partly observable member refused unless it accepts partial observation, and a missed change reaching an accepting watch through a refresh; a maintained observation released when its read succeeds, fails or is canceled and when a watch stops depending on it, and a borrowed one left running for its other holders; a first answer delivered only once no fact it reads is pending, its wait cancelable and ended by a member reporting itself unavailable; an occurrence's shape evaluated as the source delivers it, with only its answer queued; a failed evaluation reported, retried and recovered; a script reading, watching and listening with no managed bridge; a read making one crossing; a watch delivering a complete baseline and then change sets carrying only what changed, a field set to null distinct from one left out, list items added, removed and moved by element, pending changes coalesced against the receiver's baseline, a fresh baseline after a failed delivery, reconnection or retargeting, and a delivered snapshot never changing; an old delivery held through a recovery, then released with its completion, leaving state and delivery bookkeeping where the recovery put them; a failed change set exposing no partial answer, and a failing handler neither undoing nor replaying an accepted one; an occurrence's maintained member null on the first occurrence and read from its sample on a later one, and a subscription releasing the leases its shapes no longer read, cleaning up after a failed evaluation and on disposal, and leaving an observation another holder leases running; occurrences kept in order and never coalesced; `formaui-net.DOMQL` referencing neither interop assembly and its contracts naming no concrete watcher, engine or transport type; using the router alone loading no DOMQL module; a request loading only the capabilities it names, an observation naming no input loading no input integration, observation establishing no routing behavior, and a watcher-only request loading no behavior's module; focus's every state reaching C# ahead of the press or the key that follows it, on Server and WebAssembly; a Server circuit's restored connection refreshing every watch without awaiting the browser; a watch's first snapshot and an execution's answer past Blazor Server's message limit arriving whole; `Domql.registerModule` keeping one registry of definitions per document, with instances, subscriptions and owner state scoped apart and a released instance leaving its module registered; and no component-facing interop wrapper or callback reference left for a converted capability.
   DOMQL's language core is built in the sibling DOMQL repository, which holds its specification, its design and its tests. Still open within the step: DOMQL.NET's first release, with the four needs of Forma's it meets first, which [the order of the work](../forma-javascripts-domql-replacement.md#the-order-of-the-work) lists; the browser interop assembly referencing `formaui-net.DOMQL.NET` once it is published; the watcher's reads, watches and subscriptions through each component's DOMQL.NET owner, and Forma's host layer over it; and the conversions.
6. **Input routing.** Open. `InputRouterDomqlModule` exposes the router's state, occurrences, actions and behaviors through DOMQL, with the router usable on its own as before. Components establish routes through the engine and receive the actions and dismissals they matched as occurrences through the watcher, and the input registration each component holds today, with its callback reference and `[JSInvokable]` handlers, is retired. The router's browser algorithms stay as the input router design states them. Gate: input ownership, native-control claims, scopes, remapping and dismissal unchanged, and the router's existing script tests passing.
7. **Anchored presentation.** Open. Anchored surfaces move onto placement and presentation objects composed with focus, with the invalidation coverage the design's observation and position section requires, and `FormaPopover` converts. Gate: placement under scrolling and resizing, focus returned to the trigger, Tab wrapping inside, host-style ownership, and the popover's update measured:
   - The same popover follows the same moving anchor twice, once with today's direct writes of `left` and `top` and once with its two owned writes.
   - Each run records the time spent updating `left` and `top` and the frames missed, on every host the browser check runs and on the Android web view.
   - Where the owned writes miss frames the direct writes consistently make, the request's preparation is profiled before any change to DOMQL's API is proposed.
8. **Virtualization.** Open. `VirtualizerDomqlModule` exposes the virtualizer through DOMQL, with the virtualizer usable on its own. Components configure the virtualizer's browser work through the engine, and read and watch its rendered range and measurements through the watcher; its wrapper and callback are retired. Gate: the virtualization design's contracts unchanged.
9. **Gestures, files and reordering.** Open. The gesture algorithms are reused, and panning, drops, previews and reordering migrate by concern, delivering their outcomes as occurrences. Gate: input ownership, touch hold, cancellation, capture, one accepted result, URL cleanup and keyboard parity.
10. **Dialog, frame and window.** Open. These compose presentation, placement and focus objects and keep their managed policy and domain state. Gate: a native close raised once, frame bounds and placement, deferred raise, scrim and focus order, `WindowManager`'s decisions unchanged, and the frame's hand-over and the scrim close as the design's [frames](dom-watcher-engine-design.md#frames) and [native dialogs](dom-watcher-engine-design.md#native-dialogs) state them:
   - **The geometry at release.** On Server, under WebAssembly and in the web view, the geometry read at once after the release equals the placement Forma accepted, for the frame's own box and a window's. The check covers a placement accepted as the drag proposed it, one adjusted and one kept unchanged. The geometry still equals it after a render that writes the whole `style` attribute again. Geometry read while the writes are held proves nothing, since it shows the held values whatever releasing them would expose.
   - **Overlapping drags.** A first drag's hand-over, delayed until a second drag starts, releases and writes nothing of the second drag's, whichever of the two hand-overs arrives first.
   - **A lost connection.** On Server, a hand-over pending across a lost connection keeps the geometry where the reader left it, and completes with the accepted placement once the connection returns.
   - **The scrim close.** A click whose original target is the dialog element closes it during the click. A click on a descendant, empty space inside a content wrapper included, leaves it open, through the input router's delegation too. A dialog that doesn't opt in establishes no scrim close.
   - **The top layer, landed ahead.** The presentation area's first object is the top layer, the element's `TopLayer` capability: a manual popover shown in the top layer and shown again at each new revision, a press inside deferring that until it ends. `FormaToastContainer` holds it, and the window's raise converts onto it here.
11. **Remaining actions.** Open. Text, controls, media and browser facilities convert one at a time as consumers use them. Gate: correct capability-specific outcomes, activation requirements, resource cleanup and no automatic replay.
   - The autofill tracker is a text observation, `autofill`, which `FormaTextBox` and `FormaPasswordBox` watch on their input, its first state read from the field's autofill state, so a fill made before the observation began is seen, and each later one from the stylesheet's animation signal; the watcher describes it, so a check waits for it before it starts a fill. Departure from the capability mapping's opt-in presentation action: the boxes render the filled class from the observed state, since Blazor writes the input's whole `class` attribute and a class the script added was lost with the next render that changed it.
   - An element's size is a geometry observation, `size`, which `FormaStepper` watches on itself and on a ruler laying its steps out with every name shown, so it shows the steps not current by their numbers alone exactly where their names don't fit. Each state is the element's border box as laid out, along its writing mode's axes, which the document's one resize observer measures as the layout changes it and a transform leaves as it is; the first is read from the box as drawn, and the observer measuring it again corrects one a transform scaled. A change below a hundredth of a pixel is taken for the layout's rounding.

Every conversion step, 1, 2 and 4 through 11, passes the quality bar below.

Steps 6 to 11 follow the request model and can be reordered by consumer need, with anchored presentation ahead of the compositions built on it. Each concern finishes with its old entry points removed and its documentation updated, rather than leaving retirement to a final cleanup.

## The quality bar for every conversion

Each converted consumer is held to the design's principles, with the specialized systems retaining their contracts:

- **An inventory before the change.** Every behavior the script being converted has today is listed, from its code, its tests and browser checks for its supported writing directions and input modes, and each listed behavior is checked again after the conversion.
- **Improvements taken and recorded.** A directly related missing edge case, redundant listener or observer, or unnecessary crossing is corrected and recorded in the step's landed note. Broader product changes are recorded as separate work with a reason, so a conversion remains reviewable.
- **Crossings counted.** The interop crossings and notifications of each defined scenario are counted before and after, and a conversion never adds one without recording why.
- **Scale checked.** Each scenario is also run with many instances on one page, and resource counts distinguish native observer instances, observed targets, listeners and managed subscriptions. Equivalent subscribers share compatible sources; distinct targets retain their necessary bookkeeping. Releasing the last subscriber returns shared resources to their baseline.
- **Modules reviewed.** Each module holds a cohesive concept and receives its collaborators explicitly. Behavioral tests cover the concept and integration tests cover composition; entry modules compose without accumulating capability mechanics. Published module imports and cold-load requests are checked in the browser.

## The first slice

### Scope

The first slice consists of scrolling, a small watcher, the shared synchronization and failure reporting. It starts from the existing scroll measurement, equality and wheel behavior, extracting shared ownership around those proven algorithms. The freeze pane requests one combined report of its boundaries and its frozen, corner and viewport extents, and unrequested numeric scroll offsets stay in the browser.

The component keeps its rendering, CSS variables, labels, options, frozen-edge callbacks and application state. The engine owns scroll movement, the qualified wheel route and the arrows' step, and the watcher measures. Step execution reads fresh frozen geometry in JavaScript.

An arrow requests a local action: the arrow buttons stay native buttons, and their activation reaches the step through the input router's click handling, so Enter and Space activate them as a click does, a disabled arrow does nothing, the host can remap the action, and one activation runs one step. The managed click handler goes, so an activation cannot step twice. C# receives the boundary state its rendering needs.

The observation and the wheel interaction both use latest-request settlement, following `InputRegistration`'s requested-against-applied discipline. The new shared helper defines awaitable settlement, so every caller joins settlement of the latest known request; intermediate configurations can be superseded without being applied. `InputRegistration` itself is left unchanged in this migration.

One internal registration identifier and generation reject obsolete callbacks and late attachments. State transport is bounded per subscription, and application and transport failures are reported through the existing logger and browser diagnostics. Batching, acknowledgements, generic event descriptors, occurrence queues, command-causality tokens, reconnect epochs and a universal result hierarchy each wait for the evidence named under growing the design, below.

### Measuring the component plumbing

| Item | Freeze pane today | Required result |
| --- | --- | --- |
| Managed root-import invocations | Each used wrapper holds its own import task | One successful cached import per used root and runtime scope, shared across owners; watcher-only use imports only its root |
| Establishing the observation and optional wheel interaction | Wrapper imports and attaches, plus input-policy configuration where needed | After required imports, one attach invocation per registration; observation establishment returns its baseline. Input configuration is counted separately |
| Component-created `DotNetObjectReference` | One `_selfReference` | None |
| Component browser callback entry points | One `[JSInvokable] HandleOverflowAsync` | None; an ordinary typed callback remains |
| Custom attachment reconciliation | `_isSyncing`, `_attached`, a render-time loop and an attachment helper | None; shared registration synchronization |
| Browser wrappers | `_scroll` and `_wheel` | Typed observation and interaction handles, not necessarily fewer fields |
| Owner teardown | Explicit wrapper and reference release | One browser owner-resource release, plus separately counted framework reference bookkeeping; individual disposal remains available |
| Managed rendered state | The boundary report and a measured flag | Kept where rendering needs them |

Removed plumbing lines are recorded separately from new shared code, beside the handles retained, the actual interop calls, notifications, bytes and component renders. The same scenarios are compared before and after: initial render, midrange scrolling, boundary transitions, a wheel gesture, an option change and removal. The slice succeeds with less repeated component infrastructure and no unexplained increase in traffic. Any additional call must have a correctness or lifecycle reason recorded and reviewed at the gate; performance gains are established from measurements. Measure cold setup and warmed-root reuse separately, including actual browser module requests, and measure hot-path allocations rather than assuming zero allocation.

### Baseline

Measured on Blazor Server by counting the circuit's messages for each scenario on a page of freeze panes in arrows mode with wheel paging; each scenario is counted once the circuit has gone quiet. Crossings are calls in either direction; their completions are not counted, and neither are the Showcase layout's own calls.

| Scenario | C# to browser | Browser to C# | Render batches |
| --- | --- | --- | --- |
| First pane on a new circuit | Imports of the scroll, wheel and input router modules, the router's configuration and host registration, and an attach for the scroll and the wheel | Two boundary reports | 4, including the page's own first render |
| A second pane on the same circuit | Two imports and two attaches | Two boundary reports and the click that added it | 3 |
| Fifty panes added at once | 100 imports and 100 attaches | 100 boundary reports | 23 to 33 across runs |
| Scrolling within the middle, and wheel turns | None | None | None |
| Start to the middle | None | One report | 1 |
| Middle to the end | None | Two reports | 2 |
| End to the start | None | Three reports | 3 |
| Each arrow press | One step call | The click | 3 |
| Arrows switched off or on | None | The click and one report | 2 |
| Wheel paging switched off | The wheel's disposal and its reference release | The click | 1 |
| Wheel paging switched on | One attach | The click | 1 |
| One pane removed | Two disposals and four reference releases | The click | 1 |

The browser already keeps midrange scrolling and wheel paging local, and suppresses equal reports. The baseline shows four improvements for the first slice:

- **Follow-up reports.** A pane's report carries the viewport extent, which changes whenever an arrow appears or disappears, so a new pane reports twice and a boundary change up to three times. The component reads that extent only for the frozen-edge splitter, so the pane requests it only while the splitter is shown, and each creation and boundary change then reports once.
- **Arrow presses.** Each press crosses twice, the click to C# and the step back to the browser, and renders three times. A step run in the browser takes the press to no command round trip; a press that changes a boundary still produces a notification and a render, and one that does not produces neither.
- **Imports.** Each pane makes two import calls of its own. Through the bridge, each used root is imported once per runtime scope and shared, so a pane on a circuit that has already imported its roots makes none.
- **Removal.** Removing a pane makes six calls. One owner release is the ordinary teardown target; cleanup of a late attachment and the framework's reference disposal are counted separately.

### After the first slice

Measured with the same probe, page and scenarios as the baseline.

| Scenario | C# to browser | Browser to C# | Render batches |
| --- | --- | --- | --- |
| First pane on a new circuit | Imports of the watcher, the engine and the input router, the router's configuration and host registration, and an attach for the observation and the interaction | None | 3, including the page's own first render |
| A second pane on the same circuit | Two attaches | The click that added it | 2 |
| Fifty panes added at once | 100 attaches | The click | 12 |
| Scrolling within the middle, and wheel turns | None | None | None |
| Start to the middle | None | One notification | 1 |
| Middle to the end | None | One notification | 1 |
| End to the start | None | Two notifications, one for each state the smooth scroll passes through | 2 |
| An arrow press, by click, Enter or Space | None | One notification where a boundary changes, else none | 1 where a boundary changes, else none |
| Arrows switched off or on | None | The click | 1 |
| Wheel paging switched off | One detach | The click | 1 |
| Wheel paging switched on | One attach | The click | 1 |
| One pane removed | One release | The click | 1 |

Every target the baseline set is met. A new pane reports nothing beyond its attach, whose result carries its first state, and each boundary change reports once. An arrow press makes no command round trip, and a press that moves within the middle crosses nothing at all. A pane on a circuit that has already imported the entries imports nothing, and removal is one release, with no framework reference released per pane.

### Notification ordering

A notification the browser sends during an attach call, or in a microtask after it, reached C# before that call's result in every one of 2,400 attaches, sequential and concurrent alike; one sent in a later task arrived after the result in all 1,200. Overtaking is therefore the normal case for anything an attach reports synchronously, so the establishment barrier is required, not a guard against a rare race.

The first slice has the browser defer a registration's first sample until a task after its attach returns, folding anything measured meanwhile into one latest sample. That is an optimization: on Blazor Server the result then usually reaches C# first, so the barrier usually holds nothing, but the observed ordering is not a guarantee. The barrier stays independently correct: a failed attachment, a disposal and an obsolete generation each release any delivery it holds, without deadlock, whatever the deferral did.

### Verification

| Risk | Verification |
| --- | --- |
| Initialization | Return an initial zero or false snapshot while a later callback arrives before the attach response is processed. Deliver the baseline once before later state, with bounded pending work. The callback works before the observation field is assigned. Early samples carry the managed-minted token and generation. A failed establishment holding an early sample completes that delivery and clears the barrier, and a retry then delivers. |
| Option and target races | Axis, options or target changing during setup leave only the latest desired configuration; stale callbacks cannot change the new report. |
| Late completion | Disabling or disposing during an attach releases any late object, and nothing comes back. |
| Await semantics | Concurrent callers join latest-request settlement; superseded configurations need not run. A failed attach remains unapplied and equal options can retry. Equal successfully applied options make no invocation. |
| Bounded state | With a handler held pending while samples arrive, only the protected baseline, the in-flight work and the latest state are kept, and unrelated subscriptions and commands keep working. |
| Failure visibility | A handler throwing and an interop callback rejected each produce diagnostics, bounded pending state and the documented recovery. |
| Self-disposal | Disposing from the handler completes without waiting for that handler, with no deadlock and no leaked callback reference. |
| Target cleanup | Disposing or retargeting a registration releases its browser resources. Removing a target whose resize notification exposes the removal releases them without managed teardown; moving it within the document does not count as removal. A removal no resize notification reports, such as of a target already zero-sized, waits for its owner's release. |
| Functional parity | Inline and block axes, RTL, wheel enabling and disabling, action remapping, stop stepping, native scrolling, arrow boundaries, frozen and corner extents, and frozen-edge resizing. |
| Rendering ownership | Ordinary renders and the host's `Style` and `Class` keep their behavior; watcher measurements take no ownership of component-rendered CSS variables. |
| Independence | A consumer loads only the capabilities its requests name: one that only observes imports no engine or input code, creates no input registration and observes successfully, and querying input loads the input integration alone. |
| Recovery | Known-inactive state retries on sync. Explicit refresh restores browser-side suspended reporting even when managed options are equal, gives up on a send never answered, and delivers a fresh state even where it equals the last, without replaying commands. A restored Server connection refreshes each established observation of the circuit's bridge in one refresh invocation, counted apart from the notifications it causes, revives no released or replaced registration, and calls nothing on the circuit's first connection. Retained circuits reuse objects and new owners attach normally. |
| Import scope | Concurrent owners share one in-flight import per root; watcher-only use leaves the engine unloaded. Check Server and WebAssembly lifetimes, prerender deferral, transient import failure, owner-specific diagnostics and disposal during import. |
| Deferred context checks | A context created and disposed concurrently with a watcher or an engine leaks no browser session and recreates none; a disposed context's `DomWatcher` and `DomEngine` create nothing; the context's release reaches every owned session even when one release fails. |
| Arrow activation | A click, Enter and Space on an arrow each step once; a disabled arrow does not step; a remapped action steps; no managed click handler remains. |
| Owner release | Several settled registrations release in one owner-resource call. Disposal racing attachment rejects stale results and releases late resources, counting any compensating calls. Disposing one owner preserves another's session and shared imports. Count object-reference bookkeeping separately. |
| Caching | Each cache, parsed definitions and prepared execution state among them, states what keeps an entry valid and when it is released and keeps each query's requested field spelling, and a measurement shows the work it saves. Parsed definitions and prepared state are cached apart, so sharing a definition shares no owner's bindings, subscriptions or resources. |
| Diagnostics | Failures and lifecycle problems are logged with the owner, capability, registration and operation they concern. With detailed diagnostics disabled, a frequent path does no diagnostic formatting, constructs no diagnostic payload and makes no diagnostic allocation, behind a cheap check of whether they are enabled, and required failures are still reported. |
| Loading and allocation | Direct commands load their capability without requiring an interaction first. Published modules load with the correct MIME type; cold-fetch counts and hot-path allocations are measured. |

Lifecycle and script tests and component tests cover the contracts, and real browsers cover layout, routing, cleanup and RTL. The repository's build gate applies to the implemented code.

### Acceptance

The slice is accepted when the freeze pane keeps its behavior on the shared objects, with no component-owned callback reference, `[JSInvokable]` bridge method or custom attachment loop; it may keep two capability handles. Watcher-only loading, initial state, latest-request synchronization, bounded delivery, visible failures and safe disposal work in the slice, and input routing, RTL, stop-aware scrolling, frozen extents and component-owned styles keep their behavior.

## Growing the design

Each of these is added when its evidence or first consumer arrives.

| Addition | Evidence or first consumer |
| --- | --- |
| Additional observer pools | The first scroll slice shares the native sources it uses across compatible requests, including several test consumers. New capability pools arrive with their own consumers, with one subscriber's disposal shown to leave another's source running. |
| Cross-subscription batching | Counters showing channel overhead worth addressing, kept within per-subscription timing and bounds. |
| Additional public statuses or results | A real caller that branches differently on them. |
| Protocol epochs | An owner or session replacement that could confuse messages despite the registration lifetime guards. |
| Sharing the settling helper with `InputRegistration` | The DOM registrations having demonstrated awaitable settlement. `InputRegistration`'s callers already join its settle as theirs do. |

## Migrating folders

The scripting guide is updated before the first slice to state the concern-based Browser.Interop organization and its named exceptions: `components/Virtualize.js`, the input router's paths, product scripts and third-party adapters. The root and the Scrolling area are documented first, and later area folders arrive with their consumers.

Each concern moves with its consumers and removes its unused old entries before the next concern starts. A temporary compatibility wrapper forwards to the one implementation and carries a named removal gate, so no algorithm exists in two copies.

A conversion replaces its area's old scripts and wrappers with the area's concepts rather than relocating them first, so nothing moves twice. The kind folders, `behaviors/`, `operations/` and `components/` with their `Behaviors`, `Operations` and `Components` namespaces, are removed as conversions empty them. A script that survives as it is moves to its area when there is reason to work on it: `Embedding.js` and its wrapper to Integrations. `Virtualize.js` becomes the `Virtualizer.js` pillar with the virtualization step, which retires its wrapper, and `domql.js` arrives as a pillar of its own with the request model, in the `formaui-net.DOMQL` package. Each public namespace a conversion or a move changes is recorded in its landed note as a breaking change.

Before any conversion, the DOM properties it writes are listed beside the component's renders of them, and exclusive ownership, an isolated layer, or an explicit transient-write and managed-commit protocol is settled. A conversion with unresolved competing style ownership, including replacement of the whole `style` attribute, is not accepted.

The browser interop README, the component foundations design and the repository vocabulary are updated with the API as each step implements it. Progress stays in this plan and stable responsibilities in the design.

## Repository assessment

The survey of the code this plan rests on covered the browser scripts and their wrappers, the interop foundations, the input registration and router, and representative consumers: the frame, window, dialog, freeze pane and virtualizer.

| Finding | Consequence |
| --- | --- |
| `JSInterop` already centralizes attaching, disposal and invocation, and `JSModule` holds an import task per instance. | The transport foundation is reused. The browser caches module loading independently of managed calls. Each used wrapper instance currently initiates its own import invocation; the bridge shares a successful import and in-flight attempt per used root and runtime scope. |
| `InputRegistration` already reconciles the latest requested registration through one settling loop. | Its lifetime discipline is generalized in the new registrations, and its contract stays intact. |
| `Frame.js` already applies movement and resizing locally and reports placement when a gesture completes. | It becomes a reusable placement capability; it already makes no callback per pointer movement. |
| `Scroll.js` already composes boundary and sentinel observers, schedules measurements and suppresses equal reports. | Those mechanisms become requested watcher projections, for reuse and clearer ownership. |
| `Wheel.js` already separates direct scrolling from reporting a direction. | Direct browser execution is kept, and managed reporting becomes an explicitly requested output. |
| `FormaFreezePane` manages scroll and wheel wrappers, a callback reference and a custom synchronization loop. | It is the first complete consumer of the object model and the shared registration lifetime. |
| `Focus.js` combines local focus recovery, roving state, traversal and semantic leave reporting. | Its capabilities are extracted with the event-order logic and browser-local recovery kept. |
| `Window.js` defers raising a pressed window and remembers focus. | Deferred top-layer writes and focus memory move into presentation and focus objects. |
| `DragGesture.js` already owns threshold, hold, capture, edge scrolling and an active input registration. | Its algorithm sits behind a shared gesture object, with its raw-listener path reconciled through the router API when it migrates. |
| `Virtualize.js` reports changed viewport measurements, and C# may find the rendered range unchanged. | That is a separate potential optimization, excluded from this work. |
| The composer's rich-text editor composes concept classes in modules behind one entry, each taking its collaborators once, with listener lifetimes released through `AbortController`. | It is the model for the watcher's and the engine's module structure. |
| `InputRouter.js` installs document listeners on first registration, decides in the browser, and names its rules in constant tables, with several routing concerns in one entry file. | Those practices carry over; its single-file shape is the one the new modules avoid. |
| `Owner.js` discards callback rejections. | The new notification transport surfaces failures and bounds pending work; legacy reporting is left as it is. |
| `Embedding.js` holds named third-party SDK integrations. | Those integrations stay outside the generic DOM engine and may consume the asset object. |

## Capability mapping

Existing names remain until each replacement's behavior is verified and its API reviewed.

| Existing browser module | Destination | Behavior that must survive |
| --- | --- | --- |
| `AnchoredPopover.js` | Presentation, anchored placement and an optional focus registration | Anchor alignment, flip and clamp, scrolling ancestors, focus return without unwanted scrolling |
| `AutofillTracker.js` | A text observation adapter and an opt-in presentation action | The stylesheet animation signal and class behavior |
| `DragGesture.js` | A pointer gesture registration | Threshold, touch hold, capture, click claiming, cancellation, active scope, edge auto-scroll |
| `DropZone.js` | A drop registration | Accepted types, effect, nested-target lookup, depth tracking, single owner |
| `FileDropZone.js` | A file-drop composition | Assigning accepted files to the enabled input and dispatching one change event |
| `FilePreview.js` | A file preview registration | Selection matching, an engine-owned image source, object URL cleanup after load, error, replacement or disposal |
| `Focus.js` | Focus observations and focus registrations | Roving, wrapping, arranged traversal, successor timing, leave semantics |
| `PanGesture.js` | A scroll panning registration | Mouse-specific behavior, the allowed-state condition, local scroll movement |
| `ReorderInteraction.js` | A reorder registration over a gesture and the router | Pointer and keyboard parity, nested list boundaries, one resulting move request; C# changes the item order |
| `Scroll.js` | Watcher scroll and intersection, and engine scrolling | Boundary equality, frozen-region measurement, sentinel root and margin, RTL, stop-aware stepping |
| `Wheel.js` | A scroll wheel registration or a direction occurrence subscription | Qualified actions and trackpad gesture grouping |
| `Dialog.js` | A native dialog presentation object | Native modality, focus target, scrim behavior, native close integration |
| `Frame.js` | A placement registration | Own or presenter box, movement, resizing, limits, bounds, final placement, keyboard parity |
| `Window.js` | Top-layer presentation and focus memory | Scrim order, presented state, deferred raise, focus restoration, no focus on raise alone |
| `Virtualize.js` | Its browser algorithms kept, configured through the engine and read and watched through the watcher | Its specialized measurement, rendering and scroll contract |
| `Asset.js` | An engine asset object | Document-wide load deduplication, failed-load retry, sprite host recreation and symbol deduplication |
| `CheckBox.js` | An element checkbox capability | The native `indeterminate` property, separate from checked and validation state |
| `Clipboard.js` | An engine clipboard object | Native permission and activation rules, and the actual write result |
| `Download.js` | An engine download object | File name and media type, temporary URL lifetime, request completion semantics |
| `Embedding.js` | A dedicated integration adapter | Third-party rescan logic, explicit and outside the generic DOM contracts |
| `Playback.js` | An element media capability | Distinguishable muting and playback results, and callers' behavior during conversion |
| `Pointer.js` | A pointer capability | Conditional release and the correct pointer identity |
| `Print.js` | An engine printing object | Page and markup modes, styles, frame lifetime, completion limits, and the sanitization boundary |
| `Share.js` | An engine native sharing object | Capability availability and a canceled or rejected share outcome |
| `TextEntry.js` | An element text capability | Read and clear, native selection ranges, no implicit input event |
| `InputRouter.js` | Its browser algorithms kept, with routes established through the engine and matched actions as occurrences | Input precedence, native control ownership, remapping, active scopes, the query API |

Frozen-region measurement is a named geometry projection composed with scrolling, requested only by the scroll subscriptions that need it. Engine-only consumers use that projection locally, and C# receives the extents only where it needs them for rendered layout.

Reordering and anchored placement remain real algorithms in their own classes. Bringing them into the object model gives them shared access, composition and lifetime around their logic.
