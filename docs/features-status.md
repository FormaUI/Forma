# Features Status

## Current state

**Forma has 90 implemented components. It runs statically, under Interactive Server, WebAssembly and Auto, and in Blazor Hybrid on WPF, Windows Forms and MAUI on Windows. Every component is checked statically, under each interactive render mode and in a WPF web view, every call it makes to a script and every call back among it; each Blazor Hybrid host's setup is checked from its example; and an inventory holds every component to every render mode.** The product, infrastructure and release work that remains is tracked below, beside the [components still to build](#components-to-build).

| Measure | Now |
| --- | --- |
| Components | 90 implemented, as [the catalog](component-catalog.md) lists them, and 20 planned, as [the roadmap](component-roadmap.md) orders them |
| Packages | Every project under `src/` but the Showcase, released from `main` by `release.yml` to nuget.org and the organization's GitHub feed, the latest published release `1.0.0-rc.4` |
| Render modes | Interactive Server, WebAssembly and Auto implemented: every call a component makes to a script and every call back checked in each, and on the Server in WebKit, the engine of Safari and of Apple's web views, every runtime on a page following its culture coordinator, a client reading its host's own strings, and a host setting either arrangement up as the README says; static rendering implemented, every check page rendered statically with no enabled control that needs interactivity; Blazor Hybrid implemented on WPF, Windows Forms and MAUI on Windows, every component checked in a web view and each host's application set up as the README says; an inventory holds every component to a check page in every render mode |

