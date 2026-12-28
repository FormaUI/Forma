# Roadmap

## Progress

**Latest release** [`1.0.0-rc.6`](../CHANGELOG.md#100-rc6) · **[On dev](#on-dev)** `1.0.0-rc.7` · [Component catalog](component-catalog.md) · [Component roadmap](component-roadmap.md) · [The features status at its last commit](https://github.com/FormaUI/Forma/blob/4fce24766f6bc1621564901d90331de91bdc8568/docs/features-status.md)

**Current focus** `1.0.0-rc.7`, carrying every fix on dev, as [the decision](decisions.md#100-rc7s-candidate-takes-the-fixes-its-pre-test-found) holds.

### In progress

*None.*

### Next

*None.*

### Blocked

| # | Work | Target | Paused at | What unblocks it |
| ---: | --- | --- | --- | --- |
| 45 | [Blazor Hybrid on iOS and Mac Catalyst](#work-45) | — | Implementing | A Mac to run the component suite on |
| 51 | [NVDA's focus moves onto a field's suggestion list as the list opens, so whether it reads the caret's moves and a deleted character while the list is open is unchecked](decisions.md#100-rc5-ships-a-field-naming-its-suggestion-list-before-a-desktop-screen-readers-editing-is-checked) | — | Outstanding | The maintainer's check by hand |
| 53 | `@field.suggestions`, the DOMQL vocabulary [the suggestions design](proposals/suggestions-design.md#where-each-part-lives) names, isn't built | — | Outstanding | #42, whose request model every capability's vocabulary lands with |
| 59 | The locale lint takes 32 seconds, loading the solution | — | Outstanding | A Locali release whose lint takes less |

## Needs a decision

*None.*

## On dev

| # | Change | Target | Model time |
| ---: | --- | --- | ---: |
| 48 | [Forma's records in Dev-Workflows `1.0.0-rc.7`'s form](#work-48), with the decision record and the requests under `docs/` and every proposal in `docs/proposals/` | — | 2.6 h |
| 63 | Four general practices Dev-Workflows `1.0.0-rc.7` carries: a batch of fixes proven in two builds, a build outside CI stamping nothing, a filtered run building once, and a follow-up going to the agent that did the work, as [requests 72 to 75](requests.md#75-a-follow-up-goes-to-the-agent-that-did-the-work) asked | — | — |
| 64 | A watchdog finding work that stopped, `Watch-Work`, which Dev-Workflows `1.0.0-rc.7` carries, as [request 80](requests.md#80-a-watchdog-finds-work-that-stopped-progressing) asked | — | — |
| 66 | A required select, multi-select or date picker telling it's required through its trigger's description, as [a host's request 86](requests.md#86-a-required-select-tells-its-required-through-an-element-that-may-carry-it) asked | — | — |
| 67 | An Enter pressed in a combo box before its list's keys reach the page choosing the option its text names, as [a host's request 87](requests.md#87-a-combo-box-takes-an-enter-that-comes-before-its-list-opens) asked | — | — |
| 68 | The composer's plain text drag and drop checks skipping their early runs, as [the verification design](proposals/verification-design.md#early-runs) sets out for a gesture, since an early run's drag lands before the edits listen and loses where it began | — | — |
| 70 | A data view keeping its items, its appended pages and its selection when the host draws its provider or its key again as the same method, as [a host's request 88](requests.md#88-a-data-view-keeps-its-items-when-its-provider-is-the-same-method-again) asked | — | — |
| 72 | A .NET MAUI application that references no web view reading its strings through `AddFormaLocalization()`, its build marking it as the application, as [a host's request 90](requests.md#90-a-net-maui-application-without-a-web-view-reads-its-strings) asked | — | — |
| 73 | A toast container standing at the viewport's block-end where a host sets its block-start inset to `auto`, the newest toast nearest that edge, as [the decision](decisions.md#a-toast-container-stands-at-the-block-end-where-a-host-sets-its-block-start-inset-to-auto) holds and [a host's request 89](requests.md#89-a-toast-container-can-stand-at-the-viewports-block-end) asked | — | — |
| 74 | A narrow row's or list item's swipe put away by a tap on it and as the menu its actions opened closes, by Escape or otherwise, and its actions shown while a mouse rests on it, as [the decision](decisions.md#a-narrow-items-actions-stand-for-a-mouse-while-it-rests-on-the-item-or-the-focus-is-inside-it) holds and [a host's request 91](requests.md#91-a-narrow-rows-actions-are-put-away-by-escape-and-reached-by-a-mouse) asked | — | — |
| 75 | A toast breaking a word longer than its line, and wrapping its action and dismiss control beneath its message where they don't fit beside it, as [a host's request 92](requests.md#92-a-toasts-message-breaks-a-word-longer-than-its-line) asked | — | — |
| 76 | A file picker announcing its refusals from an alert standing around their list, as [a host's request 93](requests.md#93-a-file-pickers-refusals-are-announced-from-an-element-that-may-take-the-alert-role) asked | — | — |
| 77 | A click from the keyboard or a script after a finger swiped or held a data view's item reaching what it activates, where the gesture's release raised no click of its own | — | — |

## Outstanding work

| # | Work | Area | Expected outcome |
| ---: | --- | --- | --- |
| 42 | [The DOM watcher and engine's steps 5 to 11](#work-42) | Components and services | Every script a component calls runs through the watcher and engine, its queries written in DOMQL |
| 43 | [The composer's later phases](#work-43) | The composer | The Markdown and code editors, the composer's satellite capabilities and the page designer |
| 44 | [The Showcase's review modes](#work-44) | The Showcase | A reviewer sees a page in each device, pointer, theme, scheme and direction, and side by side |
| 41 | [One type for a range of text](#work-41) | Text and suggestions | One public record stands for a range of text |
| 54 | A composer plugin's `ComposerInputTrigger` fires nothing, since no editor watches its text for one | The composer | An editor fires the trigger's command, sharing the text observation [the suggestions design](proposals/suggestions-design.md#concepts) sets out where it can |
| 52 | What a phone's keyboard changes for a field's suggestions in a web view laid out at the device's own size is unchecked, since the Android checks lay a page out at the size Playwright gives it, which holds while a keyboard opens | The build and its checks | A check on the Android emulator of a page at the device's own size with its keyboard open |
| 55 | A composer command lost in WebKit on Windows, twice, pressed just after the editor lost the focus | The build and its checks | The next occurrence's report tells a stalled load from a command run on another selection, and its cause is fixed |
| 56 | A WebKit page on Windows drew no animation frame for the composer's checks, in [run 51768688094](https://github.com/FormaUI/Forma/actions/runs/51768688094) and for its print check in [run 52156631427](https://github.com/FormaUI/Forma/actions/runs/52156631427), its document visible and its processes idle, which nothing in Forma or the check causes, as [`1.0.0-rc.7` waits for](decisions.md#100-rc7-starts-once-the-composers-failures-are-fixed-or-recorded) | The build and its checks | The next occurrence's report times the page's next frame, up to 20 seconds, which tells WebKit's GPU process serving each frame only after its 15-second wait from a drawing never acknowledged, and the reading goes to Playwright's WebKit build |
| 57 | A Windows runner stalled for 142 seconds in [run 48544185165](https://github.com/FormaUI/Forma/actions/runs/48544185165), failing two checks | The build and its checks | A record of the machine's state shows whether the machine or Forma stalled |
| 58 | A label typed into the select on the Android emulator never acted, in [run 51092384113](https://github.com/FormaUI/Forma/actions/runs/51092384113) | The build and its checks | The next occurrence's report tells keys that never reached the page from keys the select didn't answer |
| 60 | The localization build's integration tests set the suite's time, one of them running a build for 9 seconds | The build and its checks | The suite takes less |
| 61 | The components host builds in about 25 seconds after a change to a component | The build and its checks | The build takes less |
| 62 | Each WebAssembly check starts its runtime anew, interactive about 2 seconds after its page opens | The build and its checks | A check starts in less |
| 65 | Forma's CI jobs download what they install anew in each run, where Dev-Workflows' `actions/download-cache` caches it, as [request 81](requests.md#81-a-ci-run-caches-what-it-downloads-keyed-by-what-pins-it) asked | The build and its checks | Each job restores its packages, Playwright's browsers and its system packages from a cache keyed by what pins them |
| 71 | The composer records its first history state with an empty selection that was never reported, so an undo reaching that state with no selection of its own gives the editor the focus at its start, as an edit made before the edits listened does | The composer | The first state records no selection, and an undo reaching it leaves the focus where it was, as [the suggestions design's history](proposals/suggestions-design.md#history) restores a state |
| 69 | [A text field taking an Enter pressed before Forma's scripts load](#work-69), as [the decision](decisions.md#a-text-field-takes-an-enter-pressed-before-formas-scripts-load-through-blazors-change) sets out | Text and suggestions | An Enter pressed before Forma's scripts load commits the field's text, the edits taking the `change` Blazor brings before they listen |
| 78 | A finger's tap on a swiped row's actions trigger raised no click once in 14, in a host's walk under Chrome's touch emulation through CDP, its listener on the document after Forma's, so a click Forma took for a gesture's would have been hidden from it; a script test keeps a primary tap's click on such a control, and 23 later taps opened the menu | Data views | The host's next walk records each tap on the window from before the page loads, which tells a click the browser never raised from one Forma took, and a cause in Forma is fixed |

## Work details

<a id="work-45"></a>

### 45. Blazor Hybrid on iOS and Mac Catalyst

**Goal** Forma's components are checked in the web views of iOS and a Mac, as they are in Windows's.

**Scope** The component suite on iOS's simulator and a Mac, whose `WKWebView` a check reaches through Safari's remote
inspector, and the theme's steps 12 and 13 there. The MAUI example builds for both in CI on a hosted Mac, and the work
waits on a Mac to run the checks.

**Done when**

- The component suite passes on iOS's simulator and on Mac Catalyst.
- The theme plan's steps 12 and 13 have landed there.

**References** [The WebView design](proposals/webview-design.md#native-operations) · [the theme design](proposals/theme-design.md) · [the theme plan](proposals/theme-implementation-plan.md)

<a id="work-69"></a>

### 69. A text field taking an Enter pressed before Forma's scripts load

**Goal** An Enter pressed in a text field before Forma's scripts load commits the field's text, as one pressed after
does, so a combo box chooses the option its text names and a form posts what was typed.

**Scope** `DomTextEdits` and the 11 fields its edits drive. The approach, worked out from `DomTextEdits` and
`TextEdits.js` and not yet built:

- **`DomTextEdits` takes Blazor's `change`** while it hasn't heard from the field: until the attach answers or an edit
  arrives, a change's text becomes the edits' text and is handed to the handler as a commit. A value that isn't a
  text, or is longer than the field takes, is refused and logged at `Debug`. Two early changes are handed over in turn.
- **The edits keep the text the field's edits stand at** as the base of the first edit after an early change, since the
  attach request carries the text from before it: the attach sends that base, the first edit applies to it, and a write
  of .NET's own or a whole text drops it. A write in its place would revert what the reader typed after the Enter.
- **Each field's control takes `@onchange`** into its edits. A handler placed after the host's attributes replaces an
  `onchange` a host passes through them, which the fix weighs before it lands.

**Done when**

- A browser check in the early runtimes types an option's name into the combo box, presses Enter before the edits
  attach, and finds the option chosen.
- bUnit tests show an early change committed, and the first edit after it applied to the text before it.

**References** [The decision](decisions.md#a-text-field-takes-an-enter-pressed-before-formas-scripts-load-through-blazors-change)
<a id="work-48"></a>

### 48. Forma's records in Dev-Workflows `1.0.0-rc.7`'s form

**References** [The decision](decisions.md#dev-workflows-100-rc7s-record-form-lands-with-formas-take-of-that-release) · [every proposal in `docs/proposals/`](decisions.md#every-proposal-stands-in-docsproposals-and-the-records-trace-it)

<a id="work-42"></a>

### 42. The DOM watcher and engine's steps 5 to 11

**Goal** The rest of Forma's browser work runs on the DOM watcher and engine, with one lifetime, one notification path
and one release for everything a component holds in the browser.

**Scope** DOMQL as the language a component's queries are written in, the input router's participation, and each
remaining script. Step 5 builds on the first release of [DOMQL.NET](https://github.com/FormaUI/DOMQL.NET), once it
meets the needs [the order of the work](proposals/dom-watcher-engine-implementation-plan.md#the-order-of-the-work)
lists.

**Done when**

- Steps 5 to 11 of the plan have landed.
- No component script stands outside the watcher, the engine and their areas.

**References** [The design](proposals/dom-watcher-engine-design.md) · [its plan](proposals/dom-watcher-engine-implementation-plan.md) · [the survey's decision](decisions.md#the-survey-of-replacing-formas-javascript-with-domql-is-part-of-the-dom-watcher-and-engines-plan)

<a id="work-43"></a>

### 43. The composer's later phases

**Goal** The composer edits Markdown and code, and lays out a page, beside its rich and plain text editors.

**Scope** Phases 4, 6 and 7 of the composer's plan: the Markdown and code editors; the satellite capabilities,
`Forma.AddOns.Composer.TextMate`, `.KaTeX` and a hardened sanitizer; and the page designer, which lands last since it
composes everything else.

**Done when**

- Phases 4, 6 and 7 of the plan have landed.

**References** [The design](proposals/composer-design.md) · [its plan](proposals/composer-implementation-plan.md#phases)

<a id="work-44"></a>

### 44. The Showcase's review modes

**Goal** A reviewer sees how a page reads on each device and setting without leaving the Showcase.

**Scope** A page in each device, pointer, theme, scheme and direction, and side by side, in nine steps, the pointer
emulation's prototype and a preview that keeps nothing first. None has landed.

**Done when**

- The plan's nine steps have landed.

**References** [The design](proposals/showcase-design.md) · [its plan](proposals/showcase-implementation-plan.md)

<a id="work-41"></a>

### 41. One type for a range of text

**Goal** A host's text fields speak of a range of text in one type.

**Scope** `Forma.Framework.Browser` holds two public records for one range of text, `TextSelection` and `TextRange`.
Merging them breaks contracts that hosts' text fields reach, so it's a change of its own, as
[the decision](decisions.md#one-type-for-a-range-of-text-after-100-rc4) sets out.

**Done when**

- `Forma.Framework.Browser` holds one public record for a range of text.
- The changelog entry of the release carrying it gives the break and its migration.

**References** [The decision](decisions.md#one-type-for-a-range-of-text-after-100-rc4)

## Proposed

*None.*

## Deferred

| Work | Why it waits | Revisit when |
| --- | --- | --- |
| [The components still to build](component-roadmap.md) · [the gallery](proposals/gallery-design.md), [the image editor](proposals/image-editor-design.md) and [the remaining icon buttons](proposals/icon-buttons-design.md) | The maintainer holds every new component, as [the decision](decisions.md#no-new-component-starts-for-now) states, so fixes come first | The maintainer ends the hold |
| Static rendering as a first-class mode: [the design](proposals/static-rendering-design.md) and [its plan](proposals/static-rendering-implementation-plan.md)'s phases 1 to 14 | The maintainer holds every new feature while Forma takes fixes alone, as [the decision](decisions.md#static-renderings-phases-wait-with-every-new-feature-while-forma-takes-fixes-alone) states; the design, its plan and phase 0's probes stand | The maintainer ends the hold |
| [Observing the document's child list](proposals/dom-watcher-engine-design.md) | No consumer needs it, and its cost is unmeasured | A consumer with a measured cost |
| [Growing the DOM watcher and engine's design beyond its plan](proposals/dom-watcher-engine-implementation-plan.md#growing-the-design) | Its plan's steps come first | Those steps landed |
| [A System preference following the device's `prefers-contrast`](proposals/theme-design.md#light-dark-and-high-contrast) | Forma High Contrast is chosen explicitly first | The theme system in use |
| [A theme picker without its token where the application validates antiforgery tokens](proposals/theme-design.md#a-statically-rendered-pickers-posts) | A page kept for every reader already carries the picker without a token in an application checking where a post comes from; one validating tokens would need `MapFormaThemes()` to check a post without a token by where it comes from instead | A host validating antiforgery tokens that keeps a page carrying the picker for every reader |
| [The device view as a component for hosts](proposals/showcase-design.md#where-the-parts-live) | It serves the Showcase's review alone | A host's concrete need |
| [Drawing a long collection without runs](proposals/item-runs-design.md#when-it-goes) | Blazor's renderer walks every item a parent already holds as it inserts each one, [dotnet/aspnetcore#70503](https://github.com/dotnet/aspnetcore/issues/70503), whose fix covers a `MarkupString` alone | A .NET release whose renderer inserts a child without walking the children beside it |
