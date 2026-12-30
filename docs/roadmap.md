# Roadmap

## Progress

**Latest release** [`1.0.0-rc.8`](../CHANGELOG.md#100-rc8) · **[On dev](#on-dev)** `1.0.0-rc.9` · [Component catalog](component-catalog.md) · [Component roadmap](component-roadmap.md) · [The features status at its last commit](https://github.com/FormaUI/Forma/blob/4fce24766f6bc1621564901d90331de91bdc8568/docs/features-status.md)

**Current focus** The work `1.0.0-rc.9` carries, as [the decision](decisions.md#100-rc9-carries-the-work-in-progress-next-and-on-dev) sets it.

### In progress

*None.*

### Next

| # | Work | Target | Expected outcome |
| ---: | --- | --- | --- |
| 87 | [Request 101](requests.md#101-formas-verification-runs-take-less-of-the-machines-time-each-change-measured)'s items 3 to 7, as [the decision](decisions.md#100-rc9-carries-request-101s-first-two-items-and-the-rest-wait-for-the-release-after-it) holds | After `1.0.0-rc.9` | Each item kept where its paired runs show it helps, and what was found for each left unchanged |
| 88 | The affected set moved to Dev-Workflows' `Get-AffectedSet`, as [the decision](decisions.md#the-affected-set-moves-to-dev-workflows-get-affectedset-after-100-rc9-from-a-design) holds | After `1.0.0-rc.9` | A design the maintainer approves, then Forma's checks in a check map that `Get-AffectedSet` reads, and `affected.ps1`'s own reach gone |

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
| Does Android stay a `ci` check in [the check map](decisions.md#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run), where `1.0.0-rc.11` holds a check the machine can run in local integration? | Install the Android environment once, and have the build read it from the main working tree's `.sandbox`, where the landing's snapshot finds it as it finds the record of passes, so the Reached check runs the Android browser checks, and remove the map's Android check. It can wait: CI's nightly and candidate runs check Android meanwhile | The check map, and how long a landing reaching a component takes |
| Does Examples and packages stay a `ci` check in [the check map](decisions.md#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run), where the machine can pack the release's packages, run the examples' smoke checks, their locale lint and the locale file format checks on them, and compare and validate the packages? | Bring them to the machine with [#88](#next)'s design, which moves the affected set to `Get-AffectedSet`, since a check of its own over the packages is that design's subject, and which would reverse [the decision](decisions.md#a-change-to-the-packages-alone-reaches-the-example-hosts-checks-and-a-packages-files-are-checked-before-it-lands) that a change's landing packs one package rather than the examples' whole step. It can wait: CI's nightly and candidate runs check them before a release publishes the packages | The check map, and #88 |

## On dev

| # | Change | Target | Model time |
| ---: | --- | --- | ---: |
| 78 | An authorize route view keeping its page and layout for the same person in a new completed authentication state, as a reconnecting circuit sets, for [a host's request 97](requests.md#97-an-authorize-route-view-keeps-its-page-when-the-authentication-state-carries-the-same-person-again), as [the decision](decisions.md#an-authorize-route-view-keeps-its-page-for-the-same-person) holds | `1.0.0-rc.9` | — |
| 81 | A language picker as wide as its field, its marks one circle at three fills, for [a host's request 100](requests.md#100-a-language-picker-takes-its-fields-width-and-its-empty-mark-reads-apart-from-the-letter-o), as [the decision](decisions.md#a-hosts-request-100-is-built-now-the-language-pickers-marks-one-circle-at-three-fills) holds | `1.0.0-rc.9` | — |
| 84 | A field's controls and icons centered on its box, the label set past an icon at its start, as [the decision](decisions.md#a-fields-controls-center-on-its-box) holds | `1.0.0-rc.9` | — |
| 85 | A stepper drawing every name whole at any width, rendered statically or measured, for [a host's request 102](requests.md#102-a-statically-rendered-stepper-reads-at-any-width-its-names-never-cut-to-a-letter-or-two), as [the decision](decisions.md#a-stepper-draws-every-name-whole) holds | `1.0.0-rc.9` | — |
| 80 | Content inside a text box at its line's end and inside a text area in its bottom strip, for [a host's request 99](requests.md#99-a-text-box-and-a-text-area-take-content-inside-the-box), as [the decision](decisions.md#a-hosts-content-stands-at-a-text-boxs-line-end-and-in-a-text-areas-bottom-strip) holds | `1.0.0-rc.9` | — |
| 79 | A notice in Forma's style while the circuit reconnects, for [a host's request 96](requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects), as [its design](proposals/reconnect-notice-design.md) sets out and [its plan](proposals/reconnect-notice-implementation-plan.md) carries out | `1.0.0-rc.9` | — |
| 83 | A popover opening two round trips after the click, its calls crossing together, as [the decision](decisions.md#a-popover-opens-a-round-trip-after-its-render) holds | `1.0.0-rc.9` | — |
| 82 | A build and a test run that take the build on disk where its record holds, and the affected set naming the test projects a change reaches, for [Dev-Workflows' request 101](requests.md#101-formas-verification-runs-take-less-of-the-machines-time-each-change-measured)'s items 1 and 2, as [the decision](decisions.md#the-affected-set-names-the-test-projects-a-change-reaches-by-their-references-and-the-paths-their-tests-read) holds | `1.0.0-rc.9` | — |
| 89 | Forma on Dev-Workflows `1.0.0-rc.11`: every change landing through `Complete-Landing` over [the check map](decisions.md#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run), and [every CI run that checks a commit running every job](decisions.md#every-ci-run-that-checks-a-commit-runs-every-job) | `1.0.0-rc.9` | — |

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
| 86 | PowerShell crashed as it started, eight times across four of the Linux gate's build cases in [run 52671650984](https://github.com/FormaUI/Forma/actions/runs/52671650984), reading `System.Private.Uri`'s name with its public key token cut short, where a runner of the same image passed them the run before | The build and its checks | The crash is reproduced, and its cause, the runner's, the runtime's or the cases', is fixed or reported to its owner |
| 58 | A label typed into the select on the Android emulator never acted, in [run 51092384113](https://github.com/FormaUI/Forma/actions/runs/51092384113) | The build and its checks | The next occurrence's report tells keys that never reached the page from keys the select didn't answer |
| 60 | The localization build's integration tests set the suite's time, one of them running a build for 9 seconds | The build and its checks | The suite takes less |
| 61 | The components host builds in about 25 seconds after a change to a component | The build and its checks | The build takes less |
| 62 | Each WebAssembly check starts its runtime anew, interactive about 2 seconds after its page opens | The build and its checks | A check starts in less |
| 90 | `checks.yml`'s `parts` input, and its jobs' conditions on it, stay while `main`'s `full.yml` passes it to the nightly run's checks of `dev` | The build and its checks | `checks.yml` takes no `parts`, once `1.0.0-rc.9` puts a `full.yml` that passes none on `main` |
| 65 | Forma's CI jobs download what they install anew in each run, where Dev-Workflows' `actions/download-cache` caches it, as [request 81](requests.md#81-a-ci-run-caches-what-it-downloads-keyed-by-what-pins-it) asked. In [run 52702586137](https://github.com/FormaUI/Forma/actions/runs/52702586137), a Linux browser share spent its 45 minutes downloading the browsers' 140 MB of system packages from Ubuntu's archive at tens of kilobytes a second, and ran no check | The build and its checks | Each job restores its packages, Playwright's browsers and its system packages from a cache keyed by what pins them |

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
