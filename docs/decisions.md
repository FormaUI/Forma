# Decisions

[Roadmap](roadmap.md)

The decisions a later session must keep for Forma, newest first, as
[What outlives a session](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/docs/records.md#what-outlives-a-session)
sets out: each with what was decided, who decided it and when, why, and what was turned down. A decision that another
document states, such as a design or a skill, is kept by that document, and its entry links it. A decision that
changes keeps its entry, marked superseded and linked to the entry that replaces it. A change that would reverse a
decision goes to the maintainer first. The entries whose date no record shows follow the dated ones. The [Index](#index)
names the record's areas, and [Decisions by area](#decisions-by-area), at its end, lists each area's entries in force.

## Index

| Area | Its decisions |
| --- | --- |
| [Releases and packages](#releases-and-packages) | What a release carries, how its version and packages are set, and what it may break |
| [The build and its checks](#the-build-and-its-checks) | How the build, the gates, CI and the checks run, and what each change runs |
| [Records and the order of work](#records-and-the-order-of-work) | Where the project's records keep what, and what is built when |
| [The repository's conventions](#the-repositorys-conventions) | How the library is organized and its code written |
| [The composer](#the-composer) | The composer's editors, its canvas, its history and its plugins |
| [Text and suggestions](#text-and-suggestions) | Text edits, ranges and the suggestions offered in a field |
| [Focus, keyboard and pointer](#focus-keyboard-and-pointer) | Where the focus goes, and how keys, presses and dialogs take input |
| [Security](#security) | What a reader's content may cost, and what the sanitizer and embedded content allow |
| [Charts and the world map](#charts-and-the-world-map) | How the charts and the world map lay out, scale and draw their data |
| [Data views and virtualization](#data-views-and-virtualization) | How a data view reads, orders, selects and draws its items |
| [Localization](#localization) | How locale files are read and their texts and counts written |
| [Components and services](#components-and-services) | The other components, the interop they call and the services behind them |

## `1.0.0-rc.10` carries every piece of agreed work, and its candidate waits for all of it

*January 1, 2027 · Decided by the maintainer · Accepted · In force*

- **Decision:** `1.0.0-rc.10` carries every piece of work the maintainer has approved, the outstanding work the report
  on recovery named among it, and its candidate is cut only once each is done, its independent reviews are complete and
  the corrected connection-drop survey has run:
  - **Recovery and interaction:** the reconnect notice hands the focus on through the focus recovery its surface
    shares, and the file and image pickers' focus recovers where their input is made anew, checked against the real
    reconnect notice; the connection-drop survey is corrected, and every failure it shows is explained and fixed; a
    data tree is drawn disabled while it attaches; and the operations a dropped connection interrupts, and how each
    recovers, are reviewed.
  - **Verification and infrastructure:** Forma takes Dev-Workflows `1.0.0` in a commit of its own; the affected set
    moves to `Get-AffectedSet`, from a design the maintainer approves, with Examples and packages checked on the
    machine; Android's browser checks run on the machine; and the intermittent browser failures #96 to #98 are
    diagnosed and fixed. Where one can't yet be reproduced, diagnostics that establish its cause come first, since
    runs that pass prove no fix. Request 101's items 3 to 7 come with them, as
    [the decision](#100-rc9-carries-request-101s-first-two-items-and-the-rest-wait-for-the-release-after-it) gave
    them the release after `1.0.0-rc.9`.
  - **No item is deferred, narrowed or accepted as a known limitation to release sooner.** Deferring one takes the
    maintainer's word, given the technical obstacle, the alternatives investigated and what remains.
  - Cutting the candidate, its full CI run and the release each wait for the maintainer's word.
- **Why:** the maintainer set it, with no deadline for the release.
- **Alternatives:** releasing `1.0.0-rc.10` with the reconnect notice's focus as a known limitation, as the report
  proposed, and the infrastructure work after it.

## A text field answers a write it took once, whatever the reader typed since

*January 1, 2027 · Decided by a session, carrying out the review of recovery · Accepted · In force*

- **Decision:** each text .NET writes through a field carries a number of its own, and the field remembers the latest
  write it took. A write a dropped connection cut short is made again under its number, and a field that had taken it
  answers the revision it took it at rather than writing it over what the reader typed since.
- **Why:** a write whose answer the drop lost was made again in full, so what the reader typed while the connection was
  down was written over and the field's whole text, sent as the connection came back, was dropped as older than the
  write.
- **Alternatives:** sending the revision .NET's text stood at with each write and refusing one the field has passed,
  which also refuses a write racing the reader's typing on a live connection, where .NET's text is meant to win.

## An input scope's state a dropped connection cut short is set again, behind the host's policy

*January 1, 2027 · Decided by a session, carrying out the review of recovery · Accepted · In force*

- **Decision:**
  - **A scope's activation, its release and a change to what it contributes are made again** where a dropped
    connection cut them short, over the connection that came up. Each sets what the browser holds for the scope, so
    making one again leaves the state it would have left once.
  - **A scope's registration made again waits for the host's policy and routes** the drop cut short, so the page
    resolves the scope, and the input it held for it, with the host's bindings.
  - The [input router design](proposals/input-router-design.md#the-hosts-policy-and-routes) states the order.
- **Why:** the [recovery decision](#what-a-dropped-connection-cut-short-is-made-again-and-the-browser-holds-each-attach-under-its-owners-key)
  sends no call cut short again, since one may have run and running it twice could act twice. A scope's calls set a
  state rather than act, so the reason doesn't hold for them, and leaving them unsent left .NET's record of whether a
  scope is active apart from the browser's, so a menu closed after a drop could keep its keys. A registration made
  again ahead of the policy met a page without the host's bindings, and the input held for the scope was replayed
  without them.
- **Alternatives:** asking the page which scopes are active as the connection comes back, a crossing for every scope;
  having the page replay held input only once it has the host's policy, which a page the policy never reaches would
  hold forever.

## A call the runtime stops waiting for while its connection is down is cut short

*January 1, 2027 · Decided by a session, carrying out the review of recovery · Accepted · In force*

- **Decision:**
  - **The Server integration marks the connection down as the circuit's connection drops.** A call whose runtime
    timeout ends it while the connection is down waits on for the next connection, and ends cut short as that
    connection comes up, so a drop longer than the timeout is made good as a shorter one is.
  - **The connection ends as its circuit closes,** so whatever waits on a connection that never comes back ends at
    once as the circuit's disconnection, and nothing waiting on it is made again.
  - **A loop that makes a call again asks the connection's `IsCutShort`,** never whether the token was canceled,
    so a call whose circuit closed is never made again, whichever way its loop learns it ended.
  - **A call the runtime's timeout ends while the connection is up still fails,** as it did, since the browser had the
    call and didn't answer it.
  - The [DOM watcher and engine design](proposals/dom-watcher-engine-design.md#cleanup-and-reconnection) states the rule.
- **Why:** the runtime's own timeout, 60 seconds, ended a call a longer drop left unanswered as a failure, before the
  connection came back. So an import, an attach or a registration that drop cut short was never made again, and its
  component stayed disabled for the rest of the circuit.
- **Alternatives:** giving every call a longer timeout, which only moves the limit a drop must outlast; telling a
  timeout from a drop by how long the call waited, which a slow browser on a live connection would pass for a drop;
  making every attach again on each reconnect, which [the recovery decision](#what-a-dropped-connection-cut-short-is-made-again-and-the-browser-holds-each-attach-under-its-owners-key)
  turned down; ending a closed circuit's waits cut short, which has each loop that makes a call again send one more
  over a circuit that's gone.

## The file picker makes its input anew where a dropped connection cut its set-up short

*January 1, 2027 · Decided by the maintainer, subject to tracking the input's set-up reliably, with the tracking decided by a session carrying it out · Accepted · In force*

- **Decision:**
  - **The picker keeps Blazor's `InputFile`** and its streaming. It draws the input through an internal subclass that
    observes the input's one set-up through `base.OnAfterRenderAsync`, reading no state of Blazor's scripts.
  - **An input whose set-up is still unanswered as the connection comes back is made anew under a new key.** An input
    that has handed a choice over is never made anew, since the host's files read through it, so no selection or file
    reference is lost and no reading is interrupted.
  - **The focus the old input held passes to the new one** through the focus hand-off, only where the focus fell to
    nothing. A focus the reader moved elsewhere stays there.
  - The [resources design](proposals/resources-design.md#decision-summary) states the rule.
- **Why:** Blazor's input sets itself up once, on its first render. A drop that cut that call short left an input that
  never listened, so a file browsed or dropped was never handed over until the page was reloaded.
- **Alternatives:** calling Blazor's set-up again on the same element, which doubles its listener where the browser had
  run the first; reading an undocumented property of Blazor's script to learn whether the set-up ran; making the input
  anew whenever the connection comes back, which breaks the files the host holds.

## A component moves the focus through its context, which ends the request with the connection

*January 1, 2027 · Decided by the maintainer, with its shape decided by a session carrying it out · Accepted · In force*

- **Decision:**
  - **A component moves the focus through `Context.TryFocusAsync`,** which honors `preventScroll` and answers whether
    the browser confirmed the focus. The component analyzers refuse Blazor's own `FocusAsync` in the library's
    components.
  - **A request ends with the connection.** A focus a dropped connection cut short ends as the next connection comes
    up, and one made as the circuit goes ends at once. Each answers false, is logged at `Debug`, and is never asked
    again. A script that refuses the element and the runtime's own timeout reach the caller.
  - **A component goes on after an interrupted focus,** as the data tree's set-up does.
  - **The helper is an extension on `IComponentContext`,** rather than a member of it. The session chose this.
- **Why:** Blazor's `ElementReference.FocusAsync` crosses outside the interop bases, so a drop left it waiting for the
  runtime's 60-second timeout, and a component awaiting it in its set-up stayed disabled that long. A focus asked
  again after a drop could take the focus from where the reader put it meanwhile. An extension leaves every host's and
  test's implementation of the public interface compiling.
- **Alternatives:** a member on `IComponentContext`, which breaks every implementation of the interface; calling
  Blazor's internal focus function through the interop bases, which rests on an undocumented identifier; asking a
  cut-short focus again once the connection returns.

## A click a component names is held until its scope registers, as its keys are

*January 1, 2027 · Decided by the maintainer, with the delivery, the time limit and the data tree's part decided by a session carrying it out · Accepted · In force*

- **Decision:**
  - **The router holds the clicks a component names, with its keys.** A component that looks ready before its scope
    registers names the buttons of its clicks in `data-forma-route-clicks`, as it names its keys. The router holds a
    click that ends a press on it, in one bounded queue with the keys, in the order they were made. A drag never
    becomes a click, a held input is raised at most once, and one whose target, component or item changed is dropped.
  - **A held input is raised again as an event of its own,** so it resolves as it would have, the host's bindings and
    the page's other listeners included. The session chose this.
  - **A held input has no time limit.** The session chose this.
  - **A data tree stays disabled while it attaches, and names nothing to hold.** The session chose this.
  - The [input router design](proposals/input-router-design.md#input-before-a-scope-registers) states the rules.
- **Why:** a world map draws its countries, and an input scope the host's content, ready before the registration
  answers, so a tap on a busy page was lost, as the map's early check showed. Raising the event again reuses the
  router's one resolution and dispatch, so nothing routes an input twice. A time limit would make what reaches a route
  depend on how fast the machine and the connection are, while the bound and the rules for dropping already end what
  can no longer be delivered. A tree's readiness needs its focus watch and its data view's scripts beside its
  registration, so a click held for its registration alone could act on a tree not yet ready.
- **Alternatives:** delivering a held click through the router's resolution and dispatch without raising it, which
  hands it to the router alone, though a click route lets the click go on, and loses a click the host's bindings no
  longer route rather than letting it reach its target; a time limit after which a held input is dropped; holding
  every click within a scope, named or not, which holds what the component doesn't route; keeping the map disabled
  until it registers, as the tree is, which shows the reader a drawn map that refuses them.

## What a dropped connection cut short is made again, and the browser holds each attach under its owner's key

*December 31, 2026 · Decided by a session, carrying out recovery, the first part of step 5 the maintainer approved · Accepted · In force*

- **Decision:**
  - **Every crossing ends with its connection.** Every import, call and release is awaited while its runtime's
    connection lasts, which the Server integration renews each time the circuit's connection comes back, so nothing
    waits for the 60-second timeout on a connection that went. The call itself goes without a token, since a call
    given one goes without the runtime's own timeout.
  - **What a drop cut short is made again.** An import, an attach, a registration and a release cut short are made
    again over the connection that came up. A reference whose release the drop cut short stays in the browser, since
    a reference is released once. A read cut short is made again, and any other call cut short is never sent again
    and reports that it didn't run.
  - **The browser holds each attach.** The floor's `Attachments.js` holds the instance each attach or registration makes
    under its owner's key and generation, and an attach first releases what an earlier one under the key made, so one
    made again leaves one instance whether or not the browser had run the first. A release names the latest generation
    it ends, so it never ends what a later attach made.
  - The [DOM watcher and engine design](proposals/dom-watcher-engine-design.md#cleanup-and-reconnection) states the rule.
- **Why:** a drop loses a message either way. Sending an attach again blindly leaves two instances where the browser
  ran the first and only its answer was lost, and leaving it unsent leaves its component disabled. A call can't be
  told apart from one that ran, so repeating it could run an action twice. The cost is a wrapper's preload,
  `TryLoadCoreAsync`, which crosses twice, once to import the registry and once to load the wrapper's module through
  it, until step 5's next part loads each module in the browser on its first use.
- **Alternatives:** attaching every wrapper again on each reconnect, which costs every component a crossing and still
  doubles an instance the browser kept; retrying once the runtime's timeout ends a call, which leaves a component
  disabled for a minute; sending a cut-short call again; giving each call the connection's token, which ends the call
  with the connection but costs it the runtime's own timeout, so a call the browser never answers for another reason
  waits forever; having each component that keeps a read's answer ask again as its connection comes back, which every
  such component would carry, where the module makes again any read made through `TryReadAsync`.

## Forma's browser infrastructure is its own, typed and in two packages, in place of DOMQL

*December 31, 2026 · Decided by the maintainer, taking a session's proposal from the survey of round trips and recovery · Accepted · In force*

- **Decision:**
  - **One infrastructure in two packages.** The DOM watcher and engine become Forma's one browser infrastructure: a
    JavaScript runtime package, and a C# interop package holding the typed surface and every wrapper. What needs
    ASP.NET Core's server framework, such as the circuit hook that starts recovery, goes in the Server registrar
    assembly a host references for its server half. A component writes no script, wrapper or callback of its own.
  - **Typed, flat requests.** A component asks through typed C# facts, actions and behaviors, each bound to a target,
    never through DOMQL text. A request is a flat list of targets, each with a fact, an action or a behavior and its
    options, and no request takes another's answer. Nothing is parsed or evaluated, so a computation a component
    needs, such as type-ahead, is a capability of its own.
  - **Capabilities as the one extension point.** A capability is one browser implementation and its C# declaration,
    each checked against the other. Its options configure it alone, so a new need becomes a new capability, never a
    parameter on a shared one.
  - **A dropped connection never leaves a component broken.** As the connection comes back, the infrastructure
    establishes again what a drop left unanswered, and sends again what the browser couldn't deliver. It never
    repeats an action. Forma recovers with no code of a host's. A host's part is the reconnect notice, for a circuit
    the server can't bring back.
  - **The order.** Recovery comes first. One load per module with an attach in one crossing comes next, then
    startup. Each is measured before and after by the survey's instrument and lands on its own, before the typed
    requests. Step 5 of [the plan](proposals/dom-watcher-engine-implementation-plan.md#steps) holds the order. The
    design's request model, crossing and packaging are written without DOMQL as the typed requests start.
  - **DOMQL and Nexo leave Forma's plan.** Forma tells their sessions, and each project changes its own requirements.
- **Why:** the maintainer wants one infrastructure that stays simple to keep however many components and libraries it
  serves. Today each need adds a script, a parameter or a wrapper, with state and other cross-cutting concerns spread
  between them. They want the components safe and stable. The survey found a dropped connection the costliest
  failure: 208 of 466 component checks failed on a drop as the page turned interactive, and 104 on a drop once it
  settled. It also measured the opening and attach costs that one load per module, and the coordinators established
  together, remove.
- **Alternatives:**
  - DOMQL and DOMQL.NET, as the plan held. Their expressions compute inside a request, at the cost of a language and
    of three projects' releases that Forma waits on.
  - The browser work spread over feature interop assemblies, each shipping its own scripts and wrappers, as Forma's
    other features are.
  - Recovery left to each host, through a hook on each component, which the session turned down: every host would
    write it again.
- **Supersedes:** in part,
  [The survey of replacing Forma's JavaScript with DOMQL is part of the DOM watcher and engine's plan](#the-survey-of-replacing-formas-javascript-with-domql-is-part-of-the-dom-watcher-and-engines-plan):
  DOMQL as what steps 5 to 11 convert the scripts onto. The survey's inventory of what each script does stays the
  plan's input.

## A reconnect notice that offers Reload gives Resume the focus

*December 31, 2026 · Decided by a session, building a host's request 104 · Accepted · In force*

- **Decision:** where the server can't bring the circuit back, `FormaReconnectNotice` shows Resume first, as its
  secondary action, and Reload after it, as its primary one, and Resume takes the focus.
  [The reconnect notice's design](proposals/reconnect-notice-design.md#the-states) states it.
- **Why:** Reload drops whatever the screen showed and nobody saved, where Resume loses nothing, so an Enter pressed
  as the state arrives keeps the screen. Reload stays the primary action, since it's the one that brings a working page
  back where the server holds nothing. The order follows a dialog's footer, its secondary action before its primary.
- **Alternatives:** the focus on Reload, the state's primary action, which an Enter pressed at once would carry out;
  Reload first in the row.

## The reconnect notice reloads the page only when Reload is pressed, in `1.0.0-rc.10`

*December 30, 2026 · Decided by the maintainer, for a host's request 104 · Accepted · In force*

- **Decision:** where the server can't bring the screen back, `FormaReconnectNotice` says so and offers Reload, with
  Resume beside it, and reloads the page only when Reload is pressed. That holds however the notice learns it: from
  Blazor's `rejected` state, and from a Retry, a Resume or the retry as the tab is shown again whose resume finds
  nothing. [Request 104](requests.md#104-a-reconnect-notice-reloads-the-page-only-when-reload-is-pressed) states the
  need.
- **Why:** a deployment restarts the server, and a notice that reloads at once drops what every open editor showed,
  unsaved text among it, without saying why. A reload the reader presses keeps the screen until they choose. Blazor
  answers a Resume pressed while its pause is still under way as it answers one that finds nothing, so Resume stays
  offered beside Reload for the reader to press again.
- **Alternatives:** reloading at once, as the notice did; waiting a fixed time and asking Blazor again, which guesses
  its timing.
- **Supersedes:** [Resume pressed during a Blazor pause reloads the page](#resume-pressed-during-a-blazor-pause-reloads-the-page).
- **Supersedes:** in part,
  [The reconnect notice composes Forma's dialog and leaves the retries to Blazor](#the-reconnect-notice-composes-formas-dialog-and-leaves-the-retries-to-blazor):
  a rejected circuit reloading the page at once.

## Forma's texts prefer gender-neutral wording where it reads naturally, and Forma ships a language notice

*December 30, 2026 · Decided by the maintainer, for a host's offer in request 103 · Accepted · In force*

- **Decision:** every language Forma writes in, one added later among them, follows one policy on grammatical gender,
  which [`forma-localizing`](../.claude/skills/forma-localizing/SKILL.md#grammatical-gender) states:
  - gender-neutral wording wherever it reads naturally, within each language's grammatical conventions;
  - a conventional gendered form where it reads clearer, shorter or more naturally, and a gender distinction kept
    where it carries meaning;
  - no forced neutrality, awkward construction or doubled gendered forms;
  - natural, clear and idiomatic language ahead of the rest.

  Existing texts aren't rewritten for neutrality alone, so Forma's Hebrew stays as it is. Forma ships a language
  notice, in English, Hebrew and Spanish: that some texts use gender-specific forms, as each language's grammar asks,
  and are meant for everyone. A host places and presents it, and a host may follow conventions of its own, overriding
  Forma's texts with its own files.
- **Why:** the host of request 103 writes its Hebrew gender-neutrally, where Forma's addresses a man, and offered its
  texts. One policy for every language keeps the texts natural in each, and the notice tells a reader the gendered
  forms include them.
- **Alternatives:** rewriting the Hebrew pack gender-neutrally, about 890 texts; changing the reconnect notice's
  Hebrew alone; no policy.

## A host's request 103 is left with the host

*December 30, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** Forma carries the reconnect notice in no language beyond its packs', so
  [request 103](requests.md#103-a-reconnect-notice-in-french-italian-chinese-german-and-arabic)'s French, Italian,
  Chinese, German and Arabic stay in the host's own locale files, as the README sets out for a language Forma has no
  pack of.
- **Why:** a language pack carries every component's texts, about 890 of them. A pack holding the notice's 9 texts
  alone would read as complete where it isn't, and five whole packs, about 4,450 texts, would rest on writing no
  reader of those languages has reviewed.
- **Alternatives:** five packs that start with the notice's texts; five whole packs.

## A language picker's empty mark stands apart by 3:1 wherever it's drawn, in `1.0.0-rc.10`

*December 30, 2026 · Decided by a session, for a host's suggestion after its pre-test of `1.0.0-rc.9` · Accepted · In force*

- **Decision:** the part of a `FormaLanguagePicker` mark's circle a fill leaves is tinted with 70% of the mark's
  color, so an empty mark's inside stands apart by 3:1 from every surface it sits on, in the light scheme and the
  dark: the trigger at rest, under the pointer and open, and the menu. A browser check holds each.
- **Why:** the trigger shows the chosen language's mark on every screen, on a surface darker than the menu's. At 60%
  the inside stood apart from the trigger by 2.97:1 in the light scheme and 2.90:1 in the dark, and by 2.65:1 under
  the pointer. 70% is the least tint that holds 3:1 on all four: 3.08:1 at its lowest, under the pointer in the dark
  scheme.
- **Alternatives:** 65%, which leaves the trigger under the pointer at 2.86:1 in the dark scheme; a tint mixed with
  the surface beneath it rather than with transparency, which would tie the mark to one surface.
- **Supersedes:** in part, [A language picker's empty mark is tinted inside by 3:1, in `1.0.0-rc.9`](#a-language-pickers-empty-mark-is-tinted-inside-by-31-in-100-rc9):
  the 60% tint, and the menu as the only surface held to 3:1.

## A language picker's empty mark is tinted inside by 3:1, in `1.0.0-rc.9`

*December 30, 2026 · Decided by the maintainer, for a host's pre-test of `1.0.0-rc.9` · Accepted · Superseded in part on December 30, 2026, by [A language picker's empty mark stands apart by 3:1 wherever it's drawn, in `1.0.0-rc.10`](#a-language-pickers-empty-mark-stands-apart-by-31-wherever-its-drawn-in-100-rc10): the tint, and the surfaces held to 3:1*

- **Decision:** `FormaLanguagePicker`'s marks stay one circle at three fills, and the part a fill leaves is tinted
  with 60% of the mark's color, so an empty mark's inside stands apart from its menu by 3:1 in the light scheme and
  the dark. `1.0.0-rc.9` waits for it.
- **Why:** the host's pre-test found the empty mark, its inside tinted with 25%, still read as the letter O at a
  desktop's pixel density, which request 100's acceptance turns down. Its inside is the part a reader needs to tell
  the mark from an O, and 3:1 is the contrast such a part of a graphic takes.
- **Alternatives:**
  - a filled dot for the empty mark, which the host draws, where a red dot and a green one differ by color alone in
    the trigger, which shows no state's name, and not at all under forced colors;
  - releasing `1.0.0-rc.9` as it was and the mark in the next release.

## A measured survey of the components' round trips and recovery starts once `1.0.0-rc.9` is on NuGet

*December 30, 2026 · Decided by the maintainer, taking a session's proposal · Accepted · In force*

- **Decision:** once `1.0.0-rc.9` is published on nuget.org, a survey measures every interactive component:
  - the crossings each of its interactions makes, under a simulated latency;
  - what it does as its circuit drops, pauses, resumes or is rejected, and as its script fails to load.

  It ranks what it finds by cost. A design drawn from it then goes to the maintainer: a budget of crossings for each
  interaction that a check holds, checks under latency and under a dropped circuit or a failed script, one rule for
  the state that survives, and each component's degraded mode. Its fixes follow, worst first, each proven by its
  numbers before and after.
- **Why:** the maintainer wants the components as stable as they can be: fewer round trips and SignalR traffic, and
  sound fallbacks, recovery and state. Forma measures none of these today, and its checks run where latency is near
  zero. The survey's measures and checks outlive the move to DOMQL and show what it gains.
- **Alternatives:** a browser bridge of its own built ahead of DOMQL, beside the DOM watcher and engine, which DOMQL
  replaces; waiting for DOMQL.NET's release before any of it.

## Android's checks come to the machine, and Examples and packages come with the affected set's design

*December 30, 2026 · Decided by the maintainer, taking a session's recommendations · Accepted · In force*

- **Decision:**
  - **Android:** the Android environment is installed once, in the main working tree's `.sandbox`, and the build
    reads it from there, where a landing's snapshot finds it as it finds the record of passes. The Reached check then
    runs the Android browser checks, with what the Android check reads, and the check map's Android check goes. This
    comes after `1.0.0-rc.9`.
  - **Examples and packages** stays a `ci` check until the design that moves the affected set to Dev-Workflows'
    `Get-AffectedSet` brings it to the machine.
- **Why:** Dev-Workflows `1.0.0-rc.11` holds a check the machine can run in local integration, and an environment
  installed once serves every landing. A check of its own over the packages is that design's subject, and would
  reverse [the decision](#a-change-to-the-packages-alone-reaches-the-example-hosts-checks-and-a-packages-files-are-checked-before-it-lands)
  that a change's landing packs one package rather than the examples' whole step. CI's nightly and candidate runs
  check both meanwhile.
- **Alternatives:** both kept as `ci` checks; Examples and packages brought to the machine on its own, ahead of that
  design.
- **Supersedes:** in part, [The check map keeps Forma's own selection, and leaves to CI what the machine can't run](#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run):
  Android as a `ci` check, and the `ci` checks left for the maintainer to confirm.

## A text area holds a host's content at its strip's end, after the count

*December 30, 2026 · Decided by the maintainer, for a host's correction to its request 99 · Accepted · In force*

- **Decision:** content a host gives `FormaTextArea` stands at the end of the strip along the area's bottom, a group's
  space after the character count, mirrored right to left. Where the area shows no count, the content still stands at
  the strip's end. A text box's content stays at the end of its line.
- **Why:** the host drew the strip as the count, a gap, then the content, in the area's bottom end corner, which
  `1.0.0-rc.9` takes so the host's text areas hold their content inside the box in that release.
- **Alternatives:** the content at the strip's start, the count at its end, which the host's correction turned down.
- **Supersedes:** in part, [A host's content stands at a text box's line end and in a text area's bottom strip](#a-hosts-content-stands-at-a-text-boxs-line-end-and-in-a-text-areas-bottom-strip):
  where a text area's strip holds the content.

## `1.0.0-rc.9` is released once the take of Dev-Workflows `1.0.0-rc.11` lands

*December 30, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** `1.0.0-rc.9` is released once Forma's take of Dev-Workflows `1.0.0-rc.11` lands on `dev`.
  - Before its candidate is cut, the hosts' requests it answers, 96, 97, 99, 100 and 102, are closed as answered in
    it.
  - The host whose requests it answers pre-tests its candidate, and is told once it's published.
- **Why:** the maintainer started the release, and asked for the requests it answers to be closed before it.
- **Alternatives:** closing the requests once the release is published; the release waiting for request 98, which
  the maintainer let wait for a later one.

## The check map keeps Forma's own selection, and leaves to CI what the machine can't run

*December 30, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.11`, its `ci` checks for the maintainer
to confirm · Accepted · Superseded in part on December 30, 2026, by
[Android's checks come to the machine, and Examples and packages come with the affected set's design](#androids-checks-come-to-the-machine-and-examples-and-packages-come-with-the-affected-sets-design):
Android as a `ci` check, and the `ci` checks left for the maintainer to confirm*

- **Decision:** `.config/checks.json`, the check map Dev-Workflows' `Complete-Landing` runs a change's affected set
  from, names three kinds of check, as
  [the verification design](proposals/verification-design.md#what-a-change-runs) sets out:
  - **Fast,** the fast gate, runs always.
  - **Reached** runs what `affected.ps1`'s selection reaches of the rest of the gate, through the select command
    `scripts/build/select.ps1` and the check `scripts/build/reached.ps1`. Its items are the format check, the locale
    lint, the build's own cases and the shuffled script tests, each by the paths it reads; the test projects the fast
    gate leaves out; a changed package's files; and the browser checks, with their early runs, on the machine, on
    Android where an emulator is installed, and in the Linux tier, but for the web view collection's, which run on
    Windows alone. A change reaching every test project and every browser check reaches every item. The items run in
    that order, up to the first that fails.
  - **Android, iOS and Mac Catalyst, and Examples and packages** run in CI. The machine has no Android emulator
    installed and no Mac, and CI packs the release's packages, runs the examples' smoke checks, the examples' locale
    lint and the locale file format checks on them, and compares them with their published versions and validates
    them.
  - A wide change set lands through `Complete-Landing` as every other change does, its affected set run on the
    machine.
  - A branch re-signed for dev's ruleset lands through `Complete-Landing` again, whose passes, keyed by the content of
    the files they read, cover a tree the signatures left unchanged.
- **Why:** Dev-Workflows `1.0.0-rc.11` lands every change through `Complete-Landing`, and its migration keeps a
  project's own selection through its checks' select commands. `affected.ps1` already decides what a change reaches,
  so a select command over it adds no second rule. The move to `Get-AffectedSet`'s own selection waits for its design,
  as [the maintainer decided](#the-affected-set-moves-to-dev-workflows-get-affectedset-after-100-rc9-from-a-design).
  `1.0.0-rc.11` holds a check the machine can run in local integration, so Android, which the Reached check runs
  once an emulator is installed where the landing reads it, and Examples and packages, whose parts the machine can
  run, are the maintainer's to confirm as `ci` checks.
- **Alternatives:**
  - one check running `affected.ps1 -Run` with no select command, which the landing would list whole for every change
    its paths reach, naming none of what it runs;
  - a check for each of the selection's stages, each with a select command of its own, which computes the selection
    once for each, while each stage's pass, keyed by every file the repository holds since no item gives its inputs,
    counts for the same tree alone, as the one check's does;
  - the Linux tier as a `ci` check, which `1.0.0-rc.11` refuses for a check the machine can run.
- **Supersedes:** [A wide change set lands through an integration branch](#a-wide-change-set-lands-through-an-integration-branch).
- **Supersedes:** in part, [The affected set names the test projects a change reaches, by their references and the paths their tests read](#the-affected-set-names-the-test-projects-a-change-reaches-by-their-references-and-the-paths-their-tests-read):
  what runs the test projects for a change to what the build reads;
  [A commit re-signed with its tree unchanged lands on the full run its tree passed](#a-commit-re-signed-with-its-tree-unchanged-lands-on-the-full-run-its-tree-passed):
  how a re-signed branch lands.

## Every CI run that checks a commit runs every job

*December 30, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.11` · Accepted · In force*

- **Decision:** the full gate's runs, on a push to `candidate`, to a long-term line's branch or to the SDK taker's
  integration branch, nightly and by hand, run every job, through Dev-Workflows' `schedule-plan`. A pull request from
  a fork runs `fast.yml`'s jobs whole. A nightly run whose commit an earlier run settled checks only every package
  `dev` restores for known vulnerabilities, since a new advisory changes that answer whatever the commit.
- **Why:** `1.0.0-rc.11` replaces `actions/reach` with `actions/schedule-plan` and runs every job on each commit CI
  checks, since a change's landing passed its affected set on the machine before `dev` moved, and CI's runs are the
  ones that check what the machine can't, every platform at once.
- **Alternatives:** keeping the jobs' reach in Forma's workflows, which `1.0.0-rc.11`'s actions no longer compute.
- **Supersedes:** in part, [A push to `candidate` packs the release's packages whatever its change reaches](#a-push-to-candidate-packs-the-releases-packages-whatever-its-change-reaches):
  the jobs a push to `candidate` runs; [A release's package versions are decided in a job of their own](#a-releases-package-versions-are-decided-in-a-job-of-their-own):
  where its jobs run.

## The take of Dev-Workflows `1.0.0-rc.11` lands on a full run in CI

*December 30, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.11` · Accepted · In force*

- **Decision:** the commit taking `1.0.0-rc.11` lands as `1.0.0-rc.10` lands a change that reaches every check, on a
  full run in CI, dispatched on its branch, with `dev` fast-forwarded to it by hand once the run passes. Its review's
  fixes to the build land with it, on the build's tooling check and the fast gate of their tip. Every change after
  them lands through `Complete-Landing`.
- **Why:** the take adds the check map, so every check is whole in its affected set, which `Complete-Landing` would
  run on the machine, its browser checks taking about 40 minutes on Windows and again in the Linux tier, where CI's
  full gate runs every check across machines in about 20. `1.0.0-rc.10`'s
  `Complete-IntegrationBranch` lands only on a run of a push of the branch, which the take's own `full.yml` no longer
  starts for an integration branch. `Complete-Landing` on the review's fixes, before the take is on `dev`, would run
  the take's affected set with theirs.
- **Alternatives:** `Complete-Landing` on the take, which runs every check on the machine; the take's workflows kept
  for a later commit, so `Complete-IntegrationBranch` could land it, which leaves `dev` on workflows that call
  `1.0.0-rc.10`'s actions.

## Forma takes Dev-Workflows `1.0.0-rc.11` once it's published

*December 30, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** Forma moves from Dev-Workflows `1.0.0-rc.10` to `1.0.0-rc.11` once that release is published, in a
  commit of its own, `build: take Dev-Workflows 1.0.0-rc.11`, migrating as its notes say and closing the requests it
  answers.
- **Why:** the maintainer set it.
- **Alternatives:** waiting for the maintainer's word on each release.

## `1.0.0-rc.9` carries request 101's first two items, and the rest wait for the release after it

*December 30, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** `1.0.0-rc.9` carries Dev-Workflows' request 101's items 1 and 2, a build and a test run that take the
  build on disk where its record holds, with the affected set naming the test projects a change reaches. Its items 3 to
  7 wait for the release after `1.0.0-rc.9`.
- **Why:** items 1 and 2 are built and measured, a build with no change taking about 3 seconds where it took about
  100, and a test run about 5 where it took about 30. Items 3 to 7 would hold the release for work not yet started.
- **Alternatives:** `1.0.0-rc.9` waiting for every item.
- **Supersedes:** in part, [`1.0.0-rc.9` carries the work in progress, next and on dev](#100-rc9-carries-the-work-in-progress-next-and-on-dev):
  what it carries of request 101.

## The affected set moves to Dev-Workflows' `Get-AffectedSet` after `1.0.0-rc.9`, from a design

*December 30, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** after `1.0.0-rc.9`, Forma's affected set moves to Dev-Workflows' `Get-AffectedSet` and
  `Invoke-AffectedSet`, with a check map, `.config/checks.json`, and a record of passes keyed by their inputs'
  content. The move changes how the build is built, so it starts from a design the maintainer approves.
- **Why:** the tooling every project follows already selects checks and skips a check whose inputs passed, so Forma's
  own reach code would be one copy of it to keep.
- **Alternatives:** keeping Forma's own affected set, `affected.ps1`, which
  [the decision on the test projects](#the-affected-set-names-the-test-projects-a-change-reaches-by-their-references-and-the-paths-their-tests-read)
  extended.

## This machine reads a path past 260 characters

*December 30, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** Windows' `LongPathsEnabled` is 1 on the machine Forma is built on, so a build in a worktree slot reads
  a path past 260 characters.
- **Why:** three test projects' Microsoft.Testing.Platform input caches lie 272 to 276 characters deep in a slot,
  which a build read as missing where the setting was 0, so those projects compiled again on every build. With it at
  1, a build with no change leaves their assemblies as they were.
- **Alternatives:** shorter slot paths, which every slot and the tooling that names them would follow.

## Resume pressed during a Blazor pause reloads the page

*December 30, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded on December 30, 2026, by [The reconnect notice reloads the page only when Reload is pressed, in `1.0.0-rc.10`](#the-reconnect-notice-reloads-the-page-only-when-reload-is-pressed-in-100-rc10)*

- **Decision:** the reconnect notice reloads the page where Blazor answers Resume with `false`, a pause still under
  way among those answers, as [its design](proposals/reconnect-notice-design.md#the-states) states.
- **Why:** Blazor answers `resumeCircuit()` with `false` during a pause as it does for a circuit the server can't
  resume, and dispatches no state as the pause ends, so the notice can't tell the two apart.
- **Alternatives:** waiting a fixed time and asking again, which guesses Blazor's timing; reading Blazor's private
  state, which no contract holds.

## The affected set names the test projects a change reaches, by their references and the paths their tests read

*December 30, 2026 · Decided by a session, building Dev-Workflows' request 101 · Accepted · Superseded in part on December 30, 2026, by [The check map keeps Forma's own selection, and leaves to CI what the machine can't run](#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run): what runs the test projects for a change to what the build reads*

- **Decision:** `affected.ps1` names each .NET test project a change set reaches, with why, as
  [the verification design](proposals/verification-design.md#what-a-change-runs) sets out, and `-Run` runs them
  through `test.ps1` before it checks the packages' files and runs the browser checks.
  - A test project is reached through the projects it's built from, transitively, its own among them.
  - A test that reads the repository through `RepositoryFolder` reads the paths its code names from the root: a string
    literal, or the literals `Path.Combine` takes one after another, joined, whose first segment is an entry at the
    root. A changed file at or under such a path reaches it.
  - A test whose reading its code doesn't name that way names it. The example test asserts that each file the README
    names is an example's.
  - A change to what the build reads reaches every test project, and `-Run` runs none of them, as it runs no browser
    check for such a change: the fast gate before the push and the integration branch's full gate run them.
  - The test projects run before the other stages, since they are the cheapest.
- **Why:** the affected set held only browser checks and packages, so a test reading source that a change reached was
  never in it. Request 99's style sink in `FormaTextBox.razor` passed every agent's affected set and failed only in
  CI's full gate, in the sink inventory, which reads every file under `src`.
- **Alternatives:**
  - Every test project that reads the repository reached by every change. It's always right, and it runs six projects,
    an integration suite among them, for every change.
  - Each literal taken as a path of its own. `Path.Combine(root, "tests", "scripts", …)` then reads every file under
    `scripts`, the build's own among them.
  - Tests declaring what they read through `RepositoryFolder`. It's exact, and it changes every test that reads the
    repository to say what its code already names.
  - Dev-Workflows' `Get-AffectedSet` and `Invoke-AffectedSet`, with a check map, `.config/checks.json`, that names
    each check, the command that runs it and what reaches it, and a record of passes keyed by their inputs' content,
    which skips a check whose inputs already passed. The affected set moves to them after `1.0.0-rc.9`, as
    [the maintainer decided](#the-affected-set-moves-to-dev-workflows-get-affectedset-after-100-rc9-from-a-design).

## A script loaded ahead is loaded by `TryLoadAsync`, on the wrappers whose callers need it

*December 30, 2026 · Decided by a session, fixing its reviewer's findings on the popover's round trips · Accepted · In force*

- **Decision:** the member that imports a module's script ahead of its first call, logs a failure and answers whether
  it loaded is named `TryLoadAsync`, after the `Try…` shape `JSModule`'s members that log and answer take. It is
  public on `JSModule`, which `InputRouter` calls from another assembly, and on the wrappers a caller loads ahead,
  `InputRouter` and `AnchoredPopover`. The `JSInterop` base offers it to its wrappers as the protected
  `TryLoadCoreAsync`, as it offers `AttachCoreAsync`.
- **Why:** a member that logs its failure and answers a `bool` takes `Try…` across `JSModule`. `TryImportAsync` is
  already the name of `JSModule`'s private import, which answers the module itself. A public member on the base would
  be public on every wrapper, where one caller, `FormaPopover`, loads two scripts ahead.
- **Alternatives:** `PreloadAsync`, which names no failure it answers; the member public on the `JSInterop` base.

## A commit re-signed with its tree unchanged lands on the full run its tree passed

*December 30, 2026 · Decided by a session · Accepted · Superseded in part on December 30, 2026, by [The check map keeps Forma's own selection, and leaves to CI what the machine can't run](#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run): how a re-signed branch lands*

- **Decision:** where dev's ruleset refuses an integration branch for a commit with no signature, the session re-signs
  the branch from that commit with `git rebase --force-rebase`. It checks that every re-signed commit's tree is the
  same as its original's, pushes dev to the re-signed tip on the full run that passed the original tip, and deletes the
  integration branch, as `Complete-IntegrationBranch` would.
  - A commit made with `git commit-tree`, as a split is, passes `-S`, since only `git commit` reads `commit.gpgsign`.
- **Why:** a signature changes a commit's hash and nothing a check reads, so the full run verified what lands. Full
  run 52675666123 passed 4d3a16427, and dev took 718f69f0f, each of its 38 commits' trees the same as before.
- **Alternatives:** pushing the re-signed branch and waiting for a full run on its tip, about an hour that verifies
  nothing the first run didn't.

## A stepper draws every name whole

*December 30, 2026 · Decided by a session, on the maintainer's word to build a host's request 102 · Accepted · In force*

- **Decision:** `FormaStepper` draws every name it shows whole.
  - Its steps wrap: a step that doesn't fit its row goes on to the next, each name on one line where one holds it, and
    a name longer than a whole row wraps at its words.
  - Where the names measured don't fit, the compact form shows the steps not current by their numbers. Its current
    step takes the room before the connectors do, up to its name on one line. Its steps go on to a second row only
    where the current name's longest word doesn't fit beside the numbers.
- **Why:** a stepper rendered statically, whose names nothing measured, gave each name a letter or two before an
  ellipsis on a phone, as [a host's request 102](requests.md#102-a-statically-rendered-stepper-reads-at-any-width-its-names-never-cut-to-a-letter-or-two)
  shows. A stylesheet can't know whether names fit without measuring them, so the layout holds every name whole
  without knowing.
- **Alternatives:**
  - Wrapping each name inside its step while the steps keep one row, as first agreed with the host. A probe in Chrome
    drew "Pay" 12 pixels wide at a phone's narrowest, and nothing at 15rem.
  - A compact form chosen by a container query, since no width threshold knows whether a language's names fit.
  - The compact form held to one row, which breaks the current name into letters where many steps leave it little room.

## `1.0.0-rc.9` carries the work in progress, next and on dev

*December 30, 2026 · Decided by the maintainer · Accepted · Superseded in part on December 30, 2026, by [`1.0.0-rc.9` carries request 101's first two items, and the rest wait for the release after it](#100-rc9-carries-request-101s-first-two-items-and-the-rest-wait-for-the-release-after-it): what it carries of request 101*

- **Decision:** `1.0.0-rc.9` carries every change the roadmap plans: the work in progress, the hosts' requests 96, 99
  and 102 and the popover's open in one crossing; the work next, Dev-Workflows' request 101; and the changes on dev,
  the hosts' requests 97 and 100 and a field's controls centered on its box. Each carries the release as its target.
- **Why:** the maintainer set the planned changes for the release.
- **Alternatives:** leaving each change unscheduled until its work is done.

## A field's controls center on its box

*December 30, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** a control or an icon that stands inside a field's box beside its value, such as `FormaPasswordBox`'s
  reveal, `FormaSearchBox`'s glyph and clear, a select's arrow, a date or time picker's arrow, toggle and clear, and a
  host's content at a text box's line end, centers on the box's height. The value keeps its row beneath the label's
  room.
  - An icon at the box's start sets the label after it, where the value starts, so the two never meet.
  - The label keeps clear of a button at the box's end under every pointer, since the centered button reaches into
    the label's room.
  - A box that holds more beneath its value, as a multi-select's tags, centers its arrow on the part above them.
  - What shows the value itself keeps the value's row: a chosen option's icon, a color picker's swatch, a number's
    adornment.
- **Why:** the maintainer saw the reveal sitting low in its box and asked for it in the middle. Centered on the
  value's row, every such control stood half the label's room below the box's middle, and read as placed at the box's
  bottom, so one rule takes them all.
- **Alternatives:** centering each control on the value's row, beside the text it acts on; leaving a start icon on
  the value's row, where the label stood over it.

## A popover opens a round trip after its render

*December 30, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** `FormaPopover` opens in one crossing after the render its open makes, ahead of the
  [DOM watcher and engine](proposals/dom-watcher-engine-implementation-plan.md)'s step 7, which replaces it:
  - its input scope's registration and activation cross as one call, and its placement's attach and open as another;
  - the two are sent together, neither waiting for the other's answer;
  - its scripts load as it first renders, rather than as it first opens.

  A click then opens a popover after two round trips, the click's and the one after its render, where it took six on
  a first open and five on each one after.
- **Why:** on a Server circuit, each round trip costs the network's delay. An open waited on five or six in turn,
  about half a second at 100 ms a round trip and over a second at 200 ms. Every popover paid it: selects, menus and
  pickers. The DOM watcher and engine design asks for one call per turn, and its step 7 waits behind steps 5 and 6.
- **Alternatives:** leaving the popover as it is until step 7 converts it.

## The reconnect notice carries its texts in each of the host's cultures

*December 30, 2026 · Decided by the maintainer, for a host's request 96 · Accepted · In force*

- **Decision:** `FormaReconnectNotice` writes its texts once for each culture the host hands it, each set in its own
  language and direction, and its script shows the set of the page's language as the notice shows, as
  [its design](proposals/reconnect-notice-design.md#localization) sets out. A page switched to another culture in
  place shows the notice in that culture.
- **Why:** the notice is rendered statically, so a culture switched in place doesn't render it again. Written in one
  culture, it kept the culture the page loaded in, and its countdown, written in the page's language, mixed the two.
  The culture design's contract has every component follow a switch.
- **Alternatives:**
  - the notice keeping the language the page loaded in until a full load, an exception to that contract;
  - the host rendering the notice interactively, which opens a circuit on a page with no other interactive component.

## A host's request 100 is built now, the language picker's marks one circle at three fills

*December 30, 2026 · Decided by the maintainer, a session deciding the width's form, for a host's request 100 · Accepted · In force*

- **Decision:** [request 100](requests.md#100-a-language-picker-takes-its-fields-width-and-its-empty-mark-reads-apart-from-the-letter-o)
  is built now:
  - `FormaLanguagePicker`'s three marks stay one circle at three fills, empty, half and full, as the maintainer
    decided. The part of the circle a fill leaves is tinted with the mark's color, so the empty mark reads as a shape
    rather than as the letter O.
  - The picker takes a `Width`, as `FormaTextBox` does, and hands it to `FormaDropDownMenu`, which takes one too. Its
    trigger then fills that width, the chosen language at its start and the arrow at its end. Without a width, each
    stands as wide as its content, as before.
- **Why:** the maintainer wants the open requests done as soon as they can be, and the three marks read as one scale
  only while they share one shape. A width in the form the inputs take lets a host size the picker as it sizes the
  fields around it, and the drop-down menu holds the trigger's anchor, so the width has to reach it.
- **Alternatives:**
  - for the empty mark, a dashed ring, a small dot, a slashed ring or a dash, each a shape apart from the other two;
  - for the width, a switch that fills the space given, which sizes the picker unlike the inputs, and the host's own
    styles reaching into the picker's markup, which break with it.

## A host's content stands at a text box's line end and in a text area's bottom strip

*December 30, 2026 · Decided by the maintainer, taking a session's recommendations, for a host's request 99 · Accepted · Superseded in part on December 30, 2026, by [A text area holds a host's content at its strip's end, after the count](#a-text-area-holds-a-hosts-content-at-its-strips-end-after-the-count): where a text area's strip holds the content*

- **Decision:** content a host gives a text box or a text area stands inside the box, where it reads as one of the
  box's own:
  - in `FormaTextBox`, at the end of the value's line, where `FormaPasswordBox`'s reveal and `FormaSearchBox`'s clear
    stand, its touch target reaching past the box under a coarse pointer as the reveal's does;
  - in `FormaTextArea`, at the start of the strip along the area's bottom, inside its box, where the character count
    stands at the end.

  Each box keeps room for the content as wide as the content is, so the typed text, a placeholder and the field's
  label never run beneath it.
- **Why:** at the end of a text box's line, the content reads as one of the box's controls, as the reveal and the
  clear do. In a text area, a control beside the first line alone read as an addition from outside, and kept every
  line below it short. The bottom strip is already a row of the area's box, so the content becomes the area's own
  toolbar row, and every line of text keeps the full width.
- **Alternatives:** in a text area, the top end corner beside the first line, as the request first asked; the end of
  the bottom strip, beside the count; the end of the label's line. In a text box, a segment at the end set off by a
  hairline, which reads unlike the password and search boxes.

## The reconnect notice composes Forma's dialog and leaves the retries to Blazor

*December 30, 2026 · Decided by the maintainer, taking a session's recommendations, for a host's request 96 · Accepted · Superseded in part on December 30, 2026, by [The reconnect notice reloads the page only when Reload is pressed, in `1.0.0-rc.10`](#the-reconnect-notice-reloads-the-page-only-when-reload-is-pressed-in-100-rc10): a rejected circuit reloading the page at once*

- **Decision:** `FormaReconnectNotice` is built as [its design](proposals/reconnect-notice-design.md) sets out, in the steps of
  [its plan](proposals/reconnect-notice-implementation-plan.md):
  - it lives in `Forma.Blazor.Server`, beside `FormaPageHead`;
  - it composes `FormaDialog`, `FormaSpinner` and `FormaButton`;
  - a host sets the retries through Blazor's own reconnection options, and the notice takes no parameter for them;
  - a rejected circuit reloads the page at once.

  Its script is a component script of `Forma.Framework.Browser.Interop`, installed by that assembly's initializer.
- **Why:** only a server circuit reconnects, so the notice belongs with the server half. Composing the library's own
  components gives it their look, focus and targets. Retries set in one place can't disagree with what the reader sees.
  A rejected circuit can't come back, so a reload takes the reader to a working page at once. The initializer already
  installs the scripts of statically rendered components, so the script needs no new one.
- **Alternatives:**
  - the notice in `Forma.Blazor`, which every host references, WebAssembly's included;
  - a notice drawn from markup of its own;
  - retry parameters on the notice, which Blazor wouldn't read;
  - a reload button on a rejection, which adds a step and saves nothing;
  - an initializer of `Forma.Blazor.Server`'s own, a second place that installs a component's script.

## A host's requests 96 and 99 are built now

*December 30, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** every request recorded open and unscheduled is taken up now. Forma builds the two that ask Forma for
  something:
  - the reconnect notice of
    [request 96](requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects);
  - the content inside a text box and a text area of
    [request 99](requests.md#99-a-text-box-and-a-text-area-take-content-inside-the-box).

  Request 98 is Dev-Workflows' to answer. The hold on every other new component and feature stands.
- **Why:** the maintainer wants the open requests done as soon as they can be.
- **Alternatives:** keeping both requests waiting with every new component and feature.
- **Supersedes:** [A host's request 96 waits with every new component](#a-hosts-request-96-waits-with-every-new-component).
- **Supersedes:** in part, [No new component starts for now](#no-new-component-starts-for-now): for the reconnect
  notice; and
  [Static rendering's phases wait, with every new feature, while Forma takes fixes alone](#static-renderings-phases-wait-with-every-new-feature-while-forma-takes-fixes-alone):
  for request 99.

## The Linux tier removes, as it starts, what no run uses

*December 30, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** a Linux tier run removes, before it starts its container, the build volume of each working tree git no
  longer lists, and the .NET volume and the image of each Playwright tag no listed working tree names, as
  [the verification design](proposals/verification-design.md#the-linux-tier) sets out. NuGet's volume, the running
  tree's build volume, and every volume the tier doesn't name stay, and so does every .NET volume where a listed
  working tree's tag can't be read. A volume or an image a container still uses stays, with a warning. The tier
  takes one clone of Forma to a machine, each working tree run from the path git lists it by: a second clone's build
  volumes, and the volume of a tree run from another path than git lists it by, are removed by the other trees' runs
  whenever no container uses them, and built anew.
- **Why:** the tier kept a volume for every working tree it ever ran in, each a full copy of the tree with its build
  output, and a volume and a 5 GB image for every tag it ran on, and nothing removed them. The machine held about
  16 GB of Forma's that no run would read again.
- **Alternatives:** removing them by hand from time to time, which is how they piled up; removing them in the tooling's
  leftover sweep, which reads no Docker; and keeping one shared build volume for every working tree, which would make
  each worktree's build start from another's output.

## An authorize route view keeps its page for the same person

*December 29, 2026 · Decided by the maintainer, taking a session's recommendation, for a host's request 97 · Accepted · In force*

- **Decision:** `FormaAuthorizeRouteView` takes a new authentication state that has already completed, carrying the
  person the current state carried as it completed, as the same authentication context, as
  [the authorize route view design](proposals/authorize-route-view-design.md#authentication-changes) sets out. It
  checks the displayed destination again, and the page and its layout keep their instances and their state. A state
  still pending, another person, a sign-out and a change of claims withdraw what was admitted at once, as before. A
  person is read as its state completes, each identity's actor and whether it is authenticated among what is read, so
  a principal changed in place and reported again is compared as it has become against what it was.
- **Why:** on the Server, a circuit that reconnects after a short drop sets its user again, as a new completed task
  carrying a new principal of the same claims. The route view took each new task as another person, so a reconnect
  rebuilt the page and the reader lost what they had typed, as
  [request 97](requests.md#97-an-authorize-route-view-keeps-its-page-when-the-authentication-state-carries-the-same-person-again)
  shows. Comparing a completed state alone keeps the design's guarantee that what was admitted leaves at once when
  the person changes: a pending sign-out still withdraws the page before it resolves.
- **Alternatives:** awaiting every new state with the page kept and comparing once it resolves, which would also cover
  a slow provider but leave the previous person's page on screen while a sign-out is pending; comparing claims in any
  order, which would cover a provider that builds them from an unordered source at the cost of a comparison no host
  has shown a need for; comparing the two principals as they stand, which would take a principal a provider changed in
  place for the person it was; and keeping every new state a new person.
- **Supersedes:** in part, [The authorize route view is built as its design states](#the-authorize-route-view-is-built-as-its-design-states):
  what changes the authentication context.

## A host's request 96 waits with every new component

*December 29, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded on December 30, 2026, by [A host's requests 96 and 99 are built now](#a-hosts-requests-96-and-99-are-built-now)*

- **Decision:** the reconnect notice a host's
  [request 96](requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects)
  asks for is built once the maintainer ends the hold
  [No new component starts for now](#no-new-component-starts-for-now) sets. The host shows .NET's own notice
  meanwhile.
- **Why:** the notice is a new component, and the maintainer holds Forma to fixes.
- **Alternatives:** building it now, as an exception to the hold.

## A release's package versions are decided in a job of their own

*December 29, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded in part on December 30, 2026, by [Every CI run that checks a commit runs every job](#every-ci-run-that-checks-a-commit-runs-every-job): where its jobs run*

- **Decision:** the full gate's versions job decides each package's version through Dev-Workflows' comparison pass,
  on Linux, where the change reaches the checks and on every push to `candidate` or to a long-term line's branch. The
  examples job and the MAUI part's job follow it, side by side, and run where it runs:
  - the examples' Linux run packs the release's packages at the versions the job decided;
  - the MAUI part's job decides its own version from the job's decisions;
  - the examples' Windows run, which packs none of the release's packages, runs only where the change reaches the
    checks.

  The packages job follows the examples job and the MAUI part's job.
- **Why:** the MAUI part's job reads the pass's decisions alone, which `1.0.0-rc.8`'s candidate run had after 4
  minutes. It still waited for both of the examples' runs, which ended after 10. The run took 18 minutes: the
  examples, then the MAUI part's 5, then the packages' 1.5. With the pass in a job of its own, a candidate run's
  longest chain is the pass, the examples' Linux run and the packages, about 13 minutes. On a candidate, the Windows
  run would wait for the pass and then check what the full gate already passed on, making the run about 15 minutes.
  Two costs come with it. Every examples run waits for the pass, about 4 minutes, which lengthens only a run whose
  browser shares end sooner than the examples' Windows run, such as one dispatched by hand with a narrow filter or
  with repeats. A failed pass skips both examples runs and the MAUI part: the report names the versions job's failure,
  and the Windows example hosts go unchecked in that run.
- **Alternatives:** keeping the pass in the examples' Linux run, which holds the MAUI part behind both runs; giving the
  examples' Linux run a job of its own, which would repeat the job's steps; and keeping the Windows run on every
  candidate.
- **Supersedes:** in part, [A push to `candidate` packs the release's packages whatever its change reaches](#a-push-to-candidate-packs-the-releases-packages-whatever-its-change-reaches):
  the jobs that follow the examples job, and its Windows run.

## A change to the packages alone reaches the example hosts' checks, and a package's files are checked before it lands

*December 29, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** Forma's affected set reads two changes to what the build reads by what they change, and checks a
  package's files on the machine, as [the verification design](proposals/verification-design.md#what-a-change-runs)
  sets out:
  - the root build properties file changed in its version alone, and `eng/package-files.txt`, reach the checks
    opening the example hosts alone, rather than every check;
  - a change to a package's project file or to a properties or targets file in its folder, one that adds, removes or
    renames any other file there but code that compiles, or one that changes the project's files in that list, packs
    that package alone, with no package validation, and compares its files with the list, when `affected.ps1 -Run`
    runs. It reaches the packages of the solution's, which the examples' pack makes.
- **Why:** a release's first change advances the version, and that edit sent the fix it came with through every
  browser check, so `1.0.0-rc.8`'s two fixes landed through an integration branch. Only the packages carry the
  version, and only the examples' pack reads the list. A script added to `formaui-net.Framework.Browser.Interop`
  without its line in the list failed in the full gate's examples on two runners, after the change had landed on the
  integration branch. The pack of one package and its comparison take about a minute.
- **Alternatives:** keeping every check for any change to a build file, which costs a fix that opens a release a full
  gate in CI; giving the version its own file, which every project would import and which keeps a change to it a
  build file's change; and running the examples' whole step on the machine for a package's files, which packs every
  package and takes about ten minutes.

## A text field's edits commit a change the field made before they listened

*December 28, 2026 · Decided by a session, under the maintainer's word to do as it recommends · Accepted · In force*

- **Decision:** Forma's initializer hears, from Blazor's start, each `change` a field makes before edits listen to it.
  The edits, as they attach, send what the field holds as a commit where it made such a change, as an Enter does. An
  Enter pressed before Forma's scripts load then commits the field's text once they load, and `FormaComboBox` chooses
  the option the text names exactly. No field takes Blazor's `change`, and the edits alone report a field's changes.
- **Why:** Blazor sends a field's whole text with every event a .NET handler takes on it. A field taking Blazor's
  `change` would send that text beside the transfer at each Enter and each time the reader left it, past the hub's
  limit for a long text, which [the browser transfer design](proposals/browser-transfer-design.md#the-transfer) rules
  out. A change heard in the page reaches .NET through the edits, within the transfer. It serves every field the edits
  drive, with nothing in any component's markup.
- **Alternatives:** taking Blazor's `change` until the edits listen, as the decision this supersedes held, which a
  browser check showed working but which sends the field's whole text outside the transfer; and an event of Forma's
  own over `change`, carrying the text only within the transfer's budget, which adds an event and its arguments to
  the public surface. Either would commit before the scripts load, so a form an early Enter submits would post the
  field's text. Under this decision, that form posts what .NET held, as it does when submitted from its button
  before the scripts load.
- **Supersedes:** [A text field takes an Enter pressed before Forma's scripts load through Blazor's change](#a-text-field-takes-an-enter-pressed-before-formas-scripts-load-through-blazors-change)

## `1.0.0-rc.7`'s candidate takes the fixes its pre-test found

*December 28, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** the `1.0.0-rc.7` candidate a host pre-tested, `323e2342f`, is replaced with `dev`'s tip, carrying
  the three fixes the pre-test found and nothing else:
  - a toast breaking a word longer than its line, as
    [a host's request 92](requests.md#92-a-toasts-message-breaks-a-word-longer-than-its-line) asked;
  - a file picker's refusals announced from an alert around their list, as
    [a host's request 93](requests.md#93-a-file-pickers-refusals-are-announced-from-an-element-that-may-take-the-alert-role)
    asked;
  - a click from the keyboard or a script after a finger swiped or held a data view's item reaching what it
    activates.

  The host pre-tests the corrected candidate before the release.
- **Why:** the host wants every known item fixed in the release it takes, and the three fixes cost the release one
  more pre-test.
- **Alternatives:** releasing the candidate the host passed, the three fixes waiting on `dev` for the next release.
- **Applies to:** [`1.0.0-rc.7` waits for a host's request 91](#100-rc7-waits-for-a-hosts-request-91)

## A narrow item's actions stand for a mouse while it rests on the item or the focus is inside it

*December 28, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, building a host's request 91 · Accepted · In force*

- **Decision:** under a pointer that hovers, a narrow `FormaDataGrid` row's or `FormaDataList` item's own actions
  stand at its end while the pointer rests on it, the focus is inside it or a swipe has shown them. Under a pointer
  that can't hover, they stand while a swipe has shown them or the keyboard's focus is on the item. A swiped item puts
  its swipe away as a control inside it that `aria-expanded` marks open closes, as a menu its actions opened does,
  however it closed. A tap or a click on a swiped item, away from a surface inside it that its actions opened, puts the
  swipe away and opens nothing, decided as the pointer lifts, so the next press opens the item.
- **Why:** a mouse can't swipe, and a narrow item keeps the room its actions would take for its text until the reader
  reaches for them. The hover is one way among the swipe, the keyboard's focus and Shift+F10, never the only way to
  the actions. The focus inside the item keeps them standing while their menu is open and the mouse moves away, so the
  menu's anchor stays put. The input router hands Escape and a press away to the open menu alone, as the foremost
  registration, so the item learns the menu closed from its opener's `aria-expanded`. A tap putting a swipe away alone
  is how a swiped row answers a tap on a phone, and deciding it as the pointer lifts gives one result whether the menu's
  closing is drawn before the tap's click or after it. Its costs: the actions take their room from the item's text as
  they stand, under the hover as under a swipe or the focus, so a detail that fit one line can wrap onto its second
  while the mouse rests on its item. A touch-first device with a mouse attached, as a tablet with a trackpad, can't
  hover by its first pointer, so its reader reaches the actions by a swipe, the keyboard's focus or Shift+F10. A
  mouse-first device with a touch screen keeps a tapped item's actions standing until the pointer rests elsewhere and
  the focus leaves the item.
- **Alternatives:** the actions standing at all times under a pointer that hovers, which costs every narrow item's
  text that room, and which only Chromium's touch emulation could check against the swipe, since every desktop engine
  hovers; `(any-hover: hover)`, which turns the hover on for every touch-first tablet with a pointer attached; a tap
  that puts the swipe away and opens the item at once, which a reader tapping the row to put the swipe away doesn't
  expect; a menu's `toggle`, which a tooltip's popover raises too; the input router dismissing every registration a
  dismissed one stands inside, which would close a dialog with the menu opened in it.
- **Applies to:** [`1.0.0-rc.7` waits for a host's request 91](#100-rc7-waits-for-a-hosts-request-91)

## `1.0.0-rc.7` waits for a host's request 91

*December 28, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** `1.0.0-rc.7` starts once
  [a host's request 91](requests.md#91-a-narrow-rows-actions-are-put-away-by-escape-and-reached-by-a-mouse) is on
  `dev` too: Escape, closing the menu a swiped row's trigger opened, takes the row's mark away, and a mouse at a narrow
  width shows a row's actions. Both are built as fixes.
- **Why:** a swiped row that never opens again and actions a mouse can't reach are faults in what the data view
  offers, and the host wants every known item fixed in the release it takes.
- **Alternatives:** cutting the candidate once request 89 landed, as the decision it supersedes held, and request 91
  in the release after it.
- **Supersedes:** in part, [`1.0.0-rc.7` takes a host's request 89, and the early Enter waits for the next release](#100-rc7-takes-a-hosts-request-89-and-the-early-enter-waits-for-the-next-release):
  when `1.0.0-rc.7` starts.

## A toast container's stack stays unbounded

*December 28, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** `FormaToastContainer` grows with its toasts, at either edge, however many stand at once, so several
  toasts at a narrow width with large text can reach past a host's header.
- **Why:** several toasts at once at that size are rare, and a bound would put away a toast before the reader read it.
- **Alternatives:** a block size bounded by the viewport less both insets, the oldest toasts giving way.
- **Applies to:** [A toast container stands at the block-end where a host sets its block-start inset to `auto`](#a-toast-container-stands-at-the-block-end-where-a-host-sets-its-block-start-inset-to-auto)

## A toast container stands at the block-end where a host sets its block-start inset to `auto`

*December 28, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, fixing its reviewer's findings on a host's request 89 · Accepted · In force*

- **Decision:** `FormaToastContainer` is sized to its toasts, and its block-end inset falls back to `--space-5` as its
  other insets do, so a block-start inset of `auto`, set through `--forma-toast-container-inset-block-start`, stands it
  at the viewport's block-end, and `--forma-toast-container-inset-block-end` sets how far. Toasts stay in the order
  they arrive, so at the block-end the newest stands nearest the edge, and reading and focus go from the oldest to the
  newest as they show.
- **Why:** one hook moves the container and the other only tunes its offset, as the block-start hook does at the
  top, and a host's media query switches it with one line. A block-end inset falling back to `auto` left a container
  given only one of the two hooks at the viewport's edge or at the top, and one relying on the browser's popover
  sheet for its size. The newest toast nearest the edge is what the request asks for, at the cost of moving the older
  toasts each time one arrives, where at the top they move only as one leaves.
- **Alternatives:** a placement parameter on the container, which a host can't switch from a media query; a
  placement hook of its own, beside the insets that already place it; the oldest toast nearest the block-end, which
  keeps the older toasts still but shows them in the reverse of their reading order.
- **Applies to:** [`1.0.0-rc.7` takes a host's request 89, and the early Enter waits for the next release](#100-rc7-takes-a-hosts-request-89-and-the-early-enter-waits-for-the-next-release)

## `1.0.0-rc.7` takes a host's request 89, and the early Enter waits for the next release

*December 28, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded in part on December 28, 2026, by [`1.0.0-rc.7` waits for a host's request 91](#100-rc7-waits-for-a-hosts-request-91): when `1.0.0-rc.7` starts*

- **Decision:** `1.0.0-rc.7` starts once
  [a host's request 89](requests.md#89-a-toast-container-can-stand-at-the-viewports-block-end) is on `dev`, and
  carries every fix on `dev` then, a host's requests 86 to 90 and the composer's two failures among them. Request 89,
  a toast container standing at the viewport's block-end, is built as a fix, since a toast at the block-start covers a
  header that grows past its offset, a control focused there among them.
  [The early Enter fix](#a-text-field-takes-an-enter-pressed-before-formas-scripts-load-through-blazors-change) and the
  composer's first history state, the roadmap's items 69 and 71, go in the release after it.
- **Why:** the host takes one release carrying requests 89 and 90, and an Enter pressed before Forma's scripts load
  went unheard in `1.0.0-rc.6` too, so waiting for its fix would hold every other fix for hours.
- **Alternatives:** waiting for the early Enter fix, as the decision it supersedes held; releasing `1.0.0-rc.7` at
  once, and request 89 in the release after it.
- **Applies to:** [Static rendering's phases wait, with every new feature, while Forma takes fixes alone](#static-renderings-phases-wait-with-every-new-feature-while-forma-takes-fixes-alone)
- **Supersedes:** in part, [`1.0.0-rc.7` starts once the composer's failures are fixed or recorded](#100-rc7-starts-once-the-composers-failures-are-fixed-or-recorded):
  the early Enter fix in `1.0.0-rc.7`.

## `1.0.0-rc.7` starts once the composer's failures are fixed or recorded

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded in part on December 28, 2026, by [`1.0.0-rc.7` takes a host's request 89, and the early Enter waits for the next release](#100-rc7-takes-a-hosts-request-89-and-the-early-enter-waits-for-the-next-release): the early Enter fix in `1.0.0-rc.7`*

- **Decision:** `1.0.0-rc.7` starts once a host's requests 86 and 87 are on `dev`, and the two composer checks that
  failed in [integration run 52156631427](https://github.com/FormaUI/Forma/actions/runs/52156631427) are each fixed,
  or recorded with what their next failure must show. It carries every fix on `dev` as its candidate is cut, the fix
  for [an Enter pressed before Forma's scripts load](#a-text-field-takes-an-enter-pressed-before-formas-scripts-load-through-blazors-change)
  among them, since it's an open issue in request 87's reach.
- **Why:** a host is waiting on both fixes, and a release cut past a check failing unexplained would ship whatever it
  failed for.
- **Alternatives:** starting it at once, the composer failures open; waiting for static rendering's first phases, as
  the decision it supersedes held.
- **Supersedes:** in part, [Requests 86 and 87 are built now, and `1.0.0-rc.7` waits for what a consumer uses](#requests-86-and-87-are-built-now-and-100-rc7-waits-for-what-a-consumer-uses): `1.0.0-rc.7`'s timing.

## A text field takes an Enter pressed before Forma's scripts load through Blazor's change

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded on December 28, 2026, by [A text field's edits commit a change the field made before they listened](#a-text-fields-edits-commit-a-change-the-field-made-before-they-listened)*

- **Decision:** a text field the edits script drives takes a `change` that Blazor's own event brings before the edits
  listen as the commit they would have sent, so an Enter pressed before Forma's scripts load commits the field's text,
  and `FormaComboBox` chooses the option it names exactly. Once the edits listen, they alone report the field's
  changes.
- **Why:** the edits script hears a field's `change` only once it attaches, so an Enter pressed before then went
  unheard, and the combo box opened its list on the option the text named with nothing chosen, as a probe showed in
  both early runtimes. Blazor's events run as soon as the page is interactive, before any Forma script loads.
- **Alternatives:** holding Enter among the keys the input router holds from the page's start, which can't serve,
  since a key the router raises again is synthetic and the browser does nothing for it; leaving the commit to the
  reader leaving the field, as the edits did.

## Static rendering's phases wait, with every new feature, while Forma takes fixes alone

*December 27, 2026 · Decided by the maintainer · Accepted · Superseded in part on December 30, 2026, by [A host's requests 96 and 99 are built now](#a-hosts-requests-96-and-99-are-built-now): for request 99*

- **Decision:** static rendering's phases 1 to 14 wait for the maintainer's word, with every other new feature, and
  the work goes to fixes alone, as [no new component starts for now](#no-new-component-starts-for-now) holds for
  components: Forma's defects, its failing and unexplained checks, and the requests that ask for a fix. The static
  rendering design and its plan stay approved, with phase 0's probes and the decisions they settled.
- **Why:** the maintainer wants what Forma has fixed, ahead of any new feature.
- **Alternatives:** static rendering's phases 1, 3, 4, 11 and 13 next, as a session recommended once phase 0 landed.
- **Applies to:** [The static rendering design and its plan are approved, each question as its recommendation stood](#the-static-rendering-design-and-its-plan-are-approved-each-question-as-its-recommendation-stood)

## The popover is the browser rule's one named exception until it's Widely Available

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** the popover with its `popovertarget` is the one native feature a capability may rest on before Baseline
  lists it as Widely Available, about July 27, 2027, as
  [the static rendering design's supported browsers](proposals/static-rendering-design.md#supported-browsers) state.
  Every other feature a capability rests on is Widely Available.
- **Why:** probe P9 showed Baseline lists the popover as Newly Available since January 27, 2025, where the design held
  it widely available. Every static menu and popover rests on it, every engine Forma checks ships it, and a browser
  lacking it shows a popover's content in place, since only the browser's own popover rules hide a closed popover.
- **Alternatives:** holding every static menu and popover back until July 2027; a script path for a browser without the
  popover, which the rule's no-polyfill line turns down.
- **Supersedes:** in part, [The static rendering design and its plan are approved, each question as its recommendation stood](#the-static-rendering-design-and-its-plan-are-approved-each-question-as-its-recommendation-stood): D1's popover.

## A command form renders into a section of its own, which the form outlet draws

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** each component's command form renders into a section of its own, named by the component's `Id`, and
  the form outlet the host places once at the end of the body draws one section outlet for each name a registry of
  the request's scope holds, as [the static rendering design's form-post convention](proposals/static-rendering-design.md#the-form-post-convention)
  states. Probe P11 proves it, a component a streamed update brings among those it draws, before the plan's phase 7
  starts. A command's post leaves a host's form around it unposted, so the reader's unsaved input there is lost, which
  is recorded as a known limit of a static page.
- **Why:** probe P4 showed one section outlet draws only the last content sent to it, so the outlet the approval named
  would draw one component's form alone. The rest of the command form held in P4: a named form in a mapping scope
  named by the `Id` takes its post, binds its command, and is posted by a button its `form` attribute names. P5 showed
  the host's form isn't posted with a command.
- **Alternatives:** each posting component wrapping itself in its own form, and commands posting the host's own form,
  which the approval turned down for a toolbar or a menu inside a host's form; posting the host's form with each
  command, which binds every unnamed command of the page and takes the host's code.
- **Supersedes:** in part, [The static rendering design and its plan are approved, each question as its recommendation stood](#the-static-rendering-design-and-its-plan-are-approved-each-question-as-its-recommendation-stood): D2's outlet.

## Requests 86 and 87 are built now, and `1.0.0-rc.7` waits for what a consumer uses

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded in part on December 27, 2026, by [`1.0.0-rc.7` starts once the composer's failures are fixed or recorded](#100-rc7-starts-once-the-composers-failures-are-fixed-or-recorded): `1.0.0-rc.7`'s timing*

- **Decision:** a host's requests 86 and 87 are built now, each on `dev` as a fix of its own. `1.0.0-rc.7` isn't cut
  for records and build changes alone: it's cut once the first usable phases of static rendering land, or once a host
  needs a fix sooner, on the maintainer's word naming it.
- **Why:** each request is a small change to one component that a check proves, and a host works around both today.
  A release carrying records and build changes alone changes nothing a consumer uses.
- **Alternatives:** deferring both requests until static rendering's phases reach their components; cutting
  `1.0.0-rc.7` now.

## The static rendering design and its plan are approved, each question as its recommendation stood

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · Superseded in part on December 27, 2026, by [The popover is the browser rule's one named exception until it's Widely Available](#the-popover-is-the-browser-rules-one-named-exception-until-its-widely-available): D1's popover · Superseded in part on December 27, 2026, by [A command form renders into a section of its own, which the form outlet draws](#a-command-form-renders-into-a-section-of-its-own-which-the-form-outlet-draws): D2's outlet*

- **Decision:** [the static rendering design](proposals/static-rendering-design.md) and
  [its plan](proposals/static-rendering-implementation-plan.md) are approved, and each of the plan's thirteen
  questions takes the answer it recommended, as [the plan's decisions](proposals/static-rendering-implementation-plan.md#decisions)
  state. A component's command form renders into a form outlet the host places once at the end of the body. The
  probes run first, as the plan's phase 0. A probe whose answer refutes a decision resting on it, as P4 could the
  outlet's, takes that decision back to the maintainer before its phase starts. Each change the design lists to
  another design or standard is written into that document in the change that first builds it.
- **Why:** the design already states each recommendation where it shapes the design, but for the command form's
  place, which it left to the plan. The probes settle the outlet, the browser rule's list and what a closed popover's
  content costs a page before the phases resting on them start.
- **Alternatives:** the alternatives the plan's decisions name for each question, such as Baseline Newly Available for
  the browsers Forma supports, and a form of each component's own, or the host's form, for where the command form
  stands.
- **Applies to:** [Static rendering becomes a first-class mode, designed before it's built](#static-rendering-becomes-a-first-class-mode-designed-before-its-built)

## Forma takes Dev-Workflows `1.0.0-rc.8` with its next take of Dev-Workflows

*December 27, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** Forma stays on Dev-Workflows `1.0.0-rc.7`, and takes `1.0.0-rc.8`, or a later release that carries its
  fix, with its next take of Dev-Workflows. Taking `1.0.0-rc.8` moves the pin alone, in one commit,
  `build: take Dev-Workflows 1.0.0-rc.8`, rendered from that release's checkout, with no records conversion.
- **Why:** `1.0.0-rc.8`'s one fix makes the tooling's import answer the Dev-Workflows module alone, and Forma's import
  already keeps that module from the two `1.0.0-rc.7` answers. Taking it now would change `CLAUDE.md` and the project
  rules for a fix Forma has no use for.
- **Alternatives:** taking `1.0.0-rc.8` now, in a commit of its own.

## Every proposal stands in `docs/proposals/`, and the records trace it

*December 27, 2026 · Decided by the maintainer, approving the proposal of the session taking Dev-Workflows `1.0.0-rc.7`, as that release's structure sets out · Accepted · In force*

- **Decision:** each design and implementation plan that stood in `docs/accepted/` stands in `docs/proposals/`,
  beside the proposals awaiting approval, as
  [Where each document lives](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/docs/records.md#where-each-document-lives)
  sets out. Its approval stays in the decision that approved it, the roadmap links the proposals of its open work, and
  each release's Work table in [the changelog](../CHANGELOG.md) links the designs its entry cites, or for
  `1.0.0-preview.1` those [the feature history](../FEATURE-HISTORY.md) cites, *Unknown* where neither cites one.
- **Why:** Dev-Workflows `1.0.0-rc.7` retires `docs/accepted/`, and its documents check fails the folder. A record
  traces a proposal's approval, its work and its release, where the folder's name stood in for the approval alone.
- **Alternatives:** keeping `docs/accepted/`, which the release Forma follows fails; and naming a proposal for each
  *Unknown* Work row by inference, where no record says which design its release's work followed.
- **Supersedes:** in part, [The designs and plans no record shows approved stand in `docs/accepted/`, their approval unknown](#the-designs-and-plans-no-record-shows-approved-stand-in-docsaccepted-their-approval-unknown): their place.
- **Supersedes:** in part, [The designs and plans in `docs/accepted/` are approved](#the-designs-and-plans-in-docsaccepted-are-approved): their place.

## Dev-Workflows' session's requests are approved work

*December 26, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** a request Dev-Workflows' session makes of Forma's, such as pre-testing its next release's converter on
  Forma's records, is approved work, carried out without asking the maintainer first. It grants no permission Forma's
  session lacks: pushing `candidate` or `main`, starting a release, and each other step the machine's rules hold for
  the maintainer's word still wait for it. A request from any other project's session still goes to the maintainer.
- **Why:** Forma follows Dev-Workflows, and its pre-tests and takes keep Forma in step with each release, so the
  maintainer approves them once rather than each one.
- **Alternatives:** taking each of Dev-Workflows' requests to the maintainer before acting on it.

## Dev-Workflows `1.0.0-rc.7`'s record form lands with Forma's take of that release

*December 26, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** Forma's records in the form Dev-Workflows `1.0.0-rc.7` gives them, the decision record and the
  requests moved under `docs/`, wait on the branch `records/rc7` and land in the commit that takes that release. Until
  then `dev` keeps the form `1.0.0-rc.6` checks, and `1.0.0-rc.6` ships without them.
- **Why:** the conversion changes no package, and the form it writes is the one `1.0.0-rc.7` defines and checks, so it
  lands with the release whose rules it follows. Landing it in `1.0.0-rc.6` would hold that release for a change no
  host reads.
- **Alternatives:** landing the conversion in `1.0.0-rc.6`.

## The theme switch endpoint takes a switch at one address

*December 26, 2026 · Decided by the session cutting `1.0.0-rc.6`, under the maintainer's word that the release takes the static rendering defects found before it · Accepted · In force*

- **Decision:** `MapFormaThemes()` maps its endpoint at `ThemeApplicationBuilderExtensions.SwitchPath`,
  `/_forma/themes`, and takes no address argument. A statically rendered `FormaThemePicker` posts to that address under
  the document's base, as [the theme design](proposals/theme-design.md#the-picker) states.
- **Why:** the picker posts to that one address, so an endpoint the host mapped at another left every static picker
  posting where nothing answered. One address keeps the picker and the endpoint in step with nothing between them.
- **Alternatives:** handing the picker the address the host mapped, through a service the server half registers, which
  adds a contract to keep for an address nothing needs to choose.

## `1.0.0-rc.6` takes the static rendering defects found before it

*December 26, 2026 · Decided by the maintainer, deciding the session's question on what the static rendering inventory found · Accepted · In force*

- **Decision:** `1.0.0-rc.6` takes eight defects the inventory for the static rendering proposal found: the breadcrumb's
  child links, the theme switch's address, the toggle switch's static mark, the password echoed into a static
  response, the color well and alpha, the file and image pickers' input, the freeze pane's arrows form, and the static
  check skipping native controls, with what that check then found. Five wait for the static rendering design the
  proposal sets out: the slider's reading, the text area's count, the checkbox's indeterminate state, a virtualizer
  drawing a few of its items, and a toast and a window that draw nothing statically.
- **Why:** each of the eight is a fix within what a component already does, while the five need behaviors that run
  with no circuit, which the design proposes.
- **Alternatives:** releasing `1.0.0-rc.6` as its first candidate stood, and holding all thirteen for the design.

## Static rendering becomes a first-class mode, designed before it's built

*December 26, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** static server rendering becomes a first-class render mode of Forma, so a developer can build a fully
  usable public website with no persistent circuit and no .NET WebAssembly runtime. JavaScript and the browser's native
  capabilities are used wherever they make architectural sense, and the work benefits the interactive modes where it
  fits. It is built under ten principles:
  1. Native HTML and CSS wherever they provide the functionality, accessibility and browser compatibility needed.
  2. JavaScript for browser-local behavior, transient presentation state among it where that fits.
  3. Application state, business rules, authoritative validation and application callbacks in .NET.
  4. Standard navigation, addresses and form posts wherever they give a static render meaningful functionality.
  5. One implementation shared across render modes wherever practical, never the same behavior in C# and in
     JavaScript.
  6. One authoritative owner for each piece of state at any time.
  7. Accessibility, the keyboard, localization, both directions and theming kept in every supported mode.
  8. No new consumer setting, render mode or static variant of a component; a component adapts on its own.
  9. A control never appears functional when its action can't be performed.
  10. Full parity wherever reasonable, while a capability that genuinely needs an interactive runtime keeps that need.

  Each capability is classed by what provides it: native HTML and CSS, browser-side JavaScript, standard requests,
  forms and navigation, or interactive .NET. The design and its plan stand in `docs/proposals/` for the maintainer's
  review before anything is built, apart from `1.0.0-rc.6` and in a later release the maintainer hasn't scheduled.
- **Why:** Forma's components run statically today by rendering what needs interactivity disabled, which leaves a
  public site without menus, dialogs, tabs and pickers unless it keeps a circuit or downloads the runtime.
- **Alternatives:** building it into `1.0.0-rc.6`; and a static variant of each component, which principle 8 rules out.

## A change to a document a check reads reaches that check

*December 26, 2026 · Decided by the session cutting `1.0.0-rc.6` · Accepted · In force*

- **Decision:** a check reads a file the build leaves alone, as the inventory reads the component catalog, by naming
  each segment of the file's path in a string literal. `affected.ps1` takes a change to such a file to the checks whose
  file names every segment, and the full gate's reach lists the component catalog among the files that reach every
  check.
- **Why:** a document reached no browser check, so a catalog entry added without a check page went unchecked until a
  later change ran the inventory, which then failed for a change that wasn't its own.
- **Alternatives:** a list of the documents each check reads, kept by hand beside the checks; and taking every document
  to every check, which runs the browser checks for a change to any prose.

## A component's catalog entry is its name and one line

*December 26, 2026 · Decided by the maintainer, deciding a request from Dev-Workflows' session, for the component catalog; the component roadmap the session's, since one rule shapes both · Accepted · In force*

- **Decision:** each entry of [the component catalog](component-catalog.md) and of
  [the component roadmap](component-roadmap.md) is the component's name and one line of what it is, naming the
  design its component belongs to where one states it, as
  [the documenting skill](../.claude/skills/forma-documenting/SKILL.md#the-component-catalog-and-the-component-roadmap)
  sets out. Neither keeps the pattern a component replaces or where it's used.
- **Why:** a catalog gives each entry a line of purpose and links its reference, so a reader scans what exists. What a
  component needs beyond that line is its design's to state.
- **Alternatives:** keeping each entry's rows for the pattern it replaces and where it's used; and moving them into
  documents of the components' own, which most components don't have.

## The survey of replacing Forma's JavaScript with DOMQL is part of the DOM watcher and engine's plan

*December 26, 2026 · Decided by the maintainer, deciding a request from Dev-Workflows' session; the plan it joins the session's · Accepted · Superseded in part on December 31, 2026, by [Forma's browser infrastructure is its own, typed and in two packages, in place of DOMQL](#formas-browser-infrastructure-is-its-own-typed-and-in-two-packages-in-place-of-domql): DOMQL as what steps 5 to 11 convert the scripts onto*

- **Decision:** the survey of what replacing Forma's JavaScript with DOMQL needs of DOMQL and DOMQL.NET, and what each
  script becomes, is an approved implementation plan. It is the section
  [replacing Forma's JavaScript with DOMQL](proposals/dom-watcher-engine-implementation-plan.md#replacing-formas-javascript-with-domql)
  of the DOM watcher and engine's plan, whose steps 5 to 11 it orders.
- **Why:** it holds a plan's content: the survey the work rests on, read at the commits it names, what each script
  becomes, the order of the work, and what was found along the way. `docs/` holds the general documents a reader
  consults regularly, and an approved plan stands in `docs/accepted/` beside the design of its subject. The conversion
  carries out [the DOM watcher and engine design](proposals/dom-watcher-engine-design.md), which has a plan, and
  the documents check pairs each plan with a design of its own subject.
- **Alternatives:** keeping it in `docs/` as a general document; `docs/proposals/`, since the DOM watcher and engine's
  approved plan already builds on its order of the work; and a plan of its own,
  `docs/accepted/domql-conversion-implementation-plan.md`, which would have no design of its subject.
- **Supersedes:** in part, [The designs and plans no record shows approved stand in `docs/accepted/`, their approval unknown](#the-designs-and-plans-no-record-shows-approved-stand-in-docsaccepted-their-approval-unknown): the survey's place in `docs/`.

## A paste's markup is measured as the sanitizer keeps it, and its text goes in where it's refused

*December 26, 2026 · Decided by the maintainer, deciding an independent review's finding, for `1.0.0-rc.6` · Accepted · In force*

- **Decision:** a paste or a drop whose markup the composer refuses puts in its plain text.
  `FormaRichTextEditor.SanitizeMarkupAsync` still reads the markup the browser sends up to three bytes for each
  character the composer's maximum length counts, and measures what the registered sanitizer keeps of it against that
  length. Where it answers no markup, the canvas puts the transfer's plain text in at the place the markup was to go,
  as [the composer's design](proposals/composer-design.md#34-engine-built-ins-shared-by-every-editor)
  states. A transfer that carries no plain text puts nothing in, nor does a call that fails.
- **Why:** the length was measured on the browser's markup, before the sanitizer shrinks it, so a few paragraphs of a
  styled page were refused though what's kept fits, and the reader saw nothing happen.
- **Alternatives:** measuring the markup as the browser sends it, and a refusal that puts nothing in.
- **Supersedes:** in part,
  [The rich text canvas puts in a transfer's markup once the registered sanitizer has passed it](#the-rich-text-canvas-puts-in-a-transfers-markup-once-the-registered-sanitizer-has-passed-it):
  markup longer than the composer's maximum length.

## The text field driver pins the interop package exactly from `1.0.0` on too

*December 26, 2026 · Decided by the maintainer, deciding an independent review's finding · Accepted · In force*

- **Decision:** `Forma.Framework.Browser.Testing` keeps its exact dependency on `Forma.Framework.Browser.Interop` from
  `1.0.0` on too. Forma asks Dev-Workflows to accept an exact pin on a stable dependency in its release check, and to
  republish a package that pins another exactly whenever that one changes, as
  [Dev-Workflows' request 36](requests.md#dev-workflows-36-a-stable-package-can-pin-another-of-its-projects-packages-exactly)
  asks.
- **Why:** the driver reads the interop package's internals and stands in for that version's script, so another
  version of the interop package can change what it stands in for. Dev-Workflows' `1.0.0-rc.6` release check accepts
  only a floor on a stable dependency, and nothing republishes the driver when only the interop package changes.
  Neither reaches a pre-release, which pins exactly already.
- **Alternatives:** an exact pin for pre-releases alone, with a floor from `1.0.0`.

## Each bUnit suite references the text field driver, which trim analysis leaves out and its reference pins

*December 26, 2026 · Decided by the session that built the text field driver, departing from [its design](#the-text-field-driver-and-the-three-composer-fixes-are-designed), for `1.0.0-rc.6` · Accepted · In force*

- **Decision:**
  - `Forma.Tests.Support.Blazor` doesn't reference `Forma.Framework.Browser.Testing`, as the design had it. Its
    `SuggestionsProbe` hands its engine module to the driver, through `TextFieldDriver(BunitContext,
    BunitJSModuleInterop)`, rather than building on the driver, so each bUnit suite that types references the package
    itself.
  - A project under `src` whose name ends in `.Testing` is left out of trim analysis, `Forma.Framework.Themes.Testing`
    among them, which was analyzed before.
  - A project reference marked `ExactVersion="true"` is pinned at its exact version in every release, a stable one
    included, by `PinProjectPackageVersions` in `Directory.Build.targets`. The driver's reference to
    `Forma.Framework.Browser.Interop` is the one marked.
- **Why:** a project keeps no reference its code doesn't use, and the support project uses nothing of the driver.
  Trim analysis keeps what a WebAssembly client loads through trimming, and a testing package loads in a host's tests
  alone. The build pinned Forma's packages exactly only while the release is a pre-release, so the design's exact
  dependency in every release needed a mark on the one reference it holds for.
- **Alternatives:** a reference the support project doesn't use, which each suite would take transitively; leaving the
  driver alone out of trim analysis by its name; and writing the driver's version range into its project file.

## A row agents built gives their run time beside its measured time

*December 26, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** a finished row of [the roadmap](roadmap.md) that delegated agents built gives two times: the model
  time `Measure-WorkTime` measures over its commits, as every row does, and beside it the time its agents ran, summed,
  as the primary session reads it from each agent's run. Forma asked Dev-Workflows to count a branch from the commit it was made from, where
  that commit is within the hour before the branch's first, and to sum branches worked side by side branch by branch,
  as [its request 37](requests.md#dev-workflows-37-measure-worktime-measures-a-piece-of-work-from-where-it-starts) records.
- **Why:** `Measure-WorkTime` counts a piece of work's first commit as 15 minutes, so an agent that works an hour and
  lands one commit measures 15 minutes. The text field driver's row measures 0.3 h for an agent that ran about 1.3 h,
  and an open row's estimate is drawn from finished rows.
- **Alternatives:** recording the measured time alone; replacing it with the agents' run time, which no other row's
  time compares with; and a larger measure of parallel work in Dev-Workflows, whose cost nothing here justifies.

## The rich text canvas puts in a transfer's markup once the registered sanitizer has passed it

*December 26, 2026 · Decided by the maintainer, and by a session building it, for `1.0.0-rc.6` · Accepted · Superseded in part on December 26, 2026, by [A paste's markup is measured as the sanitizer keeps it, and its text goes in where it's refused](#a-pastes-markup-is-measured-as-the-sanitizer-keeps-it-and-its-text-goes-in-where-its-refused): markup longer than the composer's maximum length*

- **Decision:** the markup a paste, a drop from outside the canvas or Paste from Word brings crosses to .NET, as the
  browser's sanitizer keeps it, through `FormaRichTextEditor.SanitizeMarkupAsync`. The canvas puts in only what the
  composer's registered sanitizer answers, at a live range kept where the transfer was to go. It then drops each
  declaration the markup brought that changes nothing it shows, other than those of the properties declared around
  the insertion, as [the composer's design](proposals/composer-design.md#6-security) states. The session took
  these rules as it built it:
  - Transfers go in one after another, each asking .NET once the one before it has gone in. The canvas's commit, and
    with it the composer's settle, waits for them. A transfer on its way to where an earlier one goes, or into what
    the earlier one replaces, goes in past it, as at the caret the earlier one leaves.
  - A canvas written whole while a transfer is on its way, as an undo or the host's document writes it, takes nothing
    of the transfer. A label drawn over the text a transfer's place stands in keeps the place by the same character.
  - A call that fails puts nothing in, and the page's console reports it. A reader who doesn't let the clipboard be
    read pastes nothing, and nothing reports it.
  - Markup longer than the composer's maximum length, markup that isn't a text, a stream that broke and a disposed
    editor are logged at `Debug` and answer nothing.
- **Why:** the canvas showed every declaration the browser's sanitizer kept, which the committed document lacked, and
  a page's computed styles that change nothing reached the document. Only .NET can run a host's sanitizer. Going in
  one after another keeps the order the reader pasted in, and the commit's wait keeps a form's action from reading a
  document without a paste the reader already made.
- **Alternatives:** rewriting the canvas with the sanitized document after each commit, which moves the caret; sending
  the policy to the browser, or teaching the browser's sanitizer the default policy; asking .NET for every transfer at
  once, which puts each in only as its answer comes and still has to keep their order; and telling a reader's refusal
  to let the clipboard be read as a failure.
- **Applies to:** [its design](#the-text-field-driver-and-the-three-composer-fixes-are-designed)

## The composer takes the host's answer once the host's handler completes

*December 25, 2026 · Decided by the maintainer, approving a session's design, for `1.0.0-rc.6`; the answer taken once the composer has rendered by the session building it · Accepted · In force*

- **Decision:** the composer invokes the host's `ValueChanged` handler itself and keeps the task it returns, and holds
  its own document while a handler it started runs, so a document the host binds meanwhile changes nothing it shows or
  records. The document the host has bound once its handlers complete answers the changes, the undo or the redo they
  were raised for. The last change's document lets the changes stand, the document before the first refuses them all,
  with nothing left waiting, and any other takes the last change's place with its selections. An undo or a redo
  answered with another document, a refusal of it among them, leaves the host's document a state of its own, as does a
  document the host binds while no handler runs. A handler's exception goes to the renderer, and a form's settle
  doesn't wait for a handler under way. *By the session:* the composer takes every answer once a render it began after
  the last of its handlers completed has ended, by which time the host's render after its handler has run, since the
  host queued that render first. A render that isn't interactive runs no after-render, so there the composer holds
  nothing and raises its document unheld. The design is in
  [the suggestions design](proposals/suggestions-design.md#history) and
  [the composer design](proposals/composer-design.md#37-what-the-host-binds).
- **Why:** `InputBase`'s `CurrentValue` discards the task of the host's handler, so the composer guessed the answer from
  the binds alone. The first render of a host whose handler awaits bound the document from before an undo, a redo or a
  change, which the canvas then showed, and a refused change waited on, so the host's next document took its place with
  the refused change's selections. A handler that completes as it's invoked within an event has its host's render run
  once the event's handler returns, after the handler's task completed, so answering it at once would take the
  composer's own document as a normalizing host's answer and leave every change two undo steps. A handler that resumes
  as another event completes what it awaits, as a confirmation's button does, runs within that event where nothing
  posts its continuation, as under WebAssembly, so its host's render is queued as well.
- **Alternatives:** telling a late answer from a refusal by timing or by the document's reference; raising each change
  only after the previous handler completes, which holds the bound value back; keeping `CurrentValue` and reading the
  answer from a later render; logging a throwing handler and going on; a settle that waits for a handler under way; and
  moving the history back for a refused undo. *By the session:* answering a handler that completes as it's invoked at
  once whatever the host bound, and answering a handler that completes later at once beside a render's wait for one
  that completes as it's invoked, two paths where one serves both; taking the answer at the composer's next
  after-render, which runs before the host's queued render where the handler resumes within an earlier component's
  after-render; and holding the document in a render that isn't interactive, which nothing would ever release.
- **Supersedes:** in part,
  [A bind of the document before the composer's change undoes the change, which waits on for its answer](#a-bind-of-the-document-before-the-composers-change-undoes-the-change-which-waits-on-for-its-answer):
  the change that waits on; and in part,
  [A host's answer to the composer's change takes that change's place in its history](#a-hosts-answer-to-the-composers-change-takes-that-changes-place-in-its-history):
  the first document the host binds as the answer.

## `1.0.0-rc.5` ships a field naming its suggestion list before a desktop screen reader's editing is checked

*December 25, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** `1.0.0-rc.5` releases with
  [a field naming its suggestion list while no option is active](#a-field-names-its-suggestion-list-while-no-option-is-active).
  The maintainer checks by hand, with NVDA in Chrome on Windows, whether a reader editing a handle while its list is
  open hears the caret's moves and a deleted character. Where they go unread, the release after `1.0.0-rc.5` names
  the list only once a touch has been seen in the field.
- **Why:** NVDA's runs show its focus moving onto the list as the list opens, and NVDA is expected to read a field's
  caret and deletions only while the field holds its focus. NVDA ignores keys a program sends, so the speech check
  can't press them. TalkBack reaching the options is verified, and a host needs `1.0.0-rc.5` before 16:00 UTC today.
- **Alternatives:** naming the list only once a touch has been seen before the release, about an hour and a half more
  with its checks.

## The text field driver and the three composer fixes are designed

*December 25, 2026 · Decided by the maintainer, approving a session's three proposals and its answers to their questions · Accepted · In force*

- **Decision:** the release after `1.0.0-rc.5` builds three designs, each written into its design document in the
  change that first builds it:
  - [A host's request 62](requests.md#62-a-text-field-driven-by-a-hosts-component-tests) is answered by
    `Forma.Framework.Browser.Testing`, a Framework package whose `TextFieldDriver` stands in for the edits script
    under bUnit. It's Forma's test helper `TextFieldProbe`, renamed and made public whole, and Forma's own tests use
    it in its place. It depends on `Forma.Framework.Browser.Interop` at exactly its version. A host's test leaves the
    input router's script to bUnit's loose mode, as the package's README shows.
  - The composer awaits the task of the host's `ValueChanged` handler, and the document bound when it completes
    answers the change, the undo or the redo, as
    [the first two composer fixes](#three-composer-fixes-wait-for-100-rc5) need. A refused undo is taken as the
    host's bind. A handler's exception goes to the renderer, as any event handler's does. A form's settle doesn't wait
    for a handler under way.
  - The markup a paste or a drop brings goes through the registered sanitizer before the canvas takes it, as
    [the third composer fix](#three-composer-fixes-wait-for-100-rc5) needs. The browser's sanitizer still runs first,
    and the canvas drops the declarations that change nothing it shows.
- **Why:** each design fixes its fault where it starts, and adds to the public contract only what its fault needs.
  A throwing handler is a fault the host has to see, which breaks only a host whose handler throws unseen, under
  [Forma's contract changes before `1.0.0` wherever a better design calls for it](#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it).
- **Alternatives:** a test package named for bUnit, `Forma.Framework.Browser.BUnit`; a driver that also answers the
  input router's script; logging a throwing handler and going on; a settle that waits for a handler under way; moving
  the history back for a refused undo; sending a transfer's markup to .NET without the browser's pass; and dropping a
  paste's declarations that change what the canvas shows.

## `1.0.0-rc.5` ships without the text field driver and the three composer fixes

*December 25, 2026 · Decided by the maintainer, taking a session's recommendation · Accepted · In force*

- **Decision:** `1.0.0-rc.5` releases today with what `dev` holds, the suggestions' checks and Dev-Workflows
  `1.0.0-rc.6`. The release after it carries
  [the text field driver a host's request 62 asks for](requests.md#62-a-text-field-driven-by-a-hosts-component-tests)
  and [the three composer fixes](#three-composer-fixes-wait-for-100-rc5), each built from a design the maintainer
  approves.
- **Why:** a host needs `1.0.0-rc.5` before 16:00 UTC today. The driver and the fixes each need a design approved, its
  build and its own review, about four hours with agents building them side by side.
- **Alternatives:** holding `1.0.0-rc.5` until the driver and the fixes are in it; and releasing it with no work started
  on them.
- **Supersedes:** in part, [Three composer fixes wait for `1.0.0-rc.5`](#three-composer-fixes-wait-for-100-rc5): the
  release that carries them.

## Suggestions wait for a keyboard seen composing as it types

*December 25, 2026 · Decided by the maintainer, taking the proposal of the session building step 5 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) · Accepted · In force*

- **Decision:** the suggestions keep their rule that a composition takes precedence, as
  [the suggestions design](proposals/suggestions-design.md#composition-and-virtual-keyboards) states, for a keyboard
  that composes each word as it's typed: no search is sent until the word commits, and a tap on an option is refused
  while the composition lasts. Nothing is built for that keyboard until one a reader uses is seen composing in a
  field. Then the composed text is searched once it stands unchanged for the pause, and a tap during a composition is
  accepted, the write ending it, while the keys stay the keyboard's.
- **Why:** Gboard 17.2 on the Android emulator types into a field in the web view one plain insertion to a key,
  outside any composition, so no keyboard the checks reach composes as it types, and a change for one couldn't be
  checked.
- **Alternatives:** building the change now, against a keyboard nobody has seen behave that way.

## A field names its suggestion list while no option is active

*December 25, 2026 · Decided by the maintainer, taking the proposal of the session building step 8 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) · Accepted · In force*

- **Decision:** a field offering suggestions is marked open, controlling the list and a combobox expanded, from the
  first answer to the session's latest search until the list closes. While it's marked open and no option is active,
  its `aria-activedescendant` names the listbox. Enter still accepts only the active option, as
  [the suggestions design](proposals/suggestions-design.md#accessibility) states.
- **Why:** on the Android emulator, TalkBack stopped on the list whole, *Suggestions. List*, and reached none of its
  options, since Chromium gives an option the focusable state only while the field's `aria-activedescendant` names an
  element and the field controls the option. With the listbox named, TalkBack speaks each option and a double tap
  accepts it, the focus staying in the field. Chromium counts the options as the field expands, so a field marked open
  before the first answer was spoken as *expanded, 0 autocomplete options available*.
- **Alternatives:** giving each option `tabindex="-1"`, whose double tap moves the focus to the option, ending the
  session with nothing accepted; and naming the first option as the list opens, which TalkBack speaks as selected at
  once and which Enter would accept unchosen.

## The designs and plans in `docs/accepted/` are approved

*December 25, 2026 · Decided by the maintainer, answering the roadmap's question · Accepted · Superseded in part on December 27, 2026, by [Every proposal stands in `docs/proposals/`, and the records trace it](#every-proposal-stands-in-docsproposals-and-the-records-trace-it): their place*

- **Decision:** each design and implementation plan that
  [the entry moving them to `docs/accepted/`](#the-designs-and-plans-no-record-shows-approved-stand-in-docsaccepted-their-approval-unknown)
  lists is approved, and stands as its area's contract. A component one of the designs plans that isn't built yet
  still waits for the maintainer, as [no new component starts for now](#no-new-component-starts-for-now) holds.
- **Why:** each stood under `docs/` as its area's contract, and the maintainer confirmed them.
- **Alternatives:** moving any of them to `docs/proposals/`.
- **Supersedes:** in part, [The designs and plans no record shows approved stand in `docs/accepted/`, their approval unknown](#the-designs-and-plans-no-record-shows-approved-stand-in-docsaccepted-their-approval-unknown): their approval.

## The security and verification plans retire

*December 25, 2026 · Decided by the maintainer, answering the roadmap's question · Accepted · In force*

- **Decision:** [the security plan](https://github.com/FormaUI/Forma/blob/ff0214af4224233db09a492a8f34eeda73ee3bbc/docs/accepted/security-implementation-plan.md) and
  [the verification plan](https://github.com/FormaUI/Forma/blob/ff0214af4224233db09a492a8f34eeda73ee3bbc/docs/accepted/verification-implementation-plan.md) retire, every step of each having landed, and each stands at its last
  commit. The reasoning each held alone moves into its design: the scan's DOM XSS pass into
  [the security design](proposals/security-design.md#a-scan-of-the-running-showcase), and the guard on the suites
  that run in order and the limit each browser check runs within into
  [the verification design](proposals/verification-design.md#determinism).
- **Why:** a finished plan records the code and its history, which the changelog and the repository hold, and the
  design carries the area once its plan is done.
- **Alternatives:** keeping both as records of what landed.

## Each script's heavy part runs through `Invoke-HeavyRun`

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5` · Accepted · In force*

- **Decision:** `loop.ps1`, `linux.ps1`, `Start-Showcase.ps1`, `Invoke-SecurityScan.ps1` and
  `Test-PackageValidation.ps1` each run their heavy part inside the tooling's `Invoke-HeavyRun`, and run as they are,
  as [the verifying skill](../.claude/skills/forma-verifying/SKILL.md) states:
  - the loop, each run from its build to its checks' end, the host it keeps between runs part of none;
  - the Linux tier, the life of its container;
  - the Showcase, its build, which ends before it serves;
  - the security scan, its scanner's container;
  - package validation's proof, whole.
- **Why:** Dev-Workflows `1.0.0-rc.5` removes the run slots. `Invoke-HeavyRun` starts a run once the machine has room,
  and a heavy run nested in another starts at once, so a script run inside another's heavy run never waits on itself.
- **Alternatives:** wrapping each script whole, which would count a Showcase as heavy for as long as it serves.
- **Supersedes:** [The loop, the Linux tier, the Showcase and the security scan take their own run slot](#the-loop-the-linux-tier-the-showcase-and-the-security-scan-take-their-own-run-slot)

## A push to `candidate` packs the release's packages whatever its change reaches

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5` · Accepted · Superseded in part on December 29, 2026, by [A release's package versions are decided in a job of their own](#a-releases-package-versions-are-decided-in-a-job-of-their-own): the jobs that follow the examples job, and its Windows run · Superseded in part on December 30, 2026, by [Every CI run that checks a commit runs every job](#every-ci-run-that-checks-a-commit-runs-every-job): the jobs a push to `candidate` runs*

- **Decision:** a push to `candidate` runs the jobs its change reaches, counted by Dev-Workflows' reach, and the
  examples job runs on every push to `candidate` or to a long-term line's branch whatever the change reaches, since its
  Linux run packs the release's packages. The MAUI part's job and the packages job follow it, and the packages job
  records the gate on those pushes alone, its condition reading the event and the branch.
- **Why:** the release publishes the packages built from the candidate's own commit, and refuses a run that kept none,
  as [A candidate runs what its change reaches](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/docs/verification.md#a-candidate-runs-what-its-change-reaches)
  sets out. The examples' checks run on the packages that pack makes, so they run with it.
- **Alternatives:** a job of its own for the pack, which would build the packages twice on a candidate whose change
  reaches the checks; and keeping the full gate on every push to `candidate` by naming it among the reach's branches
  that reach every job, which the release's migration replaces with the candidate's reach, since the integration run
  already passed the full gate on what a candidate holds.

## Forma's documents check pins each document a package ships, by its own path

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5` · Accepted · In force*

- **Decision:** `Get-ShippedDocument` lists each document a package ships: the README and the third-party notices beside
  each packable project under `src/`, and each Markdown file a project packs, the root README among them. The fast
  gate's documents step and CI's documents jobs pin each by its own path, at the release the repository declares, as
  `v` and its version, so each links into the repository absolutely at that release, and the jobs check out the
  whole history, where a link at a tag or a commit resolves.
- **Why:** a package's README is read where the package is installed, so a relative link or one at a branch breaks
  there. The list comes from the projects, so a package added or a document packed is pinned in the change that makes
  it.
- **Alternatives:** a list kept by hand, which drifts from the projects; and pinning `src/` whole, which pins documents
  no package installs.

## The designs and plans no record shows approved stand in `docs/accepted/`, their approval unknown

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5`, for the maintainer to confirm · Accepted · Superseded in part on December 25, 2026, by [The designs and plans in `docs/accepted/` are approved](#the-designs-and-plans-in-docsaccepted-are-approved): their approval · Superseded in part on December 26, 2026, by [The survey of replacing Forma's JavaScript with DOMQL is part of the DOM watcher and engine's plan](#the-survey-of-replacing-formas-javascript-with-domql-is-part-of-the-dom-watcher-and-engines-plan): the survey's place · Superseded in part on December 27, 2026, by [Every proposal stands in `docs/proposals/`, and the records trace it](#every-proposal-stands-in-docsproposals-and-the-records-trace-it): their place*

- **Decision:** each design and implementation plan below moves to `docs/accepted/`, where it keeps standing as its
  area's contract, since each stood under `docs/` as one and no record marks any of them as awaiting approval. Whether
  the maintainer approved each is *Unknown*: no record shows who approved one, or when, and the maintainer's answer is
  open in [the roadmap](roadmap.md#needs-a-decision). The folder approves nothing: a component one of them designs
  that isn't built yet waits for the maintainer, as [no new component starts for now](#no-new-component-starts-for-now)
  holds.
  - the designs: [browser transfer](proposals/browser-transfer-design.md), [culture](proposals/culture-design.md),
    [currency input](proposals/currency-input-design.md), [data view](proposals/data-view-design.md),
    [explorer](proposals/explorer-design.md), [gallery](proposals/gallery-design.md),
    [icon buttons](proposals/icon-buttons-design.md), [image editor](proposals/image-editor-design.md),
    [item runs](proposals/item-runs-design.md), [media](proposals/media-design.md),
    [popover](proposals/popover-design.md), [resources](proposals/resources-design.md),
    [screen reader checks](proposals/screen-reader-checks-design.md), [share](proposals/share-design.md),
    [Showcase](proposals/showcase-design.md), [time inputs](proposals/time-inputs-design.md),
    [toolbar](proposals/toolbar-design.md), [tooltip](proposals/tooltip-design.md),
    [virtualization](proposals/virtualization-design.md), [WebAssembly](proposals/webassembly-design.md),
    [WebView](proposals/webview-design.md) and [window](proposals/window-design.md);
  - the plans: [composer](proposals/composer-implementation-plan.md),
    [DOM watcher and engine](proposals/dom-watcher-engine-implementation-plan.md),
    [security](https://github.com/FormaUI/Forma/blob/ff0214af4224233db09a492a8f34eeda73ee3bbc/docs/accepted/security-implementation-plan.md), [Showcase](proposals/showcase-implementation-plan.md),
    [theme](proposals/theme-implementation-plan.md) and
    [verification](https://github.com/FormaUI/Forma/blob/ff0214af4224233db09a492a8f34eeda73ee3bbc/docs/accepted/verification-implementation-plan.md).
- **Why:** the standard holds every document in `docs/accepted/` to a decision that links it, and an approval no record
  shows can't be written as one. The survey,
  [replacing Forma's JavaScript with DOMQL](proposals/dom-watcher-engine-implementation-plan.md#replacing-formas-javascript-with-domql), stays in `docs/` as a
  general document, beside the glyph artwork specification.
- **Alternatives:** moving them to `docs/proposals/`, which would read as unapproved the designs whose areas are built
  and released.

## The roadmap takes the features status's live work, and its history stays at its last commit

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5` · Accepted · In force*

- **Decision:** [the roadmap](roadmap.md) replaces the features status:
  - a released row for each release, its model time measured by `Measure-WorkTime` between release tags, the first
    release's holding all the work before it, and one *☑ On dev* row for the commits since `1.0.0-rc.4`;
  - a row for each piece of open work, marked *Unknown* where no record says whether it is next or later, and
    explained under The work;
  - the remaining gaps, the three intermittent failures among them, as Outstanding work, and the deferrals, the hold
    on new components among them, as Deferred;
  - each request to or from Forma, with a host's integration review, in [the requests record](requests.md), under its
    own number, each link to a request pointing at its entry;
  - the features tables, whose implemented features the catalog, the feature history and the changelog hold, retired to
    [the features status at its last commit](https://github.com/FormaUI/Forma/blob/4fce24766f6bc1621564901d90331de91bdc8568/docs/features-status.md),
    which the roadmap's header and a link citing its history name.
- **Why:** the standard gives every item one home, and a state the records don't settle is the maintainer's to give.
- **Alternatives:** inferring the state of the DOM watcher's steps, the composer's later phases and the Showcase's review
  modes from their plans, which say what is open and not who builds it.

## The component catalog and the component roadmap stay beside the roadmap

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5` · Accepted · In force*

- **Decision:** [the component catalog](component-catalog.md) and [the component roadmap](component-roadmap.md)
  stay Forma's catalogs, linked from the roadmap's header. The roadmap holds the agreed work, and the component roadmap
  the components still to build, in their build order, which the roadmap defers as a whole while no new component
  starts. `CLAUDE.md` and the documenting skill name the component roadmap by its full name, since the roadmap is now
  `docs/roadmap.md`.
- **Why:** the standard places a catalog at the root of `docs/` and links it from the roadmap, and the component
  roadmap's order is the working agreement's, which the roadmap's table doesn't hold.
- **Alternatives:** folding the components still to build into the roadmap's rows, which would list twenty components
  nobody builds while the hold stands.

## Supersession pairs follow the superseded entry's own line

*December 25, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.5` · Accepted · In force*

- **Decision:** each entry's line ends with its force, and each replacement links the entries it replaces in a
  **Supersedes** bullet. Where the two entries describe the replacement differently, the superseded entry's own line
  decides whether it's in full or in part: [Forma's release candidates add compatibly](#formas-release-candidates-add-compatibly)
  is superseded in part, in what it protects, as its line says, though its replacement's line says it supersedes it,
  and the reason [package validation compares a package with its previous release candidate or stable version](#package-validation-compares-a-package-with-its-previous-release-candidate-or-stable-version)
  gave, which its replacement revises, is a partial supersession of that reason.
- **Why:** the superseded entry says what of it still holds, so its line is the narrower and the safer reading.
- **Alternatives:** marking either in full, which would read as void the parts their lines keep in force.

## The Preview's document stands in one element

*December 25, 2026 · Decided by the session building step 7 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md), on the step's independent review · Accepted · In force*

- **Decision:** the composer's Preview renders the document inside one content element, laid out with
  `display: contents` as its page's own children, and its script labels every text inside that element.
- **Why:** Blazor tracks only the top-level nodes of the markup it renders, and a document's text can stand outside
  any block. A label drawn in place of such a text replaces a node the renderer tracks, which breaks the renderer's
  removal of it at the next render.
- **Alternatives:** the script rendering the whole document, which leaves a statically rendered Preview empty; and
  labeling the blocks alone, which shows a loose text's stored text.

## A label waits out a composition in its block

*December 25, 2026 · Decided by the session building step 7 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md), on the step's independent review · Accepted · In force*

- **Decision:** while an input method composes, the rich text editor's canvas matches every block an edit touched but
  the one the composition is in, and keeps that block touched until the composition ends. The editor's commits go on
  during a composition.
- **Why:** drawing a label replaces the text nodes around it, and an input method composes into one of them, so a
  label drawn in that block breaks the composition. A plugin's answer and a refresh draw labels whenever they arrive,
  so the canvas's labels, not the editor's commits, decide where a composition holds them.
- **Alternatives:** holding the editor's commits during a composition, which a late answer or a refresh doesn't wait
  for; and skipping only the run holding the caret, which leaves the canvas guessing which nodes the input method
  holds, where the block is the unit the canvas matches.

## A label's stored text is held under a name each page load makes

*December 25, 2026 · Decided by the session building step 7 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md), on the step's independent review · Accepted · In force*

- **Decision:** the rich text editor's canvas and the Preview hold a label's stored text in a `data-forma-text-`
  attribute whose suffix is picked at random as the page loads their script. A span carrying any other attribute is
  the text it shows.
- **Why:** a document's markup comes from whoever wrote it. A fixed attribute would let it carry a span the canvas
  takes as a label, so the document would keep a stored text the reader never saw.
- **Alternatives:** stripping the attribute wherever markup enters the canvas, which every way in, a load, a paste, a
  drop and an undo, has to remember; and a set of the labels the canvas drew, which a copied label falls out of.

## A suggestion's labels are held before its list shows it

*December 25, 2026 · Decided by the session building step 7 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) · Accepted · In force*

- **Decision:** `FormaSuggestionList` takes `PrepareSuggestionsAsync`, which it awaits with the suggestions a search
  found before it shows them, once the search is still the latest. The rich text editor gives it a call that asks the
  label plugins in play for the labels of those suggestions' texts and holds them in the canvas, so an accepted
  suggestion is written labeled, with no round trip between the acceptance and the write.
- **Why:** [the design](proposals/suggestions-design.md#when-the-canvas-asks) has a suggestion labeled before it's written, and
  the acceptance is written in the browser beside its commits, as step 6's decision keeps it. Asking at acceptance
  would put a round trip to .NET between the two commits.
- **Alternatives:** a provider that wraps the plugins' providers and asks for the labels of what they find, which hides
  the labels' asks inside the search and can't tell whether its answer is still shown.

## The composer's editors commit an acceptance through the suggestions behavior

*December 25, 2026 · Decided by the session building step 6 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) · Accepted · In force*

- **Decision:** `TextSuggestionOptions.CommitsAcceptance` has the suggestions behavior dispatch `change` on the field
  before and after it writes an acceptance. The composer's plain text and rich text editors set it, and the text fields
  leave it off.
- **Why:** the composer's history records a step at each commit, and its editors commit on `change`. Dispatching it on
  each side of the write keeps the text typed before the acceptance as a step of its own, and the acceptance as the
  next, with both commits in the browser beside the write and no round trip to .NET between them.
- **Alternatives:** committing from .NET before and after the write, which lets an input arriving during the round trip
  fall between the two commits; and a commit member on the text source the behavior writes through, which gives every
  field a member only the composer's editors use.

## A search that never reached .NET closes its list

*December 25, 2026 · Decided by the session building step 5 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md), on the step's independent review, a departure the plan records · Accepted · In force*

- **Decision:** where the browser's report of a search fails, as it does while a Server circuit is down, and the search
  is still its session's latest, the browser ends the session and closes the list. The reader's next key in the
  stretch opens a new session, which searches once the pause passes.
- **Why:** nothing answers a search that never reached .NET, so its list otherwise stays open, busy or showing an
  older answer that can't be chosen, until the reader edits the stretch.
- **Alternatives:** sending each open session's latest search again as the circuit reconnects, which adds a resync path
  to the engine for a list the reader can reopen by typing.

## A field's suggestions read a stretch typed before they attached

*December 25, 2026 · Decided by the session building step 5 of [the suggestions plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md), a departure from [the suggestions design](proposals/suggestions-design.md#where-a-stretch-starts-and-ends) the plan records · Accepted · In force*

- **Decision:** the browser reads the stretch at the caret as a field's suggestions attach, where the field holds the
  focus and the registration is the field's first or replaces one whose list was open. A stretch typed before the
  field's scripts loaded then opens the list, as the field's edits take the text typed before they listened.
- **Why:** a page whose scripts load after the reader starts typing, as an interactive page can on a slow connection,
  otherwise opens no list until the next key, and a list kept open as its registration is replaced stays open.
- **Alternatives:** reading the stretch as every registration attaches to a field holding the focus, which opens a
  list the reader never typed for where a field made editable again holds its caret after an old stretch, since
  moving the caret alone never opens the list; and reading it after an input alone, as the design states, which leaves
  that page's list closed.

## The Android JDK's checksums are pinned in the repository

*December 25, 2026 · Decided by a session, as Adoptium took its API offline over a security incident · Accepted · In force*

- **Decision:**
  - `.config/android.json` pins the SHA-256 of the JDK's package for each platform, and
    `scripts/Install-Android.ps1` downloads the package from Adoptium's release on GitHub and refuses one whose SHA-256
    differs from the pin. The pins are those Adoptium publishes beside the release on GitHub. Each package they name
    carries a good signature from Adoptium's signing key, 3B04D753C9050D9A5D343F39843C48A565F8F04B, taken from
    keyserver.ubuntu.com, and the Windows package holds, file for file, the JDK this machine installed earlier through
    Adoptium's API, which checked it then.
  - a machine set up before the pins runs `./scripts/Install-Android.ps1 -Upgrade` once, which keeps its
    JDK and rewrites its record, since the record holds the declaration it was installed from.
- **Why:** the installer read both the package's address and its checksum from Adoptium's API, so the check was only
  as sound as that one service. When Adoptium took the API offline, every Android job in CI failed before it started
  its emulator.
- **Alternatives:** waiting for the API to return, which leaves the check resting on the service under investigation;
  reading the checksum from GitHub at install time, which still trusts one source for both; the runner's own JDK,
  which differs from the release every other machine installs; and leaving the pins out of the comparison with a
  machine's record, which would add code to the installer and the build for the one machine set up before them.

## A plugin's request leaves its dialog's Insert out

*December 25, 2026 · Decided by a session, answering a second host's request 67 · Accepted · In force*

- **Decision:** `ComposerInsertionRequest` takes `ShowConfirmAction`, true unless the plugin sets it, which the shell
  hands to `FormaDialog` as `DialogOptions.ShowConfirmAction`, so the dialog of a body whose pick is its
  confirmation offers Cancel alone. The lone action keeps the name Cancel, where a `FormaDialog` with no confirming
  action names it Close, since leaving an insertion dialog inserts nothing.
- **Why:** a body confirming on its own pick left the shell's Insert nothing to do but refuse, pressed with nothing
  picked. Whether the shell offers Insert is the shell's layout, as the room it gets is, which the request carries;
  the body carries what it says.
- **Alternatives:** a member of `IComposerInsertionDialog` the body declares, which every body would have to implement
  or inherit as a default for a setting about the shell; `DialogOptions` itself, which the extensibility package
  can't name, since it belongs to the components library built on it; and an options record for the shell's
  settings, which one more beside `Size` doesn't need.

## A CI job stops at a time limit, and a watchdog finds a stall

*December 24, 2026 · Decided by the maintainer, taking a session's proposal and changing it · Accepted · In force*

- **Decision:**
  - every job of Forma's workflows stops at 45 minutes, and the canary at 90. The longest job of the full
    gate took 24 minutes over its last 13 runs, and the canary up to 44. `release.yml` stays Dev-Workflows' release
    workflow template, which the release command holds it to. The limit is the backstop for the hours nothing watches.
  - finding a stall as it happens is a watchdog's job, which Forma's request 33 asks Dev-Workflows for: one
    for the machine, which every five minutes or so checks that each CI run, heavy run, background command and agent in
    flight is progressing. It tells the owner and the maintainer where one stopped, with what it was doing, and stops
    nothing itself. Forma's request 34 asks Dev-Workflows for a rule that a run caches what it downloads, keyed by what
    pins it, as the WebKit system packages a Linux browser job installs.
- **Why:** a Linux browser job of an integration run stalled an hour in its WebKit package downloads, at a few
  kilobytes a second, and nothing failed it. GitHub stops a job at six hours unless a workflow sets less, and the CI
  watcher reads only a run that failed or didn't start. The job's log, which says where it stopped, could be read only
  once the run was cancelled.
- **Alternatives:** a time limit alone, which ends a stall without saying where it stopped; and a watchdog checking
  every 45 minutes.

## Three composer fixes wait for `1.0.0-rc.5`

*December 24, 2026 · Decided by the maintainer, taking a session's recommendation, for `1.0.0-rc.4` · Accepted · Superseded in part on December 25, 2026, by [`1.0.0-rc.5` ships without the text field driver and the three composer fixes](#100-rc5-ships-without-the-text-field-driver-and-the-three-composer-fixes): the release that carries them*

- **Decision:** `1.0.0-rc.4` ships without three composer fixes, which `1.0.0-rc.5` carries, as
  [the features status](https://github.com/FormaUI/Forma/blob/4fce24766f6bc1621564901d90331de91bdc8568/docs/features-status.md#the-composers-later-phases) lists them:
  - an asynchronous host's answer to an undo or a redo;
  - a refused change's selections carried into the host's next bind;
  - the markup a paste or a drop brings, which the registered policy doesn't reach before the canvas takes it.

  The browser's sanitizer goes on parsing markup in the page, though some versions of Chromium report an inline
  handler it drops as a violation of the page's `script-src-attr`, as
  [the security design](proposals/security-design.md#a-content-security-policy) states.
- **Why:** each was already in `1.0.0-rc.3`, and none lets a document run script or reach what it shouldn't. The
  first two need the composer to know when the host's handler completes, a change to how it takes a host's answer,
  and the third reaches every paste and drop, so each takes a design and a review of its own rather than holding the
  release. The Chromium reports come from a parse that runs nothing.
- **Alternatives:** holding `1.0.0-rc.4` for the three fixes; and parsing a transfer's markup away from the page, in a
  document of its own, to spare a host those reports.

## The composer's canvas and preview hold what their document positions

*December 24, 2026 · Decided by a session, for `1.0.0-rc.4`, under the maintainer's standing word that a fix found before a release ships in it · Accepted · In force*

- **Decision:** the rich text canvas and the composer's preview contain their document's layout and paint, as
  `FormaFileViewer` contains a converted page, so an element the document positions draws inside the surface. The
  rule is in [the composer's design](proposals/composer-design.md#6-security) and
  [the security design](proposals/security-design.md#what-forma-writes-into-a-page).
- **Why:** the browser's sanitizer keeps every declaration that fetches nothing, so a paste or a drop from another
  page put an element fixed to the window, above everything, into the canvas, where it covered the host's page. The
  registered sanitizer drops positioning declarations from the committed document under the default policy, but the
  canvas holds what it was given until it is rewritten, a host's policy may keep those declarations in what the
  preview shows, and the browser's sanitizer and the default policy keep a document's classes, which the host's
  stylesheet can position.
- **Alternatives:** dropping positioning declarations in the browser's sanitizer, which leaves what the preview shows to
  a host's policy and positioning by a class to the host's stylesheet, and gives that sanitizer, whose rule is to drop
  what fetches an address or runs an expression, a list of properties to keep besides.

## A bind of the document before the composer's change undoes the change, which waits on for its answer

*December 24, 2026 · Decided by a session, from an independent review of the answer rule in the next entry, for `1.0.0-rc.4` · Accepted · Superseded in part on December 25, 2026, by [The composer takes the host's answer once the host's handler completes](#the-composer-takes-the-hosts-answer-once-the-hosts-handler-completes): the change that waits on*

- **Decision:** where the document a host binds after the composer's change is the one the composer held before it, the
  change is undone, the state below standing as an undo of the change shows it with nothing left to redo, and the
  change waits on: the next other document the host binds before the composer's next change, undo or redo takes the
  change's place as an answer does. The answer rule takes for granted that a host renders the composer once the change
  reaches it, and the design states that a host whose handler renders nothing has its next bind taken as its answer.
  The design is in [the suggestions design](proposals/suggestions-design.md#history).
- **Why:** a host whose handler completes after its render, as an asynchronous one does, binds the document before the
  change first. The answer rule took that as the answer, so once the real answer came the session's first change had
  nothing to undo. A host refusing a change binds that same document, which merged into the state below and overwrote
  the caret an undo of that state puts back.
- **Alternatives:** telling a late answer from a refusal by the document's reference, since a host ignoring the change
  binds back the reference it held as well; and keeping the refused change to redo, which brings back a change the host
  refused.

## A host's answer to the composer's change takes that change's place in its history

*December 24, 2026 · Decided by the maintainer, approving a session's proposal, for `1.0.0-rc.4` · Accepted · Superseded in part on December 25, 2026, by [The composer takes the host's answer once the host's handler completes](#the-composer-takes-the-hosts-answer-once-the-hosts-handler-completes): the first document the host binds as the answer*

- **Decision:** the first document a host binds after the composer raised a change of its own answers that change. An
  answer other than the change's document, as a host normalizing what it takes binds, replaces the state the change
  recorded, keeping that state's selections, so an undo of the change takes one step and a redo comes back to the
  host's document. The design is in [the suggestions design](proposals/suggestions-design.md#history).
- **Why:** under a host that normalizes each document it takes, each change left a bound document the history held no
  state of, which the next record made a state of its own, so every change took two Undos. A host that binds the
  composer renders it again once the change reaches it, so its first bind after the change is its answer.
- **Alternatives:** releasing `1.0.0-rc.4` with two Undos to each change under such a host, and building the rule after
  it; and, *by the session*, telling the answer by how soon it arrives, which a host's asynchronous handler outlasts.

## An Undo's restore takes the focus where the reader moved it in the meantime

*December 24, 2026 · Decided by the maintainer, accepting what a session found, for `1.0.0-rc.4` · Accepted · In force*

- **Decision:** an Undo or a Redo that restores a state with a selection gives its editor the focus as the restore
  lands, also where the reader moved the focus elsewhere between pressing the command and the restore landing.
- **Why:** the restore lands a render's length after the command, a window the reader rarely moves the focus in, and
  a toolbar command gives its editor the focus the same way.
- **Alternatives:** watching where the focus goes after the command, to leave it there, which adds a focus watch to
  every restore for so short a window.

## The rich text canvas tells its own drag by its start and keeps what it moves as it was

*December 24, 2026 · Decided by a session, from a browser check that drags text within the canvas, for `1.0.0-rc.4` · Accepted · In force*

- **Decision:**
  - the rich text canvas takes a drag that starts in it as its own until that drag ends, and writes nothing
    into the drag's data, much as
    [the drop zone tells the page's own drag](#a-page-drag-the-drop-lost-its-token-for-is-told-by-its-start). It hears
    the drag's start and end at the document, and the end at the node the drag left from too, and a drag that starts
    anywhere else ends any drag of its own before it. A drag whose start a listener cancelled is none of its own. The
    drop of its own drag is the browser's move. Every other drop carrying content, one from another composer's canvas
    among them, is the canvas's to put in through its sanitizer, so a drag from one composer's canvas into another's
    copies the text.
  - where the move put text into the canvas, the canvas takes out of the styled elements the moved text
    holds, as the drag ends, each declaration that changes nothing the text shows, then a style left empty and a span
    left bare. An element whose style is the one it held as the drag started stays as it is, and so does a property the
    dragged text or the elements around it declared inline. WebKit selects the text it moved only as the drag ends.
- **Why:** WebKit doesn't drop a drag within the canvas that carries a data kind of the page's own, so a marker left
  the drag moving nothing there. A move that takes the node a drag left from out of the canvas ends the drag at the
  canvas, never at that node, and a drag taken as the canvas's own past its end would leave the next drop from outside
  to the browser; a cancelled start starts no drag, which never ends. Both engines give the text they move the styles
  the canvas's own rule declares, Chrome its `background: transparent` and WebKit its `font-family` and `font-size`,
  which it can't match while they're tokens. They wrap part of a mark in a span, and write the styles on a mark they
  move whole. The document kept them, and the selection state the toolbar shows reads an element's background and
  font. An author's own declaration can match what the text would show without it, and it still holds where the host
  renders the document, as it does on the element the text is dropped into.
- **Alternatives:** the canvas making the move itself, which takes over the selection, image and block handling the
  browser's move does; giving the canvas's typography to the element around it, which the selection bar, the gutter
  and the dialogs would inherit too; taking the transparent background out of the canvas's rule, which fixes Chrome
  alone; a drag one composer's canvas starts counting as every canvas's own, which keeps a move between two composers
  for state the canvases share; and ending the canvas's own drag at the first drop the document hears, for a drag's end
  a host stops before the document, since that drop can't be told from the drag's own.

## A check box no label encloses takes a finger's press around it

*December 24, 2026 · Decided by a session, from measuring every Showcase page under a touch screen for `1.0.0-rc.4` · Accepted · In force*

- **Decision:**
  - under a coarse pointer, a `FormaCheckBox` no label encloses takes a press anywhere in a square a touch
    target wide around its box. The box's own `::before` is that square, drawn unseen and taking no room. A box a label
    encloses, the check box's own or a host's, as the data view's are, takes its presses from that label, and has no
    square.
  - a control standing closer to the box than the square's edge, 10 pixels, gives the box the presses
    that land in the overlap, so a host keeps that room beside a bare box, as a table cell's padding does.
- **Why:** a bare box is the root a host places, with no element of its own around it. Padding the box would enlarge
  the box a reader sees, and a wrapper would have to be a label for a press on it to reach the box.
- **Alternatives:** the check box drawing a label around a bare box, which would nest a label inside each of the data
  view's target labels; and leaving a bare box's target to its host.

## A document the host binds is a state of the composer's history

*December 24, 2026 · Decided by the session, for `1.0.0-rc.4` · Accepted · In force*

- **Decision:**
  - a document the host bound since the history's last state becomes a state of its own before the next
    state is recorded, whether that state is typing, an editor switch or an insertion. Every record goes through one
    place that applies this. Documents are compared by format, content and attachments, the attachments item by item,
    so a host binding back a copy of the document the composer raised adds no state. The design is in
    [the suggestions design](proposals/suggestions-design.md#history).
  - the rule applies before an Undo and a Redo too, so an Undo right after the host bound a document goes
    back to the state the host's document replaced, and a Redo comes back to the host's document. The toolbar offers
    that Undo once such a document stands, and no Redo, since recording the host's document drops what was undone. A
    composer whose history holds a single state, as it does before it has recorded anything, takes a bound document as
    that state, so a host loading its document after the first render adds no undo step. `ComposerHistory`
    compares documents the same way, so a record of a document equal to the top state's replaces that state on every
    path, a canvas commit whose sanitized content is unchanged among them; the comparison is internal to
    `Forma.Framework.Composer`, which `Forma.Blazor.Composer` sees, and `ComposerDocument`'s own equality stays as it
    is. The design is in [the suggestions design](proposals/suggestions-design.md#history). *By the session, December 24, 2026.*
- **Why:**
  - an undo of typing after the host bound a document went back past that document to the one before. The
    approved design already records the host's document as a state for an insertion, and one rule should cover every
    record. An undo step that changes nothing is a defect of its own, so an equal copy adds none, and
    `ComposerDocument`'s own equality compares its attachments by reference.
  - an Undo right after a bind went back past the host's document, and a Redo then lost it. A host loading its
    document once the composer has rendered would otherwise leave an undo step back to the empty document.
- **Alternatives:** clearing the history as the host binds a document, since the approved design already records the
  host's document as a state for an insertion, and one rule should cover every record; and recording the host's
  document as it's bound, which makes each of several binds in a row a step of its own, *by the session, December 24,
  2026*.
- **Review:** approved by the maintainer the same day.

## One type for a range of text, after `1.0.0-rc.4`

*December 23, 2026 · Decided by the maintainer, from a review of the text edits' caret · Accepted · In force*

- **Decision:** `Forma.Framework.Browser`'s two public records for a range of text, `TextSelection`, which the selection
  watch uses, and `TextRange`, which a selection read and `TextChange.Selection` use, become one type in a change of
  its own after `1.0.0-rc.4`.
- **Why:** one concept keeps one name. Merging them breaks contracts that hosts' text fields reach, and `1.0.0-rc.4`
  carries a host's findings alone.
- **Alternatives:** merging them in `1.0.0-rc.4`.
## A busy dialog takes no dismissal

*December 23, 2026 · Decided by the maintainer, approving a session's proposal from a review of the dialog focus handoff for `1.0.0-rc.4`, for that release · Accepted · In force*

- **Decision:** `FormaDialog` takes `Busy`, and while it's set the dialog takes no dismissal: Escape, its close button,
  its cancel action and a click on its scrim. Its owner still closes it. The composer and the rich text editor set it
  while an insertion they already hold runs. Once the editor takes the insertion, the dialog closes onto the editor.
  Once it's refused, the dialog follows the rule for a refusal: a plugin's dialog stays open with the composer's
  refusal, and the rich text editor's own closes onto its opener.
- **Why:** a cancel pressed while an insertion ran closed the dialog onto the button that opened it, and the editor
  took the focus back a round trip later, though the insertion landed.
- **Alternatives:** a dialog ignoring every dismissal while its confirmation runs, which would stop a plugin body's slow
  confirmation from being cancelled; and leaving the race in `1.0.0-rc.4`.
- **Supersedes:** in part, [The editor that takes a dialog's insertion takes the focus](#the-editor-that-takes-a-dialogs-insertion-takes-the-focus): its rule for the rich text editor's own dialog.

## The text edits carry the caret

*December 23, 2026 · Decided by the maintainer, approving a session's proposal from a host's pre-test of `1.0.0-rc.4`, for that release · Accepted · In force*

- **Decision:**
  - each edit a text source commits carries the caret it left, as offsets in the text the source counts,
    through the edits' browser interop and the public `TextChange`. The rich text editor records that caret with each
    state typing commits, so Undo and Redo put it back and give the canvas the focus, as they do for a state a command
    recorded. The design is in [the DOM watcher and engine design](proposals/dom-watcher-engine-design.md).
  - every edit a text source sends carries the caret it left, an edit sent as it is typed and a commit
    alike, and the rich text editor records that caret with each state the canvas commits, a state a toolbar command
    made in the canvas among them, so Undo and Redo of any of them put the caret back and give the canvas the focus.
    This supersedes the wording above where it's wider. *By the session, December 23, 2026, to match the build.*
  - a commit also carries the caret the source held as the commit's first edit began, which Undo puts back,
    so Undo puts the caret where the undone typing was. A state records the caret as it stood when the state was
    committed, which is what Redo puts back. *By the maintainer, December 23, 2026. Worded by the session, December 24,
    2026, to match the build.*
  - each state of the composer's history keeps the caret its change began at apart from the one it left, as
    `ComposerHistoryState.PreviousSelection`, and an undo answers the state below with it, so a redo back to that state
    still puts back the caret as it stood when that state was committed, which recording the caret its change began at
    on the state below lost. The design is in [the suggestions design](proposals/suggestions-design.md#history). *By the session,
    December 23, 2026. Approved by the maintainer, December 24, 2026, with
    `IComposerHistory.Record(document, selection, previousSelection)`.*
- **Why:** a state the canvas's typing committed recorded no selection, so a toolbar Undo or Redo of typing could put
  neither the caret nor the focus back, as the host found. The canvas alone knows its caret as it commits, and an edit
  carrying it can't be overtaken by a later one.
- **Alternatives:** the canvas reporting its caret on a channel of its own before each commit, which a long edit's
  streamed transfer can arrive behind; and releasing `1.0.0-rc.4` with typed states recording no caret; Undo putting
  back the caret the state below recorded, which is where the previous typing ended, a place the writer may have left;
  and Redo putting the caret where the redone typing ended once an arrow key moved it in the commit's pause, since
  telling that move from a script's change after the last input, as Bold, a list or a paste makes, needs the canvas to
  report its script changes, *by the maintainer, December 24, 2026*.

## A closing dialog hands the focus to the element its owner names

*December 23, 2026 · Decided by the maintainer, approving a session's proposal from a review of the fix for a host's pre-test of `1.0.0-rc.4`, for that release · Accepted · In force*

- **Decision:** an owner closing a dialog, or taking it away, can name the element that takes the focus as it goes, and
  the dialog's script hands the focus to that element in the same step, in place of the element that held the focus
  as it opened. The composer names its editor once the editor takes a dialog's insertion.
- **Why:** in Interactive Server, the editor's own call for the focus reaches the browser a round trip after the
  dialog goes, and the dialog's script hands the focus back to its opener on the next frame. The toolbar button that
  opened the dialog held the focus for that round trip, so a screen reader could announce it and a space typed then
  pressed it again.
- **Alternatives:** recording it as a gap of Interactive Server alone, to be built after `1.0.0-rc.4`.

## The editor that takes a dialog's insertion takes the focus

*December 23, 2026 · Decided by the maintainer, approving a session's proposal from a host's pre-test of `1.0.0-rc.4` · Accepted · Superseded in part on December 23, 2026, by [A busy dialog takes no dismissal](#a-busy-dialog-takes-no-dismissal): its rule for the rich text editor's own dialog*

- **Decision:** once the editor takes the insertion a dialog confirmed, a plugin's dialog's or the rich text editor's
  own, that editor takes the focus, with its selection where the insertion left it. A cancel returns the focus to what
  opened the dialog. A plugin's dialog whose insertion the editor refused stays open with the composer's refusal, the
  focus in it. The rich text editor's own dialog closes as the canvas tries its insertion, so one the canvas refused
  hands the focus back to what opened it. The rule is in
  [Confirming and cancelling](proposals/suggestions-design.md#confirming-and-cancelling). It replaces the approved
  composer design's rule that the dialog's shell closes as a dialog does, handing the focus back to what opened it.
- **Why:** a writer who chose a piece of text to insert goes on typing after it. With the focus back on the toolbar
  button that opened the dialog, the next keystroke went to the button, and a space pressed it again, as the host
  found walking the candidate.
- **Alternatives:** returning the focus to the opener after a confirmation too, as the APG dialog pattern does by
  default, which suits a dialog whose result isn't where the reader works next.
## Suggestions are listed under their source's heading

*December 23, 2026 · Decided by the maintainer, amending the suggestions design before its contracts landed; the member's name, the one row for a text, the order and the separator by the session building it · Accepted · In force*

- **Decision:**
  - a provider can give the title the list shows over its suggestions, and a suggestion a title of its own.
    The list shows each group under its heading, with every label and description aligned in two columns across the
    whole list, as [The list's rows](proposals/suggestions-design.md#the-lists-rows) sets out.
  - the title is `Group` on both, `ISuggestionProvider.Group` and `Suggestion.Group`, and is never empty or
    white space.
  - the same text from two providers stays one row, in the first provider's group. The list keeps the
    merged order, repeating a group's heading where the group comes back, and a separator sets a suggestion of no group
    apart from a group before it.
- **Why:** where several providers answer, the reader sees where each suggestion comes from, and aligned columns let
  them scan the labels and the descriptions apart. One name keeps one concept. The document holds an accepted
  suggestion's text alone, so two rows writing the same text would be a choice that changes nothing; a host whose
  sources share a text gives each its own, such as `@team:design` beside `@member:design`. The merged order is the
  order each provider chose.
- **Alternatives:**
  - `ISuggestionProvider.Title`. A composer plugin that is also a provider already has a `Title`, an English
    localization key, which would become an unlocalized heading.
  - A row for each provider that gives the same text, for the reason above.
  - Gathering a group's suggestions together, which would reorder what the providers gave.
  - Showing headings only where the list holds more than one group, a rule the host's choice of a group already
    makes.

## A host makes its suggestions distinct to the reader

*December 23, 2026 · Decided by the maintainer, amending the suggestions design before its contracts landed · Accepted · In force*

- **Decision:** each suggestion shows its label and description as its provider gives them, and suggestions are never
  merged by label. Making each one distinct to the reader is the host's: its provider gives two that share a label
  descriptions of their own, such as each member's unique username. The same text from two providers stays one
  suggestion, as [Several providers](proposals/suggestions-design.md#several-providers) states.
- **Why:** a provider's suggestions refer to what the host keeps unique, such as a username, so the host knows how to
  tell two apart, and a rule of Forma's can only guess.
- **Alternatives:** the approved design's rule, which gave each suggestion sharing a label and a description its text
  as its description. It still left two rows alike where one suggestion's description was another's text, and making
  it certain would take repeated passes for a case only a provider written that way meets.

## Leftovers are removed from the first listing on

*December 23, 2026 · Decided by the maintainer, approving a session's proposal, the project's first run of Dev-Workflows `1.0.0-rc.4`'s `Remove-Leftover` · Accepted · In force*

- **Decision:**
  - `Remove-Leftover` runs in this repository without `-WhatIf`. Its first listing with `-WhatIf` named 625
    leftover items, 16 of them sensitive, 24 merged branches and the idle worktrees `hosts`, `perf` and `signals`, with
    no fault, and the maintainer approved it.
  - the worktree slots `landing` and `gate-dev` are locked, beside `gate`, and `integrate` isn't.
  - the VS Code workspace lives in `.sandbox/workspace`, a kept folder, and `.sandbox/session-reclaim` keeps
    its scripts alone, marked kept.
- **Why:** every listed item is a finished task's, untouched for the window, and holds nothing unsaved. Sessions reuse
  `landing` and `gate-dev`, so their builds stay incremental, and `integrate`'s branch has landed. A loose file can't
  hold a `.keep`, so the workspace moved into a folder that does, and the reclaim's copy of a session's original
  transcript took 2.1 GB nothing needs once the rewritten session opens.
- **Alternatives:** keeping `session-reclaim` whole, which keeps a session's whole transcript on disk for no task.

## Every pack validates each package against a baseline or declares it has none

*December 23, 2026 · Decided by a session, taking as the package versions plan's step 11 the safeguard Dev-Workflows `1.0.0-rc.4` sets out for Forma's request to it, its request 24, which the maintainer approved · Accepted · In force*

- **Decision:**
  - every pack compares each package with its own previous version where that version is a release
    candidate or a stable release, through the file `Write-PackageBaselineFile` writes, as
    [the repository document](repository-structure.md#branches-and-releases) sets out. A release's pack reads the
    versions from its pack job's decisions. Every other pack, a CI check's or one on a machine, reads them from the
    latest release at or below the product version, which is the product version's own once it's released.
  - the file declares that every other package has no baseline: one the release manifest gives no such
    version, one new since that release among them, and in a release's pack one the release carries forward. A baseline
    that is a release candidate or a stable release whose GitHub release holds no release manifest is refused.
  - `Directory.Build.targets` fails a pack that names no baseline and declares none, unless it's the
    comparison pass's, and permits unnecessary suppressions in those two alone, as
    [Dev-Workflows' packages document](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/docs/packages.md#validating-from-the-first-release-candidate)
    sets out.
  - the Linux tier's host writes the file, and its container's pack reads it, mounted read-only.
  - the theme's MAUI part, packed for one platform, leaves the baseline's target for the other platform out
    of validation, and validates the target it builds.
  - `scripts/Test-PackageValidation.ps1` proves each behavior of the SDK's validator these rest on with real
    packs, and the full gate's package validation job runs it on every run.
  - a pack that only builds packages to build against, as a consumer packing Forma from source into a local
    feed does, turns validation off with the SDK's `-p:EnablePackageValidation=false`, and needs no baseline.
- **Why:**
  - a pack without a baseline passed a break and an obsolete suppression alike, so either reached the release's
    pack before anything failed. With a baseline in every pack, a break fails the first check that packs it, and a
    missing baseline fails rather than passing as none.
  - a released product version is its own latest release, and a pack of it compares each package with what that
    release published. A baseline whose manifest can't be read would compare nothing, and pass every break.
  - a pack of the theme's MAUI part for one platform builds that platform's target alone, so it can't validate
    the other's.
  - the SDK's package validation decides what a pack passes, so its behaviors are proven by packing, and a later
    SDK that changes one fails the gate rather than a release.
  - a consumer's pack publishes nothing, so validating it checks nothing a release relies on, and it needs
    neither the tooling nor a token to read a release manifest. The Linux tier's container needs neither for the same
    reason.
- **Alternatives:**
  - keeping the permit for every pack outside a release, which hides a break until the release;
  - a consumer's pack declaring `PackageHasNoBaseline`, which says no release candidate or stable release published
    the package, and so would be false of every package a release published;
  - naming each package without a baseline one by one, from the solution's packable projects, which adds a list to
    keep in step with the solution and declares nothing the file's last group doesn't: the release manifest lists every
    package its release holds, so one it doesn't list is new since, and one it lists at an earlier stage has no
    validated baseline;
  - comparing a package a release carries forward with the version it's carried at, which its pack rebuilds at that
    same version and doesn't publish;
  - the Linux tier's container reading the latest release itself, which would take the tooling and a token into it;
  - the proofs kept as a by-hand run, which a later SDK could change without any check failing.
- **Supersedes:** in part, [Forma's contract changes before `1.0.0` wherever a better design calls for it](#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it): its permit for a pack with no previous version.

## Suggestions, labeled text and text insertion are built as their design states

*December 22, 2026 · Decided by the maintainer, approving a session's proposal with the maintainer's own amendments, for a host's requests 59 and 60 · Accepted · In force*

- **Decision:** [the suggestions design](proposals/suggestions-design.md) states the area, and
  [its implementation plan](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) the order it is built in, text insertion and dialog
  cancellation first, releasable alone. In particular:
  - the list part stays internal;
  - the contract is its own assembly, `Forma.Framework.Suggestions`, independent of Blazor, ASP.NET Core and the
    composer, so one provider serves a text box, a text area and the composer's editors with no adapter;
  - a labeled text's pattern is an ECMAScript source, the browser's `RegExp` authoritative, from trusted host
    configuration, matched only where an edit reached;
  - an accepted suggestion writes its text with nothing added, white space ends the search, and the plain text editor
    takes suggestions and text insertion as the rich text canvas does;
  - each session is identified by its surface, revisions, trigger and range, the browser checks a replacement just
    before writing it, and a stale answer or insertion never acts;
  - the browser owns the stretch, the pause, the caret, the active option and writing a replacement, and C# owns the
    providers, the models, localization and the document, so no key the list acts on makes a round-trip;
  - Tab keeps its focus navigation, no option is active until an arrow makes one so, the first Escape is the list's,
    and IME composition takes precedence;
  - the anchored popover measures against the visual viewport as a fix of its own;
  - `ComposerInputTrigger` stays separate, its missing editor integration recorded in the features status;
  - no `execCommand` and no second undo stack for a text field, while the composer records an accepted suggestion and
    a text insertion as one operation each, undo restoring the text and selection before it;
  - three breaks under [Forma's contract changes before `1.0.0`](#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it),
    as [the composer design's decisions](proposals/composer-design.md#10-decisions) C24 to C26 state them:
    `IComposerDialogInteraction.CancelAsync` has no default, on the maintainer's word;
    `RichTextEditorPlugin.JoinInsertions` takes a `ComposerInsertion`, on the maintainer's word that it may where
    that is cleaner; and `IComposerHistory.Undo` and `Redo` answer the selection with the document.
- **Why:** a host's text fields and composer need the same suggestions, and a stale answer that wrote over the
  reader's later typing would make them unsafe to offer at all.
- **Alternatives:** a public list component; a .NET `Regex` over the serialized markup, which matches inside attributes;
  a space appended after a suggestion; Tab accepting a suggestion; the first option active as the list opens; a
  round-trip for each arrow key; a `CancelAsync` default throwing `NotSupportedException`; a second insertion delegate
  for `TextInsertion`; and a second history for selections beside the documents'.

## Forma's contract changes before `1.0.0` wherever a better design calls for it

*December 22, 2026 · Decided by the maintainer · Accepted · Superseded in part on December 23, 2026, by [Every pack validates each package against a baseline or declares it has none](#every-pack-validates-each-package-against-a-baseline-or-declares-it-has-none): its permit for a pack with no previous version*

- **Decision:**
  - until `1.0.0`, Forma puts correctness, consistency, maintainability and the quality of its public API
    before compatibility. A release before `1.0.0`, a release candidate among them, may break what the release before it
    allowed wherever the break makes a better design and its justification is clear. Where correctness and compatibility
    conflict, correctness wins. Forma keeps no inferior abstraction, unnecessary overload, meaningless default
    implementation or compatibility layer for compatibility's sake. Each break:
    - is listed in the changelog entry of the release that carries it, with what changed, why, and how to migrate, with
      examples;
    - updates the design documents, READMEs, examples and tests it makes false;
    - is verified against each consumer it reaches, which pre-tests the candidate that carries it.

    The compatibility guarantee begins at `1.0.0`. From then on, Semantic Versioning applies: a patch fixes, a minor
    release adds compatibly, and only a major release breaks.
    [Dev-Workflows' `1.0.0-rc.3` stages](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.3/docs/versions.md#stages)
    freeze a release candidate's contract. Its `1.0.0-rc.4` answers its request 22, which lets a release candidate
    break on the maintainer's recorded decision, and Forma's request to it, its request 24, which lets a project's
    maintainer record once that its release candidates before the first stable release take deliberate breaks, as
    [A standing decision before the first stable release](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.4/docs/versions.md#a-standing-decision-before-the-first-stable-release)
    sets out. This decision is that record, so it is each break's explicit decision, and a break
    needs no entry of its own. The changelog line, the documents it updates and its review still record each break.
  - **Package validation keeps every break a reviewed one:** a release's pack still compares each package with its
    previous release candidate or stable version, so a break the validator finds fails the pack. A deliberate break
    passes through the package project's `CompatibilitySuppressions.xml`, committed with the change and its changelog
    line, and any other break still fails. Once the release carrying a break is the baseline, its suppression is
    unnecessary, which fails the pack too, so the first change landed after that release removes the file. A pack with
    no previous version to compare against, as every run's but a release's is, permits a suppression it can't use. The
    validator doesn't find every break, such as an interface member losing its default implementation, or a change of
    behavior, so the changelog and the change's review remain the record of what breaks.
- **Why:** before `1.0.0`, a better design costs each consumer one migration, while an inferior one costs every
  consumer from `1.0.0` until `2.0.0`.
- **Alternatives:** protecting the contract from `1.0.0-rc.1`, as the decision this supersedes did, which keeps an
  inferior design until `2.0.0`; and turning package validation off until `1.0.0`, which lets an accidental break
  through.
- **Supersedes:** in part, [Forma's release candidates add compatibly](#formas-release-candidates-add-compatibly): what it protects.
- **Supersedes:** in part, [Package validation compares a package with its previous release candidate or stable version](#package-validation-compares-a-package-with-its-previous-release-candidate-or-stable-version): its reason.

## A toast stands above a modal dialog and outside its boundary

*December 22, 2026 · Decided by the maintainer, approving for `1.0.0-rc.3` the toast container a host's request 58 asked for · Accepted · In force*

- **Decision:** `FormaToastContainer` stands in the browser's top layer, shown there again as each toast arrives, so a
  toast raised while a modal dialog is open shows above it. The dialog keeps its interaction boundary: the toast stays
  inert, out of reach of the keyboard, the pointer and a screen reader, until the dialog closes. An operation that
  leaves its dialog open reports its result inside the dialog. A toast with a duration can leave before the dialog
  closes, so a host never makes such a toast the only means of feedback that matters, as
  [the feedback README](../src/Framework/Forma.Framework.Feedback/README.md#toasts) says.
- **Why:** a modal dialog holds the reader's attention and input inside it, so what an action taken in it did belongs
  there, where the reader looks and where assistive technology reaches.
- **Alternatives:** drawing the toasts inside the topmost modal dialog, which would make them reachable while it is
  open but would breach the dialog's boundary.

## Forma's release candidates add compatibly

*December 22, 2026 · Decided by the maintainer, revising Dev-Workflows' release candidate stage across all his projects, as Forma's request to Dev-Workflows carries, filed there as its request 22 and answered in its `1.0.0-rc.4` · Accepted · Superseded in part on December 22, 2026, by [Forma's contract changes before `1.0.0` wherever a better design calls for it](#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it): what it protects*

- **Decision:** from `1.0.0-rc.1` on, Forma's existing public contract is protected: until `2.0.0`, a release keeps its
  public APIs, documented behavior and guarantees.

  | Change | Preview | Release candidate | Stable patch | Stable minor |
  | --- | :---: | :---: | :---: | :---: |
  | Compatible fixes | ✅ | ✅ | ✅ | ✅ |
  | New components | ✅ | ✅ | ❌ | ✅ |
  | New compatible APIs | ✅ | ✅ | ❌ | ✅ |
  | New optional parameters | ✅ | ✅ | ❌ | ✅ |
  | Breaking existing behavior | ✅ | ❌ | ❌ | ❌ |
  | Removing existing APIs | ✅ | ❌ | ❌ | ❌ |

  An addition is held to the same guarantees from the release candidate that introduces it, and `1.0.0` introduces no
  capability a release candidate hasn't carried. After `1.0.0`, Semantic Versioning applies: a patch fixes, a minor
  release adds compatibly, and only a major release breaks. `FormaAuthorizeRouteView` lands on `dev` and ships in
  `1.0.0-rc.3`, holding to these guarantees. The hold on every other new component stands.
- **Why:** a preview differs from a release candidate in that it may break, with migration guidance, and a release
  candidate never does. An addition a consumer needs, such as the route view a host's request 56 asks for, then ships
  in a release candidate, rather than waiting through the stable release for the next minor one.
- **Alternatives:** a release candidate taking compatible fixes alone, as Dev-Workflows' stage stated until this
  decision; and an exception for Forma alone, which would give a release candidate another meaning in Forma than in
  the maintainer's other projects.
- **Supersedes:** in part, [Forma's next release is its first release candidate, `1.0.0-rc.1`](#formas-next-release-is-its-first-release-candidate-100-rc1): what its contract allows.
- **Supersedes:** in part, [The authorize route view is built as its design states](#the-authorize-route-view-is-built-as-its-design-states): its release.
- **Supersedes:** in part, [The authorize route view is built now, on a branch of its own until `1.0.0` is released](#the-authorize-route-view-is-built-now-on-a-branch-of-its-own-until-100-is-released): its placement.

## The authorize route view is built now, on a branch of its own until `1.0.0` is released

*December 22, 2026 · Decided by the maintainer, lifting the hold on new components for `FormaAuthorizeRouteView` alone, with its placement a session's, under the rules for branches and versions · Accepted · Superseded in part on December 22, 2026, by [Forma's release candidates add compatibly](#formas-release-candidates-add-compatibly): its placement*

- **Decision:** `FormaAuthorizeRouteView` is built now, as [its design](proposals/authorize-route-view-design.md) states, on the
  branch `feature/authorize-route-view`. The branch lands on `dev` once `1.0.0` is released, and the component opens
  `1.1.0`. Every other component stays held.
- **Why:** every release comes from `dev`'s history, as Dev-Workflows' rule for stabilizing a candidate sets out, and
  `1.0.0-rc.1` froze the contract, so a release candidate and `1.0.0` take compatible fixes alone. A new public
  component on `dev` before `1.0.0` would leave no release that could carry it.
- **Alternatives:** landing it on `dev` now, which would hold every compatible fix behind it until `1.1.0`; and waiting
  to start until `1.0.0` is released, which would leave the work idle.
- **Supersedes:** in part, [No new component starts for now](#no-new-component-starts-for-now): for `FormaAuthorizeRouteView` alone.

## The authorize route view is built as its design states

*December 22, 2026 · Decided by the maintainer, approving a session's proposal with the amendments of a review and three clarifications of his own, for `1.1.0` · Accepted · Superseded in part on December 22, 2026, by [Forma's release candidates add compatibly](#formas-release-candidates-add-compatibly): its release · Superseded in part on December 29, 2026, by [An authorize route view keeps its page for the same person](#an-authorize-route-view-keeps-its-page-for-the-same-person): what changes the authentication context*

- **Decision:** `FormaAuthorizeRouteView`, in `Forma.Blazor.Authorization`, is built as
  [the authorize route view design](proposals/authorize-route-view-design.md) states, as the first component of `1.1.0`, once
  the hold on new components is lifted. It admits a page exactly as Blazor's `AuthorizeRouteView` does, the fallback
  policy and `IAuthorizationRequirementData` included, cascades the authentication state as it does, keeps the displayed
  page and its layout while a later move is authorized within the same authentication context, and withdraws what was
  admitted at once when that context changes, carrying no component instance across identities.
- **Why:** a host's request 56 asks for it, and every host whose layout holds state meets the rebuild once a page's
  policy waits. A drop-in replacement that answers exactly as Blazor does weakens nothing a host relies on.
- **Alternatives:** the session's proposal to admit a page without its fallback policy, which would have made it more
  permissive than `AuthorizeRouteView`; and throwing where no authentication state cascades, which `AuthorizeRouteView`
  supplies itself.

## A control not yet ready keeps its focus

*December 22, 2026 · Decided by the maintainer, approving a session's proposal, for `1.0.0-rc.2` · Accepted · In force*

- **Decision:** a control whose press, key or edit a script carries, while its attach hasn't yet answered in an
  interactive render, is unavailable the way a button disabled with a reason is: it keeps its focus, carries
  `aria-disabled`, is drawn disabled and ignores its presses and keys, where it carried the `disabled` attribute. A
  focus a host or a reader gives it at any time then lands on it, and an input's `FocusAsync` asks the control at once.
  [The component foundations design](proposals/component-foundations-design.md) states the rule. A static render still draws such
  a control disabled.
- **Why:** a disabled control takes no focus, so a host that focused a drop-down menu's trigger in its first render,
  as one host did restoring the focus after a navigation, got no focus and no error saying why. The rule that a reader
  never meets a control that looks ready and ignores its keys holds, since the control looks and is announced
  unavailable until it's ready.
- **Alternatives:** a `FocusAsync` on the element components that waits for the control to be ready, a new member the
  frozen contract holds for `1.1.0`; and documenting the gap alone, which leaves a host no way to know when the control
  can take its focus.

## Forma's next release is its first release candidate, `1.0.0-rc.1`

*December 21, 2026 · Decided by the maintainer · Accepted · Superseded in part on December 22, 2026, by [Forma's release candidates add compatibly](#formas-release-candidates-add-compatibly): what its contract allows*

- **Decision:** the release `dev` holds, planned as `1.0.0-preview.33`, is released as `1.0.0-rc.1`, Forma's first
  release candidate, once Forma has taken Dev-Workflows `1.0.0-rc.3`. From it, Forma's public contract is frozen: until
  `2.0.0`, a release changes only by compatible fixes, as
  [Dev-Workflows' stages](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.3/docs/versions.md#stages) set
  out. Every new capability, the roadmap's components and the open plans' steps that add to the contract among them,
  comes in `1.1.0` and later. The decisions recorded for `1.0.0-preview.33` hold for `1.0.0-rc.1`.
- **Why:** a host takes each release knowing it breaks nothing it uses until `2.0.0`, and what Forma still adds comes
  in minor releases, which add compatibly.
- **Alternatives:** releasing it as `1.0.0-preview.33`, which keeps the contract open for the roadmap's components
  before `1.0.0`.

## The complete set installs into a consumer written from the release manifest

*December 21, 2026 · Decided by a session, carrying out the package versions plan · Accepted · In force*

- **Decision:** the full gate's packages job installs every package the release manifest lists, at its version, into a
  consumer `Test-PackageSet` writes from the manifest, and checks what it resolved through Dev-Workflows'
  `Test-PackageResolution -Complete`. The consumer targets Windows, the one platform every package has an asset for,
  with build files of its own, and takes Forma's packages from the release's packages or nuget.org.
- **Why:** no project of Forma's references every package, so no existing restore resolves the whole set. A consumer
  written from the manifest needs no list kept in step with the packages. On every package at `1.0.0-preview.32` it
  restores and resolves all 64 in a minute and a half, and a set listing `formaui-net.Framework.Localization` at
  `1.0.0-preview.31` beside the rest fails its restore with NU1605.
- **Alternatives:** a checked-in project referencing every package, which a new package has to be added to by hand; and
  running the set's restore on Linux and Windows apart, since a Windows target holds every package's asset.

## Package validation compares a package with its previous release candidate or stable version

*December 21, 2026 · Decided by a session, carrying out the package versions plan on the maintainer's decision of the same day that Forma's next release is `1.0.0-rc.1`, from which releases change Forma's contract by compatible fixes alone until `2.0.0` · Accepted · Superseded in part on December 22, 2026, by [Forma's contract changes before `1.0.0` wherever a better design calls for it](#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it): its reason*

- **Decision:** a release's pack validates each package it publishes against the package's own previous version, its
  version in the release manifest of the release the comparison pass compared against, where that version is a release
  candidate or a stable release. A package whose previous version is a preview, a package new since that release, one
  the release carries forward and a release whose previous release holds no release manifest are validated across
  their targets alone. `Write-PackageBaselineFile` writes each package's `PackageValidationBaselineVersion` into a file
  the pack reads, `FormaPackageBaselines`.
- **Why:** from the first release candidate, a change that breaks a package's contract is a bug the release must not
  publish, and package validation names it at the pack. A preview may break the one before it, so the first release
  candidate is compared with none: `Forma.Framework.Composer` packed against `1.0.0-preview.32` fails on
  `ComposerHistory(int)`, which `dev` replaced.
- **Alternatives:** validating from the first stable release alone, as Dev-Workflows' packages document sets for a
  project whose release candidates may still break, which leaves the frozen contract unchecked until `1.0.0`; and
  comparing with the product's previous release, which may never have published the package.

## Forma takes Dev-Workflows `1.0.0-rc.3` before its next release

*December 20, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** Forma takes Dev-Workflows `1.0.0-rc.3` before its next release, so that release is its first under
  [individual package versions](#formas-packages-take-the-version-of-the-release-that-last-changed-them) and publishes
  every package as the baseline. The root `dev-workflows.json` sets `"packageVersioning": "individual"` in the take.
- **Why:** the maintainer wants Forma's next release to be its first under individual versions, rather than one more
  under the one version. `1.0.0-rc.3` carries the model, as it answers Forma's request 16.
- **Alternatives:** a session's proposal to release on Dev-Workflows `1.0.0-rc.1` first and take `1.0.0-rc.3` after.
- **Supersedes:** in part, [Forma's packages take the version of the release that last changed them](#formas-packages-take-the-version-of-the-release-that-last-changed-them): the release it turns on from.

## A chart's render at long spans stays as it is until a slot's content is decided

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, measuring the costs the stability check left for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** `FormaLineChart` and `FormaBarChart` render as they do. At a long span, their cost is what they draw for
  every slot: its column, a marker or a bar for each series, a readout naming each series' value, and the table's row.
  Drawing less for each slot, as drawing a readout only for the slot read, changes what the chart draws, and waits for
  the maintainer's decision.
- **Why:** BenchmarkDotNet runs rendered a line chart over a span as an interactive host's renderer renders it,
  building the render tree and its diff, after the layout found a series' last value and a span's dates once. A day, a
  week or a month of hours and a year of days took 3 to 12 ms at one to four series, within a frame of 16 ms. Five
  years of days at four series took 53 to 57 ms, ten years 54 to 81 ms, and a year of hours 55 to 65 ms at one series
  and 170 to 209 ms at four. A profile of ten years of days at four series put about two fifths of the render in the
  slots' columns, with their markers and readouts, a fifth in the diff, a tenth each in the layout and the lines'
  points, and a twelfth in the table's rows. Writing numbers, spread across all of these, took about a fifth.
- **Alternatives:** writing the slots' numbers by a faster format, which saves part of that fifth, leaves long spans
  over a frame, and risks writing a number otherwise than the format the chart names.
- **Review:** kept by the maintainer on December 25, 2026, until a host's chart shows the cost.

## A data view orders only the drawn items a selection changes

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, measuring the costs the stability check left for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** as a selection changes, a data view walks the items whose selection changed once, keeps the keys of the
  items a component draws, and orders only those from the item the gesture reached. It collected every changed item's
  key and sorted them all, though no component can draw again an item it doesn't draw, and a virtualizing view, which
  holds no items of its own, ranked every key alike. A change of more items than a round holds is still told apart by
  the count of every changed item, so the order the drawn items draw in stays as it was.
- **Why:** a profile of a virtualizing grid of 1,000,000 items handed a selection of all of them, then cleared, spent
  about two fifths of the work in that sort. Paired BenchmarkDotNet runs against `3e0d0846`, two rounds, handed a
  selection to a virtualizing grid and cleared it. Without a master box, a selection of all of 100,000 items fell from
  41 and 39 ms to 13 and 12 ms, half of them from 20 and 21 ms to 7.0 and 5.6 ms, and all of 1,000,000 from 331 and
  330 ms to 139 and 96 ms. With a master box, which reads the set as well, all of 100,000 fell from 60 and 62 ms to 26
  and 23 ms. A selection of one item, which never sorted, stayed at about 0.3 ms. At 100,000 items the allocation
  halved, from 19.9 to 9.5 MB. At 10,000 items and under, every case stayed under 5.2 ms before and 3.8 ms after.
- **Alternatives:** keeping the sort, which held two and a half frames of 16 ms for a selection of all of a set of
  100,000; and counting the changed items from the sets' sizes without walking them, which saves the walk but loses
  the order the drawn items came in.

## A data view reads its set in the set's own order for a selection's members

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, measuring the costs the stability check left for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** a data view over a set it holds reads the set for the members of a selection its host hands over in the
  set's own order, without the grouping and the sort it shows, and strikes each member off a copy of the selection,
  stopping once none is left. It read the set sorted and built a set of every member to look the selection up in. A
  slice from the set's first item skips nothing, so the read asks no query provider to skip rows it hasn't ordered.
- **Why:** paired BenchmarkDotNet runs against `1c9c3af5` handed a selection of the set's last items to a virtualizing
  grid with a master box, and cleared it. In a grid sorted by a text column, a selection of one item fell from 51 to
  3.3 ms at 100,000 items and from 605 to 28 ms at 1,000,000, and a selection of half the set from 79 to 23 ms at
  100,000. Unsorted, one item fell from 6.9 to 3.9 ms and from 38 to 29 ms. The sort was most of the cost, and reading
  in the set's own order alone took one item to 6.3 and 37 ms; striking members off the selection took it the rest. At
  10,000 items and under, every case took under 8 ms before and under 3.4 ms after. Two more rounds, on a machine
  other work loaded, ran slower on both sides and showed the same gains. An `Items` source of 10,000 to
  100,000 items is what a virtualizing view over a set in memory is for, and there the sorted read held three to four
  frames of 16 ms.
- **Alternatives:** keeping the read as it was; and skipping the read while the selection holds fewer items than the
  set, which saves the rest but checks the box once the reader's own checks bring a selection holding items outside
  the set to the set's count.
- **Supersedes:** in part, [A virtualizing data view checks its master box by the members it selects](#a-virtualizing-data-view-checks-its-master-box-by-the-members-it-selects): its read of the set.

## The chart layout finds a series' last value and a span's dates once

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, measuring the costs the stability check left for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** the chart layout finds each series' last slot holding a value, and whether every slot starts at
  midnight, once as it lays the chart out. The marker of each point and the text of each slot read what it found,
  where each scanned the slots again.
- **Why:** paired BenchmarkDotNet runs against `1c9c3af5` measured both. A span of days scanned every slot for each
  slot's text, and a series that ends before the span does scanned back over its gap for each point's marker. On a
  first render of a line chart through bUnit, which writes the markup out as well, a span of five years of days fell
  from 31 to 23 ms, ten years from 81 to 49 ms, and a year of hours with three of four series ending halfway from 435
  to 370 ms. Rendered as an interactive host's renderer renders it, building the render tree and its diff alone, ten
  years of days fell from 69 and 47 ms to 20 and 22 ms in two rounds. The layout alone fell from 8.0 to 0.5 ms, from
  31.6 to 1.1 ms and from 56 to 6.1 ms. A day, a week or a month of hours and a year of days, the sizes a dashboard
  draws, stayed within the runs' spread. A public library's charts reach years of days and a year of hours, and there
  the passes held half a frame of 16 ms to three frames.
- **Alternatives:** keeping the passes, which hold a frame or more at sizes a host plausibly draws.
- **Supersedes:** [The chart layout's quadratic passes wait for a measurement](#the-chart-layouts-quadratic-passes-wait-for-a-measurement).

## A browser-called handler runs its work at once

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** a component's `[JSInvokable]` handler that a script tells of an interaction runs its work at once, on
  the dispatcher the call arrives on, and still hands any failure to the renderer with `DispatchExceptionAsync`.
- **Why:** every host calls such a handler on the renderer's dispatcher, the Server and WebAssembly as well as the web
  views, and MAUI's dispatcher posts an `InvokeAsync` behind what is already queued. A handler that hopped through it ran
  after an event the browser sent after its call, so an Insert pressed after an Enter in the composer's file dialog
  inserted the file chosen before, in three of ten runs on Android.
- **Alternatives:** having a press wait for the reports the page's scripts sent before it, which needs the input router
  to follow every route's answer and risks a press waiting on the reader.
- **Supersedes:** in part, [A browser-called handler hands a host's failure to the renderer](#a-browser-called-handler-hands-a-hosts-failure-to-the-renderer): its `InvokeAsync`.

## A composer's canvas takes what a transfer carries unless its host bounds it

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** `ComposerOptions.DefaultMaxLength` is the 16 Mi characters a transfer between the browser and .NET
  carries, and a host bounds a composer lower with `MaxLength`. The history keeps its bound of 8 Mi characters, which
  holds the current state whatever its length.
- **Why:** a default of a mebibyte refused the documents of two megabytes that Forma's browser checks save and export,
  which the canvas took before, so it broke what hosts relied on.
- **Alternatives:** a default between the two, which still refuses documents of a size nothing else in Forma refuses.
- **Supersedes:** in part, [A composer's canvas takes at most a mebibyte of characters](#a-composers-canvas-takes-at-most-a-mebibyte-of-characters): its default.

## A composer's canvas takes at most a mebibyte of characters

*December 18, 2026 · Decided by a session, fixing a finding of the stability check for `1.0.0-preview.33` · Accepted · Superseded in part on December 18, 2026, by [A composer's canvas takes what a transfer carries unless its host bounds it](#a-composers-canvas-takes-what-a-transfer-carries-unless-its-host-bounds-it): its default*

- **Decision:** `ComposerOptions.MaxLength` bounds the characters a reader can bring the document's content to in an
  editor's canvas, its markup counted with its text, at `DefaultMaxLength`, 1,048,576, unless the host sets it. The
  plain text editor's textarea carries it as its `maxlength`, and both editors' text edits refuse an edit past it, as
  a text field's do; a longer document the host gives stays, and the reader can shorten it.
- **Why:** the canvas took any text up to the 16 Mi characters a transfer carries, which the history then held. A
  mebibyte of text is about five hundred pages, as the bound on a Markdown document, and eight documents at the bound
  fill the 8 Mi characters the history holds.
- **Alternatives:** counting the text alone, without its markup, which bounds nothing that markup inflates; and no
  default, which leaves the canvas unbounded for every host that doesn't set one.

## A page drag the drop lost its token for is told by its start

*December 18, 2026 · Decided by a session, fixing the browser check of a drop on a folder and on a crumb in WebKit, for `1.0.0-preview.33` · Accepted · In force*

- **Decision:** the drop zone's script takes a drop as the page's own drag where it carries the page's token, as
  [a drag given up](#an-explorer-drag-given-up-is-told-apart-by-the-drop-not-by-its-end) sets out, and, where it
  carries none of the page's data kind, where a drag the page started hasn't ended and the drop carries no files. A
  drop carrying the page's data kind with another token is never the page's. The drag's end is heard at its source,
  which hears it even once it has left the document.
- **Why:** WebKit keeps only data kinds of its own to the drop, so the token the page set on `dragstart` is gone from
  it, and every drop of an item onto a folder or a crumb moved nothing there; a probe in Playwright's WebKit shows the
  drop carrying `text/plain`, `text/uri-list` and `text/html` alone, and Chrome keeping the token. Android's web view,
  which ends a drag before its drop, keeps the token to the drop, so nothing waits on the drag's end coming after it.
- **Alternatives:** carrying the token as `text/plain`, which WebKit keeps but which writes the token into whatever the
  reader drops an item on outside the page and replaces the text of a dragged selection; and taking every drop with no
  files as the page's own, which a drop of text from another application, after a drag the reader gave up, would pass.

## A print frame's language and a dropped transfer stay as they are

*December 18, 2026 · Decided by a session, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** two of the check's findings are kept as they are: a print frame takes the language of the host's page,
  and a transfer the connection drops is released by .NET.
- **Why:** a print frame prints within the host's page, whose language is the one it shows, and .NET releases what a
  dropped connection held, so neither leaves the reader a wrong language or a held resource.
- **Alternatives:** the record names no alternative the check weighed.

## The chart frame stays public, checking its own parameters

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaChartFrame` stays public and refuses parameters it can't draw, as `1.0.0-preview.32` shipped it;
  `FormaLineChart` and `FormaBarChart` stay the charts a host draws.
- **Why:** a component written in a `.razor` file can't be internal, since the compiler's generated half declares the
  class public and an internal component can't stand as a markup tag, which both charts draw it as.
- **Alternatives:** rewriting the frame as a component of C# alone, rendered through builder code, which costs its markup
  for no gain a host sees.
- **Supersedes:** [The chart frame is internal](#the-chart-frame-is-internal).

## A chart refuses values and times its arithmetic can't hold

*December 18, 2026 · Decided by a session, fixing a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaLineChart` and `FormaBarChart` refuse a value or a threshold beyond 10^300 either side of zero,
  and a start, an end or a point's time outside the years 3 to 9997, as
  [the charts design](proposals/charts-design.md#decision-summary) states.
- **Why:** a scale rounded out to even steps past a value near `double.MaxValue` overflows, and the periods, the labels
  and the zone's clock of a time near either end of `DateTimeOffset` fall outside the calendar; both threw as the chart
  rendered.
- **Alternatives:** clamping the scale or the times, which would draw values past the plot's edge or periods that never
  were.

## A chart's value axis steps by what its format writes at the scale's magnitude

*December 18, 2026 · Decided by a session, fixing a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a chart's value scale steps by a whole multiple of the smallest power of ten its `ValueFormat` writes
  apart from the scale's magnitude, the largest power of ten within its larger end, as
  [the charts design](proposals/charts-design.md#decision-summary) states. For a format of decimal places that is the power it
  writes apart from zero, as before; for a format of significant figures it is the figures it writes there.
- **Why:** a format of significant figures, such as `G2`, writes every power of ten apart from zero, so its resolution
  from zero was the finest the scale takes, and a scale from 1,000 to 1,100 drew gridlines reading `1E+03` three times
  and `1.1E+03` twice.
- **Alternatives:** refusing a format of significant figures, which suits values of any size; and widening the step
  until the labels read apart, which still lets a label misstate its gridline's value.
- **Supersedes:** in part, [A chart's value axis steps by what its format writes](#a-charts-value-axis-steps-by-what-its-format-writes): its resolution.

## A breadcrumb takes its drops through the drop zone

*December 18, 2026 · Decided by a session, fixing a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaBreadcrumb` takes a drop on a segment through the `DropZone` behavior, as the explorer's folder
  tree does, and hands `OnItemDrop` a `BreadcrumbItemDrop<TItem>` saying whether the drop carries a drag the page
  started. `FormaExplorer` moves nothing on a crumb drop that carries none, as the decision on
  [a drag given up](#an-explorer-drag-given-up-is-told-apart-by-the-drop-not-by-its-end) sets out for its tree.
- **Why:** the page marks its drags with its token only while a drop zone telling an owner is attached, so a breadcrumb
  reading the drop's data kinds in Blazor's `ondrop` would see no mark in an explorer whose sidebar is hidden, and
  refuse every drop there. A zone of its own marks the page's drags while the trail takes drops, and reads the token
  rather than the data kind alone, which another page can name.
- **Alternatives:** reading `DataTransfer.Types` for the page's data kind in Blazor's `ondrop`, as the brief proposed,
  and raising `OnItemDrop` for the page's own drags alone, which takes from a host the drops of files onto a crumb.

## The bounds on what a reader's content costs

*December 18, 2026 · Decided by a session, fixing findings of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `MarkdownResourceProvider` converts at most 1 MiB and `OfficeResourceProvider` at most 16 MiB, each
  through a `MaxContentBytes` a host sets, returning null for a longer document; `ComposerHistory` holds at most 8 Mi
  characters across its states, through a `maxCharacters` argument, keeping the state the document holds whatever its
  length; and the explorer confirms a rename or a new folder only with a name of at most 255 characters.
- **Why:** each read or held a reader's content of any length. A mebibyte holds about five hundred pages of Markdown;
  an Office package carries its images, so its bound is larger; 8 Mi characters keep a history near 16 MiB; and 255
  is the longest name the file systems allowing the longest names take.
- **Alternatives:** refusing a longer document by throwing, since the content is the reader's, and a history bounded
  by its count of states alone, which holds a hundred states of any length.

## A virtualizer takes no measured item smaller than a quarter of its size

*December 18, 2026 · Decided by a session, fixing a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaVirtualize` takes an item size the browser measures only where it is at least a pixel and at least
  a quarter of the `ItemSize` its caller gives, and keeps the size it had for a smaller one, logged at `Debug`.
- **Why:** the browser reports the size, so a report of a one-pixel item had the list draw a viewport's height in
  items, thirty thousand at the tallest viewport, where its caller expects tens; a floor relative to the caller's own
  size bounds that by what the caller expects, whatever the size of its items.
- **Alternatives:** a fixed floor in pixels, which bounds nothing for small items and refuses real ones for large items,
  and a cap on the items drawn, which leaves gaps a real viewport of small items needs filled.

## An explorer drag given up is told apart by the drop, not by its end

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaExplorer` keeps an item's drag until the next drop, as before, and ends nothing on the drag's
  `dragend`. A drop that follows a drag the reader gave up, such as a file dragged in from outside the page, is told
  apart by the drop itself: the drop zone's script tells .NET whether the drop carries the page's own drag. That fix
  follows the release, as the features status records.
- **Why:** Android's web view ends a drag before the drop it ends in reaches the page, so ending the drag on `dragend`
  dropped every item dragged onto a folder there, as the browser check on Android shows.
- **Alternatives:** ending the drag on `dragend`, and holding the end for a while in the hope the drop comes first.

## Foreign content stays the policy's, built in its own namespace

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, correcting the reasons of the maintainer's decision of December 17 · Accepted · In force*

- **Decision:** the sanitizer still leaves `svg` and `math` to the markup policy, and the containment browser check
  still places hostile `svg` and `math` samples between host elements. The sanitizer builds each element in the
  namespace the parser builds it in, closes a drawing or a formula where the parser breaks out of it, and reads the
  tags of an integration point as HTML.
- **Why:** while the sanitizer modeled every element as HTML, a closing tag in foreign content could reach past the
  host's container, as the review before the check landed showed. Modeling the namespaces as the parser does keeps
  the output inside its container, which the browser check and a fuzz run against an HTML parser prove.
- **Alternatives:** adding `svg` and `math` to the floor, as on December 17.
- **Supersedes:** in part, [Foreign content stays the policy's, proven contained](#foreign-content-stays-the-policys-proven-contained): its reasons.

## The sanitizer writes an element's text content escaped

*December 18, 2026 · Decided by a session, fixing a finding of the review before the stability check for `1.0.0-preview.32` landed · Accepted · In force*

- **Decision:** the sanitizer writes the content of an HTML element the parser reads as text, `textarea`, `title`,
  `style`, `script`, `xmp`, `iframe`, `noembed` and `noframes`, as the text up to the element's closing tag, with each
  `<` in it escaped, rather than as the parser read it. A `textarea`'s or a `title`'s text means the same, since the
  parser resolves its character references; the others show the escape as written. The
  [security design](proposals/security-design.md#what-forma-writes-into-a-page) states the rule.
- **Why:** text holding no `<` ends only at the closing tag the sanitizer wrote, however a parser reads it: as text, as
  a script's text with its escapes, or as markup where it stands in a drawing or a parser runs without script. The
  content as the parser read it would put tags in the output that only one reading keeps as text.
- **Alternatives:** writing the content as the parser read it, and dropping these elements' content.

## The sanitizer removes a noscript with its content under every policy

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, fixing a finding of the review before the stability check for `1.0.0-preview.32` landed · Accepted · In force*

- **Decision:** the sanitizer's floor removes a `noscript` with its content, whatever the markup policy permits.
- **Why:** the parser reads a `noscript`'s content as text where script runs, as in a static render, and as markup
  where it doesn't, as in the template an interactive render parses markup in, so no content of it builds the same in
  both, and its content is never shown in a page that runs script.
- **Alternatives:** keeping its content as escaped text, which builds as two different texts, and as markup, which a
  static render reads as text.

## A sanitized select holds only what every parser builds alike

*December 18, 2026 · Decided by a session, fixing a finding of the review before the stability check for `1.0.0-preview.32` landed · Accepted · In force*

- **Decision:** within a `select` the sanitizer keeps only options, their groups, rules and text, and only the closing
  tags of the select, an option and a group, where the parser's rules for a customizable select build any content.
- **Why:** the classic rules drop most tags in a select and end it on others, an `input` or a nested `select` among
  them, while the customizable select's rules build them, so anything more builds differently in different browsers,
  and a tag that ends the select early leaves what the sanitizer closed after it to close the host's elements.
- **Alternatives:** modeling either parser's rules for the rest, which keeps markup one browser builds another way.

## `1.0.0-preview.32` carries the check's finished fixes, and the rest follows it

*December 18, 2026 · Decided by the maintainer, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `1.0.0-preview.32` is released once the check's first round lands on `dev`. It carries:
  - the first round's fixes: the data view, the sanitizer's balance, the file viewer's surfaces, the inputs and the
    external services;
  - the fixes of the independent review of that round;
  - the finished localization and components fixes.

  The explorer and inputs batches, the small fixes still to build, the decisions recorded during the check that are still
  to build, and the security scan's second pass follow the release, for the next one.
- **Why:** the release is needed now, and every fix it carries is proven by a test that fails without it.
- **Alternatives:** holding the release about four more hours for the whole check, and releasing the first round alone.

## The chart layout's quadratic passes wait for a measurement

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · Superseded on December 18, 2026, by [The chart layout finds a series' last value and a span's dates once](#the-chart-layout-finds-a-series-last-value-and-a-spans-dates-once)*

- **Decision:** the chart layout's two quadratic passes, over every moment and back over the standing spans, stay until
  paired runs measure them against a chart of the size hosts draw. The work is recorded in the features status.
- **Why:** a change made for speed is kept only where a measurement shows it helps, and nothing has measured what the
  passes cost at the sizes hosts draw.
- **Alternatives:** rewriting the passes during the check, unmeasured.

## A slider takes an off-step value at its nearest step

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaSlider` takes a value that falls between its steps at the nearest step, within a tolerance for
  decimal steps, rather than refusing it.
- **Why:** a value a host binds or a reader types can fall between steps by a rounding error alone, and refusing it would
  leave the slider unable to show a value it was given.
- **Alternatives:** refusing an off-step value.

## A plural field naming an argument it isn't given is a text that can't be evaluated

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a localized entry whose plural field names an argument the call doesn't supply shows the key's own text
  and logs once at `Warning`, as a text a translator broke does, rather than counting the argument as zero.
- **Why:** a misnamed argument is the translator's mistake, which "a localized text a translator broke shows its key's
  text" already answers; counting it as zero showed a wrong count with nothing but a `Debug` line.
- **Alternatives:** keeping the count of zero.

## A satellite assembly that can't load is logged

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a locale source reads past a satellite assembly that fails to load, as it reads past a missing one, and
  logs the failure once at `Warning` through the locale factory's logger.
- **Why:** a missing satellite is a culture the application doesn't carry, but one that fails to load is a broken
  deployment, which a host should hear of.
- **Alternatives:** reading past it silently.

## Inserted values aren't bidi-isolated

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a localized string inserts its values as they are, with no first-strong isolate around them.
- **Why:** no failure was shown, and isolating every value changes every rendered string, which the design would have
  to state first.
- **Alternatives:** isolating each value, or each value under a right-to-left UI culture.

## A tab added late takes its place in the strip

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaTabs` renders a marker before its content that starts each pass, and each tab reports its place in
  the pass from its parameters, so a tab its host adds after the first render stands where the host's markup puts it.
- **Why:** a tab registered late landed last in the strip, whatever its place among the panels, and the marker gives the
  order with no new public parameter.
- **Alternatives:** a public `Order` parameter on `FormaTab`, which a host would have to keep in step with its markup.

## A toolbar's roving focus skips a freeze pane's scroll arrows

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** the scroll arrows a freeze pane draws inside a toolbar's command bar take `tabindex="-1"`, so the toolbar's
  arrow keys, Home and End move between its commands alone.
- **Why:** the roving focus already scrolls the focused command into view, so an arrow the keys land on adds a stop
  that does nothing a reader asked for.
- **Alternatives:** leaving the arrows in the roving order.

## The chart frame is internal

*December 18, 2026 · Decided by a session, on the maintainer's standing word to act on its recommendations, during the stability check for `1.0.0-preview.32` · Accepted · Superseded on December 18, 2026, by [The chart frame stays public, checking its own parameters](#the-chart-frame-stays-public-checking-its-own-parameters)*

- **Decision:** `FormaChartFrame` is internal to the charts assembly; `FormaLineChart` and `FormaBarChart` are the charts a
  host draws.
- **Why:** nothing outside the assembly uses the frame, and a public frame is a second surface to keep checked and stable.
- **Alternatives:** keeping it public with checks of its own.

## Sanitized markup stands in a container no host link, button or nobr encloses

*December 18, 2026 · Decided by the maintainer, deciding a finding of the review before the stability check landed · Accepted · In force*

- **Decision:** the sanitizer's containment holds for markup placed in a container that no host `<a>`, `<button>` or
  `<nobr>` encloses, which HTML's own content rules already require. The security design and the sanitizer's README
  state the rule. Within it, the sanitizer drops an `<li>` outside a list its output opened, and a `<dd>` or `<dt>`
  outside a `<dl>` it opened, so a list item can't close the host's own.
- **Why:** the HTML parser ends an open link at the next link, a button at the next button, and a `nobr` at the next
  `nobr`, whatever their containers, so no markup the sanitizer writes can keep a sanitized link from ending the host's.
  A list item, by contrast, closes the host's only where the output writes one outside its own list, which the
  sanitizer can refuse.
- **Alternatives:** dropping `<a>`, `<button>` and `<nobr>` under every policy, which takes the links out of rich text.

## An embedded player's frame opens no popups

*December 18, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaVideoPlayer`'s embedded frame is sandboxed with `allow-scripts allow-same-origin` alone, so the
  players play, their links out to their own sites open nothing, and neither the frame nor anything it opens can
  navigate the host page.
- **Why:** the decision it supersedes rested on a popup giving the frame no control over the host page. A browser probe
  showed that in Firefox a popup the frame opens, escaping the sandbox, can navigate the host page to another address;
  Chrome refuses. Popups that stay sandboxed open YouTube's link as a broken window in both browsers.
- **Alternatives:**
  - `allow-popups allow-popups-to-escape-sandbox`, which lets a hostile or compromised player send the host page
    elsewhere in Firefox;
  - `allow-popups` alone, which opens the players' links as broken windows.
- **Supersedes:** [An embedded player's frame may open popups](#an-embedded-players-frame-may-open-popups).

## A data view shows an error where its source fails to load

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a load whose source throws is logged at `Error` under the data view, which shows a localized message
  saying the items couldn't be loaded in their place, its refresh offering the load again. The data view design states
  the error state.
- **Why:** a host's source failing, a database or a service down, reached the renderer and ended the reader's circuit,
  where the maintainer's rule for an external service is that its failure ends nothing.
- **Alternatives:** leaving the failure to reach the renderer, the host's to handle.

## A virtualizing data view checks its master box by the members it selects

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · Superseded in part on December 18, 2026, by [A data view reads its set in the set's own order for a selection's members](#a-data-view-reads-its-set-in-the-sets-own-order-for-a-selections-members): its read of the set*

- **Decision:** for an `Items` source, a data view counts the members of the set the host's selection holds when it
  adopts that selection, and checks its master box only when that count reaches the set's.
- **Why:** a virtualizing view holds no items on screen to check, so a selection holding as many items as the set,
  none of them the set's, checked the box.
- **Alternatives:** counting the selection alone, which leaves that gap to a host that hands over such a selection.

## A statically rendered data view opens sorted as its address says

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a grid and a sort menu apply the sort an address names as they collect their columns and options, in
  their parameters' pass, so a statically rendered page opens sorted. The data view design records how the address is
  applied.
- **Why:** the columns are known only after the first render, so a static page drew its rows unsorted and never applied
  the address's sort.
- **Alternatives:** keeping the two-step open, which only an interactive page finishes.

## A localized text a translator broke shows its key's text

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a localized entry that can't be evaluated, as an unnamed expression for a named argument or a format
  specifier its value refuses, shows the key's own text, in the source language, in its place, and logs the mistake once
  at `Warning`, naming the key and the culture. A key whose own text breaks its syntax still throws, since that is the
  code's mistake. This supersedes the localization design's rule that such a text throws `FormatException`.
- **Why:** a translator's mistake ended the reader's circuit as the page rendered.
- **Alternatives:** throwing, leaving the locale lint to catch the mistake at build time.

## Foreign content stays the policy's, proven contained

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · Superseded in part on December 18, 2026, by [Foreign content stays the policy's, built in its own namespace](#foreign-content-stays-the-policys-built-in-its-own-namespace): its reasons*

- **Decision:** the sanitizer leaves `svg` and `math` to the markup policy, as before, and the containment browser check
  places hostile `svg` and `math` samples between host elements, so the containment claim is proven in every rendering.
- **Why:** the parser's breakout rules in foreign content only close elements, so a closing tag can't reach past the
  host's container; the check proves it rather than assuming it.
- **Alternatives:** adding `svg` and `math` to the floor, which takes them from a host policy that allows them.

## The sanitizer reopens no formatting element

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** the sanitizer doesn't reopen a formatting element after a misnested close, as the browser's parser does,
  so `<b><i>x</b>y</i>` gives `y` without its italics. The output is contained and builds alike in static and
  interactive rendering.
- **Why:** reopening makes the output, and the sanitizer's work, grow quadratically with hostile input, which breaks
  the floor's guarantee that the work grows with the content's length alone.
- **Alternatives:** matching the parser's formatting reconstruction.

## An embedded player's frame may open popups

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · Superseded on December 18, 2026, by [An embedded player's frame opens no popups](#an-embedded-players-frame-opens-no-popups)*

- **Decision:** `FormaVideoPlayer`'s embedded frame is sandboxed with `allow-scripts allow-same-origin allow-popups
  allow-popups-to-escape-sandbox`.
- **Why:** under the narrower sandbox the players played, but their own links out, as "Watch on YouTube", opened
  nothing; a popup gives the frame no control over the host page.
- **Alternatives:** the narrower sandbox, leaving those links dead.

## A host vouches for a PDF the file viewer embeds

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `DocumentResourceInfo` gains `IsTrusted`, false by default. `FormaFileViewer` embeds a PDF in an
  `<object>` only where its provider set it, which a host's provider does only where its server answers that address
  as `application/pdf` with `X-Content-Type-Options: nosniff`, or from an origin of its own. Forma's own providers never
  set it, so every other PDF downloads.
- **Why:** a browser shows no PDF in a sandboxed frame, and an `<object>` renders whatever the server answers, so only
  the host can know that an address serves a PDF.
- **Alternatives:**
  - embedding a PDF from another origin, which needs no host code but downloads every same-origin PDF, and lets a
    hostile document there show a convincing page;
  - never embedding a PDF.

## A data view leaves out what the browser or a source sends past what it can draw

*December 17, 2026 · Decided by a session, checking Forma's stability for `1.0.0-preview.32` · Accepted · In force*

- **Decision:**
  - a tree whose source names a node beneath itself leaves the repeated node out and logs the source once at
    `Warning`;
  - a grid takes a column width past 30,720 pixels, the widest a screen shows, as 30,720 and logs it at `Debug`, as the
    virtualizer takes a viewport past its maximum;
  - a grid's report of widths naming a column it doesn't hold leaves that width out, logs it at `Debug`, and takes the
    rest.
- **Why:**
  - a tree keeps a node's state by its key, so a closed copy of the repeated node would toggle the node above it, and
    in a virtualizing tree it would be a second row of the same key;
  - only the host can correct a source whose children run in a circle, so it hears of it where a host's logging
    shows;
  - one legitimately wide column, or a report made while a column leaves, is the grid's to take, where refusing the
    whole report would lose its fit.
- **Alternatives:**
  - drawing the repeated node closed;
  - refusing a width past the cap, or a whole report naming one column the grid doesn't hold.

## A browser-called handler hands a host's failure to the renderer

*December 17, 2026 · Decided by a session, checking Forma's stability for `1.0.0-preview.32` · Accepted · Superseded in part on December 18, 2026, by [A browser-called handler runs its work at once](#a-browser-called-handler-runs-its-work-at-once): its `InvokeAsync`*

- **Decision:** a component's `[JSInvokable]` handler whose script tells it of an interaction and discards its answer,
  as `Owner.js`'s `tell` does, runs its work through `InvokeAsync`, and hands any failure to the renderer with
  `DispatchExceptionAsync`, as an event's failure is handed. What the browser sent is still refused at `Debug`, never
  thrown. A window closed while its host still draws it takes no input, so the manager's `ArgumentException` for a
  window it no longer holds reaches no handler.
- **Why:** such a failure is the host's, from a callback the interaction raised, such as `ItemsChanged` or
  `PlacementChanged`. Thrown back to the script, it was dropped, and the interaction stopped with nothing reported to
  the host or the reader.
- **Alternatives:**
  - logging the failure and going on, which hides a host's own exception from it where the renderer would show it;
  - having `tell` report a rejection in the browser, which reports a .NET failure where .NET can't see it;
  - a helper on the component base, which forwards only what every component needs, so each component keeps its own
    private one.

## A file viewer shows a file with no preview where its provider fails

*December 17, 2026 · Decided by a session, checking Forma's stability for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaFileViewer` catches a resource provider's failure resolving its file, logs it at `Warning` under
  the viewer with the viewer's runtime identity, and shows the file as one with no preview, from what its address
  alone tells.
- **Why:** a provider converting a document, as the Office and Markdown providers do, can fail on a damaged file.
  Thrown from the viewer's parameters, the failure ended the circuit and every component on the page with it. A
  provider is the host's choice, so the host hears of its failure at `Warning`, as it hears of its theme store's.
- **Alternatives:**
  - handing the failure to the renderer, which ends the circuit as before;
  - logging it at `Debug`, which hides a provider's failure from a host that turned no category on.

## A theme's revision stops at the highest whole number a script holds

*December 17, 2026 · Decided by a session, checking Forma's security for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a `ThemePreference` takes a revision from zero to `ThemePreference.MaximumRevision`, 2^53 − 1, as
  [the theme design](proposals/theme-design.md#the-hosts-store) states. A theme record or a coordinator's request naming a
  revision past it is refused, and a write past the latest at that revision keeps it.
- **Why:** the browser compares revisions in script, whose numbers hold whole numbers exactly up to 2^53 − 1. A cookie
  naming the highest revision a `long` holds made the switch endpoint's increment overflow and answer with a server
  error, and a revision past the ceiling, once a store kept it, compared equal to its neighbors in the browser. The
  ceiling is public, so a host's store can hold what it reads to the same bound.
- **Alternatives:**
  - checked arithmetic at each increment, which turns the overflow into another server error;
  - refusing a switch at the ceiling, which leaves a reader whose store holds it unable to switch again.

## Sanitized markup stays inside its container

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** the sanitizer's output is structurally contained, under every markup policy and with no setting to turn
  it off. It drops a closing tag it didn't open, closes the elements still open at the end in reverse nesting order,
  resolves misnested elements as the HTML parser does, implicit closes among them, and leaves void elements such as
  `<br>`, `<hr>` and `<img>` unclosed. It keeps valid permitted markup as written, and sanitizing its own output
  changes nothing. The composer's design states the rule: sanitized markup stays inside the container it's rendered
  in and never alters the structure of the host's content around it. Tests render sanitized content between two known
  host elements and check the resulting DOM in static and in interactive rendering.
- **Why:** a statically rendered page writes sanitized markup into the response as it is, so a stray `</div>` closed
  the host's element and an unclosed `<a>` or `<details>` took in the host's content after it. Balanced tags alone
  aren't enough, since the parser's implicit closes can move what follows. The same content must behave the same in
  static and interactive rendering.
- **Alternatives:** leaving the output unbalanced and warning a host that renders statically in the README.

## A plural count is formatted in the formatting culture

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `UICulture` chooses the localized string, the language of the string resolved chooses the plural rule,
  and `Culture` formats the count, `#`, as it formats every other hole. The plural rule reads the count's value before
  it's formatted, so a change of formatting culture never changes the form chosen. The `Forma.Framework.Localization`
  README names both cultures and what each decides, and tests cover a `Culture` and a `UICulture` that differ.
- **Why:** the count was formatted in `UICulture` and the holes beside it in `Culture`, so English strings under
  German formatting read "1,234 of 5.678 files". The language decides the grammar, and the formatting culture how a
  value is written.
- **Alternatives:** keeping the count in `UICulture` and rewording the README to say so.

## A file viewer embeds only a trusted PDF in an object

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `FormaFileViewer` chooses a document's surface by what it can trust about the document:

  | Document | Surface |
  | --- | --- |
  | Plain text and source code | Escaped text |
  | A trusted PDF | `<object>` |
  | SVG, HTML, XHTML and XML | A sandboxed `<iframe>` |
  | An unknown or untrusted document | A sandboxed `<iframe>`, or a download |
  | An unsupported document | A download |

  A sandboxed preview takes neither `allow-scripts` nor `allow-same-origin`. Neither a file's extension nor a content
  type a user supplied decides a surface's security. The viewer's README says what a host answers for: validating
  uploaded files, and serving untrusted content from an origin of its own. Tests cover hostile documents and documents
  whose served type differs from the one declared.
- **Why:** the viewer gave every document type it couldn't show as text an unsandboxed `<object>`, so an SVG or XHTML
  file ran its scripts in the origin serving it. An `<object>`'s declared type doesn't bind what the server answers,
  as the HTML standard warns, so the declared type alone can't make a document safe to embed. A viewer has to be safe
  by default, without a host first finding out that a preview runs script in its origin.
- **Alternatives:** keeping the `<object>` for every type and leaving a host to isolate its documents' origin.

## A failed share is reported in the menu, and an external service's failure ends nothing

*December 17, 2026 · Decided by the maintainer, deciding a finding of the stability check for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a failed share is a recoverable operation. `FormaShareMenu` and the share targets answer each outcome
  so:

  | Outcome | Answer |
  | --- | --- |
  | A network failure, a timeout or the provider's refusal | Logged at `Warning`, and a localized notice |
  | The reader's cancellation | Nothing |
  | An unexpected exception from a host's target | Logged at `Error`, and a localized notice |
  | A share that succeeds | As before |

  The catch surrounds the share operation alone. Each failure is logged once, the notice never shows an exception's
  message, and nothing is retried, since a timeout may come after the provider acted. The same rule holds for every
  Forma component that calls an external service: the service's failure never ends a circuit or an application. The
  share design states it.
- **Why:** a share target's failure escaped the menu's click handler, which ended the reader's circuit on the Server,
  for an operation the reader can simply try again.
- **Alternatives:**
  - throwing, as the share design had a failure do;
  - handing the failure to the renderer, which ends the circuit as before.

## The window manager goes on in its caller's context

*December 17, 2026 · Decided by a session, checking Forma's stability for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `WindowManager` awaits every window with `ConfigureAwait(true)`, so each of its operations goes on in
  the synchronization context it was called in. It is the one service of a framework project that does, and its
  remarks say why.
- **Why:** the workspace's components read the manager's lists and sets as they render, and call it from their
  renderer. With `ConfigureAwait(false)`, an operation that waited on a window, as a close waits on a host's answer,
  went on changing those collections on a thread of the pool while a component could be rendering from them.
- **Alternatives:**
  - a lock around every read and write, with snapshots for the lists, which adds a second discipline to every member
    of the manager for what the caller's context already gives;
  - turning `CA2007` off for the project, which would let a plain `await` pass for a considered one.

## A shortcut matches the key in its place under a layout of another script

*December 17, 2026 · Decided by a session, checking Forma's stability for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** a key binding naming a Latin letter or a digit matches the key in that letter's or digit's place where
  the event names a character of another script and Control, Meta or Alt is held, as
  [the input router design](proposals/input-router-design.md#matching) states. A character composed through AltGr matches by
  the character alone, and so does a key pressed with no modifier.
- **Why:** under a Hebrew, an Arabic or a Russian layout a key names its own letter, so `Control+B` matched no binding
  and every shortcut of a letter did nothing, while the browser's own shortcuts, which read the key's place, went on
  working. A field keeps its own editing shortcuts by the same reading, so a route on `Control+C` is taken from a
  field under no layout.
- **Alternatives:**
  - matching every binding by the key's place, which moves the shortcuts of a Latin layout that places its letters
    elsewhere, as AZERTY and Dvorak do;
  - matching a key pressed with no modifier by its place, which a reader typing in another script would set off.

## An editor of the composer shows a document of its own format alone

*December 17, 2026 · Decided by a session, checking Forma's security for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** the composer opens a document only in an editor that can show it, one of the document's format or a
  plain text editor, and picks again when the document's format changes under the active editor, as
  [the composer design](proposals/composer-design.md#37-what-the-host-binds) states. A document no registered editor
  can show opens in the fallback plain text editor.
- **Why:** the composer sanitizes a document by its format and an editor draws it by its own. A rich text editor that
  was the only one registered, or the one a host named, drew a plain text or a Markdown document as markup, unsanitized,
  a script element in it among the rest.
- **Alternatives:**
  - sanitizing every document as HTML whatever its format, which rewrites a plain text author's `2 < 3`;
  - encoding another format's content in the rich text editor, whose first commit would store HTML in a document that
    still names another format;
  - the named editor winning over the document's format with a conversion as the document loads, which changes the
    host's stored document before its author has done anything.

## The security scan has the Showcase close each connection

*December 17, 2026 · Decided by a session, checking Forma's security for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** every request the scan's plan sends carries `Connection: close`, as
  [the security design](proposals/security-design.md#a-scan-of-the-running-showcase) states.
- **Why:** ZAP opens a connection for each request, and a closed connection keeps its port on the side that closed it
  first. Closed by ZAP's side, the scan's connections held 15,000 of the machine's 16,384 dynamic ports and another
  project's tests found none to connect from. Closed by the Showcase, they wait on its one port, and a port ZAP's side
  used can be bound again at once.
- **Alternatives:**
  - slowing the scan until its connections fit the ports, which adds hours to a run of hours;
  - shortening the time a closed connection waits, or widening the port range, which are the machine's settings and
    every project's on it;
  - a `Connection: keep-alive` header, which ZAP sends and still opens a connection for each request.

## The security scan is held to the pages the Showcase's home page links to

*December 17, 2026 · Decided by a session, checking Forma's security for `1.0.0-preview.32` · Accepted · In force*

- **Decision:** `scripts/Invoke-SecurityScan.ps1` fails a scan in which ZAP didn't reach every page the Showcase's home
  page links to, and its plan takes each SVG `image` element out of the responses ZAP reads, as
  [the security design](proposals/security-design.md#a-scan-of-the-running-showcase) states.
- **Why:** ZAP's spider, in 2.17.0 and 2.17.1, reads a page that holds an SVG `image` element as an SVG document and
  passes over its links and forms. The Showcase's wordmark has held one on every page since it was drawn inline, so
  each scan since reached the home page alone, attacked eight addresses and passed. A scan nothing holds to its pages
  passes the same way whatever stops its spider next.
- **Alternatives:**
  - drawing the wordmark another way, which changes the Showcase for its scanner and leaves the next page that holds
    such an element unread;
  - a count of addresses the scan must reach, which goes stale as pages are added;
  - listing the pages to ZAP in a site map, which reaches the pages and still leaves their forms unread.

## The check pages' policy allows Playwright's screenshot rule by its hash

*December 17, 2026 · Decided by a session, fixing the world map's checks in WebKit · Accepted · In force*

- **Decision:** the policy the check pages are served under allows one inline style element by its hash, the empty
  `body {}` rule Playwright adds to a page and removes at once before each screenshot in WebKit, as
  [the security design](proposals/security-design.md#a-content-security-policy) states. Every other inline style element stays
  blocked, and the policy the README sets out for a host stays as it is.
- **Why:** Playwright's screenshot adds the rule in every WebKit run, whatever the screenshot's options. The page's
  policy blocked it, so every check that reads a screenshot's pixels in WebKit failed for what the check's own tool
  wrote, and never for what Forma emits.
- **Alternatives:**
  - serving those checks with Playwright's `BypassCSP`, which would hide a violation of Forma's own;
  - dropping the violations whose report names no source file, which recognizes the rule by what its report lacks
    rather than by what was blocked;
  - reading those checks' pixels in Chromium alone, which leaves WebKit's patterns and borders unchecked.

## Forma's packages take the version of the release that last changed them

*December 17, 2026 · Decided by the maintainer, refining a session's proposal · Accepted · Superseded in part on December 20, 2026, by [Forma takes Dev-Workflows `1.0.0-rc.3` before its next release](#forma-takes-dev-workflows-100-rc3-before-its-next-release): the release it turns on from*

- **Decision:** a package's version is the version of the product release that last changed it. A release publishes a
  package for one of three reasons: its content changed, an exact pin of a pre-release dependency moved, or the
  product moved to a later stage. A package nothing changed keeps its version, and the release's manifest names every
  package's version, the carried-forward ones among them. The rest of the design, and the tooling that carries it out,
  stays internal to Dev-Workflows, and Forma adopts it from a Dev-Workflows release:
  - A project turns the model on, and one that doesn't keeps publishing every package at every release, so the model
    breaks nothing for a project that doesn't take it up. Dev-Workflows' next release candidate, `1.0.0-rc.3`, carries
    it, and Forma turns it on from `1.0.0-preview.32`, the release that publishes every package as the baseline.
  - A package changes when its fingerprint does: a digest of its content, kept apart from the digest of the artifact,
    under a versioned algorithm. A change of algorithm republishes every package once, as an explained migration.
    The first release under the model publishes every package as the baseline.
  - A stable package that's unchanged keeps its dependency floors, and one that's republished raises its floors on the
    product's own packages to the manifest's versions. A dependency's new stable version alone republishes nothing.
    Pre-release packages keep their exact pins, which carry a change on to the packages that pin it.
  - Every candidate is built twice, cleanly and apart, and both builds must give the same fingerprints. The candidate's
    feed holds the complete set, and a carried-forward package is checked against the record of the release that
    published it.
  - A consumer pre-tests a candidate with its manifest and its packages; a build of the tip publishes every package,
    and no longer stands in for that test. Dev-Workflows' upgrade command pins a consumer's direct and transitive
    references on the product to the manifest's versions, and checks the graph the restore resolved.
  - An ordinary release with nothing to publish is refused. The changelog says what changed for a consumer, the release
    notes list the packages published, and the manifest holds the whole inventory.
  - A packaged document names no release's version, and installs a package with `dotnet add package … --prerelease`.
- **Why:** under one version for every package, each release republished all 64, so a package nothing changed still
  showed a new version. Locali, which bundles the localization packages and compares the core's version a project takes
  with the one it was built against, found a difference at every Forma release, even one that left those packages
  alone. It then said so, held inconclusive a finding resting on what its own core doesn't define, and failed the run
  under `--strict-runtime`, until a release of Locali targeted the new version. A version that moves only with a change answers that for every package, rather than as
  Locali's special case, and leaves a product of any number of packages as easy to take as one, through its manifest.
- **Alternatives:**
  - one version for every package, which marks every package changed at every release;
  - an aggregate package standing for the product, which hides which package changed;
  - an independent semantic version for each package, which asks every change to judge its own compatibility;
  - raising a stable package's floors from an analysis of the members it uses;
  - a build of the tip standing in for a candidate's pre-test;
  - the changelog listing the packages a release published;
  - fingerprints recomputed under a new algorithm without republishing, which leaves the record unable to tell an old
    package from a changed one;
  - waiting for a Dev-Workflows release after `1.0.0`, such as `1.1.0`, since a project that doesn't turn the model on
    finds `1.0.0-rc.3` unchanged.

## A statically rendered world map shows its table's toggle

*December 17, 2026 · Decided by the maintainer, from the world map's review · Accepted · In force*

- **Decision:** a statically rendered world map puts its table behind its toggle whatever `ShowTable` says, as
  [the world map design](proposals/world-map-design.md#reading-the-values) states. A prerendered interactive map shows the toggle
  until it turns interactive.
- **Why:** static rendering leaves the range control out, and the table is otherwise hidden but for assistive
  technology, so a sighted reader on a keyboard alone had no way to the exact values. The toggle needs no script.
- **Alternatives:** leaving the table to `ShowTable` on a static page, which leaves that reader the readouts a pointer
  shows alone.

## A figure may draw its interactive marks with native elements

*December 17, 2026 · Decided by the maintainer, from the world map's review · Accepted · In force*

- **Decision:** a figure may use native HTML elements for interactive marks that form part of its drawing when the
  corresponding Forma component cannot represent them. Conventional controls surrounding the figure or appearing in its
  popovers must continue to use Forma components, as
  [the authoring standard](../.claude/skills/forma-authoring-components/SKILL.md) states. The world map's cluster marks
  are native buttons placed on its drawing, while the countries its popovers list, its table's choices and its choose
  command are `FormaButton`s.
- **Why:** a mark takes its look and its place from the drawing, which a button component has no reason to know. The
  rule holds for maps, charts and later figures alike, and keeps every conventional control on the library's own
  components.
- **Alternatives:** a `FormaButton` capability for drawing a figure's mark, which complicates the button for one case.

## The world map's densest classes border their countries in the surface in print, and its patterns keep their size

*December 17, 2026 · Decided by the maintainer, taking a session's recommendation from the map's review · Accepted · In force*

- **Decision:** in print and forced colors, the countries of the two densest steps, the dense crosshatch and the solid
  last step, take their borders in the surface color, and every other border keeps the text color, as
  [the world map design](proposals/world-map-design.md#rendering) states. The patterns keep their tile, 8 of the drawing's 1,000
  units across, at every width.
- **Why:** countries must stay distinguishable whatever their values. With every border in the text color, neighbors
  in those steps drew as one shape, and Western Europe printed as one black area. A coarser tile would make the smaller
  countries harder to read, and a phone's display draws the fine one crisply.
- **Alternatives:**
  - the surface for every border, which loses the outline of a country without a value, plain on the surface;
  - a last step short of solid, which leaves the dense crosshatch's neighbors merged;
  - a coarser tile at a narrow width.

## An early run's hold lets the browser load each script that passes

*December 17, 2026 · Decided by a session, fixing a `webassembly-early` check whose page stayed static with the input interop's initializer on its way for a minute · Accepted · In force*

- **Decision:** the hold passes a Forma initializer, and each script one that passed imports, by letting the browser's
  own request go on, and tells an import by the script the browser names as the request's referrer, as
  [the early runs](proposals/verification-design.md#early-runs) set out.
- **Why:** the hold fetched each script that passed itself, through the route, read the scripts it imports from its
  text and answered the browser's request with what it fetched. That fetch is a second request, made outside the
  browser, and when it fails Playwright drops the route handler's exception, so the browser's request is never
  answered and Blazor never starts. The referrer names the same scripts as the text did on every check page.
- **Alternatives:**
  - answering the browser's request once the hold's own fetch fails, which turns the stall into another failure
    rather than removing the request that fails;
  - reading each script's text from the browser's response, which keeps the routing of every other script waiting on
    that reading.

## The world map classes equal shares, as written, and dots only what can't be seen

*December 17, 2026 · Decided by the maintainer, taking a session's recommendation on the departures the map's first two steps made from its design · Accepted · In force*

- **Decision:** [the world map design](proposals/world-map-design.md) takes each departure:
  - without a host's breakpoints, each class takes an equal share of the values not yet classed, a run of the class's
    lowest value that fills its share is a class of its own, and a breakpoint whose nearest rounding would leave its
    class empty rounds up;
  - a value is classed as `ValueFormat` writes it;
  - a country takes a dot where its largest part spans fewer than 4 pixels at the map's width, the dot's target still
    24 pixels;
  - a single class writes its lowest and highest values beside its swatch;
  - `WorldMapCountries.Codes` lists the codes the map knows.
- **Why:** quantiles of all the values, with a breakpoint dropped where it would leave a class empty, draw one class for
  nine values of 1 and one of 100, and three for sixty values of 1 beneath forty others, where equal shares draw two
  and five. Classing as written keeps the legend and the table agreeing on every country's class. A 24-pixel threshold
  turns most of Europe, the Caribbean and the Gulf into clusters at a phone's width, while the table and the range
  control reach every country, as WCAG 2.5.8 accepts in place of a target. The codes let a host check its figures
  before the map refuses them.
- **Alternatives:**
  - quantiles of all the values, which empty classes where many values are equal;
  - classing the values themselves, which can shade two countries the legend writes alike in different classes;
  - a dot for every country smaller than a 24-pixel target, which hides the shades of the regions densest in
    countries.
- **Supersedes:** in part, [The world map is built as its design states](#the-world-map-is-built-as-its-design-states): its default classing.

## A third party's format is checked through Forma's packages in every full run

*December 16, 2026 · Decided by the maintainer, making the package probe built for Locali's request 52 a permanent check · Accepted · In force*

- **Decision:** the locale file format checks, `Forma.LocaleFileFormats.Integration.Tests`, hold the architecture's
  test as a third-party developer meets it. A format package, a library and applications in a fixture of their own
  take Forma through its packed packages alone, with no project reference to Forma and none of the repository's build,
  reading only the platform's package versions from it, as the examples do. The checks hold each application to
  finding, registering, embedding and reading the format with no line of it naming the format's type. The browser
  step runs them from the packages it packed for the examples, so they run in the full gate's examples job on each
  platform and stay out of the fast gate, as
  [the repository document](repository-structure.md#the-locale-file-format-checks) sets out.
- **Why:** the guarantee rests on what a package carries and what a consumer's build does with it, which no project
  within the repository exercises, since every one imports the localization targets from source. Packing is the full
  gate's work, so the checks read the packages the examples' step packed rather than packing their own.
- **Alternatives:**
  - the probe staying in `.sandbox`, run once, which leaves the guarantee unchecked by every change after it;
  - the checks running in the fast gate or through `dotnet test`, which would pack the solution for every commit.

## A locale file format is declared once, and the runtime names none

*December 16, 2026 · Decided by the maintainer, approving the architecture a session proposed after reviewing the first design for Locali's request 52, and the naming ledger it brought · Accepted · In force*

- **Decision:**
  - A format's `LocaleFileFormat` item, in the format's own project file, is its one declaration: its extension, its
    marker and its `ImplementationType`. The library's build writes `LocaleFileFormatAttribute` into the format's
    assembly from it, carries it in the format's package under `buildTransitive`, answers a project reference with it,
    and records each format reaching an application in `LocaleFileFormatReferenceAttribute`, as
    [the localization design](proposals/localization-design.md#locale-file-formats) states. Both attributes name the type
    `ImplementationType`.
  - Localization ships as three kinds of package: the contract, `Forma.Framework.Localization`; the runtime,
    `Forma.Framework.Localization.Runtime`, registered with `AddFormaLocalization()`; and a package for each format,
    `Forma.Framework.Localization.{Format}`, JSON's being `Forma.Framework.Localization.Json`. The contract and the
    runtime name no format, and JSON is declared by its own package, as any format is.
  - The runtime's types drop the `Json` prefix, `JsonStringLocaleFactory` becoming `StringLocaleFactory` and
    `JsonStringLocale<T>` becoming `StringLocale<T>`, and its log class is `LocalizationRuntimeLog`, since the contract
    has a `LocalizationLog`.
  - The architecture's test: a third party adds a format with no change to Forma or to Locali, and neither knows of it
    beforehand.
- **Why:** the build needs the item to embed a format's files, so writing the attributes from it keeps one
  declaration, which the build, the runtime and a tool all read. A format reaching a project through a package or a
  project reference brings what the build embeds and what the runtime reads together, and a package referenced
  without its build assets brings neither. A runtime naming no format reads a third party's as it reads JSON, and an
  application carries only the formats it reads.
- **Alternatives:**
  - the application's build deriving each format's implementation from a `LocaleFileFormatAttribute` the format's
    author writes, by a source generator or a task reading metadata, which keeps a second declaration beside the item
    embedding still needs and reads compile references rather than what the build embeds;
  - the runtime staying in the JSON package, which made JSON the one format the runtime knew and every application
    carry it.
- **Supersedes:** [The runtime reads every format an application's build records](#the-runtime-reads-every-format-an-applications-build-records).
- **Supersedes:** in part, [The library's build embeds every format's locale files](#the-librarys-build-embeds-every-formats-locale-files): its JSON declaration and its reasons.

## The runtime reads every format an application's build records

*December 16, 2026 · Decided by the maintainer, approving the design a session proposed for Locali's request 52 · Accepted · Superseded on December 16, 2026, by [A locale file format is declared once, and the runtime names none](#a-locale-file-format-is-declared-once-and-the-runtime-names-none)*

- **Decision:** a locale file format's `LocaleFileFormat` item names its format's type, an application's build records
  each such format in the application, and every source reads its files through every recorded format, each file
  through the format its extension names, as
  [the localization design](proposals/localization-design.md#the-runtime-reads-every-format-the-applications-build-records) states. It
  replaces the design's statement that a host registers the format it reads by, which no code carried out.
- **Why:** an application's locale files and its libraries' can be written in different formats, Forma's own in JSON,
  so the runtime reads several at once. A record the build writes needs no code of the host's, keeps each format under
  trimming, and lets the linter read the formats the runtime reads, as Locali asked.
- **Alternatives:**
  - a host registering its formats at startup, which a linter can't read, and which, forgotten, has every lookup
    answered in the source language;
  - the runtime finding formats by `LocaleFileFormatAttribute` in the loaded assemblies, which misses a format's
    assembly the application's code never names, since the compiler records only the references code uses.

## The world map is built as its design states

*December 16, 2026 · Decided by the maintainer, approving a session's proposal with changes of the maintainer's own · Accepted · Superseded in part on December 17, 2026, by [The world map classes equal shares, as written, and dots only what can't be seen](#the-world-map-classes-equal-shares-as-written-and-dots-only-what-cant-be-seen): its default classing*

- **Decision:** `FormaWorldMap` is built as [the world map design](proposals/world-map-design.md) states, and starts while the
  hold on every other new component stands:
  - it ships in an assembly of its own, from Natural Earth's countries in the Equal Earth projection, generated ahead
    of time with no dependency at run time;
  - it draws every code ISO 3166-1 assigns but Antarctica's, and `XK` for Kosovo, a country too small for a shape
    drawn as a dot;
  - it draws one geography, folding Natural Earth's two units without an ISO code into Cyprus and Somalia;
  - it shades five classes at the values' quantiles by default, or at breakpoints the host gives;
  - hovering, the keyboard's place and the selection are separate states, a tap selects without choosing, and the
    table chooses as the map does;
  - overlapping dots form clusters that list their countries.
- **Why:** the map is a general Forma component, so sales, orders or response times by country need nothing its
  parameters lack. Quantiles suit values spread over orders of magnitude, but move a country between shades when other
  countries' values change, so a host comparing periods gives fixed breakpoints. Dots at the label points of small
  countries can stand less than a pixel apart, so a larger dot alone can't make them reachable.
- **Alternatives:**
  - the 237 countries Natural Earth's 1:50m countries give, which leave out territories such as Réunion and Gibraltar;
  - national points of view on the borders, which would multiply the data to ship and maintain;
  - quantiles alone, and a continuous gradient, which leaves most countries in the lightest shade where one country's
    value dwarfs the rest;
  - choosing a country on its first tap, which would leave a touch reader no way to read a value without acting on it.
- **Supersedes:** in part, [No new component starts for now](#no-new-component-starts-for-now): for `FormaWorldMap` alone.

## A chart's value axis steps by what its format writes

*December 16, 2026 · Decided by a session, answering a host's request 51 · Accepted · Superseded in part on December 18, 2026, by [A chart's value axis steps by what its format writes at the scale's magnitude](#a-charts-value-axis-steps-by-what-its-format-writes-at-the-scales-magnitude): its resolution*

- **Decision:** a chart's value scale steps by a whole multiple of the smallest power of ten its `ValueFormat` writes
  apart from zero, so a format of whole numbers, such as `#,0`, steps by whole numbers, as
  [the charts design](proposals/charts-design.md#decision-summary) states.
- **Why:** a step finer than the format writes draws gridlines whose labels repeat or misstate their values, as counts
  under `#,0` drew `0, 0, 1, 1, 1`. The format is already where the host says how precisely its values are written, so
  a count's format says its values are whole.
- **Alternatives:** a parameter saying the values are counts, a second way to say what the format already says, which
  a chart with the format alone would still draw wrongly.

## A wide change set lands through an integration branch

*December 16, 2026 · Decided by the maintainer, approving a session's proposal · Accepted · Superseded on December 30, 2026, by [The check map keeps Forma's own selection, and leaves to CI what the machine can't run](#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run)*

- **Decision:** a change set whose browser checks hold more than 50 facts and theories, about 300 checks in their
  runtimes, or that reaches every check, runs its targeted checks, the probe proving a fix and the fast gate where it's
  made, and lands through an integration branch whose full gate in CI is its broad run, as
  [the verification design](proposals/verification-design.md#what-a-change-runs) states. `affected.ps1` counts the checks and
  says so, and runs none of them through the loop.
- **Why:** the loop took 40 minutes on one machine for a change reaching 384 facts and theories, where CI's full gate,
  split across machines, checked the change set in 18 minutes. Dev-Workflows has each change pass its whole affected set
  before it lands, so Forma asked Dev-Workflows for the same rule.
- **Alternatives:**
  - running a wide affected set on a snapshot while work goes on, which still holds a run slot for most of an hour and
    finds what the full gate finds;
  - a limit in checks rather than facts and theories, which `affected.ps1` can't count before the checks are listed.

## A change to the build's own scripts reaches no browser check

*December 16, 2026 · Decided by the maintainer, approving a session's proposal · Accepted · In force*

- **Decision:** a change to the build's own scripts, those under `scripts/build/` and `build.ps1`, reaches no browser
  check in a change's affected set. The build's own cases and the fast gate check it where it's made, and the full gate
  runs every check through it, as
  [the verification design](proposals/verification-design.md#what-a-change-runs) states.
- **Why:** the scripts drive the checks rather than build what they check, and a change to them reached every browser
  check. The loop took 40 minutes on one machine for 124 of the 129 classes of checks, before the web view's rows and
  the examples' checks, where the full gate checks every one in CI in 20 minutes.
- **Alternatives:** mapping each of the build module's functions to the checks it runs, which would follow every change
  to the module's structure for a reach that comes to every check for most of its steps.

## The library's build embeds every format's locale files

*December 16, 2026 · Decided by the maintainer, approving the design a session proposed for Locali's request 50 · Accepted · Superseded in part on December 16, 2026, by [A locale file format is declared once, and the runtime names none](#a-locale-file-format-is-declared-once-and-the-runtime-names-none): its JSON declaration and its reasons*

- **Decision:** a locale file format's package declares its format to the build with a `LocaleFileFormat` item, its
  extension and the marker its locale files match, and the library's build finds, names and embeds every format's
  files by one set of rules, as [the localization design](proposals/localization-design.md#a-format-declares-itself-once)
  states. JSON's declaration stays in the library's own build files.
- **Why:** one step naming every file keeps a format's files under the names the runtime reads and holds them to a
  pack's cultures with no rule of the format's own, and an item is read wherever MSBuild runs, .NET Framework among
  them, where a format's code doesn't load.
- **Alternatives:**
  - targets in each format's package that find and embed its own files, which would repeat the naming and the pack
    rules in every format;
  - the build loading a format's assembly to ask which files are its locale files, which fails under MSBuild on .NET
    Framework;
  - JSON's declaration moved to `Forma.Framework.Localization.Json`, which would stop a library referencing the core
    package alone from embedding its JSON files.

## No new component starts for now

*December 16, 2026 · Decided by the maintainer · Accepted · Superseded in part on December 22, 2026, by [The authorize route view is built now, on a branch of its own until `1.0.0` is released](#the-authorize-route-view-is-built-now-on-a-branch-of-its-own-until-100-is-released): for `FormaAuthorizeRouteView` alone · Superseded in part on December 16, 2026, by [The world map is built as its design states](#the-world-map-is-built-as-its-design-states): for `FormaWorldMap` alone · Superseded in part on December 30, 2026, by [A host's requests 96 and 99 are built now](#a-hosts-requests-96-and-99-are-built-now): for the reconnect notice*

- **Decision:** no component on [the roadmap](component-roadmap.md) starts until the maintainer lifts the hold,
  `FormaWorldMap`, which a host's request 49 asks for, among them. The work goes to fixing what Forma has: its
  defects, its failing and unexplained checks, and the requests that change its existing components or its build, as
  Locali's request 50 does.
- **Why:** the maintainer wants what Forma has fixed before it grows.
- **Alternatives:** designing and building `FormaWorldMap` next, as a session recommended once `FormaSideNavigation`
  was approved.

## A focus rule keeps a transparent outline beside its ring

*December 16, 2026 · Decided by the maintainer, approving what a session proposed · Accepted · In force*

- **Decision:** a focus rule draws the focus ring as a shadow beside a transparent outline of the ring's width, offset
  to where the ring stands, and never sets `outline: none`, as
  [the checking skill](../.claude/skills/forma-checking-components/SKILL.md) states. A test of every stylesheet under
  `src/` fails on a focus rule that removes its outline.
- **Why:** forced colors drops every shadow, so a ring drawn as a shadow over `outline: none` leaves a focused control
  with no mark at all. Forced colors draws a transparent outline in a system color, so the one declaration keeps the
  focus visible there and draws nothing elsewhere.
- **Alternatives:**
  - a rule in the base stylesheet forcing an outline on every focused element under forced colors, with
    `!important`, which would override the components that draw their own forced-colors focus;
  - a forced-colors rule in each component, which every new component would have to remember.

## The side navigation lays out its section and folds in place

*December 15, 2026 · Decided by the maintainer, approving the design a session proposed · Accepted · In force*

- **Decision:** `FormaSideNavigation` is built as [the side navigation design](proposals/side-navigation-design.md) states:
  - it takes the page as its child content and folds by its own width, through a container query;
  - a host gives its links as `SideNavigationGroup` and `SideNavigationLink` records, and the rule for the current
    page is one that `FormaLinkTabs` shares;
  - at a narrow width the links fold into a native `<details>` disclosure above the page, which pushes the page down.
- **Why:** a navigation stacked above the page at a narrow width is wide, so only a component holding the whole
  section can tell from its own width that it should fold, and a container query does so without script, in static
  and interactive pages alike. A disclosure opens without script and needs no placement, and `::details-content` draws
  its links in place at a wide width, so each link stands in the page once.
- **Alternatives:**
  - a navigation alone, placed by the host's layout and folded at a viewport width the host gives;
  - groups of `FormaLinkTabs`' `LinkTab`, whose trailing position and tab name mean nothing in a side navigation;
  - the links in a popover sheet over the page, as the share menu's static sheet is drawn.

## The loop, the Linux tier, the Showcase and the security scan take their own run slot

*December 15, 2026 · Decided by the session that took Dev-Workflows `1.0.0-rc.1` · Accepted · Superseded on December 25, 2026, by [Each script's heavy part runs through `Invoke-HeavyRun`](#each-scripts-heavy-part-runs-through-invoke-heavyrun)*

- **Decision:** `loop.ps1`, `linux.ps1`, `Start-Showcase.ps1` and `Invoke-SecurityScan.ps1` each take one of the
  machine's run slots themselves, and run as they are, never inside `Invoke-HeavyRun`, as
  [the verifying skill](../.claude/skills/forma-verifying/SKILL.md) states. Each holds its slot for its heavy part
  alone:
  - the loop, for a whole run of checks;
  - the Linux tier, for the life of its container;
  - the Showcase, while it builds, freeing the slot before it serves;
  - the security scan, around its scanner's container.
- **Why:** the tooling's run slots don't nest. A run that holds a slot and waits for a second can wait forever once
  the other slots are taken. A Showcase kept open would hold a slot for as long as it serves, so it takes one only
  while it builds.
- **Alternatives:**
  - wrapping each script whole in `Invoke-HeavyRun`, which would hold a slot for the whole life of a served host;
  - detecting a nested slot in the slot commands, which are Dev-Workflows' and not Forma's to change.

## A release leaves nothing open

*November 15, 2026 · Decided by the maintainer, who added to it on November 25, December 3 and December 4, 2026 · Accepted · In force*

- **Decision:** a release sequence starts from the repository's open GitHub issues, where the nightly run files each
  check that fails, as [Branches and releases](proposals/verification-design.md#branches-and-releases) sets out. Before the
  release commit goes to `candidate`:
  - each open issue is fixed, or its fixing commit found, by reproducing it filtered, repeated and under load;
  - each issue is closed by hand once its fix is reviewed, with a comment naming what was wrong, the fixing commit and
    the evidence that the fix works, such as the failure rate before it and the runs that pass after it;
  - whatever the release's own runs turn up, a check that fails only under load among them, is fixed and proven;
  - a fix known before the release goes into it, unless the maintainer puts it later.

  A commit carries no closing keyword, such as `Fixes`.
  [When a release is cut](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/docs/releases.md#when-a-release-is-cut)
  states the general rule: a release carries every fix known when its candidate is cut.
- **Why:** the nightly run opens an issue for each failing check, comments on it each night the check fails, and
  closes none. The open issues are where a flaky or failing check shows, so a release planned without them misses what
  blocks it. A closing keyword closes its issue unreviewed once its commit reaches `main`. A finding left open after a
  release is a loose end the maintainer has to raise again.
- **Alternatives:** releasing while a check that failed only under load was still being hunted, as Forma's
  `1.0.0-preview.27` was; scheduling known fixes for after the next release; and closing an issue before its fix is
  reviewed.

## Forma's word for the concept is localization

*November 14, 2026 · Decided by the maintainer, who had raised it once before · Accepted · In force*

- **Decision:** Forma's word for the concern is localization, and for a file or a culture it's locale, in code,
  documents, tests and the Showcase. The words around them are:
  - an **entry**, a key with its text, in a file, a source or the model;
  - a **text**, what a key maps to;
  - a **string**, what a locale serves its caller;
  - **localized** and **unlocalized**, whether a key has text in a culture;
  - **localize**, the verb: a file localizes a key.

  "Translation", "translator" and "translate" are retired for the concept. They keep their other senses, such as the
  glyph `Glyph.Translation`, the CSS `translate` property, the browser's `translate="no"` and a demo's Translate
  action.
- **Why:** one concept takes one word, as [the repository vocabulary](repository-vocabulary.md) asks of every concept.
  A second word for it makes a reader wonder whether the two differ, and it came back one plausible name at a time.
  Locali keeps the same vocabulary.
- **Alternatives:** "translation" as the word for it, in a design for the locale packs and again in the layout
  redesign's `LocaleTranslations` type and its Translations section.

## Forma's repository is public, and nothing committed names a private host or the legacy application

*November 4, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** Forma's repository is public, with its history as it stood, and so is Locali's. Nothing committed from
  then on names a private consumer of Forma or the legacy application its components replace: a commit, a document,
  code, a test's name or a fixture. Each is named by its role, "a host" or "the legacy application", as
  [Origins](repository-structure.md#origins) and [Consumers](repository-structure.md#consumers) name them. A commit's
  diff is checked for such names before it's made, and whatever names them stays in the ignored `.sandbox`.
- **Why:** everything committed is published at once: commit messages, documents, test names and fixtures.
- **Alternatives:** no record shows.

## A capability is one behavior, and a new aspect of it is an option

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** a capability the browser layer gives an element is one behavior, named for the capability, with one C#
  entry. A new aspect of the capability is an option on that behavior, in place of a sibling behavior and wrapper
  beside it. A supporting type, such as an option enum, sits beside the wrapper. Focus is the case: `DomFocus` attaches
  one interaction, and wrapping, the order of regions, roving and the element that takes the focus when its holder goes
  away are options of `FocusInteractionOptions`. Its script modules sit together in the focus folder, one concept to a
  module, as [The DOM watcher and engine](../.claude/skills/forma-scripting/SKILL.md#the-dom-watcher-and-engine) sets
  out. The maintainer took it in October 2026, on a day no record shows.
- **Why:** the behavior is focus, and handing the focus on is an aspect of it. A sibling for each aspect splits one
  capability across several classes and scripts, so a reader looks for it in several places.
- **Alternatives:** `FocusHandOff` beside `Focus`, a split a session made without a recorded decision, which was folded
  back into `Focus` as its `heir` option.

## Forma is one library, with no paid tier

*September 20, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** Forma is one library under one license. The composer and the explorer, with their Framework engines,
  are ordinary parts of it, in this repository. A paid tier is the maintainer's to raise, and a session proposes none.
- **Why:** the split's engineering cost fell on the free side: a package feed, a second Showcase, a packaged
  test-support project and contracts across two repositories. A permissive license, MIT then and Apache 2.0 from
  September 28, 2026, removed the boundary the split existed to serve. The maintainer holds the whole copyright, so a
  paid tier stays possible, and a proposal for one starts from this trade-off.
- **Alternatives:** a separate `Forma.Blazor.Pro` repository holding the composer and the explorer as a paid tier, made
  in September 2026 and folded back within days.

## A reference is favored over an id where it serves better

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** references, typed values and objects are favored over identifiers where they serve the design better,
  for the type safety and clarity they give. An id stays where it's the better choice: each place an id travels weighs
  the two and keeps the better one. A name holding an id says so, in the term the codebase already has for the value.
  `RuntimeKey` is the text form of `RuntimeId`, and it keeps its name on both sides of the interop boundary, as
  `runtimeKey` in the browser.
- **Why:** a bare name hides that it holds an id. Two names for one value, differing only in form, make a reader
  wonder whether the two differ.
- **Alternatives:** a bare `owner` holding a runtime id's text; and `OwnerId` beside `RuntimeId`, a second name for the
  same value.

## A test project has a README only where its code needs one

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** the rule that every project has a README, as
  [READMEs](../.claude/skills/forma-documenting/SKILL.md#readmes) sets out, covers the source projects: the packages,
  the internal assemblies, the locale packs and the Showcase. A test project gets one only where a contributor needs
  something its code doesn't show.
  `Forma.Framework.Localization.Runtime.Tests` is the model: its README lays out how its embedded fixtures' names meet the
  names the runtime derives from types, since moving a fixture changes what is tested.
- **Why:** a test project whose tests read plainly from their names has nothing for a README to say, and one written
  for it is churn.
- **Alternatives:** a README for every test project, which a session had begun writing.

## Forma's scale targets come from what any host may give it

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** a benchmark, a scale target or a performance budget is set from what a general-purpose component
  library is expected to carry and from the web's own thresholds, such as its 200-millisecond threshold for an
  interaction. A host can hand any view any number of items, so the data volumes of the hosts Forma serves set none of
  them. The legacy application and the hosts still give a component its real states, vocabulary, edge cases and
  behavior, as [Designing from what came before](../CLAUDE.md#designing-from-what-came-before) asks.
- **Why:** Forma is published to the public. A host's small numbers would justify a view that can't carry a larger
  set, a limit a public library can't assume.
- **Alternatives:** sizing the data view's list, cards and tree by the data the hosts Forma serves hold.

## A Showcase page's tabs come from its variant files

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** a Showcase page that needs tabs is split into variant files, one for each tab. A variant is a sibling
  file named `{Page}.{Variant}.razor`, such as `FormaEmojiPage.Twemoji.razor`, with a route of its own under the
  page's. The Showcase's catalog finds it by its name, and the layout draws the tab strip over the page, each tab a
  link to its page's route, labeled with its variant's name. A page draws no tab strip of its own.
- **Why:** the Showcase already has the convention, so a tab takes one file, and each tab has an address of its own.
- **Alternatives:** wrapping a page's demos in the library's tabs component inside the page, as a session first did for
  the data view's views.

## A concept gets a project of its own, however small

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** each concept is its own project and package, however small it is, laid out as
  [Solution structure](repository-structure.md#solution-structure) sets out. Small projects stay apart, and a session
  never proposes folding them into a shared core or common assembly, nor asks whether one is too small to be a
  project. The README, test project and project file each one carries are a cost the maintainer accepts for it.
- **Why:** a shared core is the assembly every other depends on. Nothing placed there can be reshaped, deprecated or
  removed without touching every consumer at once, so it only grows. A small assembly holding one concept can be
  replaced or retired on its own.
- **Alternatives:** folding the smallest dependency-free assemblies of the time, `Events`, `Timing` and
  `Emojis.Unicode`, into a shared `Forma.Framework` core, with a size under which a new primitive would join the core.

## Code that stays is written in its own language's idiom

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** everything in the repository that stays is written to the conventions, patterns and best practices of
  its own language, at the quality the library holds, whatever folder it sits in. A C# task program is held to the
  library's standard, and a PowerShell script is written as PowerShell. Only throwaway work, which lives in
  `.sandbox`, is exempt. [Task scripts](../.claude/skills/forma-verifying/SKILL.md#task-scripts) gives PowerShell's
  case: a here-string builds a file, never a `StringBuilder` appended a line at a time.
- **Why:** a pattern carried over from another language reads as that language in the wrong syntax. Whether code
  stays decides the quality it's held to.
- **Alternatives:** holding task scripts to a lower standard than the library, as `scripts/` was written when the
  maintainer raised it.

## Configuration sits in the file of the scope it applies to

*Recorded on December 15, 2026 · Decided by the maintainer · Accepted · In force*

- **Decision:** where a directory or a project has a `Directory.Build.props` or an `.editorconfig` of its own, such as
  `tests/Directory.Build.props` or `src/Blazor/Forma.Blazor/.editorconfig`, a setting for that scope goes in that
  file. The root files hold what is repository-wide, and reach into such a scope by neither a path glob nor an MSBuild
  condition naming a project.
- **Why:** a reach from the root repeats a boundary a nearer file already draws, breaks when something is renamed or
  moved, and puts the setting far from the code it governs.
- **Alternatives:** a `NoWarn` in the root `Directory.Build.targets` behind a condition naming `Forma.Blazor.Tests`,
  where `tests/Directory.Build.props` already set `NoWarn` for that scope; and sections of the root `.editorconfig`
  keyed by path globs for the JavaScript interop assembly and the tests.

## Decisions by area

### Releases and packages

- [`1.0.0-rc.10` carries every piece of agreed work, and its candidate waits for all of it](#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it)
- [`1.0.0-rc.9` is released once the take of Dev-Workflows `1.0.0-rc.11` lands](#100-rc9-is-released-once-the-take-of-dev-workflows-100-rc11-lands)
- [Forma takes Dev-Workflows `1.0.0-rc.11` once it's published](#forma-takes-dev-workflows-100-rc11-once-its-published)
- [`1.0.0-rc.9` carries request 101's first two items, and the rest wait for the release after it](#100-rc9-carries-request-101s-first-two-items-and-the-rest-wait-for-the-release-after-it)
- [`1.0.0-rc.9` carries the work in progress, next and on dev](#100-rc9-carries-the-work-in-progress-next-and-on-dev)
- [A release's package versions are decided in a job of their own](#a-releases-package-versions-are-decided-in-a-job-of-their-own)
- [`1.0.0-rc.7`'s candidate takes the fixes its pre-test found](#100-rc7s-candidate-takes-the-fixes-its-pre-test-found)
- [`1.0.0-rc.7` waits for a host's request 91](#100-rc7-waits-for-a-hosts-request-91)
- [`1.0.0-rc.7` takes a host's request 89, and the early Enter waits for the next release](#100-rc7-takes-a-hosts-request-89-and-the-early-enter-waits-for-the-next-release)
- [`1.0.0-rc.7` starts once the composer's failures are fixed or recorded](#100-rc7-starts-once-the-composers-failures-are-fixed-or-recorded)
- [Requests 86 and 87 are built now, and `1.0.0-rc.7` waits for what a consumer uses](#requests-86-and-87-are-built-now-and-100-rc7-waits-for-what-a-consumer-uses)
- [Forma takes Dev-Workflows `1.0.0-rc.8` with its next take of Dev-Workflows](#forma-takes-dev-workflows-100-rc8-with-its-next-take-of-dev-workflows)
- [`1.0.0-rc.6` takes the static rendering defects found before it](#100-rc6-takes-the-static-rendering-defects-found-before-it)
- [The text field driver pins the interop package exactly from `1.0.0` on too](#the-text-field-driver-pins-the-interop-package-exactly-from-100-on-too)
- [Each bUnit suite references the text field driver, which trim analysis leaves out and its reference pins](#each-bunit-suite-references-the-text-field-driver-which-trim-analysis-leaves-out-and-its-reference-pins)
- [The text field driver and the three composer fixes are designed](#the-text-field-driver-and-the-three-composer-fixes-are-designed)
- [`1.0.0-rc.5` ships without the text field driver and the three composer fixes](#100-rc5-ships-without-the-text-field-driver-and-the-three-composer-fixes)
- [A push to `candidate` packs the release's packages whatever its change reaches](#a-push-to-candidate-packs-the-releases-packages-whatever-its-change-reaches)
- [Three composer fixes wait for `1.0.0-rc.5`](#three-composer-fixes-wait-for-100-rc5)
- [Every pack validates each package against a baseline or declares it has none](#every-pack-validates-each-package-against-a-baseline-or-declares-it-has-none)
- [Forma's contract changes before `1.0.0` wherever a better design calls for it](#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it)
- [Forma's release candidates add compatibly](#formas-release-candidates-add-compatibly)
- [Forma's next release is its first release candidate, `1.0.0-rc.1`](#formas-next-release-is-its-first-release-candidate-100-rc1)
- [The complete set installs into a consumer written from the release manifest](#the-complete-set-installs-into-a-consumer-written-from-the-release-manifest)
- [Package validation compares a package with its previous release candidate or stable version](#package-validation-compares-a-package-with-its-previous-release-candidate-or-stable-version)
- [Forma takes Dev-Workflows `1.0.0-rc.3` before its next release](#forma-takes-dev-workflows-100-rc3-before-its-next-release)
- [`1.0.0-preview.32` carries the check's finished fixes, and the rest follows it](#100-preview32-carries-the-checks-finished-fixes-and-the-rest-follows-it)
- [Forma's packages take the version of the release that last changed them](#formas-packages-take-the-version-of-the-release-that-last-changed-them)
- [A release leaves nothing open](#a-release-leaves-nothing-open)

### The build and its checks

- [Android's checks come to the machine, and Examples and packages come with the affected set's design](#androids-checks-come-to-the-machine-and-examples-and-packages-come-with-the-affected-sets-design)
- [The check map keeps Forma's own selection, and leaves to CI what the machine can't run](#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run)
- [Every CI run that checks a commit runs every job](#every-ci-run-that-checks-a-commit-runs-every-job)
- [The take of Dev-Workflows `1.0.0-rc.11` lands on a full run in CI](#the-take-of-dev-workflows-100-rc11-lands-on-a-full-run-in-ci)
- [The affected set moves to Dev-Workflows' `Get-AffectedSet` after `1.0.0-rc.9`, from a design](#the-affected-set-moves-to-dev-workflows-get-affectedset-after-100-rc9-from-a-design)
- [This machine reads a path past 260 characters](#this-machine-reads-a-path-past-260-characters)
- [The affected set names the test projects a change reaches, by their references and the paths their tests read](#the-affected-set-names-the-test-projects-a-change-reaches-by-their-references-and-the-paths-their-tests-read)
- [A commit re-signed with its tree unchanged lands on the full run its tree passed](#a-commit-re-signed-with-its-tree-unchanged-lands-on-the-full-run-its-tree-passed)
- [The Linux tier removes, as it starts, what no run uses](#the-linux-tier-removes-as-it-starts-what-no-run-uses)
- [A change to the packages alone reaches the example hosts' checks, and a package's files are checked before it lands](#a-change-to-the-packages-alone-reaches-the-example-hosts-checks-and-a-packages-files-are-checked-before-it-lands)
- [Each script's heavy part runs through `Invoke-HeavyRun`](#each-scripts-heavy-part-runs-through-invoke-heavyrun)
- [Forma's documents check pins each document a package ships, by its own path](#formas-documents-check-pins-each-document-a-package-ships-by-its-own-path)
- [The Android JDK's checksums are pinned in the repository](#the-android-jdks-checksums-are-pinned-in-the-repository)
- [A CI job stops at a time limit, and a watchdog finds a stall](#a-ci-job-stops-at-a-time-limit-and-a-watchdog-finds-a-stall)
- [Leftovers are removed from the first listing on](#leftovers-are-removed-from-the-first-listing-on)
- [The security scan has the Showcase close each connection](#the-security-scan-has-the-showcase-close-each-connection)
- [The security scan is held to the pages the Showcase's home page links to](#the-security-scan-is-held-to-the-pages-the-showcases-home-page-links-to)
- [The check pages' policy allows Playwright's screenshot rule by its hash](#the-check-pages-policy-allows-playwrights-screenshot-rule-by-its-hash)
- [An early run's hold lets the browser load each script that passes](#an-early-runs-hold-lets-the-browser-load-each-script-that-passes)
- [A third party's format is checked through Forma's packages in every full run](#a-third-partys-format-is-checked-through-formas-packages-in-every-full-run)
- [A change to a document a check reads reaches that check](#a-change-to-a-document-a-check-reads-reaches-that-check)
- [A change to the build's own scripts reaches no browser check](#a-change-to-the-builds-own-scripts-reaches-no-browser-check)

### Records and the order of work

- [A host's requests 96 and 99 are built now](#a-hosts-requests-96-and-99-are-built-now)
- [Static rendering's phases wait, with every new feature, while Forma takes fixes alone](#static-renderings-phases-wait-with-every-new-feature-while-forma-takes-fixes-alone)
- [The popover is the browser rule's one named exception until it's Widely Available](#the-popover-is-the-browser-rules-one-named-exception-until-its-widely-available)
- [A command form renders into a section of its own, which the form outlet draws](#a-command-form-renders-into-a-section-of-its-own-which-the-form-outlet-draws)
- [The static rendering design and its plan are approved, each question as its recommendation stood](#the-static-rendering-design-and-its-plan-are-approved-each-question-as-its-recommendation-stood)
- [Every proposal stands in `docs/proposals/`, and the records trace it](#every-proposal-stands-in-docsproposals-and-the-records-trace-it)
- [Static rendering becomes a first-class mode, designed before it's built](#static-rendering-becomes-a-first-class-mode-designed-before-its-built)
- [A component's catalog entry is its name and one line](#a-components-catalog-entry-is-its-name-and-one-line)
- [The survey of replacing Forma's JavaScript with DOMQL is part of the DOM watcher and engine's plan](#the-survey-of-replacing-formas-javascript-with-domql-is-part-of-the-dom-watcher-and-engines-plan)
- [The designs and plans in `docs/accepted/` are approved](#the-designs-and-plans-in-docsaccepted-are-approved)
- [The security and verification plans retire](#the-security-and-verification-plans-retire)
- [The designs and plans no record shows approved stand in `docs/accepted/`, their approval unknown](#the-designs-and-plans-no-record-shows-approved-stand-in-docsaccepted-their-approval-unknown)
- [The roadmap takes the features status's live work, and its history stays at its last commit](#the-roadmap-takes-the-features-statuss-live-work-and-its-history-stays-at-its-last-commit)
- [The component catalog and the component roadmap stay beside the roadmap](#the-component-catalog-and-the-component-roadmap-stay-beside-the-roadmap)
- [Supersession pairs follow the superseded entry's own line](#supersession-pairs-follow-the-superseded-entrys-own-line)
- [No new component starts for now](#no-new-component-starts-for-now)
- [A row agents built gives their run time beside its measured time](#a-row-agents-built-gives-their-run-time-beside-its-measured-time)
- [Dev-Workflows `1.0.0-rc.7`'s record form lands with Forma's take of that release](#dev-workflows-100-rc7s-record-form-lands-with-formas-take-of-that-release)
- [Dev-Workflows' session's requests are approved work](#dev-workflows-sessions-requests-are-approved-work)

### The repository's conventions

- [Forma's repository is public, and nothing committed names a private host or the legacy application](#formas-repository-is-public-and-nothing-committed-names-a-private-host-or-the-legacy-application)
- [A capability is one behavior, and a new aspect of it is an option](#a-capability-is-one-behavior-and-a-new-aspect-of-it-is-an-option)
- [Forma is one library, with no paid tier](#forma-is-one-library-with-no-paid-tier)
- [A reference is favored over an id where it serves better](#a-reference-is-favored-over-an-id-where-it-serves-better)
- [A test project has a README only where its code needs one](#a-test-project-has-a-readme-only-where-its-code-needs-one)
- [Forma's scale targets come from what any host may give it](#formas-scale-targets-come-from-what-any-host-may-give-it)
- [A Showcase page's tabs come from its variant files](#a-showcase-pages-tabs-come-from-its-variant-files)
- [A concept gets a project of its own, however small](#a-concept-gets-a-project-of-its-own-however-small)
- [Code that stays is written in its own language's idiom](#code-that-stays-is-written-in-its-own-languages-idiom)
- [Configuration sits in the file of the scope it applies to](#configuration-sits-in-the-file-of-the-scope-it-applies-to)

### The composer

- [A paste's markup is measured as the sanitizer keeps it, and its text goes in where it's refused](#a-pastes-markup-is-measured-as-the-sanitizer-keeps-it-and-its-text-goes-in-where-its-refused)
- [The rich text canvas puts in a transfer's markup once the registered sanitizer has passed it](#the-rich-text-canvas-puts-in-a-transfers-markup-once-the-registered-sanitizer-has-passed-it)
- [The composer takes the host's answer once the host's handler completes](#the-composer-takes-the-hosts-answer-once-the-hosts-handler-completes)
- [The Preview's document stands in one element](#the-previews-document-stands-in-one-element)
- [A label waits out a composition in its block](#a-label-waits-out-a-composition-in-its-block)
- [A label's stored text is held under a name each page load makes](#a-labels-stored-text-is-held-under-a-name-each-page-load-makes)
- [The composer's editors commit an acceptance through the suggestions behavior](#the-composers-editors-commit-an-acceptance-through-the-suggestions-behavior)
- [A plugin's request leaves its dialog's Insert out](#a-plugins-request-leaves-its-dialogs-insert-out)
- [The composer's canvas and preview hold what their document positions](#the-composers-canvas-and-preview-hold-what-their-document-positions)
- [A bind of the document before the composer's change undoes the change, which waits on for its answer](#a-bind-of-the-document-before-the-composers-change-undoes-the-change-which-waits-on-for-its-answer)
- [A host's answer to the composer's change takes that change's place in its history](#a-hosts-answer-to-the-composers-change-takes-that-changes-place-in-its-history)
- [An Undo's restore takes the focus where the reader moved it in the meantime](#an-undos-restore-takes-the-focus-where-the-reader-moved-it-in-the-meantime)
- [The rich text canvas tells its own drag by its start and keeps what it moves as it was](#the-rich-text-canvas-tells-its-own-drag-by-its-start-and-keeps-what-it-moves-as-it-was)
- [A document the host binds is a state of the composer's history](#a-document-the-host-binds-is-a-state-of-the-composers-history)
- [A composer's canvas takes what a transfer carries unless its host bounds it](#a-composers-canvas-takes-what-a-transfer-carries-unless-its-host-bounds-it)
- [A composer's canvas takes at most a mebibyte of characters](#a-composers-canvas-takes-at-most-a-mebibyte-of-characters)
- [An editor of the composer shows a document of its own format alone](#an-editor-of-the-composer-shows-a-document-of-its-own-format-alone)

### Text and suggestions

- [A text field answers a write it took once, whatever the reader typed since](#a-text-field-answers-a-write-it-took-once-whatever-the-reader-typed-since)
- [A text field's edits commit a change the field made before they listened](#a-text-fields-edits-commit-a-change-the-field-made-before-they-listened)
- [Suggestions wait for a keyboard seen composing as it types](#suggestions-wait-for-a-keyboard-seen-composing-as-it-types)
- [A field names its suggestion list while no option is active](#a-field-names-its-suggestion-list-while-no-option-is-active)
- [`1.0.0-rc.5` ships a field naming its suggestion list before a desktop screen reader's editing is checked](#100-rc5-ships-a-field-naming-its-suggestion-list-before-a-desktop-screen-readers-editing-is-checked)
- [A suggestion's labels are held before its list shows it](#a-suggestions-labels-are-held-before-its-list-shows-it)
- [A search that never reached .NET closes its list](#a-search-that-never-reached-net-closes-its-list)
- [A field's suggestions read a stretch typed before they attached](#a-fields-suggestions-read-a-stretch-typed-before-they-attached)
- [One type for a range of text, after `1.0.0-rc.4`](#one-type-for-a-range-of-text-after-100-rc4)
- [The text edits carry the caret](#the-text-edits-carry-the-caret)
- [Suggestions are listed under their source's heading](#suggestions-are-listed-under-their-sources-heading)
- [A host makes its suggestions distinct to the reader](#a-host-makes-its-suggestions-distinct-to-the-reader)
- [Suggestions, labeled text and text insertion are built as their design states](#suggestions-labeled-text-and-text-insertion-are-built-as-their-design-states)
- [Inserted values aren't bidi-isolated](#inserted-values-arent-bidi-isolated)

### Focus, keyboard and pointer

- [A component moves the focus through its context, which ends the request with the connection](#a-component-moves-the-focus-through-its-context-which-ends-the-request-with-the-connection)
- [A click a component names is held until its scope registers, as its keys are](#a-click-a-component-names-is-held-until-its-scope-registers-as-its-keys-are)
- [A reconnect notice that offers Reload gives Resume the focus](#a-reconnect-notice-that-offers-reload-gives-resume-the-focus)
- [A check box no label encloses takes a finger's press around it](#a-check-box-no-label-encloses-takes-a-fingers-press-around-it)
- [A busy dialog takes no dismissal](#a-busy-dialog-takes-no-dismissal)
- [A closing dialog hands the focus to the element its owner names](#a-closing-dialog-hands-the-focus-to-the-element-its-owner-names)
- [The editor that takes a dialog's insertion takes the focus](#the-editor-that-takes-a-dialogs-insertion-takes-the-focus)
- [A toast stands above a modal dialog and outside its boundary](#a-toast-stands-above-a-modal-dialog-and-outside-its-boundary)
- [A control not yet ready keeps its focus](#a-control-not-yet-ready-keeps-its-focus)
- [A toolbar's roving focus skips a freeze pane's scroll arrows](#a-toolbars-roving-focus-skips-a-freeze-panes-scroll-arrows)
- [A shortcut matches the key in its place under a layout of another script](#a-shortcut-matches-the-key-in-its-place-under-a-layout-of-another-script)
- [A focus rule keeps a transparent outline beside its ring](#a-focus-rule-keeps-a-transparent-outline-beside-its-ring)

### Security

- [The bounds on what a reader's content costs](#the-bounds-on-what-a-readers-content-costs)
- [Foreign content stays the policy's, built in its own namespace](#foreign-content-stays-the-policys-built-in-its-own-namespace)
- [The sanitizer writes an element's text content escaped](#the-sanitizer-writes-an-elements-text-content-escaped)
- [The sanitizer removes a noscript with its content under every policy](#the-sanitizer-removes-a-noscript-with-its-content-under-every-policy)
- [A sanitized select holds only what every parser builds alike](#a-sanitized-select-holds-only-what-every-parser-builds-alike)
- [Sanitized markup stands in a container no host link, button or nobr encloses](#sanitized-markup-stands-in-a-container-no-host-link-button-or-nobr-encloses)
- [An embedded player's frame opens no popups](#an-embedded-players-frame-opens-no-popups)
- [Foreign content stays the policy's, proven contained](#foreign-content-stays-the-policys-proven-contained)
- [The sanitizer reopens no formatting element](#the-sanitizer-reopens-no-formatting-element)
- [A host vouches for a PDF the file viewer embeds](#a-host-vouches-for-a-pdf-the-file-viewer-embeds)
- [Sanitized markup stays inside its container](#sanitized-markup-stays-inside-its-container)
- [A file viewer embeds only a trusted PDF in an object](#a-file-viewer-embeds-only-a-trusted-pdf-in-an-object)

### Charts and the world map

- [A chart's render at long spans stays as it is until a slot's content is decided](#a-charts-render-at-long-spans-stays-as-it-is-until-a-slots-content-is-decided)
- [The chart layout finds a series' last value and a span's dates once](#the-chart-layout-finds-a-series-last-value-and-a-spans-dates-once)
- [The chart frame stays public, checking its own parameters](#the-chart-frame-stays-public-checking-its-own-parameters)
- [A chart refuses values and times its arithmetic can't hold](#a-chart-refuses-values-and-times-its-arithmetic-cant-hold)
- [A chart's value axis steps by what its format writes at the scale's magnitude](#a-charts-value-axis-steps-by-what-its-format-writes-at-the-scales-magnitude)
- [A statically rendered world map shows its table's toggle](#a-statically-rendered-world-map-shows-its-tables-toggle)
- [A figure may draw its interactive marks with native elements](#a-figure-may-draw-its-interactive-marks-with-native-elements)
- [The world map's densest classes border their countries in the surface in print, and its patterns keep their size](#the-world-maps-densest-classes-border-their-countries-in-the-surface-in-print-and-its-patterns-keep-their-size)
- [The world map classes equal shares, as written, and dots only what can't be seen](#the-world-map-classes-equal-shares-as-written-and-dots-only-what-cant-be-seen)
- [The world map is built as its design states](#the-world-map-is-built-as-its-design-states)
- [A chart's value axis steps by what its format writes](#a-charts-value-axis-steps-by-what-its-format-writes)

### Data views and virtualization

- [A narrow item's actions stand for a mouse while it rests on the item or the focus is inside it](#a-narrow-items-actions-stand-for-a-mouse-while-it-rests-on-the-item-or-the-focus-is-inside-it)
- [A data view orders only the drawn items a selection changes](#a-data-view-orders-only-the-drawn-items-a-selection-changes)
- [A data view reads its set in the set's own order for a selection's members](#a-data-view-reads-its-set-in-the-sets-own-order-for-a-selections-members)
- [A virtualizer takes no measured item smaller than a quarter of its size](#a-virtualizer-takes-no-measured-item-smaller-than-a-quarter-of-its-size)
- [A data view shows an error where its source fails to load](#a-data-view-shows-an-error-where-its-source-fails-to-load)
- [A virtualizing data view checks its master box by the members it selects](#a-virtualizing-data-view-checks-its-master-box-by-the-members-it-selects)
- [A statically rendered data view opens sorted as its address says](#a-statically-rendered-data-view-opens-sorted-as-its-address-says)
- [A data view leaves out what the browser or a source sends past what it can draw](#a-data-view-leaves-out-what-the-browser-or-a-source-sends-past-what-it-can-draw)

### Localization

- [Forma's texts prefer gender-neutral wording where it reads naturally, and Forma ships a language notice](#formas-texts-prefer-gender-neutral-wording-where-it-reads-naturally-and-forma-ships-a-language-notice)
- [A host's request 103 is left with the host](#a-hosts-request-103-is-left-with-the-host)
- [A plural field naming an argument it isn't given is a text that can't be evaluated](#a-plural-field-naming-an-argument-it-isnt-given-is-a-text-that-cant-be-evaluated)
- [A satellite assembly that can't load is logged](#a-satellite-assembly-that-cant-load-is-logged)
- [A localized text a translator broke shows its key's text](#a-localized-text-a-translator-broke-shows-its-keys-text)
- [A plural count is formatted in the formatting culture](#a-plural-count-is-formatted-in-the-formatting-culture)
- [A locale file format is declared once, and the runtime names none](#a-locale-file-format-is-declared-once-and-the-runtime-names-none)
- [The library's build embeds every format's locale files](#the-librarys-build-embeds-every-formats-locale-files)
- [Forma's word for the concept is localization](#formas-word-for-the-concept-is-localization)

### Components and services

- [An input scope's state a dropped connection cut short is set again, behind the host's policy](#an-input-scopes-state-a-dropped-connection-cut-short-is-set-again-behind-the-hosts-policy)
- [A call the runtime stops waiting for while its connection is down is cut short](#a-call-the-runtime-stops-waiting-for-while-its-connection-is-down-is-cut-short)
- [The file picker makes its input anew where a dropped connection cut its set-up short](#the-file-picker-makes-its-input-anew-where-a-dropped-connection-cut-its-set-up-short)
- [What a dropped connection cut short is made again, and the browser holds each attach under its owner's key](#what-a-dropped-connection-cut-short-is-made-again-and-the-browser-holds-each-attach-under-its-owners-key)
- [Forma's browser infrastructure is its own, typed and in two packages, in place of DOMQL](#formas-browser-infrastructure-is-its-own-typed-and-in-two-packages-in-place-of-domql)
- [The reconnect notice reloads the page only when Reload is pressed, in `1.0.0-rc.10`](#the-reconnect-notice-reloads-the-page-only-when-reload-is-pressed-in-100-rc10)
- [A language picker's empty mark stands apart by 3:1 wherever it's drawn, in `1.0.0-rc.10`](#a-language-pickers-empty-mark-stands-apart-by-31-wherever-its-drawn-in-100-rc10)
- [A language picker's empty mark is tinted inside by 3:1, in `1.0.0-rc.9`](#a-language-pickers-empty-mark-is-tinted-inside-by-31-in-100-rc9)
- [A measured survey of the components' round trips and recovery starts once `1.0.0-rc.9` is on NuGet](#a-measured-survey-of-the-components-round-trips-and-recovery-starts-once-100-rc9-is-on-nuget)
- [A text area holds a host's content at its strip's end, after the count](#a-text-area-holds-a-hosts-content-at-its-strips-end-after-the-count)
- [A script loaded ahead is loaded by `TryLoadAsync`, on the wrappers whose callers need it](#a-script-loaded-ahead-is-loaded-by-tryloadasync-on-the-wrappers-whose-callers-need-it)
- [A stepper draws every name whole](#a-stepper-draws-every-name-whole)
- [A field's controls center on its box](#a-fields-controls-center-on-its-box)
- [A popover opens a round trip after its render](#a-popover-opens-a-round-trip-after-its-render)
- [The reconnect notice carries its texts in each of the host's cultures](#the-reconnect-notice-carries-its-texts-in-each-of-the-hosts-cultures)
- [A host's request 100 is built now, the language picker's marks one circle at three fills](#a-hosts-request-100-is-built-now-the-language-pickers-marks-one-circle-at-three-fills)
- [A host's content stands at a text box's line end and in a text area's bottom strip](#a-hosts-content-stands-at-a-text-boxs-line-end-and-in-a-text-areas-bottom-strip)
- [The reconnect notice composes Forma's dialog and leaves the retries to Blazor](#the-reconnect-notice-composes-formas-dialog-and-leaves-the-retries-to-blazor)
- [An authorize route view keeps its page for the same person](#an-authorize-route-view-keeps-its-page-for-the-same-person)
- [A toast container's stack stays unbounded](#a-toast-containers-stack-stays-unbounded)
- [A toast container stands at the block-end where a host sets its block-start inset to `auto`](#a-toast-container-stands-at-the-block-end-where-a-host-sets-its-block-start-inset-to-auto)
- [The theme switch endpoint takes a switch at one address](#the-theme-switch-endpoint-takes-a-switch-at-one-address)
- [The authorize route view is built now, on a branch of its own until `1.0.0` is released](#the-authorize-route-view-is-built-now-on-a-branch-of-its-own-until-100-is-released)
- [The authorize route view is built as its design states](#the-authorize-route-view-is-built-as-its-design-states)
- [A browser-called handler runs its work at once](#a-browser-called-handler-runs-its-work-at-once)
- [A page drag the drop lost its token for is told by its start](#a-page-drag-the-drop-lost-its-token-for-is-told-by-its-start)
- [A print frame's language and a dropped transfer stay as they are](#a-print-frames-language-and-a-dropped-transfer-stay-as-they-are)
- [A breadcrumb takes its drops through the drop zone](#a-breadcrumb-takes-its-drops-through-the-drop-zone)
- [An explorer drag given up is told apart by the drop, not by its end](#an-explorer-drag-given-up-is-told-apart-by-the-drop-not-by-its-end)
- [A slider takes an off-step value at its nearest step](#a-slider-takes-an-off-step-value-at-its-nearest-step)
- [A tab added late takes its place in the strip](#a-tab-added-late-takes-its-place-in-the-strip)
- [A browser-called handler hands a host's failure to the renderer](#a-browser-called-handler-hands-a-hosts-failure-to-the-renderer)
- [A file viewer shows a file with no preview where its provider fails](#a-file-viewer-shows-a-file-with-no-preview-where-its-provider-fails)
- [A theme's revision stops at the highest whole number a script holds](#a-themes-revision-stops-at-the-highest-whole-number-a-script-holds)
- [A failed share is reported in the menu, and an external service's failure ends nothing](#a-failed-share-is-reported-in-the-menu-and-an-external-services-failure-ends-nothing)
- [The window manager goes on in its caller's context](#the-window-manager-goes-on-in-its-callers-context)
- [The side navigation lays out its section and folds in place](#the-side-navigation-lays-out-its-section-and-folds-in-place)
