# Roadmap

## Progress

**Latest release** [`1.0.0-rc.6`](../CHANGELOG.md#100-rc6) · **[On dev](#on-dev)** `1.0.0-rc.6` · [Component catalog](component-catalog.md) · [Component roadmap](component-roadmap.md) · [The features status at its last commit](https://github.com/FormaUI/Forma/blob/4fce24766f6bc1621564901d90331de91bdc8568/docs/features-status.md)

**Current focus** Static rendering as a first-class mode, its probes answered and two of its decisions back with the maintainer.

### In progress

| # | Work | Target | Stage | Next step |
| ---: | --- | --- | --- | --- |
| 50 | [Static rendering as a first-class mode](#work-50) | — | Implementing | Phases 3, 4, 11 and 13, while phases 1 and 7 wait for the maintainer's word on D1 and D2 |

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

| Question | Recommendation | Affects |
| --- | --- | --- |
| Does the supported browsers rule take the popover with `popovertarget` as its one named exception until Baseline lists it as Widely Available, about July 27, 2027, as P9 asks? | Yes: every static menu and popover rests on it, every engine Forma checks ships it, and a browser without it can show a popover's content in place | [#50](#work-50), [D1](proposals/static-rendering-implementation-plan.md#decisions) |
| How does the command form's outlet hold several components' forms, since P4 shows one section outlet renders only the last content? | A section for each component, named by its `Id`, and an outlet rendering one section outlet for each name a scoped registry holds, once a probe shows it holds a component a streamed update brings; and a command's post losing a host form's unsaved input, which P5 shows, recorded as a limit of a static page, as D7 records the browser's culture | [#50](#work-50), [D2](proposals/static-rendering-implementation-plan.md#decisions) |
| Does Forma build a host's requests 86 and 87 now? | Yes, each on `dev` as a fix of its own, since each is a small change to one component that a check proves | [#86](requests.md#86-a-required-select-tells-its-required-through-an-element-that-may-carry-it), [#87](requests.md#87-a-combo-box-takes-an-enter-that-comes-before-its-list-opens) |

## On dev

| # | Change | Target | Model time |
| ---: | --- | --- | ---: |
| 48 | [Forma's records in Dev-Workflows `1.0.0-rc.7`'s form](#work-48), with the decision record and the requests under `docs/` and every proposal in `docs/proposals/` | — | 2.6 h |
| 63 | Four general practices Dev-Workflows `1.0.0-rc.7` carries: a batch of fixes proven in two builds, a build outside CI stamping nothing, a filtered run building once, and a follow-up going to the agent that did the work, as [requests 72 to 75](requests.md#75-a-follow-up-goes-to-the-agent-that-did-the-work) asked | — | — |
| 64 | A watchdog finding work that stopped, `Watch-Work`, which Dev-Workflows `1.0.0-rc.7` carries, as [request 80](requests.md#80-a-watchdog-finds-work-that-stopped-progressing) asked | — | — |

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
| 56 | A WebKit page on Windows drew no animation frame for the composer's Browse Files check in [run 51768688094](https://github.com/FormaUI/Forma/actions/runs/51768688094), every WebKit process idle | The build and its checks | The next occurrence's report tells a hidden page from a held rendering update, and its cause is fixed |
| 57 | A Windows runner stalled for 142 seconds in [run 48544185165](https://github.com/FormaUI/Forma/actions/runs/48544185165), failing two checks | The build and its checks | A record of the machine's state shows whether the machine or Forma stalled |
| 58 | A label typed into the select on the Android emulator never acted, in [run 51092384113](https://github.com/FormaUI/Forma/actions/runs/51092384113) | The build and its checks | The next occurrence's report tells keys that never reached the page from keys the select didn't answer |
| 60 | The localization build's integration tests set the suite's time, one of them running a build for 9 seconds | The build and its checks | The suite takes less |
| 61 | The components host builds in about 25 seconds after a change to a component | The build and its checks | The build takes less |
| 62 | Each WebAssembly check starts its runtime anew, interactive about 2 seconds after its page opens | The build and its checks | A check starts in less |
| 65 | Forma's CI jobs download what they install anew in each run, where Dev-Workflows' `actions/download-cache` caches it, as [request 81](requests.md#81-a-ci-run-caches-what-it-downloads-keyed-by-what-pins-it) asked | The build and its checks | Each job restores its packages, Playwright's browsers and its system packages from a cache keyed by what pins them |

## Work details

<a id="work-50"></a>

### 50. Static rendering as a first-class mode

**Goal** A developer builds a fully usable public website with Forma, with no persistent circuit and no .NET
WebAssembly runtime.

**Scope** Every component offers each of its capabilities at the lowest level that serves it in a static render: what
the browser does natively, what a declared behavior does with no circuit, and what a link or a post carries. The design
and its plan of fourteen phases are approved, each of the plan's questions decided as its recommendation stood.

**Done when**

- The plan's fourteen phases have landed.
- A check page of each component, rendered statically, offers each capability the design gives a static render.

**References** [The design](proposals/static-rendering-design.md) · [its plan](proposals/static-rendering-implementation-plan.md) · [the decision](decisions.md#static-rendering-becomes-a-first-class-mode-designed-before-its-built) · [its approval](decisions.md#the-static-rendering-design-and-its-plan-are-approved-each-question-as-its-recommendation-stood)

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
| [Observing the document's child list](proposals/dom-watcher-engine-design.md) | No consumer needs it, and its cost is unmeasured | A consumer with a measured cost |
| [Growing the DOM watcher and engine's design beyond its plan](proposals/dom-watcher-engine-implementation-plan.md#growing-the-design) | Its plan's steps come first | Those steps landed |
| [A System preference following the device's `prefers-contrast`](proposals/theme-design.md#light-dark-and-high-contrast) | Forma High Contrast is chosen explicitly first | The theme system in use |
| [A theme picker without its token where the application validates antiforgery tokens](proposals/theme-design.md#a-statically-rendered-pickers-posts) | A page kept for every reader already carries the picker without a token in an application checking where a post comes from; one validating tokens would need `MapFormaThemes()` to check a post without a token by where it comes from instead | A host validating antiforgery tokens that keeps a page carrying the picker for every reader |
| [The device view as a component for hosts](proposals/showcase-design.md#where-the-parts-live) | It serves the Showcase's review alone | A host's concrete need |
| [Drawing a long collection without runs](proposals/item-runs-design.md#when-it-goes) | Blazor's renderer walks every item a parent already holds as it inserts each one, [dotnet/aspnetcore#70503](https://github.com/dotnet/aspnetcore/issues/70503), whose fix covers a `MarkupString` alone | A .NET release whose renderer inserts a child without walking the children beside it |