The gate runs every check [the verification design](verification-design.md#gates) sets out, each platform's where the machine can run it. It passes locally on Windows and in CI on Linux, on Windows and on an Android emulator.

[The catalog](component-catalog.md) lists the components that exist and [the roadmap](component-roadmap.md) those to build. Each area's design under `docs/` is its contract, and an implementation plan beside a design carries the steps still to build it. [The feature history](../FEATURE-HISTORY.md) records what each month added and what it broke. This file tracks where each feature stands and the work that remains. "Implemented" means built and passing the gate; a feature waiting for the maintainer's approval stays in progress.

<a id="remaining-work"></a>

## Remaining work

| Work | State |
| --- | --- |
| [Components to build](#components-to-build) | Every new component held by the maintainer |
| [Blazor Hybrid on phones and Macs](#blazor-hybrid-on-phones-and-macs) | The component suite on iOS and Mac Catalyst |
| [The DOM watcher and engine](#the-dom-watcher-and-engine) | Steps 5 to 11 open, and one type for a range of text after `1.0.0-rc.4` |
| [The composer's later phases](#the-composers-later-phases) | Planned, and three fixes for `1.0.0-rc.5`: an asynchronous host's answer to an undo or a redo, a refused change's selections, and the markup a paste or a drop brings |
| [The build](#the-build) | Faster tests, a faster gate, builds in processes of their own, the examples' locale lint, the check loop, the affected-checks command, CI's full run in 15 minutes on four occasions alone, the SDK's pin following Microsoft's patches daily, and a time limit on every CI job, with a watchdog and download caches asked of Dev-Workflows |
| [Deterministic checks](#deterministic-checks) | All eight steps landed in `1.0.0-preview.28`; three intermittent failures left to name |
| [The input router's host routes](#the-input-routers-host-routes) | Installed on every interactive page with a Forma component |
| [A host's integration](#a-hosts-integration) | Fifteen findings, all fixed |
| [A host's requests](#a-hosts-requests) | Nine components implemented, forty-five changes fixed and one already met; a text field driver for a host's component tests, planned for `1.0.0-rc.5` |
| [A second host's requests](#a-second-hosts-requests) | Three answered for `1.0.0-rc.3`: a route view keeping the page's layout while the next page is authorized, a data view's item a press acts on taking the pointer, and a toast standing above an open modal dialog; a composer dialog writing text implemented for `1.0.0-rc.4`; suggestions on a typed character designed and approved, their contract, popovers placed within the part of the page the reader sees and suggestions in the text fields and the composer's editors implemented for `1.0.0-rc.5`, with [their plan](suggestions-implementation-plan.md) open; one period where a hole's value and the text both bring one, a composer dialog filling a phone's screen and a plugin's dialog without the shell's Insert, fixed for `1.0.0-rc.5`; a freeze pane a finger pans along its axis, a check box's label a touch target tall and a breadcrumb's links a touch target each way, fixed for `1.0.0-rc.4` |
| [Locali's requests](#localis-requests) | A locale file inspected through the runtime's parser, fixed in `1.0.0-preview.31`; another format's locale files embedded by the build, a lookup answered from them, a pack referenced as a project read, the emoji picker's count in Hebrew and Spanish, and a `.resx` locale file embedded as written, fixed in `1.0.0-preview.32` |
| [Package versions](#package-versions) | Turned on with Dev-Workflows `1.0.0-rc.3`, first released in `1.0.0-rc.1`, every pack validating each package against a baseline |
| [A security check](#a-security-check) | Every step in place |
| [A stability check](#a-stability-check) | Done: fixed in `1.0.0-preview.32` and on `dev` for `1.0.0-rc.1`, its two costs and a large selection's measured and cut, a long chart's render open for the maintainer |
| [Themes](#themes) | Steps 1 to 11 landed, and 12 and 13 on every platform but iOS and Mac Catalyst, which wait on a Mac |
| [The Showcase's review modes](#the-showcases-review-modes) | Planned, nine steps open, the pointer emulation's prototype and the preview first |

- **One component at a time,** built, reviewed and approved before the next starts, as the working rules in `CLAUDE.md` set out.
- **A change is a commit,** each passing its own checks, and the full gate runs at integration and release, as [the verification design](verification-design.md#gates) sets out.
- **The contract changes before `1.0.0` wherever a better design calls for it:** correctness, consistency, maintainability and the quality of the public API come before compatibility, and each break says in [the changelog](../CHANGELOG.md)'s entry what changed, why and how to migrate, as [the decision record](decisions.md#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it) sets out. Package validation still compares each package with its previous release candidate or stable version, so a deliberate break passes through the package's compatibility suppressions and an accidental one fails. From `1.0.0`, a patch fixes, a minor release adds compatibly, and only a major release breaks. Before the first release, breaking changes were made directly, as [the feature history](../FEATURE-HISTORY.md) lists what each month broke.
- **Documents move with their change.** A design, a README, the catalog, the roadmap, this file and the changelog change in the commit that changes what they describe.

<a id="features"></a>

## Features

Each feature, the document that states it, its state, and the month it first landed, which [the feature history](../FEATURE-HISTORY.md) records, or for a feature that lands after the first release, the release it first shipped in, which [the changelog](../CHANGELOG.md) records.

### Components

| Feature | Contract | State | Since |
| --- | --- | --- | --- |
| Authorization: the authorize route view | [Catalog](component-catalog.md#formaauthorizerouteview), [authorize route view design](authorize-route-view-design.md) | Implemented | [`1.0.0-rc.3`](../CHANGELOG.md#100-rc3) |
| Bars: the toolbar, the search and selection toolbars, the status strip | [Catalog](component-catalog.md#formatoolbar), [toolbar design](toolbar-design.md) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Buttons: the button, close, eye and toggle buttons | [Catalog](component-catalog.md#formabutton), [icon buttons design](icon-buttons-design.md) | Implemented; eight more icon buttons [planned](#components-to-build) | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Charts: the line and bar charts | [Charts design](charts-design.md) | Implemented | [`1.0.0-preview.14`](../CHANGELOG.md#100-preview14) |
| Collections: the sortable list | [Catalog](component-catalog.md#formasortablelisttitem) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Feedback: dialogs, popovers, toasts, the spinner, status badges and the capacity indicator | [Catalog](component-catalog.md#formadialog), [popover design](popover-design.md) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Files: the file picker, uploader and viewer and the image picker | [Catalog](component-catalog.md#formafileviewer), [resources design](resources-design.md) | Implemented; the media picker [planned](#components-to-build) | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Inputs: seventeen fields, text, numbers, currency, choices, dates and times among them, each in the field chrome | [Catalog](component-catalog.md#formafield), [time inputs](time-inputs-design.md), [currency input](currency-input-design.md) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Layout: backdrops, stacks, frames and chromes, the command area, the freeze pane, the splitter and tabs | [Catalog](component-catalog.md#formabackdrop) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Maps: the world map | [World map design](world-map-design.md) | Implemented | [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32) |
| Media: the video player | [Catalog](component-catalog.md#formavideoplayer), [media design](media-design.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Menus: the drop-down, overflow and share menus | [Catalog](component-catalog.md#formadropdownmenu), [share design](share-design.md) | Implemented; the context menu [planned](#components-to-build) | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Navigation: the breadcrumb, pagination and link tabs | [Catalog](component-catalog.md#formabreadcrumb) | Implemented | [July 2026](../FEATURE-HISTORY.md#2026-07) |
| Page: the page title and the document head | [Catalog](component-catalog.md#formapagehead) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Symbols: icons, emoji and the emoji picker | [Catalog](component-catalog.md#formaicon), [glyph artwork specification](glyph-artwork-specification.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Windows: managed windows and the rest area | [Catalog](component-catalog.md#formawindow), [window design](window-design.md) | Implemented; the launch bar [planned](#components-to-build) | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| Input scopes and the input inspector | [Catalog](component-catalog.md#formainputscope), [input router design](input-router-design.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| Virtualization, `FormaVirtualize` | [Virtualization design](virtualization-design.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |

### Products

| Feature | Contract | State | Since |
| --- | --- | --- | --- |
| The data view: one engine over a grid, a list, cards and a tree, with its sort menu and view switch | [Data view design](data-view-design.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| The explorer | [Explorer design](explorer-design.md) | Implemented, its content on the data view | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| The composer, its rich text editor and its plugins | [Composer design](composer-design.md) | Implemented through its phases 1 to 3, 5 and 8; [later phases](#the-composers-later-phases) planned | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| The gallery | [Gallery design](gallery-design.md) | Planned | — |

### Foundations

| Feature | Contract | State | Since |
| --- | --- | --- | --- |
| The component bases and the component context | [Component foundations design](component-foundations-design.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| Design tokens, backdrops and theming | [Styling and theming](../README.md#styling-and-theming) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Themes: named themes in a light and a dark scheme, the reader's choice kept and switched in place | [Theme design](theme-design.md) | [In progress](#themes): a theme and a scheme drawn wherever an element names them, Forma's in both schemes and Forma High Contrast beside it | — |
| The culture state and the switch | [Culture design](culture-design.md) | Implemented, coordinated across a page's circuits and WebAssembly runtimes, in an application's own cultures where it provides them | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| Culture addresses | [Culture addresses](culture-design.md#culture-addresses) | Implemented, in coordination, in every runtime | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Pages with a path in each culture | [Pages with a path in each culture](culture-design.md#pages-with-a-path-in-each-culture) | Implemented: a page a host declares with its path in each culture and a fallback, read by its links, its alternate addresses, a switch, a web view following its application, the server's redirect and an interactive landing | [`1.0.0-preview.21`](../CHANGELOG.md#100-preview21) |
| Localization and locale packs | [Localization design](localization-design.md) | Implemented: every locale file, in whatever layout its project chose, read into one entry, a culture, an assembly, a type and a key with its text, and embedded by the build from its entry; the text chosen by culture, then source; a conflict within a source logged by the runtime and reported by the locale lint as an error; a WebAssembly client and a Web App's server reading the host's strings; code written against Microsoft's `IStringLocalizer` reading the same strings through `Forma.Framework.Localization.StringLocalizerAdapter` | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| The input router | [Input router design](input-router-design.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| The browser transfer, text edits and the edit boundary | [Browser transfer design](browser-transfer-design.md) | Implemented: every value a reader can make large crosses under Blazor's default hub limit, in every runtime; text fields and the rich text editor send their edits; an action in a form, a host's own form's submit and validation among them, waits for every field, a composer among them, and acts on the text as the reader left it when they invoked it | [November 2026](../FEATURE-HISTORY.md#2026-11) |
| The DOM watcher and engine | [DOM watcher and engine design](dom-watcher-engine-design.md) | Implemented for focus, scrolling, intersection, autofill and size; [the rest](#the-dom-watcher-and-engine) open | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| Suggestions, labeled text and text insertion: a host's list opened at the caret in the text fields and the composer | [Suggestions design](suggestions-design.md) | In progress: text insertion, dialog cancellation, the suggestions contract, `Forma.Framework.Suggestions`, the anchored popover's visual viewport, the browser's half of a suggestion session and suggestions in `FormaTextBox`, `FormaTextArea` and the composer's editors and labeled text in the composer implemented, [one step](suggestions-implementation-plan.md) open | — |
| The window manager | [Window design](window-design.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| Resources, files and the catalog | [Resources design](resources-design.md), [`Forma.Framework.Catalog`](../src/Framework/Forma.Framework.Catalog/README.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Sharing | [Share design](share-design.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Icons and glyphs | [Glyph artwork specification](glyph-artwork-specification.md), [`Forma.Framework.Icons`](../src/Framework/Forma.Framework.Icons/README.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Emojis | [`Forma.Framework.Emojis`](../src/Framework/Forma.Framework.Emojis/README.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Media | [Media design](media-design.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Feedback services | [`Forma.Framework.Feedback`](../src/Framework/Forma.Framework.Feedback/README.md) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Sanitization | [`Forma.Framework.Sanitization`](../src/Framework/Forma.Framework.Sanitization/README.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |
| Plugins | [`Forma.Framework.Plugins`](../src/Framework/Forma.Framework.Plugins/README.md) | Implemented | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| Currencies | [`Forma.Framework.Currencies`](../src/Framework/Forma.Framework.Currencies/README.md) | Implemented | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| Events and debouncing | [`Forma.Framework.Events`](../src/Framework/Forma.Framework.Events/README.md) | Implemented | [March 2026](../FEATURE-HISTORY.md#2026-03) |
| Typed CSS values | [`Forma.Framework.Css`](../src/Framework/Forma.Framework.Css/README.md) | Implemented | [July 2026](../FEATURE-HISTORY.md#2026-07) |
| JavaScript interop | [`Forma.Framework.JavaScript.Interop`](../src/Framework/Forma.Framework.JavaScript.Interop/README.md) | Implemented | [August 2026](../FEATURE-HISTORY.md#2026-08) |

### Hosting

| Feature | Contract | State | Since |
| --- | --- | --- | --- |
| The server half, `AddFormaServerIntegration` and `FormaPageHead` | [`Forma.Blazor.Server`](../src/Blazor/Forma.Blazor.Server/README.md) | Implemented | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| The WebAssembly half, `AddFormaWebAssemblyIntegration` | [WebAssembly design](webassembly-design.md) | Implemented: every call a component makes to a script and every call back checked under WebAssembly and Auto, each runtime following the page's culture coordinator, an independent client culture and a standalone app's page included, a client reading its host's own strings, and the README's setup an example host for each arrangement | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| Trimming | [The client's build](webassembly-design.md#the-clients-build) | Implemented: every client library trimmed, Forma's analyzer keeping each type crossing the interop serializable and its generator keeping those types' members with their library | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| Blazor Hybrid, the WebView half | [WebView design](webview-design.md) | Implemented on WPF, Windows Forms and MAUI on Windows: `AddFormaWebViewIntegration`, one culture across an application's web views or [a culture per web view](culture-design.md#a-culture-per-web-view), a host's own strings embedded in its application, every component checked in a web view, and the README's setup an example host for each | [November 2026](../FEATURE-HISTORY.md#2026-11) |
| Blazor Hybrid on Android, iOS and Mac Catalyst | [WebView design](webview-design.md#native-operations) | In progress: the MAUI example host builds for Android from the packages and runs on an emulator in CI, its web view driven by its smoke check on Android, every component checked in an Android web view, and builds for iOS and Mac Catalyst in CI on a hosted Mac, saving, printing and sharing through the platform's share sheet with `Forma.Framework.Browser.Maui`; the components are not yet driven on iOS and Mac Catalyst | — |

### Build and verification

| Feature | Contract | State | Since |
| --- | --- | --- | --- |
| The gate and CI on Linux and Windows | [Build and verification](repository-structure.md#build-and-verification) | Implemented, Android's checks in [the environment the repository declares](repository-structure.md#the-android-environment), its JDK and its emulator, on every machine and in CI alike | [September 2026](../FEATURE-HISTORY.md#2026-09) |
| The browser check | [Tests](repository-structure.md#tests) | Implemented | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| The early runs: every component checked as a reader meets it on a page still loading, its scripts held back | [Verification design](verification-design.md#early-runs) | Implemented, required of every full run in CI | [`1.0.0-preview.24`](../CHANGELOG.md#100-preview24) |
| The Showcase's review modes: a page in each device, pointer, theme, scheme and direction, and side by side | [Showcase design](showcase-design.md) | [Planned](#the-showcases-review-modes) | — |
| The screen reader check | [Screen reader checks design](screen-reader-checks-design.md) | Implemented | [October 2026](../FEATURE-HISTORY.md#2026-10) |
| Releases | [Build and verification](repository-structure.md#build-and-verification) | Implemented: each release published from its signed tag on `main` to nuget.org and the organization's GitHub feed, and proven against what it published: a consumer outside the repository reading a locale pack it restored from a feed into an empty cache, and a project outside it declaring `IsLocalePack` packing as a pack | [September 2026](../FEATURE-HISTORY.md#2026-09) |

<a id="components-to-build"></a>

## Components to build

The maintainer holds every new component for now, as [the decision record](decisions.md#no-new-component-starts-for-now) states, so fixes come first. [The roadmap](component-roadmap.md) orders what is built once the hold ends: the notes editor, export button, design picker and font picker; the permission matrix, product options editor and filter editor; the remaining icon buttons; the context menu; the media picker; the launch bar; the gallery; and the image editor.

<a id="blazor-hybrid-on-phones-and-macs"></a>

## Blazor Hybrid on phones and Macs

A MAUI application on Android builds from Forma's packages, in Release and trimmed, and runs on an emulator in CI,
where its smoke check on Android drives its web view: its strings switching with the culture, its stylesheets and
its share menu reaching the share sheet. On iOS and Mac Catalyst it builds in CI on a hosted Mac carrying Xcode 27,
reported beside Android's without holding a release to it. Each saves, prints and shares
through the platform's share sheet with
[`Forma.Framework.Browser.Maui`](../src/Framework/Forma.Framework.Browser.Maui/README.md), as the WebView design's
[native operations](webview-design.md#native-operations) set out. Every component's check page runs on Android
as a runtime of its own beside the Web App's and WebView2's, in a check host of its own on an emulator, nightly
on `dev`, on every push to `candidate` and on demand in CI, and in Playwright's WebKit, the engine of Apple's web
views, in the browser check. What remains is the component suite on iOS's simulator and a Mac, whose `WKWebView` a
check reaches through Safari's remote inspector.

<a id="the-dom-watcher-and-engine"></a>

## The DOM watcher and engine

[Its plan](dom-watcher-engine-implementation-plan.md) has landed the component context's disposal, the watcher and engine, intersection and focus, steps 0 to 4, and of step 11 the autofill and size observations. Steps 5 to 11 move the rest of the browser work onto them: DOMQL as the language a component's queries are written in, the input router's participation, and each remaining behavior, operation and component script, retiring the kind folders as each empties.

DOMQL's language now lives in Nexo, which was ported out of DOMQL, and DOMQL has moved onto it in its own repository. C# reaches DOMQL through [DOMQL.NET](https://github.com/FormaUI/DOMQL.NET), DOMQL's own .NET host, which carries every request, snapshot and occurrence between them; step 5 builds on its first release, once it meets the four needs of Forma's [the order of the work](forma-javascripts-domql-replacement.md#the-order-of-the-work) lists. The queries [the DOM watcher and engine design](dom-watcher-engine-design.md) writes as examples predate the notation DOMQL took with Nexo, which [replacing Forma's JavaScript with DOMQL](forma-javascripts-domql-replacement.md) writes, and are brought up to it with the design.

**One type for a range of text** waits for a change of its own after `1.0.0-rc.4`. `Forma.Framework.Browser` holds two public records for one: `TextSelection`, which the selection watch uses, and `TextRange`, which a selection read and `TextChange`'s `Selection` and `PreviousSelection` use. Merging them breaks contracts that hosts' text fields reach, as [the decision record](decisions.md#one-type-for-a-range-of-text-after-100-rc4) sets out.

<a id="the-composers-later-phases"></a>

## The composer's later phases

[Its plan](composer-implementation-plan.md) leaves three phases open: the Markdown and code editors with `Forma.AddOns.Composer.Markdown`; the satellite capabilities, `Forma.AddOns.Composer.TextMate`, `.KaTeX` and a hardened sanitizer; and the page designer, with its palette, canvas, widget tree and the text widget hosting the rich text editor, which lands last since it composes everything else.

- **Three fixes are planned for `1.0.0-rc.5`**, as [the decision record](decisions.md#three-composer-fixes-wait-for-100-rc5) sets out:
  - *An asynchronous host's answer to an undo or a redo.* A host whose handler completes after it renders first renders
    the composer back with the document it held before the undo or the redo. Fixing it has the composer know when the
    host's handler completes.
  - *A refused change's selections.* A host refusing a change binds back the document before it, so the change waits
    for an answer, and the next document the host binds for another reason takes the change's place with the
    change's selections. The same knowledge of when the handler completes fixes it.
  - *The markup a paste or a drop brings.* The canvas keeps the style declarations the browser's sanitizer keeps, which
    the registered policy drops from the document, so the canvas shows what the document doesn't hold, and the inline
    styles a browser copies with a page's text reach the document. Fixing it passes that markup through the registered
    policy before the canvas takes it, and drops the declarations that change nothing the canvas shows.
- **An input trigger fires nothing yet.** A plugin declares a `ComposerInputTrigger`, and the command registry routes its command, but no editor watches its text for one. Before an editor does, the work examines whether it can share the text observation and matching that [the suggestions design](suggestions-design.md#concepts) sets out.

<a id="the-build"></a>

## The build

- **Faster tests.** The suite runs in about 13 seconds on the build on disk, its test projects side by side. The explorer's component tests stand in classes named for their subjects, which run side by side too, taking 5 seconds where one class of 129 took 16, and so do the data view grid's, the data view's project taking 11 seconds in the fast gate where it took 15 to 19, and so do the Office provider's, its 37 tests taking 1.4 seconds where one class of them took 2.9. What remains: the localization build's integration tests set the full suite's time, one of them running a build for 9 seconds.
- **A faster gate.** The format check reads each tracked C# file's whitespace, line endings, final newline and charset in about 6 seconds, where it took 132, the build holding the code style; the test step runs on the build the gate has just made; the build's own cases and the task scripts' contract run side by side, in about 20 seconds where they took 60; a filtered browser run builds its checks and their hosts once, through a solution filter, and starts the host and the components host from that build rather than publishing them, so the chart checks in two runtimes take about a minute where the step spent four minutes building and publishing before its first check; a filtered Android run builds the check host untrimmed, as a plain package, the narrow grid's eight checks taking three minutes where they took nine; a build outside CI stamps no commit into its assemblies, so a build after a commit finds the projects it didn't change up to date, a 50-second no-op where it compiled the solution again; and a change set's gate runs in one kept worktree, moved to each commit, the steps the set reaches. What remains: the locale lint's 32 seconds, which are the linter's own, loading the solution, and which a faster Locali takes up.
- **Builds in processes of their own.** Every project or solution built from the command line in the repository, by the
  gate or by hand, starts build processes of its own and uses no MSBuild server, as `Directory.Build.rsp` asks, so it
  holds each project under the path as it spells it itself. A server or a worker node an earlier build left held a
  project under that build's spelling, and a build spelling the drive letter in the other case listed
  `Forma.Framework.Culture.Browser.Interop`'s JS initializer twice and stopped in its compression; the incremental build
  takes the time it took before.
- **The examples' locale lint.** From Locali 1.0.0-preview.27 a run given a solution reads the files of the projects
  it loads alone, so `Forma.Examples.slnx` is linted in a run of its own. The examples restore only once their
  packages are packed, so the browser step makes the run, after it has published every example, on Windows, where
  the Blazor Hybrid examples publish; elsewhere the gate names it among the checks the machine couldn't run. The run
  reads a linting configuration of the examples' own, in `examples/`, which allows the locale files each example's
  build embeds.
- **Browser checks in seconds.** A browser run's feed says where its time goes: each phase of the step, and what the
  checks' process spends beside its checks, its own start, Playwright's, each browser's launch and each host's start.
  The menus' 24 checks in the Server and WebAssembly, rerun through `browser.ps1` with nothing changed, spent 108 of 182
  seconds building, 8 listing the checks, 3 finding the hosts' build and 5 starting the checks' process, Playwright,
  Chrome and the components host, beside 56 running the checks. `loop.ps1` keeps a build of the checks and their hosts,
  and the components host itself, running between runs, builds only what changed since its last build, and of the hosts
  only those the checks it runs open: the same rerun takes 50 seconds, 6 of them beside the checks, and after a change
  to a check, which builds the checks' project alone, 113 where it took 192; after a change to a component, which builds
  what the component reaches, 203 where it took 275. One check, the overflow menu's on the Server, reruns in 7 seconds
  where `browser.ps1` took 176, and after a change to it in 39 where it took 201. Every time was taken on a machine two
  other browser runs kept busy, its processor near full, as both runs met it. The checks' project alone builds after a
  change to a check in 10 to 13 seconds where it took 37 to 41, with two other runs on the machine, since the disposal
  analyzer, CA2000, follows a disposable one call deep in it rather than three, which took most of its compile time;
  one call deep reports every leak three calls deep reports in a probe of how a check holds what it disposes. The
  components host builds after a change to a component's code and stylesheet in about 25 seconds where it took 45 to
  52, and after a change to its library's public members in 36 to 41 where it took 58 to 70, in one build process
  rather than one for each core, each of which compiled the localization's build tasks and evaluated the projects
  again; the overflow menu's check on the Server reruns through the loop after such a change in 42 seconds.
  `affected.ps1` computes a change set's
  browser checks from Git, following each change through the types naming what it changed to the pages and hosts naming
  them, each check with the chain that chose it, and runs them through the loop, up to 50 facts and theories; a change
  set reaching more lands through an integration branch, whose full run checks it. CI's full run checks each platform's
  browser check beside its gate rather than after it: one job builds the checks, publishes their hosts side by side and
  archives that build, six shares of the checks on Windows and three on Linux run on it, the components' early runs in
  two more, and another job packs the solution and runs the checks of the examples; the Android checks run in two
  shares, each on an emulator of its own. It ran the same checks as the last candidate's run in 15 minutes where that
  took 46, its longest job the Windows examples' 15 minutes where the Windows gate's took 45. It runs on an integration
  branch, `candidate`, the nightly run and a run dispatched by hand alone, and files issues on the nightly run alone; a
  push runs nothing, its author having run the fast gate first. What remains:
  - the components host's build after a change to a component, about 25 seconds, the component's library compiling for
    5 of them and the 50 projects the change leaves up to date taking most of the rest;
  - each WebAssembly check starting its runtime anew, in a browser context of its own: the page is interactive about 2
    seconds after it opens, its 213 files, 7.6 MB, fetched from the local host within 0.6 of them. A context kept
    between checks, its storage cleared, fetches nothing and is interactive 0.2 seconds sooner, so the time is the
    runtime's own start, which a check in a context of its own pays;
  - a heavy run only in one of the machine's run slots, and the full gate only on a quiet machine;
  - long-lived worktrees reused for parallel work, so their builds stay incremental rather than cold;
  - Dev-Workflows' rule that a change passes its whole affected set before it lands, which Forma's request 14 to
    Dev-Workflows asks it to relax for
    [a wide change set](decisions.md#a-wide-change-set-lands-through-an-integration-branch), one landing through an
    integration branch whose integration run is its broad run, as Forma's change sets land meanwhile. Dev-Workflows'
    contract is frozen for its release candidates, so a later release answers it;
  - four general practices, which Forma's requests 17 to 20 to Dev-Workflows ask of it: a batch of fixes proven in
    two builds; a build outside CI stamping nothing that changes with each commit; a filtered check run building once
    and starting its hosts from that build; and a follow-up going to the agent that did the work. A later release
    answers them, as it does request 14.
- **The SDK follows Microsoft's patches.** `global.json` names SDK 11.0.101, the patch of the December 8 security
  release, and lets a machine build with any later patch of the 11.0.1xx band, so a patch Microsoft installs no longer
  stops a local build, as 11.0.101 replacing 11.0.100 did, while CI installs exactly the pinned patch. Dev-Workflows
  `1.0.0-preview.17` answered Forma's request 5 with [the SDK taker](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-preview.17/README.md#the-sdk-taker),
  a daily workflow that takes each new patch of the band into `dev` through an integration run. `dev-workflows.json`
  at the root opts the repository in, and the taker's GitHub App bypasses "Pull requests" and "Pull requests into
  dev", the two rulesets that ask `dev` for a pull request.
- **A stalled CI job fails at a time limit.** Every job stops at 45 minutes, and the canary at 90, as
  [the decision record](decisions.md#a-ci-job-stops-at-a-time-limit-and-a-watchdog-finds-a-stall) sets out. Two
  practices remain, which Forma's requests 33 and 34 to Dev-Workflows ask of it:
  - a watchdog for the machine, which every five minutes or so checks that each CI run, heavy run, background command
    and agent in flight is progressing, and tells the owner and the maintainer where one stopped;
  - a run caching what it downloads, keyed by what pins it, as the WebKit system packages a Linux browser job
    installs.

<a id="deterministic-checks"></a>

## Deterministic checks

Every test is to fail only for a bug or a change, as [the verification design's determinism](verification-design.md#determinism)
sets out: never for how fast the machine is, what else runs on it or which tests ran before it, and never leaving
anything behind for the next. An audit of the browser checks, the script tests and the component and unit tests found
where each depends on timing, on load or on the tests before it, and
[the verification implementation plan](verification-implementation-plan.md) takes what it found in eight steps.

- **Landed in `1.0.0-preview.28`.** All eight steps: the checks the browser suite failed, one failure reaching no other
  check, the early runs released by the check, the script tests isolated and off real time, the component and unit
  tests off the clock, the checks waiting on signals the product shows, the remaining script-test waits, and a guard
  against the patterns coming back.
- **Left.** A composer command lost in WebKit on Windows, twice: a host plugin's "Insert Picture" on December 8, and its
  "Show Selection" on December 10. Each was pressed in the plugins' bar just after the editor lost the focus to it. The
  page kept answering and drawing, the command changed nothing, and Forma logged nothing on its host or its pages,
  though each place the command's path drops a command logs it at `Debug`. Neither has failed on a developer's
  machine, in 720 runs and in 200. A load the browser never answers stalls a command in just this way: the plain text
  editor reads the selection through a module it first imports as it loses the focus, and a check holding that import
  fails as the second occurrence did. A failed check names each request its pages made that never finished, and the
  selection check names the readout it found, so the next occurrence tells a stalled load and a command run on another
  selection from a command that never ran.
- **Left.** A WebKit page on Windows that drew no animation frame on December 25, in
  [run 51768688094](https://github.com/FormaUI/Forma/actions/runs/51768688094): the composer's Browse Files dialog
  had listed its files, and the click on a file's name waited 30 seconds for the name to stand still. The page answered
  a script in 11 ms and drew no frame in 2 s, and every WebKit process stood idle. Clicks on the same page had drawn
  frames moments before, and the WebKit pages of the checks running beside it drew theirs. Nothing the page runs stops
  its frames while idle: it neither prints nor goes full screen, and a long script would have kept its web process
  busy. Two states of WebKit's own stop a page's frames this way: a hidden page draws none, and WebKit's Windows drawing
  area holds every rendering update after one whose acknowledgment never comes back from the GPU process or the UI
  process. The stall didn't recur in 45 runs of the dialog's checks in WebKit, nor in 40 openings of the dialog, four at
  once, on a developer's machine. A failed check now names whether each page's document stood visible, so the next
  occurrence tells a hidden page from a held rendering update.
- **Left.** A Windows runner that stalled for 142 seconds on December 10, in
  [run 48544185165](https://github.com/FormaUI/Forma/actions/runs/48544185165): every page its four lanes were loading
  from the components host, in Chromium and WebKit alike, and the job's own log stopped together and went on within the
  same 3 ms, failing the two checks that hit their limits. The host's timers and the test process's pipes ran through
  it, and what stopped reads or writes the disk, which points at the machine rather than Forma, though nothing records
  the machine's state to show it. It is the one time in some 160 runs of the Windows shares that several lanes stalled
  together.
- **Left.** A label typed into the select on the Android emulator that never acted, on December 22, in
  [run 51092384113](https://github.com/FormaUI/Forma/actions/runs/51092384113): the check focused the trigger and typed
  "ca" through the device's input, and the list stayed closed, its value unchanged, while the page answered scripts in
  3 ms and drew its frames. The select's other type-ahead checks had passed on the device just before it, typing the
  same way, and the previous full run on the same code passed every Android check. The device's input reports nothing
  where no window holds the device's focus, as an emulator's does for seconds while an activity comes to the front, so
  keys typed then go unseen. Typing on Android now fails at once where the check host's window doesn't hold the
  device's focus or no element holds the page's, and otherwise once the page stops changing without taking every key,
  naming the keys it took, where both focuses stand and the device focus's last moves from its event log, so the next
  occurrence tells keys that never reached the page, and what took the focus, from keys the select took and didn't
  answer.

<a id="the-input-routers-host-routes"></a>

## The input router's host routes

A host's own routes, such as the shortcut that opens a command palette, answer on every interactive page that renders a
Forma component, from the moment one shows: the first to be given its parameters in an interactive render has the input
router send the host's policy and routes to the page ahead of the render that draws it, as
[its design](input-router-design.md#the-hosts-policy-and-routes) sets out, whether or not any component on the page
registers with the router.

<a id="a-hosts-integration"></a>

## A host's integration

Reviewing a host's integration against Forma's source turned up fifteen findings, listed here in the order they are taken, each with what the code does and its state.

| Finding | What the code does | State |
| --- | --- | --- |
| A tab submits its form | `FormaTabs` rendered its tab buttons without a type, so inside a form choosing a tab, by press, Enter or Space, submitted it. Every other button a component renders is typed, and every Enter a component consumes goes through the input router, which cancels the browser's default | Fixed |
| The explorer's asynchronous first load | `FormaExplorer` heard from its data view only after its first render, which on the Server and in a web view runs once the page has taken that render in, so a store answering within that round trip announced its answer to nobody and the explorer showed it loading until a refresh. It now hears from the data view as it captures it | Fixed |
| A menu runs its command before it closes | `FormaDropDownMenuItem` awaited its `OnClick` before it closed the menu, so a command opening a dialog kept the menu open while the dialog was up, and one removing its row left focus on a removed element. An item that doesn't keep the menu open now closes it, handing the focus back to its trigger, before its command runs; where the focus goes once a row is gone stays with the list or the host | Fixed |
| A field's description | No input carried instructions in its `aria-describedby`, and `FormaField`'s `FooterContent` served the password box alone. Every input now takes a `Description`, drawn beneath it and named after the host's own ids, its field, a checkbox's label or the composer's frame drawing it | Fixed |
| Focusing an input | No input had a focus operation, and the roots of `FormaDateTimePicker` and the composer are wrappers rather than what takes the focus. Every input now has a `FocusAsync`, which focuses the control it is worked in and answers whether it asked an element, answering false before the input is drawn, once it is disposed, under a static render and while it is disabled | Fixed |
| A paged data view's reserved height | `FormaDataView` held a full page's height whenever it paged and never let it go, a single page included, as its design's rule said. It now holds it only while another page is known to exist, by its count, its source's `HasMore` or a page before the one shown, and lets it go once the set fits one page; the design says so | Fixed |
| Upload refusals | `IFileStore.SaveAsync` refused only by throwing, and `CatalogConstraints` had no per-file ceiling. `SaveAsync` now answers with the resource it saved or a `FileRefusal`, its reason and the limit the file went past, which `FormaFileUploader` words for the reader and reports apart from a failure; `CatalogConstraints.MaxFileBytes` refuses a file in `FormaExplorer` as it is picked, and the store still keeps its own limits | Fixed |
| A link that looks like a button | `FormaButton` always rendered a `<button>`. Given an `Href`, it is now a link in the button's look, with `Target` and `Rel`; disabled or busy, it names no address and stays a link, and it neither submits nor reads a form | Fixed |
| Type-ahead in the select | `FormaSelect` and `FormaDropDownMenu` matched no typed label, and only `FormaDataTree` jumped, by one letter. All three now search with one `TypeAhead`, a prefix built within a pause, a space among it, and a repeated character cycling, in the culture in force, the select opening on the match and choosing nothing, and the menu reading each item's label as the page shows it | Fixed |
| Resetting the image picker | Neither `FormaFilePicker` nor `FormaImagePicker` could be cleared, and the file dialog couldn't choose the same file twice in a row. Each now has a `ClearAsync`, which lets go of the files, previews and refusals and empties the file input; nothing clears on its own, since a host's handling of the files doesn't show that each was taken | Fixed |
| The toast container's offsets | `FormaToastContainer` sat `--space-5` from the block-start and inline-end edges, with no hook of its own, and a toast could run past a narrow screen. It now reads `--forma-toast-container-inset-block-start` and `--forma-toast-container-inset-inline-end`, which the README shows, and keeps a toast between them | Fixed |
| The page title's actions | `FormaPageTitle`'s row didn't wrap and its heading couldn't shrink. Its actions now move beneath the heading, still at the end, where the two don't fit one line, and a long word breaks; `FormaDialog`'s title shrinks beside its close button too | Fixed |
| Localized routing | The culture router replaced the culture segment and kept the rest of the path. A host's `ICultureDestinationResolver` now names where a page leads in another culture, its own address there or a fallback, and every switch, link and web view following its application's culture goes there; publication stays the host's | Fixed |
| Localized references carried as data | No type carried a localization source, a key and arguments to resolve when displayed. `LocalizableText` now does, localized by `IStringLocaleFactory.Localize` in the cultures in force when it is shown, and the locale lint checks its keys as it checks a lookup's | Fixed |
| The composer's integration guidance | The composer's README said to sanitize on the server, but not how authoring and saving share one policy, that the selected plugins don't set the policy, or how a stored video placeholder is rendered. It now says each, with every attribute a placeholder carries, a sanitizer pass over what the composer kept changes nothing, and the icon set has a solid `Pause` beside `TriangleRight` | Fixed |

<a id="a-hosts-requests"></a>

## A host's requests

A host's list of what it needs from Forma named five components Forma lacked: `FormaComboBox`, `FormaLinkTabs`,
`FormaLineChart`, `FormaBarChart` and `FormaRadioGroup`, all now implemented, as [the catalog](component-catalog.md) lists them. It named a search of its commands too, which
`FormaCommandPalette` is, and fifty more requests:

- forty-six changes to components that exist;
- a way for its component tests to drive a text field, which Forma's own tests have and no package ships;
- a language picker for editors, a component Forma lacked and now implements;
- a grouped side navigation, a component Forma lacked and now implements;
- a world map, a component Forma lacked and now implements.

They are listed here in the order they are taken, each under Forma's number for it, with what the code does and its
state, and, from those after `1.0.0-preview.27`, the release that answers it.

| # | Request | What the code does | State |
| --- | --- | --- | --- |
| 1 | A read-only text area | `FormaTextArea` had no `ReadOnly`, which the text box and the number, currency, date and time fields have. It takes one now, and every labeled field draws a read-only element with the read-only fill, its hook `--forma-input-readonly-bg-color` | Fixed |
| 2 | A select option's mark | A `SelectOption` was a value and a label. It carries an optional `Icon`, drawn ahead of the label in the select's and the multi-select's lists, trigger and tags, and an `IconLabel` describing the option to assistive technology | Fixed |
| 3 | Tabs past their width | `FormaTabs` wrapped its tabs onto a second line once they ran out of width. Its strip keeps one line and scrolls behind an arrow at each end, and a freeze pane keeps the focused element in view as an arrow appearing narrows it | Fixed |
| 4 | A badge's colors from a theme | `StatusBadgeStyle` took its colors as `CssColor` values. It takes `CssColorValue`s, a literal color or a custom property a theme defines, rendered as `var(--name)` | Fixed |
| 5 | The canvas under a dark scale | `--backdrop-canvas-bg-color` is a step toward ink on the gray scale, so a theme reversing the scale drew the canvas lighter than the backdrops laid on it. The theme contract, in the README and the token stylesheet, names the canvas among what a dark theme sets, since its scale holds no step below the paper, and the emphasis of each role it uses whose emphasis mixes toward black | Fixed |
| 6 | The explorer's toolbar in a bounded height | The header keeps its height in an explorer held short, but an open upload panel kept its full height and pushed the media out of the explorer. The media now give way first, and the panel then scrolls what it holds | Fixed |
| 7 | A row removed under the focus | A command removing the row it was run from, as a row's menu deleting the row does, left the focus on the page's body. The data view hands it to the item after it, else the one before, else the first control of its empty state. A command that confirms first left it there too, the dialog handing it back to the row's trigger, which had gone with the row; a dialog or a popover whose opener went with an item now hands the focus to the same heir | Fixed |
| 8 | Sharing from a static page | `FormaShareMenu`'s trigger was disabled on a page rendered statically. It opens the browser's own popover there, its networks, email and download links and the commands a script runs disabled | Fixed |
| 9 | A role's color as text in a dark theme | A role's `-emphasis-color` was both the hover fill under white text and the role's color as text on the paper, which no one dark value serves. Each role now has an `-ink-color` for text, the emphasis in the light theme, which a dark theme sets apart | Fixed |
| 10 | The share menu's commands on a static page | Copy Link, Print and the device's share were drawn disabled on a page rendered statically. The page's script enables each the browser can run and runs it | Fixed |
| 11 | A list as wide as its field | The combo box's, the select's and the multi-select's lists were as wide as their options, narrower than a wide field. Each is now at least as wide as its field | Fixed |
| 12 | A stepper on a static page | A statically rendered stepper, measured by no renderer, cut each name short at a phone's width. The page's script measures it, so its steps not current show by their numbers | Fixed |
| 13 | A stepper's current marker apart from its marks | `FormaStepper` filled its current marker in the active color its completed steps' marks take, and no one shade fills the marker deep enough for its number and draws the marks light enough on a dark band. The current marker takes its fill from `--forma-stepper-current-marker-bg-color`, the active color where it's unset | Fixed |
| 14 | An image picker's types | `FormaImagePicker` set `Accept` to `image/*` whatever the host gave. It takes the image types the host names, and every image type where it names none | Fixed |
| 15 | A multi-select's search by every word, without accents | `FormaMultiSelect` matched the text typed by case alone. It finds an option by every word typed, ignoring case, accents and width, ranks the options as `FormaComboBox` does, and offers to add the text only where no option holds that name | Fixed |
| 16 | A disabled control's reason | A disabled control left the tab order and the pointer's reach, so a reason attached to it was never met. [The tooltip design](tooltip-design.md) adds `FormaTooltip`, and `IDisableable`, which the buttons, the inputs, the menus, the toolbars, the sortable list and the composer implement, each showing its `DisabledReason` as its tooltip; the data view's items show theirs through `ItemDisabledReason`, the explorer's catalog items among them, and a region, the frame, the chrome and the window, makes its content inert whole, its content's controls saying why | Fixed |
| 17 | A path per culture | The culture router gave a page one path in every culture. A host now declares [a page with a path in each culture](culture-design.md#pages-with-a-path-in-each-culture), `/es/noticias` and `/en/news` one page, with a fallback where a culture lacks it, and the router's links, the alternate addresses, a switch, a web view following its application, the server's redirect and an interactive landing all read the declaration, a host's resolver still asked first | Fixed |
| 18 | The data view on a phone | At a phone's width a grid keeps every column its priority holds, its check box and actions columns among them, so a cell is left a few letters wide and its text wraps a letter or two a line. Built as the maintainer set it out, as [the data view design](data-view-design.md#at-a-narrow-width) holds it: at a narrow width a row is stacked into two lines, or three where its detail needs them, the item's picture at its start where it has one, its name on one line and its detail beneath, cut short rather than wrapped, and no other columns; in place of the actions column one menu of three dots offering Select and the host's commands, Edit and Delete among them, each enabled by what is selected and by the host's context, a disabled one saying why; a row's own actions from a swipe toward its inline start and from a command the keyboard and a screen reader reach; and selection on demand, from a long press or a command, a row's box appearing at its start and pushing its content toward its end, and a card's mark on its thumbnail | Fixed |
| 19 | Tabs on a phone | `FormaTabs` and `FormaLinkTabs` scrolled sideways behind arrows at every pointer, so at a phone's width a title was cut mid-word under an arrow. Now, under a coarse pointer, the freeze pane's arrow form they scroll in scrolls by a swipe, a title cut at an edge fading out, and the arrows stay with a fine pointer | Fixed |
| 20 | One mark on a field that opens a list | `FormaSelect`, `FormaMultiSelect`, `FormaDateBox` and `FormaDateRangePicker` drew a `▾` character at the extra-small type size, where `FormaComboBox` draws the chevron icon in a button, so two fields side by side carried two marks. Now every field that opens a list draws the combo box's chevron icon | Fixed |
| 21 | A picker's prompt under touch | `FormaFilePicker` and `FormaImagePicker` took one `Prompt`, "Drop files here or click to browse" unless a host gives another, so a phone was told to drop where nothing can be dropped. Now both take `TouchPrompt`, which a coarse pointer reads, speaking of choosing alone, the library's own or a host's | Fixed |
| 22 | The composer's toolbar on a phone | At a phone's width the composer's bars stood a row each, each scrolling with an overflow of its own. Now, under a coarse pointer, the bars stand in one row a finger swipes | Fixed |
| 23 | A text area's grip under touch | `FormaTextArea` kept `resize: vertical` under a coarse pointer, whose grip a finger can't drag. Now it draws no grip under a coarse pointer, a longer text scrolling within the area's rows | Fixed |
| 24 | Switches in a column | `FormaToggleSwitch` stood right after its label, so a column of switches was ragged. Now, under a coarse pointer, the switch stands at its row's end, its label at the start | Fixed |
| 25 | The explorer on a phone | `FormaExplorer` was a box of `40rem` at most that scrolled inside the page. On a phone, a viewport under 40rem wide or under 40rem tall beneath a coarse pointer, it now has no height of its own, so its items are the page's own list, an infinite scroll appending each page as the page nears their end, its header staying at the top; a height the host gives it keeps it a box. The virtualizer follows what scrolls a list now, so a container that grows with its content leaves its list to the page | Fixed |
| 26 | A line chart's axis on a phone | At a phone's width `FormaLineChart` drew its value axis's labels over the series they measure. Now both charts label their values in a gutter at the plot's inline start, as wide as the longest label, the marks and the time axis standing past it at every width | Fixed |
| 27 | The data view's Load More | `FormaDataViewMore`'s Load More was a ghost button, which read as text. Now it is a secondary button, drawn as one | Fixed |
| 28 | A toast's action | `IToastService.ShowAsync` took a message, a type and a duration, so a toast couldn't lead to what it announces, such as the request it says was sent. It takes a `ToastAction` now, a label with an address or a callback, drawn as a button within the toast's live region, and a toast with one stays until it's dismissed or its action is used | Fixed |
| 29 | A tag left open in sanitized markup | `AllowlistHtmlSanitizer` copied a `<` that opened no complete tag as typed, so a rich text ending in a tag never closed, such as a `meta` refresh, reached the page whole and took the page's own markup after it as its end, keeping every attribute the policy refuses. It writes such a `<` as `&lt;` now, so the tag stays text | Fixed |
| 30 | A theme picker at one press | `FormaThemePicker` drawn statically was a form of lists with an Apply button, so in a header's menu a reader chose and then applied. Its `ThemePickerLayout.Buttons` offers each theme and each scheme as a button that applies its choice as it's pressed, posted from a static page and switched in place on an interactive one, the choice in force pressed and checked | Fixed |
| 31 | A theme picker on a page kept for every reader | `FormaThemePicker` drawn statically writes into each form the antiforgery token its request generates, and ASP.NET Core generates one only where the application calls `UseAntiforgery()`. In an application relying on its check of where a post comes from, by the Fetch Metadata a browser sends, the forms carry no token, so a page carrying the picker sets no cookie and can be kept for every reader, and `MapFormaThemes()` takes their posts from the application's own pages and refuses another site's. [The theme design](theme-design.md#a-statically-rendered-pickers-posts) and the server half's README say so, and the picker's and the endpoint's tests hold them to it | Already met |
| 32 | The page's scroll over a data view | `FormaDataView`'s region, and the explorer's media and folder tree, contained their overscroll, which in Chromium ends a wheel's or a swipe's scroll at the box whether or not it has anything to scroll, so over a view growing with its page, or an explorer flowing in a phone's, the page didn't scroll. None contains it now, so a turn or a swipe the box can't take goes on to the page, as it does over the rest of the page | Fixed |
| 33 | A sortable list in another's item | Every `FormaSortableList` on the path of a press on a handle took it, so a press on the handle of a list nested in another's item lifted the outer list's item, and the inner list kept its order. The press is a route on the input router, as the handle's keys are, so the innermost list whose handle it is takes it alone | Fixed |
| 34 | A row brought back by its key | `FormaDataView`'s `ScrollToItemAsync` moved a paged view to an index's page and no further, and nothing brought a row on screen with the focus by its key, so a reader coming back to a list landed at its top. `FocusItemAsync` gives the item a key names the focus once the items on their way have arrived, on the page shown, among the pages appended or among the items a virtualizing view draws, and answers whether it took it | Fixed |
| 35 | A catalog filter a provider reads | `CatalogResourceFilter` answered whether it accepted a resource, and kept the globs and content types it was parsed from to itself, so a provider answering a slice from a database couldn't turn it into its query. It gives them in `Globs` and `ContentTypes` now, and `AcceptsAll` answers whether it takes every item of a `CatalogItemKind` | Fixed |
| 36 | A refusal of the host's own | `FileRefusalReason` named a file's type, its size, its width and its height, so a host refusing a file for a reason of its own, such as access taken away while the dialog stood open, threw. A store answers `Other` now, and a refusal's `Message` carries its own words, which `FormaFileUploader` shows beneath the file in the reader's language | Fixed |
| 37 | A count on a link tab | A `LinkTab` carried a title, an address and an icon, with nothing to draw a count beside its title. It takes a `Count` now, drawn after the title, and a `CountLabel`, which a screen reader reads as the link's description | Fixed |
| 38 | A time zone's offset on each day | `FormaDateTimePicker` gave every day it can pick the one `Offset` it takes, so in a zone that changes its clocks a day picked across the change was kept an hour off. It takes a `TimeZone` now, whose offset on the day and at the hour entered the value takes, an hour the zone skips moving past the skip and an hour it tells twice keeping the offset of a value entered in it | Fixed |
| 39 | Options a host finds from the typed text | `FormaComboBox`, `FormaSelect` and `FormaMultiSelect` took their options as one list and filtered it in memory, the typed text kept to themselves, so a choice among thousands had the host hand over every one. `FormaComboBox` and `FormaMultiSelect`, which a reader types in, take an `OptionSearch` now, asked once typing pauses, saying while it searches and where more match than it answered, an option chosen from it shown for its value and the text offered to add only where none it found is named by it; all three take a `ValueLabel` naming a value no option holds | Fixed |
| 40 | A multi-select's chosen values in view | The host asked for `FormaMultiSelect`'s chosen values shown by their labels, each with a button removing it. The multi-select drew them so already, as tags beneath its trigger, each with a remove button named for its label, but removing one left the focus on the page's body. It hands the focus to the tag that takes the removed one's place now, else the one before it, else the trigger | Fixed in `1.0.0-preview.28` |
| 41 | Addresses on a re-executed page, and a theme switch kept on the site | A page a host re-executes a request at, a status code's page from `UseStatusCodePagesWithReExecute` or a failure's from `UseExceptionHandler`, built its addresses from its own, so a language menu on a page that wasn't found led to `/he/status/404` and a statically rendered theme picker sent the reader back there. `CultureSwitcher`, `FormaThemePicker`, `FormaLinkTabs` and `FormaDataView` build them from the address the reader asked for now, which `IRequestedAddressSource` gives, and which a host's own links, a skip link among them, can read too. `MapFormaThemes()` took a return address of a slash, a tab and another host's name for a path of the application's own, and a browser, stripping the tab, went to that host; it sends a return address holding a control character to the application's root now | Fixed in `1.0.0-preview.28` |
| 42 | A culture-routed static page's own address | On a static page served under a language segment, such as `/es/contact`, the culture routing rewrites the request's path to the route's, so `NavigationManager.Uri` reads `/contact`: a named `EditForm` with no action posts to the primary language's page, and a page sending the browser back to `NavigationManager.Uri` lands there too. `FormaLinkTabs`, `FormaThemePicker` and `FormaDataView` read the address the reader asked for through `IRequestedAddressSource`, which a plain `EditForm` can't. `AddFormaCultureAddresses()` on `MapRazorComponents` renders each page at its culture address now: the segment joins the path base while the page renders, after routing, authentication and antiforgery read the application's, so `NavigationManager` reads `/es/contact` under `/es/`, a form posts there and a `NavLink` to it is current | Fixed in `1.0.0-preview.30` |
| 43 | A language picker for editors | Forma had no component choosing the one language an editor shows, so an editor whose text is written in several languages drew a box for each. The host asks for a drop-down menu of languages whose button shows the chosen one, each language marked by how much of the editor's text is written in it, all, part or none, by a shape and a word as well as a color, its name drawn in its own language and direction, any language markable read-only, the languages and their fill given as data, and a callback raised with the chosen language. `FormaLanguagePicker`, in [the catalog](component-catalog.md), is that component | Fixed in `1.0.0-preview.31` |
| 45 | A busy button named by its label alone | `FormaButton` with a `BusyText` drew both its labels in one place and hid the one not shown by its opacity alone, so both named the button, and an idle Load More was read as "Load More Loading More". The label not shown is out of the accessibility tree now, so an idle button is named by its label alone and a busy one by its busy label | Fixed in `1.0.0-preview.31` |
| 46 | Load More's scroll and focus | A grid's Load More, pressed from the keyboard, pulled the page down by each page of rows it brought, since the freeze pane it stands in kept its focused element in view by scrolling every ancestor; the pane moves its own content alone now. The focus stayed on the action, and fell to the page's body once the last page hid it. A press hands it on now to the first item the page brought, or to the last item where the page ending the run brought none, as [the data view design](data-view-design.md#sorting-paging-and-the-address) sets out | Fixed in `1.0.0-preview.31` |
| 47 | A narrow item's actions reached by Tab | A narrow `FormaDataGrid` row and a narrow `FormaDataList` item drew their own actions only while a swipe had shown them or the keyboard's focus was on the item, and took them out of the layout otherwise. Tab from the item gave up the item's focus before the actions could take it, so they left the layout first and the focus fell to the page's body. The actions stand out of sight now, where Tab still reaches them, and the focus they take draws them | Fixed in `1.0.0-preview.31` |
| 48 | A grouped side navigation | Forma had no component listing a section's pages beside the page under group headings. The host asks for one that marks the current page's link with `aria-current="page"`, draws a list without headings as one group, and can carry a short badge on an item, such as a count that needs attention. At a narrow width it folds into a menu above the page, whose button names the current page. It's a navigation landmark the host labels, it mirrors right to left, and its links are plain anchors that work in static and interactive rendering. `FormaSideNavigation`, in [the catalog](component-catalog.md), is that component | Fixed in `1.0.0-preview.32` |
| 49 | A world map | Forma had no map. The host asks for the world's countries, each shaded by a value it gives for the country's ISO 3166-1 alpha-2 code, on a scale drawn from the theme's tokens with a legend, a country without a value drawn plain. Hovering or focusing a country shows its name and its value in the host's format, the keyboard moves through the countries that hold a value, and assistive technology reads the values as a table, as the charts give theirs. It draws as SVG without a script, fills its container's width in every theme and scheme, and raises an event when a country is chosen. `FormaWorldMap`, which [the world map design](world-map-design.md) states, in [the catalog](component-catalog.md), is that component | Fixed in `1.0.0-preview.32` |
| 51 | A count chart's whole-number steps | `FormaLineChart` and `FormaBarChart` stepped their value axis by a quarter of its span, so counts drawn with `ValueFormat="#,0"` that stayed at 0 had gridlines at 0, 0.25, 0.5, 0.75 and 1, labelled `0, 0, 1, 1, 1`. A scale's step is a whole multiple of the smallest power of ten the format writes apart from zero now, as [the charts design](charts-design.md#decision-summary) sets out, so a format of whole numbers steps by whole numbers: counts that stay at 0 read 0 and 1, and counts below four read 0, 1, 2 and 3 | Fixed in `1.0.0-preview.32` |
| 62 | A text field driven by a host's component tests | A Forma text field sends what the reader types through its edits script, which a bUnit context doesn't run. Forma's own tests drive the field through `TextFieldProbe`, which can take a field's typing unsent until it releases it, but that probe is test support no package ships. So a host's bUnit test can't press a form's save while a `FormaNumberInput`'s or a `FormaTextBox`'s edit is unsettled, and check what `EditContext.SettleEditsAsync` holds back. The host asks for a package its component tests can type into those fields with, holding an edit unsent and then releasing it | Open, planned for `1.0.0-rc.5` |

The host's pre-test of `1.0.0-preview.32` found that on `FormaWorldMap` a reader could take a cluster's count, "21" in
the Caribbean, where no country has a value, for a value. For `1.0.0-rc.3` a cluster writes its count after a plus
sign, "+21", so it reads as countries gathered, as [the world map design](world-map-design.md) states.

<a id="a-second-hosts-requests"></a>

## A second host's requests

A second host asked Forma for eleven changes, listed here under Forma's number for each, with what the code does and its
state.

| # | Request | What the code does | State |
| --- | --- | --- | --- |
| 56 | A route view that keeps the page's layout while the next page is authorized | Blazor's `AuthorizeRouteView` draws its authorizing state and a refusal in its `DefaultLayout`, so in an interactive application whose page policies wait, as one reading a database does, each move between two pages of one layout takes the layout away and builds it again, losing its state. The host asks for a route view its `Router` draws in its place: it admits a page as ASP.NET Core authorizes the request for it, keeps the page on screen until the next is admitted, so an authorization a later one overtook changes nothing, draws a refusal in the layout the refused page names, and moves the focus once a page of another kind shows | Implemented for `1.0.0-rc.3` as `FormaAuthorizeRouteView`, in `formaui-net.Blazor.Authorization`, as [the authorize route view design](authorize-route-view-design.md) sets out |
| 57 | A data view's item that a press opens shown as one | Every item of a data view kept the arrow, so a row a press opens, as a list of requests does, read as text. An item a press acts on now takes the pointer: one it selects or checks, a folder it opens, or one whose press reaches the host's `OnItemClick`, as [the data view design](data-view-design.md#selection) sets out | Fixed for `1.0.0-rc.3` |
| 58 | A toast seen above an open modal dialog | A modal dialog stands in the browser's top layer, above every z-index, so a toast raised while one was open, as by a dialog's Test that keeps it open, stood under it, and on a phone, where the dialog fills the screen, couldn't be seen. `FormaToastContainer` stands in the top layer now, shown there again as each toast arrives, so the toast shows above the dialog. The dialog keeps the page outside it inert, the toast included, so the keyboard, the pointer and a screen reader can't reach that toast until the dialog closes, and one with a duration can leave before then, as [the feedback README](../src/Framework/Forma.Framework.Feedback/README.md#toasts) and [the decision record](decisions.md#a-toast-stands-above-a-modal-dialog-and-outside-its-boundary) say | Fixed for `1.0.0-rc.3` |
| 59 | Suggestions opened by a typed character | `FormaTextBox`, `FormaTextArea` and the composer's editors offer a host's suggestions as a trigger is typed, and the composer's rich text editor shows a stretch of its text a host's plugin matches by the label the plugin gives. The host asks for a list of its own opened at the caret as a character it names is typed, narrowed by what is typed after it, each narrowing answered by the host, and the choice replacing what was typed with the text the host gives; and for the composer to show a stretch of its text the host matches by a label the host gives, the document keeping the text itself | Designed and approved, as [the suggestions design](suggestions-design.md) states; its contract, `Forma.Framework.Suggestions`, and the anchored popover's visual viewport implemented for `1.0.0-rc.5`, the browser's half of a suggestion session implemented, suggestions in `FormaTextBox`, `FormaTextArea` and the composer's editors and labeled text in the composer implemented for `1.0.0-rc.5`, and step 8 of [its plan](suggestions-implementation-plan.md) open |
| 60 | A composer dialog that writes text and closes itself | A plugin's dialog answers a `ComposerInsertion`, and the rich text editor took a `ResourceInsertion` alone, so a body that collected a piece of text had nothing to answer; and a body's `IComposerDialogInteraction` confirmed its dialog but couldn't close it without an insertion. The host asked for a text insertion the rich text editor writes at the caret it kept as the dialog opened, and a body able to close its dialog as its own cancelling action does. Both editors take a `TextInsertion` now, written as text at the selection frozen as the dialog opened, and `CancelAsync` closes the dialog as the cancelling action does, as [the composer extensibility README](../src/Framework/Forma.Framework.Composer.Extensibility/README.md) says | Implemented for `1.0.0-rc.4`, as [the suggestions design](suggestions-design.md#the-composer) sets out |
| 61 | One period where a hole's value ends in one and the text goes on with one | `LocalizedFormat` wrote each hole's value and the text after it as they stood, so `"Confirmed until {Time}."` read in Spanish "Confirmado hasta el 23 de diciembre de 2026, 5:19 a. m..", the time on a 12-hour clock ending in its designator's period and the text adding its own. Where the text a hole writes ends in a period and the text right after the hole starts with one, it now writes one period, and every other character as it stands, so "¿A las 5 p. m.?" keeps both its marks, as [the localization README](../src/Framework/Forma.Framework.Localization/README.md#holes) sets out | Fixed for `1.0.0-rc.5` |
| 63 | A freeze pane a finger pans along its axis | `FormaFreezePane`'s viewport took a finger's pan only across its axis: the inline pane's `touch-action: pan-y` left a sideways drag nothing to scroll, so a `FormaTabs`, `FormaLinkTabs` or `FormaCommandBar` strip too narrow for its items couldn't be scrolled under a touch screen, and the block pane's `pan-x` did the same to a drag up or down. Every pane's viewport takes `touch-action: manipulation` now, so a finger's pan along its axis scrolls it, a pan across it scrolls the page, and a pinch zooms the page; a check drags each pane, in both directions, with a touch screen's touches | Fixed for `1.0.0-rc.4` |
| 64 | A check box's label a touch target tall | Under a coarse pointer `FormaCheckBox` grew its box to 24 pixels and gave its label no height of its own, so the row a finger taps stood 24 pixels high, where a `FormaRadioGroup`'s option and a `FormaToggleSwitch` stand a touch target's 44. The label stands `--target-size-touch` tall under a coarse pointer now, its box in the middle | Fixed for `1.0.0-rc.4` |
| 65 | A breadcrumb's links a touch target each way | Under a coarse pointer `FormaBreadcrumb` kept a segment it draws as a link `--target-size-md` tall, 32 pixels, and as wide as its name, so a finger climbing back up a trail had 32 pixels to press, where a segment drawn as a button, a `FormaButton`, stands a touch target's 44. Each segment stands `--target-size-touch` tall under a coarse pointer now, its line in the middle, and as wide where its name is shorter | Fixed for `1.0.0-rc.4` |
| 66 | A composer dialog that fills a phone's screen | `FormaComposerDialog`, the shell every dialog the composer opens is drawn in, its own link, image, table, video and embed dialogs and a plugin's alike, drew its `FormaDialog` without `FullScreenOnPhone`, so on a phone, at 390 by 844, each stood inset at 352 by 760 with its form scrolling inside it, where the host's other dialogs that hold a form fill the screen. The shell fills a phone's screen now, as [the composer design](composer-design.md#34a-dialogs-and-insertion) sets out | Fixed for `1.0.0-rc.5` |
| 67 | A plugin's dialog without the shell's Insert | `FormaComposerDialog` drew Cancel and Insert beneath every plugin's body, and `ComposerInsertionRequest` had no way to leave Insert out, so a body that confirms the item a reader picks, as a list of tags writing the one pressed, offered an Insert that could only refuse, pressed with nothing picked. A request leaves Insert out with `ShowConfirmAction` now, and the dialog offers Cancel alone, as [the composer design](composer-design.md#34a-dialogs-and-insertion) sets out | Fixed for `1.0.0-rc.5` |

<a id="localis-requests"></a>

## Locali's requests

[Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files, builds on
`Forma.Framework.Localization` and asks Forma for what its linter needs. Each request stands under Forma's number for
it, the host's requests and Locali's numbered in one sequence.

| # | Request | What the code does | State |
| --- | --- | --- | --- |
| 44 | A locale file inspected through the runtime's parser | The linter reads JSON with a parser of its own, which has passed files the runtime refuses, and can read no other format. `JsonLocaleFileFormat` now implements `ILocaleFileInspector` through the one parser its read uses, as [the localization design](localization-design.md#inspecting-a-file) sets out: the file as written, every finding with an identifier a third party's format can extend, and whether the runtime accepts the file. Its assembly names it to a tool through `LocaleFileFormatAttribute`. Tests hold the inspection to the read for every kind of file the linter's reader passed and every locale file Forma ships, and the read takes the time and the memory it took before. | Fixed in `1.0.0-preview.31` |
| 50 | Another format's locale files embedded by the build | A format other than JSON reads its files through `ILocaleFileFormat` and names itself to a tool through `LocaleFileFormatAttribute`, but the build gathered only `*.json` files, so another format's files reached no application through the build, and no locale pack carried them. A format now declares itself once, with a `LocaleFileFormat` item in its own project file giving the extension, the marker its locale files match and its implementation type, and the library's build finds, names and embeds every format's files alike, in an assembly and in a locale pack, as [the localization design](localization-design.md#a-format-declares-itself-once) sets out. The build writes the format's `LocaleFileFormatAttribute` and the item its package carries from that one declaration. Two declarations claiming the same files fail the build, and so does a declaration without an extension, a marker or a type the build reads | Fixed in `1.0.0-preview.32` |
| 52 | A lookup answered from another format's locale files | `JsonStringLocaleFactory`, the one localizer that reads locale files, read through `JsonLocaleFileFormat` alone, so an application whose locale files are written in another format, which the build embeds, had every lookup answered in the source language. The runtime is a package of its own now, `formaui-net.Framework.Localization.Runtime`, registered with `AddFormaLocalization()`, which names no format, as [the localization design](localization-design.md#a-format-is-a-package-of-its-own) sets out. The build of an application, and of any other executable, records each format that reaches it with `LocaleFileFormatReferenceAttribute`, naming the implementation type and the extension, and every source reads its files through every recorded format, each file through the format its extension names, with no precedence between formats. A format reaches an application through a package's build files or a project reference; a package referenced without its build assets brings none, and neither does a project referenced without its assembly. A format whose assembly the project doesn't compile against fails its build, naming the project or the package to reference, and the runtime refuses a format whose `Extension` isn't its item's. [The locale file format checks](repository-structure.md#the-locale-file-format-checks), in every full run, hold a format written by a third party and packed against Forma's packages alone to be read with no line of the application naming its type: in an application referencing it directly or through another package, in a trimmed publish, a WebAssembly client and a Blazor Hybrid application, and with no JSON in an application whose files are all written in it | Fixed in `1.0.0-preview.32` |
| 53 | A locale pack referenced as a project | The build recorded a pack in an application only through the build file the pack's package carries, so an application referencing the pack's project, as a host keeping a language for a library in its own solution does, recorded no pack, and its texts answered in the language their keys are written in. The localization package's build now asks each project whose assembly an application references whether it is a pack, and records and roots each one that is, before a publish that compiles nothing too, as [the localization design](localization-design.md#finding-a-pack) sets out | Fixed in `1.0.0-preview.32` |
| 54 | The emoji picker's count in Hebrew and Spanish | The Hebrew and Spanish packs wrote `{Count} emoji found.` as an ICU plural, which the runtime doesn't read, so `FormaEmojiPicker` announced the expression as written and no count. Both write it in Forma's plural form now, `[$ [Count] plural; one: …; other: …; $]`, as every other count in the packs is written | Fixed in `1.0.0-preview.32` |
| 55 | A `.resx` locale file embedded as written | The build embedded each locale file through an item the SDK types by its extension, so it compiled a `.resx` locale file into a binary stream, and a format reading RESX's XML read binary. The build now embeds every locale file as written, as [the localization design](localization-design.md#the-build-embeds-every-formats-files) sets out | Fixed in `1.0.0-preview.32` |

<a id="package-versions"></a>

## Package versions

Each package takes the version of the release that last changed it, as
[the decision](decisions.md#formas-packages-take-the-version-of-the-release-that-last-changed-them) sets out. The root
`dev-workflows.json` sets `"packageVersioning": "individual"`, and `1.0.0-rc.1` is Forma's first release under the model,
as [the decision to take Dev-Workflows `1.0.0-rc.3` first](decisions.md#forma-takes-dev-workflows-100-rc3-before-its-next-release)
sets out. That release publishes every package as the baseline. `1.0.0-preview.32` published every package at its one
version.

The mechanism is Dev-Workflows', and Locali's check follows it:

- **Dev-Workflows** computes the fingerprints, writes the release manifest, builds a candidate twice, packs its
  complete feed, and pins a consumer to a release manifest through its upgrade command, as
  [its package versions design](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.3/docs/package-versions-design.md)
  sets out. Dev-Workflows `1.0.0-rc.3` answered Forma's request 16 with
  [individual package versions](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.3/README.md#individual-package-versions):
  `"packageVersioning": "individual"`, `Update-ProductRelease`, `Test-PackageResolution` and `New-CandidateFeed`.
- **Locali** checks each localization package it bundles, not the core alone, as its request 4 asked, answered in
  Locali `1.0.0-rc.1`, which Forma takes.

The steps:

1. ✅ A packaged document names no release's version: the localization README's locale pack example installs its
   packages with `dotnet add package … --prerelease`.
2. ✅ The pack jobs pack through the arguments Dev-Workflows' release pass gives for the versions file, and the exact
   pins of pre-release dependencies leave a version the versions file pins in brackets as it is.
3. ✅ A package's release-notes link reads the package's own version, so it stays the same at the comparison version.
4. ✅ The full gate runs both passes and the reproducibility check through Dev-Workflows' comparison pass. The examples'
   Linux job packs its packages first and the MAUI part's job after it, reading its decisions, and the examples and the
   locale file format checks build against the release's packages, a carried-forward one restored as published.
5. ✅ The full gate installs the complete set at the release manifest's versions, in a consumer of its own that
   `Test-PackageSet` writes, and checks what it resolved through `Test-PackageResolution -Complete`.
6. ✅ The release workflow takes Dev-Workflows' actions that attach the release manifest, verify the carried-forward
   packages and push only what the release published.
7. ✅ Package validation compares each package a release publishes with its own previous version, where that version
   is a release candidate or a stable release, as
   [the decision](decisions.md#package-validation-compares-a-package-with-its-previous-release-candidate-or-stable-version)
   sets out.
8. ✅ A candidate for a consumer's pre-test is packed into Dev-Workflows' candidate feed, as
   [Branches and releases](repository-structure.md#branches-and-releases) sets out.
9. ✅ The README's install section points a host at the upgrade command for upgrading.
10. ✅ The root `dev-workflows.json` sets `"packageVersioning": "individual"`.
11. ✅ Every pack has a baseline for each package. A release's pack compares a package with its previous release
    candidate or stable version, and every other pack, a CI check's or one on a machine, with the latest release's.
    A package with no such version declares it has none, and only the comparison pass packs without a baseline, so a
    pack with neither fails, as
    [the decision](decisions.md#every-pack-validates-each-package-against-a-baseline-or-declares-it-has-none) sets out.
    `scripts/Test-PackageValidation.ps1` proves the validator's behaviors this rests on, on every full run. This is the
    safeguard Dev-Workflows' packages document sets out in `1.0.0-rc.4`, answering its request 24.

<a id="a-security-check"></a>

## A security check

[The security design](security-design.md) states what Forma accepts from a host and from the browser, what it writes
into a page from the data it's given, and the checks that hold it to both. [Its implementation plan](security-implementation-plan.md)
carries it out in seven steps:

1. ✅ One standard for validating arguments, applied across the codebase and enforced by the analyzers.
2. ✅ Every place Forma writes markup, an address or a style from data, found from the source and tested with hostile
   input or held to a typed value, an address with a script-running scheme written inert.
3. ✅ Malformed input from the browser refused, never thrown.
4. ✅ A cap on every size Forma accepts from the browser, the uploader's 10 MB by default among them.
5. ✅ A job of the full gate failing on a known vulnerability in any NuGet or npm package.
6. ✅ An OWASP ZAP scan of the running Showcase, rerun from a script.
7. ✅ Forma under a strict Content Security Policy.

<a id="a-stability-check"></a>

## A stability check

The maintainer asked for a check of all of Forma's code and libraries for security, stability and bugs, for
`1.0.0-preview.32`. It found 167 findings across eleven areas, and an independent review of the riskiest fixes, the
sanitizer's balance, the file viewer's surfaces and the external services, found eleven more. Each fix lands with a test
that fails without it.

`1.0.0-preview.32` carries the fixes made before its release, as [the decision record](decisions.md) sets out, and
`dev` holds the rest for `1.0.0-rc.1`. Two findings are kept as they are: a print frame's language, which is the
host's page's, and a transfer the connection drops, which .NET releases. The security scan of the Showcase passed both
its passes, as [the security plan's step 6](security-implementation-plan.md) records.

Paired runs measured the two costs the check left, and both held frames at sizes hosts plausibly draw, so both
changed:

- the chart layout's quadratic passes, which held up to three frames on a chart of years of days, and the layout finds
  what they scanned for once, as
  [the decision record](decisions.md#the-chart-layout-finds-a-series-last-value-and-a-spans-dates-once) sets out;
- a virtualizing data view reading its whole set sorted for the members of a selection its host hands over, which held
  three to four frames over a sorted set of 100,000 items, and the view reads the set in its own order, as
  [the decision record](decisions.md#a-data-view-reads-its-set-in-the-sets-own-order-for-a-selections-members) sets
  out.

Measuring them found a selection handed over at large sizes costly with or without a master box, since the data view
sorted the key of every item the selection changed. It orders only the drawn items' keys, which took a selection of all
of 100,000 items from about 40 to 13 ms, as
[the decision record](decisions.md#a-data-view-orders-only-the-drawn-items-a-selection-changes) sets out.

A chart's render at long spans holds frames too, from about 55 ms for five years of days at four series to about
190 ms for a year of hours at four, and the cost is what the chart draws for every slot. Whether a slot draws less, as
a readout only for the slot read, is open for the maintainer, as
[the decision record](decisions.md#a-charts-render-at-long-spans-stays-as-it-is-until-a-slots-content-is-decided)
sets out.

<a id="themes"></a>

## Themes

[The theme implementation plan](theme-implementation-plan.md) carries out [the theme design](theme-design.md) in
thirteen steps and four parts:

- the page state synchronizer, taken out of the culture coordinator;
- the themes, which a host draws by writing the two attributes itself;
- the reader's choice, kept, resolved, painted first and switched in place, with the picker;
- Blazor Hybrid, once each platform's document-start script is proven.

The first two parts are independent of each other. Steps 1 to 11 have landed: the culture coordinator runs on the
page state synchronizer the theme's is to be built on, the tokens draw the theme and the scheme the nearest element naming
them carries, so a host draws a theme of its own by writing the two attributes, `Forma.Framework.Themes.Testing` holds a
theme to the contrast targets, Forma's theme meets them in both its schemes, as Forma High Contrast, a stylesheet
beside the tokens, meets its own in both of its, `FormaThemeScope` draws a part of a page in a theme or a scheme of its
own, a host registers its themes with `AddFormaThemes`, beside Forma's two, a server-rendered page draws the reader's
choice from its first paint, as a standalone app's does through the bootstrap, a switch changes it in place in
every runtime on the page, and `FormaThemePicker` offers the reader the choice, interactive or posted from a static page.
Step 12's probes show a document-start script drawing the choice before the first paint on WebView2, under WPF, Windows
Forms and MAUI on Windows, and on Android's web view from 109 on; the older Android web views probed lack such scripts
and can't run Blazor at all. WKWebView on iOS and Mac Catalyst is queued for a Mac. Step 13's Blazor Hybrid half has
landed for WPF, Windows Forms and MAUI on Android and Windows: one choice for the application, read from and kept in its
store, which every web view draws from its first paint and follows as it switches, on the ordering the culture's
application coordinator now runs on too. MAUI's part builds outside the solution, since it targets each platform, and a
job of its own on a Windows machine packs it beside the candidate's other packages; iOS and Mac Catalyst wait on the Mac
probe.

<a id="the-showcases-review-modes"></a>

## The Showcase's review modes

[The Showcase implementation plan](showcase-implementation-plan.md) carries out [the Showcase design](showcase-design.md)
in nine steps. A prototype proving the pointer emulation and a preview that keeps nothing come first, then the
review bar, the device view, the pointer emulation, and direction and comparison. The themes in a view, the
window's theme picker and the Themes page follow, each waiting on the theme plan's steps it names. None of the
steps has landed.

<a id="deferred"></a>

## Deferred

Each waits for the trigger named beside it before its design or its implementation resumes.

| Work | Why it waits | Reopened by |
| --- | --- | --- |
| Observing the document's child list | No consumer needs it, and its cost is unmeasured | A consumer with a measured cost |
| Growing the DOM watcher and engine's design beyond its plan | Its plan's steps come first | Those steps landed |
| A System preference following the device's `prefers-contrast` | Forma High Contrast is chosen explicitly first, as [the theme design](theme-design.md#light-dark-and-high-contrast) sets out | The theme system in use |
| A theme picker without its token where the application validates antiforgery tokens | A page kept for every reader already carries the picker without a token in an application checking where a post comes from, as [the theme design](theme-design.md#a-statically-rendered-pickers-posts) sets out; one validating tokens would need `MapFormaThemes()` to check a post without a token by where it comes from instead | A host validating antiforgery tokens that keeps a page carrying the picker for every reader |
| The device view as a component for hosts | It serves the Showcase's review alone, as [the Showcase design](showcase-design.md#where-the-parts-live) sets out | A host's concrete need |
| Drawing a long collection without runs | Blazor's renderer walks every item a parent already holds as it inserts each one, [dotnet/aspnetcore#70503](https://github.com/dotnet/aspnetcore/issues/70503), whose fix covers a `MarkupString` alone, so `FormaItemRuns` draws a long collection in runs, as [the item runs design](item-runs-design.md#when-it-goes) sets out | A .NET release whose renderer inserts a child without walking the children beside it |
