# Roadmap

## Progress

**Latest release** [`1.0.0-rc.9`](../CHANGELOG.md#100-rc9) · **[On dev](#on-dev)** `1.0.0-rc.10` · [Component catalog](component-catalog.md) · [Component roadmap](component-roadmap.md) · [The features status at its last commit](https://github.com/FormaUI/Forma/blob/4fce24766f6bc1621564901d90331de91bdc8568/docs/features-status.md)

**Current focus** The work `1.0.0-rc.10` carries, as [the decision](decisions.md#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it) holds: recovery from a dropped connection, the first part of [#42](#in-progress), and the build's work beside it.

### In progress

| # | Work | Target | Stage | Next step |
| ---: | --- | --- | --- | --- |
| 42 | [The DOM watcher and engine's steps 5 to 11](#work-42): Forma's one browser infrastructure, with typed requests in place of DOMQL, as [the decision](decisions.md#formas-browser-infrastructure-is-its-own-typed-and-in-two-packages-in-place-of-domql) holds | — | Implementing | Step 5's recovery, #100 to #103: a dropped connection never leaves a component broken, its measure the corrected connection-drop survey |

### Next

| # | Work | Target | Expected outcome |
| ---: | --- | --- | --- |
| 87 | [Request 101](requests.md#101-formas-verification-runs-take-less-of-the-machines-time-each-change-measured)'s items 3 to 7, as [the decision](decisions.md#100-rc9-carries-request-101s-first-two-items-and-the-rest-wait-for-the-release-after-it) holds | `1.0.0-rc.10` | Each item kept where its paired runs show it helps, and what was found for each left unchanged |
| 88 | The affected set moved to Dev-Workflows' `Get-AffectedSet`, as [the decision](decisions.md#the-affected-set-moves-to-dev-workflows-get-affectedset-after-100-rc9-from-a-design) holds | `1.0.0-rc.10` | A design the maintainer approves, then Forma's checks in a check map that `Get-AffectedSet` reads, Examples and packages among them on the machine, as [the decision](decisions.md#androids-checks-come-to-the-machine-and-examples-and-packages-come-with-the-affected-sets-design) holds, and `affected.ps1`'s own reach gone |
| 91 | Android's browser checks on the machine, from an Android environment installed once in the main working tree's `.sandbox`, as [the decision](decisions.md#androids-checks-come-to-the-machine-and-examples-and-packages-come-with-the-affected-sets-design) holds | `1.0.0-rc.10` | A landing reaching a component runs its Android browser checks in the Reached check, and the check map has no Android check |
| 96 | A composer check's Undo click waited 30 seconds in WebKit on Windows under a landing's load, Playwright's check of the button never answering while the page drew frames and idled, where ten runs of the check alone passed in 3 seconds each | `1.0.0-rc.10` | The next occurrence's report tells a check WebKit never answered from a button that never became actionable, with the button's state as the wait ends, and its cause is fixed |
| 97 | A static check page's scripts never said they were installed within 30 seconds in Firefox under a landing's load, on `/static/data-list-append`, the page answering scripts and drawing frames and every request it made finished, where the same check passed on every other page and in every other landing | `1.0.0-rc.10` | The next occurrence's report names what the page raised before its wait ended, or that it raised nothing, and its cause is fixed |
| 98 | The select's late-keys check, typing "on h" on a page its first key holds busy, left the focus on Online rather than On Hold in WebAssembly through Auto in Chromium on Linux under a landing's load, the list open and the page answering scripts, where a probe of 162 typings on Windows, the keys sent up to 300 ms apart and the renderer throttled up to 20 times, never did | `1.0.0-rc.10` | The next occurrence's report names, from the first key typed, each key as it was pressed, as the page took it, where and whether a route took it, and each move of the focus, and its cause is fixed |
| 100 | The reconnect notice hands the focus on through the focus recovery its surface shares, and the file and image pickers' focus recovers where their input is made anew, as [the decision](decisions.md#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it) holds | `1.0.0-rc.10` | A reader's focus on a picker's input that a drop cut short is on the new input once the circuit comes back, checked through the real reconnect notice, browsing and dropping files, and over repeated drops |
| 101 | The connection-drop survey corrected, and every failure it shows explained and fixed, as [the decision](decisions.md#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it) holds | `1.0.0-rc.10` | Every check passes under an early and a settled drop, the survey leaving out only the checks that drop the connection themselves, and no failure is unexplained |
| 102 | A data tree drawn disabled while it attaches, as [the decision](decisions.md#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it) holds | `1.0.0-rc.10` | A reader with a pointer sees the tree disabled until it's ready, as assistive technology already says |
| 103 | The operations a dropped connection interrupts, and how each recovers, reviewed, as [the decision](decisions.md#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it) holds | `1.0.0-rc.10` | An independent review of every operation a drop can cut short, each finding fixed or its dismissal recorded |

### Blocked

| # | Work | Target | Paused at | What unblocks it |
| ---: | --- | --- | --- | --- |
| 45 | [Blazor Hybrid on iOS and Mac Catalyst](#work-45) | — | Implementing | A Mac to run the component suite on |
| 51 | [NVDA's focus moves onto a field's suggestion list as the list opens, so whether it reads the caret's moves and a deleted character while the list is open is unchecked](decisions.md#100-rc5-ships-a-field-naming-its-suggestion-list-before-a-desktop-screen-readers-editing-is-checked) | — | Outstanding | The maintainer's check by hand |
| 53 | The suggestions behavior's facts, which [the suggestions design](proposals/suggestions-design.md#where-each-part-lives) names, aren't built | — | Outstanding | #42's typed requests, which every capability's facts land with |
| 59 | The locale lint takes 32 seconds, loading the solution | — | Outstanding | A Locali release whose lint takes less |

## Needs a decision

*None.*

## On dev

| # | Change | Target | Model time |
| ---: | --- | --- | ---: |
| 99 | Forma on Dev-Workflows `1.0.0`, its first stable release, taken in a commit of its own, as [the decision](decisions.md#100-rc10-carries-every-piece-of-agreed-work-and-its-candidate-waits-for-all-of-it) holds | `1.0.0-rc.10` | — |
| 94 | [Request 104](requests.md#104-a-reconnect-notice-reloads-the-page-only-when-reload-is-pressed): the reconnect notice offers Reload, with Resume beside it, where the server can't bring the circuit back, and reloads only when Reload is pressed, as [the decision](decisions.md#the-reconnect-notice-reloads-the-page-only-when-reload-is-pressed-in-100-rc10) holds | `1.0.0-rc.10` | — |
| 95 | The policy on grammatical gender in `forma-localizing`, and `FormaLanguageNotice`, the language notice a host shows, in English, Hebrew and Spanish, as [the decision](decisions.md#formas-texts-prefer-gender-neutral-wording-where-it-reads-naturally-and-forma-ships-a-language-notice) holds | `1.0.0-rc.10` | — |
| 93 | A language picker's empty mark apart by 3:1 from its trigger, at rest, under the pointer and open, as from its menu, for [a host's request 100](requests.md#100-a-language-picker-takes-its-fields-width-and-its-empty-mark-reads-apart-from-the-letter-o), as [the decision](decisions.md#a-language-pickers-empty-mark-stands-apart-by-31-wherever-its-drawn-in-100-rc10) holds | — | — |

## Outstanding work

| # | Work | Area | Expected outcome |
| ---: | --- | --- | --- |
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

**Scope** The infrastructure step 5 builds, recovery first, then one load per module, startup, a failed script's
degraded mode, typed requests and budgets in the gate; the input router's participation; and each remaining script.

**Done when**

- Steps 5 to 11 of the plan have landed.
- No component script stands outside the watcher, the engine and their areas.

**References** [The design](proposals/dom-watcher-engine-design.md) · [its plan](proposals/dom-watcher-engine-implementation-plan.md) · [the decision](decisions.md#formas-browser-infrastructure-is-its-own-typed-and-in-two-packages-in-place-of-domql) · [the survey of round trips and recovery](proposals/dom-watcher-engine-implementation-plan.md#the-survey-of-round-trips-and-recovery)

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
