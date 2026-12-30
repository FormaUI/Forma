# Requests

[Roadmap](roadmap.md) · [Changelog](../CHANGELOG.md) · [Decisions](decisions.md)

The requests between Forma and other projects, as Dev-Workflows'
[Requests](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/docs/requesting.md) sets out. They make one
list, newest first, each under Forma's number, one sequence for the requests other projects filed with Forma and those
Forma filed with other projects.

Each request gives its need and, once it's answered, the release that answers it, `1.0.0-preview.27` or earlier for
the oldest. It calls the consumer that asked a host, never naming which. A request Forma filed links the record of the
project that answers it.

## 104. A reconnect notice reloads the page only when Reload is pressed

*Answered · `1.0.0-rc.10`*

- **Need** — for a host: `FormaReconnectNotice` offers Reload where the server can't bring the screen back, neither
  the dropped circuit nor one resumed from what the server kept, and reloads the page only when Reload is pressed.
  That holds however the notice learns it: from Blazor's `rejected` state, and from Retry, Resume, or the retry as the
  tab is shown again, wherever the resume finds nothing. Blazor answers a Resume pressed while its pause is still under
  way as it answers one that finds nothing, `resumeCircuit` returning false, so the notice tells that case apart where
  it can.
  - The case: a host's editors hold what a reader typed and hasn't saved. A deployment restarts the server, so every
    open editor's circuit is gone, with what the server kept of it, and the notice reloads each editor at once,
    dropping what it showed without saying why.
- **Current workaround** — a script the host loads before Blazor starts listens for the notice's states ahead of the
  notice, stops `rejected` from reaching it, and wraps `Blazor.resumeCircuit` so a resume that finds nothing never
  settles. It then hides the notice and opens a dialog of its own, which reloads on a press of Reload alone. It relies
  on the order of the notice's listeners and on its actions reading `Blazor.resumeCircuit` as they run, so a release
  that changes either tells the host first.
- **Related record** — [the decision that takes it](decisions.md#the-reconnect-notice-reloads-the-page-only-when-reload-is-pressed-in-100-rc10),
  superseding in part
  [the reconnect notice's](decisions.md#the-reconnect-notice-composes-formas-dialog-and-leaves-the-retries-to-blazor),
  where a rejected circuit reloads the page at once, and superseding
  [Resume pressed during a Blazor pause reloads the page](decisions.md#resume-pressed-during-a-blazor-pause-reloads-the-page).
- **Acceptance** — a Forma release whose notice offers Reload, in its own words and languages, in each of those ways,
  and reloads only when Reload is pressed, with its tests. The host, having taken it, draws the notice with no script
  or notice of its own for it.
- **Evidence** — what the host's walk found, and what Forma's probe of it showed:
  - A step back or forward while a modal notice is open over a page an enhanced navigation reached patches the
    dialog's `open` away, and the dialog stays in the top layer, so the page is inert with nothing showing. The host's
    dialog answers `popstate` ahead of Blazor's listeners while it offers Reload, so the step loads the page whole. In
    Chrome 159 and WebKit 27.2, `showModal()` on that dialog shows it again, as Forma's notice calls it on
    `enhancedload`.
  - A screen paused by `Blazor.pauseCircuit()` comes back with its unsaved state on Resume after the whole server
    restarted, since the pause hands the state to the browser.
- **Answered in** — [`1.0.0-rc.10`](../CHANGELOG.md#100-rc10): where the server can't bring the circuit back, as Blazor
  rejects it or a Retry, a Resume or the retry as the page is shown again finds nothing to resume, the notice says so
  in each of its languages and offers Reload, with Resume beside it taking the focus. The page reloads only as Reload is
  pressed. Blazor gives the notice nothing that tells a pause still under way from a resume that finds nothing, so
  Resume stays offered, and pressed once the pause ends, it brings the circuit back. Browser checks press Resume while
  Blazor is still pausing, find Reload offered and the page kept, then the circuit resumed, or the page reloaded as
  Reload is pressed.

## 103. A reconnect notice in French, Italian, Chinese, German and Arabic

*Rejected · Unscheduled*

- **Need** — for a host: `FormaReconnectNotice`'s texts in French, Italian, Chinese, German and Arabic, as Forma's
  Spanish and Hebrew language packs carry them, so a host whose pages are read in those languages shows the notice in
  its page's language.
  - The case: a host's site is read in eight languages, and its interactive parts draw the notice on every page, in
    the page's language. Forma carries the notice's texts in English, Spanish and Hebrew.
- **Current workaround** — the host's own locale files carry the notice's nine texts in the five languages, under
  `FormaReconnectNotice` in `.locales/<culture>/Forma.Blazor.Server/Components/Page.json`, and the host offers them as
  a start. It keeps its own Hebrew, written gender-neutrally where Forma's addresses a man, and offers those texts too.
  Its German label for reconnecting reads "Verbindung wird Wiederhergestellt", the auxiliary lowercase inside a label,
  and its Hebrew for a paused circuit "השרת השהה את ההפעלה הזו. אפשר לחדש אותה כדי להמשיך."
- **Acceptance** — a Forma release that carries the notice's texts in the five languages. The host, having taken it,
  draws the notice in each of them without texts of its own, where Forma's match its rules for the language.
- **Answered in** — [its decision](decisions.md#a-hosts-request-103-is-left-with-the-host), the five languages staying
  in the host's files. The host's gender-neutral Hebrew is answered by
  [Forma's policy on grammatical gender](decisions.md#formas-texts-prefer-gender-neutral-wording-where-it-reads-naturally-and-forma-ships-a-language-notice),
  which keeps Forma's Hebrew as it is and leaves a host its own conventions.

## 102. A statically rendered stepper reads at any width, its names never cut to a letter or two

*Answered · `1.0.0-rc.9`*

- **Need** — for a host: `FormaStepper`, rendered statically, reads at any width and in any language without
  measuring its names. Either every step's name shows whole, or each step shows its number and the step in force is
  named whole, wrapping where it must. A compact form chosen by the width of the stepper's container, as a container
  query chooses, would give it.
  - The case: a host renders a stepper of four steps statically above a gallery, named from "Find Your Event" to
    "Download Without the Watermark". The stepper never takes its compact form there, so every name keeps to one line
    and gives way to an ellipsis. On a phone each name ends after a letter or two, in every language, and no step can be
    read.
- **Current workaround** — below `64rem` the host's own styles hide the names from the eye, keeping them for screen
  readers, and a line of its own beneath the stepper names the step in force.
- **Acceptance** — a Forma release whose stepper, rendered statically, shows every name whole or names the step in
  force whole at any width, in a left-to-right and a right-to-left language, with its tests. The host, having taken
  it, draws its steps with no styles of its own on the stepper.
- **Answered in** — [`1.0.0-rc.9`](../CHANGELOG.md#100-rc9): the stepper sets a step that doesn't fit its row on the
  next, each name on one line where one holds it, and in the compact form the current step's name takes the room
  beside the other steps' numbers. Browser checks draw every name whole on a static page whose names nothing measures,
  and the current name whole at a phone's narrowest, left to right and right to left.

## 101. Forma's verification runs take less of the machine's time, each change measured

*In progress · items 1 and 2 in `1.0.0-rc.9`, items 3 to 7 after it, as [the decision](decisions.md#100-rc9-carries-request-101s-first-two-items-and-the-rest-wait-for-the-release-after-it) holds*

- **Need** — for Dev-Workflows: Forma's builds, tests and gates take less of the machine's time. Each change is kept
  only where paired runs before and after it show it helps under the machine's usual load, and none gives up
  correctness, determinism, isolation or coverage. The items, in the order the maintainer set for every project:
  1. A run builds and restores only what its inputs need, so a run whose inputs haven't changed since the last pass
     rebuilds neither the browser loop's host nor its bundle.
  2. A test run takes the build already on disk, with `--no-build`, where a build of the same inputs just passed.
  3. A test environment starts in less time. A script test file that needs no DOM runs without one, and the browser
     loop's start-up of its host and browser is measured apart from the pages it walks.
  4. A run shares one host and one browser, each test keeping a fresh context of its own.
  5. Independent steps run at once, within the room `Invoke-HeavyRun` gives, counting the machine's other load.
  6. A whole-solution operation, such as the DotNet part's build and its locales step, runs only on what the change
     reaches, where the tooling allows it.
  7. The slowest checks left, by their own timings, once the items above are done.
  - The case: from November 9 to December 29, 2026, the browser loop took 84.1 hours of the machine's time over 713
    runs, a median of 356 s. A `dotnet build` run again with no edit since a pass took 3.7 hours over 153 runs, and a
    Vitest run spent a median of 80 s setting up its environment for 25 s of tests.
- **Acceptance** — for each change, what it changed and its paired runs before and after: the command, the number of
  runs, each run's time, and the difference against the spread between runs of the same commit. For each item left
  unchanged, what was found. Both are sent to Dev-Workflows.

## 100. A language picker takes its field's width, and its empty mark reads apart from the letter O

*Answered · `1.0.0-rc.9`*

- **Need** — for a host: `FormaLanguagePicker` can be drawn as wide as the field it stands in, as a text box is, with
  the chosen language at its start and its arrow at its end. The mark of a language with none of its text written
  reads apart from the letter O beside the language's name, and the three marks, none, part and all of the text
  written, stay told apart by their shape as well as their color, where the colors are forced too.
  - The case: a host sets the picker among a panel's fields, under a label of its own. Drawn at the width of its text,
    it stands apart from the fields around it, and a reader takes the empty mark, a ring, for an O.
- **Current workaround** — the host's own styles reach into the picker's markup: they stretch the drop-down menu's
  anchor and the trigger to the field's width, push the arrow to the end, and draw the empty mark as a small filled
  dot.
- **Acceptance** — a Forma release whose picker takes its field's width where a host asks, and whose empty mark reads
  apart from an O, with its tests. The host, having taken it, draws its panel's picker with no styles of its own.
- **Answered in** — [`1.0.0-rc.9`](../CHANGELOG.md#100-rc9): the picker takes a `Width` and stands that wide, the
  chosen language at its start and the arrow at its end. Its marks are one circle, empty, half-filled and full, the
  part a fill leaves tinted with the mark's color, so the empty mark reads as a shape apart from an O. Component tests
  find the picker as wide as its width, and each language's mark by how much of its text is written. A browser check
  finds the empty mark's inside apart from its menu by 3:1 in the light scheme and the dark. In
  [`1.0.0-rc.10`](../CHANGELOG.md#100-rc10), the empty mark the trigger shows, which stood apart from the trigger by
  2.97:1, stands apart by 3:1 at rest, under the pointer and open, its inside tinted with 70% of the mark's color. The
  browser check finds it so on the trigger in each of those states and in the menu, in either scheme.

## 99. A text box and a text area take content inside the box

*Answered · `1.0.0-rc.9`*

- **Need** — for a host: `FormaTextBox` and `FormaTextArea` take content the host gives, such as a small button, inside
  the box: at the end of a text box's line, where `FormaPasswordBox`'s reveal and `FormaSearchBox`'s clear stand in
  theirs, and at the end of the strip along a text area's bottom, after its count with a gap between them. The typed
  text never runs beneath it, the box keeps its full width, the content follows the field in the tab order, and it
  keeps its touch target under a coarse pointer and its place in a right-to-left page.
  - The case: a host's workspace offers a field's tags through an @ button beside the box, which narrows the field, so
    a form's tagged and plain fields don't line up, and the button reads as apart from the field it writes into.
  - A text area's strip reads `X / Y    @` left to right, the count, a gap, then the content, in the area's bottom
    end corner, mirrored right to left. Where the area shows no count, the content still stands at the strip's end.
- **Current workaround** — the host keeps the button beside the field, and lays nothing over Forma's box.
- **Acceptance** — a Forma release whose tests show the content inside each box, the text kept clear of it, and the
  tab order going from the field to the content, left to right and right to left. The host, having taken it, draws a
  tagged field's @ inside its box, and a form's tagged and plain fields line up.
- **Answered in** — [`1.0.0-rc.9`](../CHANGELOG.md#100-rc9): both take `EndContent`. A text box holds it at its line's
  end, centered on the box, and a text area at the end of the strip along its bottom, after the count. Browser checks
  find the content clear of the text and the label, and in a text area at the strip's end after its count, in either
  direction, a finger's target under a touch screen, and the focus moving from the box to the content in either
  direction.

## 98. `Remove-Leftover`'s help states the window its items are judged by

*Answered · Dev-Workflows `1.0.0-rc.11`*

- **Need** — of Dev-Workflows: `Remove-Leftover`'s help says what its
  [Agents](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/docs/agents.md#work-items) says, that an
  item's window counts from the latest of its registration, its last hold's end, its work's completion and anything
  written in it.
  - The case: in `1.0.0-rc.10`, the help's description says an item is a leftover once the window has passed since
    anything in it was written. Forma's first run with the registry kept folders last written twelve days before, each
    "released, and its window counts from when it was registered", which reads as a fault against the help.
- **Current workaround** — Forma reads the rule from Agents.
- **Related record** — [Dev-Workflows' request 44](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/docs/requests.md#44-remove-leftovers-help-states-the-window-its-items-are-judged-by)
- **Acceptance** — a Dev-Workflows release whose `Remove-Leftover` help states the window as Agents does.
- **Answered in** — [Dev-Workflows `1.0.0-rc.11`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/CHANGELOG.md),
  whose `Remove-Leftover` help states the window as
  [Leftovers](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/docs/agents.md#leftovers) does.

## 97. An authorize route view keeps its page when the authentication state carries the same person again

*Answered · `1.0.0-rc.9`*

- **Need** — for a host: `FormaAuthorizeRouteView` keeps the displayed page and its layout, their component instances
  and their state, when a new authentication state carries a principal equal to the one before it. It still withdraws
  them on a sign-in, a sign-out or a change of claims.
  - The cause: the route view takes every new authentication state task as a new authentication context, as
    [its design](proposals/authorize-route-view-design.md#authentication-changes) states, and keys the layout's subtree
    by the generation that advances with it. On the Server, a circuit that reconnects after a short drop sets its user
    again, as a new completed task carrying a new principal of the same claims.
  - The case: a reader types into a host's editor, and the network drops for about ten seconds. The circuit
    reconnects, and the page comes back rebuilt, its typed text gone.
- **Current workaround** — none: the host's reconnect notice doesn't promise that changes stay.
- **Acceptance** — a Forma release with tests in which a second authentication state carrying an equal principal keeps
  the page's instance and its state, and one carrying another principal rebuilds it. The host, having taken it, drops
  a workspace's connection mid-edit and keeps the typed text after the reconnect.
- **Answered in** — [`1.0.0-rc.9`](../CHANGELOG.md#100-rc9): a new completed authentication state carrying the same
  person keeps the page and its layout, with their state, while the page is checked again, and another person, a
  sign-out or a change of claims withdraws them at once. Component tests keep the layout and the page for the same
  person in a new state and make them anew for the same claims under another authentication type.

## 96. A notice in Forma's style tells the reader when the circuit drops and while it reconnects

*Answered · `1.0.0-rc.9`*

- **Need** — for a host: a component that tells the reader when the circuit under Forma's components drops, while it
  retries, and when it can't reconnect, in place of .NET's own notice. It draws from Forma's tokens and reads in the
  host's language through Forma's localization. A screen reader hears each change of state, the keyboard's focus is
  held while the page can't be used, and the host sets how the retries run.
  - The case: a host's workspace on a phone whose network drops shows .NET's notice, in its own look and in English
    alone, beside the workspace's Spanish.
- **Current workaround** — the host shows .NET's own notice.
- **Acceptance** — a Forma release with the notice, proven by tests of each state. The host, having taken it, drops
  its workspace's connection and sees the notice in Spanish through each state to the reconnection.
- **Answered in** — [`1.0.0-rc.9`](../CHANGELOG.md#100-rc9): `FormaReconnectNotice`, in `Forma.Blazor.Server`, as
  [its design](proposals/reconnect-notice-design.md) sets out. Browser checks drop a circuit beneath it and find it
  opening, counting down to the next attempt and offering Retry once Blazor gives up, left to right and right to left,
  and offering Resume while the server pauses the circuit, closing each time once the circuit is back.

## 95. A consumer's pre-test runs what its take of the candidate reaches

*Answered · Dev-Workflows `1.0.0-rc.10`*

- **Need** — a consumer pre-testing a candidate runs the checks its take of the candidate reaches, and walks the
  screens the change touches. Today
  [How a consumer tests a candidate](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.9/docs/requesting.md#how-a-consumer-tests-a-candidate)
  asks for its whole fast gate. The pre-test the producer runs, `Invoke-PreTest`, already runs the consumer's
  affected set of the take, and a consumer testing a candidate itself would run the same. With request 94, a take
  reaches the code that uses what the release changed. A release of fixes alone then goes from landing to
  publication in about 90 minutes.
  - The case: Forma's `1.0.0-rc.8` carried two fixes, a text field's Enter pressed before its scripts load and the
    composer's first history state. Its candidate's gate passed in 18 minutes, and the release then waited about 75
    minutes on a host's pre-test, which ran the host's whole fast gate.
- **Current workaround** — a consumer runs its whole fast gate.
- **Related record** — [Dev-Workflows' request 42](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/docs/requests.md#42-a-consumers-pre-test-runs-what-its-take-of-the-candidate-reaches)
- **Acceptance** — How a consumer tests a candidate asks for the consumer's affected set of its take, computed the
  way the consumer computes it, and the walk of the screens the change touches.
- **Answered in** — [Dev-Workflows `1.0.0-rc.10`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/CHANGELOG.md),
  whose [How a consumer tests a candidate](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/docs/requesting.md#how-a-consumer-tests-a-candidate)
  asks for the consumer's affected set of its take

## 94. A change to a shared build file reaches what its changed lines reach

*Answered · Dev-Workflows `1.0.0-rc.10`*

- **Need** — the check map places a change to a file `everyCheck` names by the lines it changes, wherever their reach
  is certain, so the change stops reaching every check. Two cases:
  - **A version advance:** a change to `Directory.Build.props` that sets only `Version`, `VersionPrefix` or
    `VersionSuffix` reaches the checks that pack, since nothing else reads the version.
  - **A release's take:** a change to `Directory.Packages.props` that changes only package versions reaches the .NET
    projects referencing each package whose version changed, and what depends on them. A take's affected set, and the
    pre-test `Invoke-PreTest` runs from it, are then the checks of the code that uses what the release changed.

  The case: the version advance in Forma's `1.0.0-rc.8` reached every browser check, so its fix landed through an
  integration branch, whose full gate ran 25 minutes in CI.
- **Current workaround** — Forma computes its own affected set, which places a version-only change to its build
  properties itself, as [the decision](decisions.md#a-change-to-the-packages-alone-reaches-the-example-hosts-checks-and-a-packages-files-are-checked-before-it-lands)
  sets out.
- **Related record** — [Dev-Workflows' request 41](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/docs/requests.md#41-a-change-to-a-shared-build-file-reaches-what-its-changed-lines-reach)
- **Acceptance** — `Get-AffectedSet` gives a version-only change to `Directory.Build.props` the checks that pack
  alone, and a change to one package's version in `Directory.Packages.props` the checks of the projects referencing
  it and what depends on them. Any other change to either file still reaches every check.
- **Answered in** — [Dev-Workflows `1.0.0-rc.10`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/CHANGELOG.md),
  through [a version-only change](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.10/docs/proposals/affected-set-design.md#a-version-only-change),
  in its own terms:
  - a version-only change to `Directory.Build.props` reaches the checks that always run and those whose paths name
    the file;
  - a change to package versions alone in `Directory.Packages.props` reaches the projects whose lock file names a
    changed package, and what depends on them.

  Forma computes its own affected set, which reads no `.config/checks.json`, so taking the release configures nothing
  in Forma.

## 93. A file picker's refusals are announced from an element that may take the alert role

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: `FormaFilePicker` announces the files it refuses from an element ARIA allows the `alert` role
  on, the refusals still a list. They're a `ul` carrying `role="alert"`, which ARIA in HTML doesn't allow on a list,
  and the role takes the list's semantics from a screen reader.
- **Acceptance** — the refusals are announced from an element that may take the role, and are still a list, proven by a
  test.
- **Evidence** — in the `1.0.0-rc.7` candidate, axe reported `aria-allowed-role` on a host's page holding a file
  picker, its one violation there.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): an alert stands around the refusals' list, which takes no
  role of its own. A component test finds the alert there before a refusal, and the refusal inside the list it holds.

## 92. A toast's message breaks a word longer than its line

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: a `FormaToastContainer` toast whose message holds a word longer than its line, such as a
  file's name or an address, breaks the word, its action and its dismiss control in view. At 320 px wide with text at
  200%, such a word runs past the toast's edge and pushes the dismiss control out of view, since the message, a flex
  item, grows no narrower than its longest word.
- **Acceptance** — the message breaks the word, its dismiss control and action in view, proven by a test.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): a toast's message breaks a word longer than its line
  anywhere in it, and the toast's action and dismiss control wrap beneath the message where they don't fit beside
  it. Browser checks in every runtime raise a toast whose message is one word longer than its line, at
  320 px with text at 200%, and find the word broken inside the message, and the message, the action and the dismiss
  control inside the toast.

## 91. A narrow row's actions are put away by Escape and reached by a mouse

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: two things a narrow `FormaDataGrid` row's actions do.
  - **Escape takes the swipe's mark away.** A row swiped open under touch, its actions' menu opened from its trigger and
    closed by Escape, keeps `data-swiped`, and every later press on the row neither opens the item nor takes the mark
    away. `SelectionInteraction.js` says a press elsewhere or Escape takes the mark away, and a swipe put away by
    swiping back or by a press elsewhere leaves the row opening on its next press.
  - **A mouse reaches a row's actions.** A narrow row's actions stand clipped until a swipe or the keyboard's focus
    shows them, so a mouse at a narrow width, as in a narrow window, has no way to show them. `FormaDataList` clips a
    narrow item's actions the same way.
- **Current workaround** — none; the host adds no handling over the grid's script, since the script owns the mark.
- **Acceptance** — Escape, closing the menu a swiped row's trigger opened, takes the row's mark away, so the next press
  opens the item; and a mouse at a narrow width shows a row's actions; each proven by a test. The host then swipes a
  row at 390 px, closes its menu by Escape and opens the item with the next press.
- **Evidence** — in `1.0.0-rc.6`, a `FormaDataGrid` with `ActionsTemplate`, `EnableItemFocus="true"`,
  `TabOrder="DataViewTabOrder.ActiveItem"` and `OnItemClick` at 390 px under touch emulation: after the swipe, the
  trigger's tap and Escape, two taps on the row's detail line each raised `pointerdown`, `touchstart`, `pointerup`,
  `touchend` and `click`, none prevented, and the page stayed on the list with the row's `data-swiped` standing.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): a swiped row or list item puts its swipe away on a tap
  on it and as a menu its actions opened closes, however it closed, so the next press opens the item; and under a
  pointer that hovers, its actions stand while the pointer rests on it or the focus is inside it. Script tests put a
  swiped item's swipe away by a tap and by Escape closing its menu, and open the item with the next press. Browser
  checks in every runtime close a swiped row's menu by Escape, and rest a mouse on a narrow row and on a narrow list's
  item, finding the actions shown where the pointer hovers. The swipe at 390 px under touch is the host's pre-test.

## 90. A .NET MAUI application without a web view reads its strings

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: `AddFormaLocalization()` reads the locale files of a .NET MAUI application built on
  `Microsoft.Maui.Controls` alone, which sets `UseMaui` and builds an executable or an Android application. The build
  knew an application only by the WebAssembly or Web SDK or by a `BlazorWebView` platform package, so such an
  application recorded no locale file format, and on Android, whose host names no entry assembly, the runtime found
  neither the application nor a format.
- **Current workaround** — the application builds its own `StringLocaleFactory`, naming `JsonLocaleFileFormat` in its
  `LocalizationOptions`, and registers it and `IStringLocale<>` in place of `AddFormaLocalization()`.
- **Acceptance** — a build of such an application marks it as the application and records its formats, proven by a test
  of its build. The host then registers its strings through `AddFormaLocalization()` and sees them in Spanish on an
  Android emulator.
- **Evidence** — in `1.0.0-rc.6`, an application whose shared library embeds JSON locale files and references the JSON
  format's package showed every string in English on an Android emulator, and its build recorded no format.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): the build knows a project that sets `UseMaui` and builds
  an executable or an Android application as an application, as it knows a Blazor Hybrid one. Build cases find an
  executable, a Windows executable and an Android application each marked and recording its formats, and a MAUI
  library neither.

## 89. A toast container can stand at the viewport's block-end

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: `FormaToastContainer` placed at the viewport's block-end where the host sets it so, offset from
  that edge as `--forma-toast-container-inset-block-start` offsets it from the block-start, each new toast entering and
  stacking from that edge. The container stands at the block-start and the inline-end, and its stylesheet leaves every
  other inset `auto`, so a host can't move it. A header that grows past a fixed offset, as one whose controls wrap onto
  rows of their own at a narrow width with large text, has its lower rows covered by a toast until the toast closes,
  a control focused there among them.
- **Current workaround** — the host keeps its toasts beneath its header's one-row height, which covers the header's
  lower rows at such a width.
- **Acceptance** — a toast container a host sets at the block-end stands there, its toasts entering and stacking from
  that edge, proven by a test. At 320 px wide with text at 200%, a toast stands clear of the host's header.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): a host that sets the container's block-start inset to
  `auto` stands it at the block-end, as far from that edge as `--forma-toast-container-inset-block-end` sets, the
  newest toast nearest it. Browser checks in every runtime find the container at the block-end, at the default inset
  and at one the host sets, with the newer of two toasts beneath the older. The header at 320 px wide with text at
  200% is the host's, so the host's pre-test checks it.

## 88. A data view keeps its items when its provider is the same method again

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: `FormaDataView` keeps the items it loaded when a draw hands it an `ItemsProvider` equal to the
  one it loaded from. A provider given as a method, `ItemsProvider="ProvideAsync"`, is a new delegate at each draw,
  which the data view compared by reference, so each draw of the host's page asked the provider again, and an
  appending view started over at its first page.
- **Current workaround** — a provider held in a field, which keeps its items.
- **Acceptance** — a data view keeps its items and its appended pages when a draw hands it a provider equal to the
  last, proven by a test that gives the provider as a method.
- **Evidence** — a data view of 10 items, 2 to a page, appending manually, showed 4 after `LoadMoreAsync`. A draw of
  its host left 2 and asked the provider once more, where the same provider held in a field kept 4 and asked nothing.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): the data view tells two providers apart as delegates
  compare, by their method and their target, and two `ItemKey` delegates the same way. A key given as a method had
  sent a selection the host leaves unbound back to `SelectedItems` at each draw. Tests give each as a method, draw the
  data view again, and find the appended pages and the selection kept.

## 87. A combo box takes an Enter that comes before its list opens

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: an Enter pressed in `FormaComboBox` just after typing chooses the option the typing matches,
  even where it reaches .NET before the typing has opened the list.
- **Current workaround** — a second Enter, or a press on the option, chooses it.
- **Acceptance** — a check that delivers the typing and then the Enter before the list opens finds the matching option
  chosen.
- **Evidence** — on a loaded machine, typing a value that is already an option and pressing Enter left the list open
  with that option active and nothing chosen; an Enter at once, or once the list showed, chose it. The combo box takes
  its choose action only while its list is open with an active entry, so an Enter that comes first is dropped.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): an Enter the field takes before its list's keys reach the
  page commits the option the typed text names exactly, as leaving the field does, unless the open list holds another
  option active, which the Enter then chooses. The Enter went to the field, whose commit left the text to an action
  that never came. A browser check holds the list's keys back, types an option's name and presses Enter, and finds that
  option chosen and the list closed, in every runtime.

## 86. A required select tells it's required through an element that may carry it

*Answered · `1.0.0-rc.7`*

- **Need** — for a host: a required `FormaSelect` tells a screen reader it's required through an element ARIA allows
  `aria-required` on. Its trigger, a `<button aria-haspopup="listbox">`, carries `aria-required="true"`, which ARIA
  doesn't allow on a button, so axe reports `aria-allowed-attr` on every required select.
- **Current workaround** — none; the select's visible required mark stays.
- **Acceptance** — a required select passes axe's `aria-allowed-attr` and still tells a screen reader it's required.
- **Evidence** — a browser walk of a host's editor holding a required select, on `1.0.0-rc.6`.
- **Answered in** — [`1.0.0-rc.7`](../CHANGELOG.md#100-rc7): the trigger of a required `FormaSelect`,
  `FormaMultiSelect`, `FormaDatePicker` and `FormaDateTimePicker` carries no `aria-required`, and its description,
  an element its `aria-describedby` names, reads "Required" in the page's language. A browser check reads both from a
  required select in every runtime.

<a id="a-hosts-integration-review"></a>

## 85. A host's integration reviewed against Forma's source

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — a host's integration reviewed against Forma's source, and each finding fixed.
- **Evidence** — reviewing a host's integration against Forma's source turned up fifteen findings, listed here in the order they are taken, each with what the code does and its state:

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

- **Answered in** — `1.0.0-preview.27` or earlier

<a id="dev-workflows-37-measure-worktime-measures-a-piece-of-work-from-where-it-starts"></a>

## 84. `Measure-WorkTime` measures a piece of work from where it starts

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a row of [the roadmap](roadmap.md) that delegated agents built measuring their work.
  `Measure-WorkTime` counts a piece of work's first commit as 15 minutes, so an agent that works an hour and lands one
  commit measures 15 minutes, as the text field driver's row measures 0.3 h for an agent that ran about 1.3 h.
- **Current workaround** — a row agents built gives its agents' run time beside its measured time, as
  [the decision](decisions.md#a-row-agents-built-gives-their-run-time-beside-its-measured-time) records.
- **Related record** — [Dev-Workflows' request 37](https://github.com/AlonSoft-net/Dev-Workflows/blob/3268b89c93e72426ff434f9c61df4fd293b3a848/REQUESTS.md#37-measure-worktime-measures-a-piece-of-work-from-where-it-starts)
- **Acceptance** — a branch made within the hour before its first commit counts from the commit it was made from, a
  branch started from an older commit keeps today's rule, and branches worked side by side are summed branch by branch.
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md)

<a id="dev-workflows-36-a-stable-package-can-pin-another-of-its-projects-packages-exactly"></a>

## 83. A stable package can pin another of its project's packages exactly

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a package that depends on another of its project's packages at exactly its version, from the first
  stable release on, as `formaui-net.Framework.Browser.Testing` depends on `formaui-net.Framework.Browser.Interop`,
  whose internals it reads. In `1.0.0-rc.6`'s tooling, two parts refuse that:
  - the release check, `Test-ReleasePackage`, gives a stable NuGet dependency only as `$on` or `[$on, )`, so it reports
    the driver's `[1.0.0]`;
  - the decisions publish a package because a package it depends on is published only under a pre-release, so a
    stable release that changes Interop alone carries the driver forward pinning the earlier Interop, and a host
    restoring both fails with NU1107.

  It blocks Forma's first stable release carrying the driver. Its pre-releases pin exactly already, which both parts
  accept.
- **Current workaround** — the driver keeps its exact pin.
- **Related record** — [Dev-Workflows' request 36](https://github.com/AlonSoft-net/Dev-Workflows/blob/6b940d425bf1d166d0720ea818a1c20abcaf5cca/REQUESTS.md#36-a-stable-package-can-pin-another-of-its-projects-packages-exactly)
- **Acceptance** — the release check accepts a dependency the package declares exact, at any version, and a package
  that pins another exactly is published whenever that one is.
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md)

<a id="dev-workflows-35-the-documents-actions-metadata-loads-in-a-github-run"></a>

## 82. The documents action's metadata loads in a GitHub run

*Answered · Dev-Workflows `1.0.0-rc.6`*

- **Need** — `actions/documents/action.yml` loading in a GitHub run. In `1.0.0-rc.5`, its description is a plain
  scalar holding a colon and a space, which YAML refuses, so the runner fails the documents job before its first step,
  as it did in [run 51784624433](https://github.com/FormaUI/Forma/actions/runs/51784624433). Every other job of that
  run passed. It blocks every integration branch's landing, since one lands only on a passing run of `full.yml` on its
  tip, and with it the release of `1.0.0-rc.5`.
- **Related record** — [Dev-Workflows' request 35](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.6/REQUESTS.md#35-the-documents-action-loads-in-a-github-run)
- **Answered in** — Dev-Workflows `1.0.0-rc.6` writes the description as a folded block, and Forma takes it in a commit
  of its own.

<a id="dev-workflows-34-a-ci-run-caches-what-it-downloads-keyed-by-what-pins-it"></a>

## 81. A CI run caches what it downloads, keyed by what pins it

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a run caching what it downloads, keyed by what pins it, as the WebKit system packages a Linux browser job
  installs.
- **Related record** — [Dev-Workflows' request 34](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#34-a-ci-run-caches-what-it-downloads-keyed-by-what-pins-it)
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md),
  whose `actions/download-cache` Forma's CI takes up as [item 65](roadmap.md#outstanding-work) of the roadmap.

<a id="dev-workflows-33-a-watchdog-finds-work-that-stopped-progressing"></a>

## 80. A watchdog finds work that stopped progressing

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a watchdog for the machine, which every five minutes or so checks that each CI run, heavy run,
  background command and agent in flight is progressing, and tells the owner and the maintainer where one stopped, and
  a time limit on every CI job as its backstop. Forma stops every job at 45 minutes and its canary at 90, as
  [the decision](decisions.md#a-ci-job-stops-at-a-time-limit-and-a-watchdog-finds-a-stall) sets out.
- **Related record** — [Dev-Workflows' request 33](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#33-a-watchdog-finds-work-that-stopped-progressing)
- **Answered in** — its time limit, [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`, and its watchdog, `Watch-Work`,
  [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md).

<a id="dev-workflows-31-a-file-a-probe-puts-in-place-takes-the-current-time-so-an-incremental-build-compiles-it"></a>

## 79. A file a probe puts in place takes the current time, so an incremental build compiles it

*Answered · Dev-Workflows `1.0.0-rc.5`*

- **Need** — a file a probe puts in place taking the current time, so an incremental build compiles it.
- **Related record** — [Dev-Workflows' request 31](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#31-a-file-a-probe-puts-in-place-takes-the-current-time-so-an-incremental-build-compiles-it)
- **Answered in** — [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

<a id="dev-workflows-30-a-visible-run-keeps-the-windows-it-opens-within-the-screens-work-area"></a>

## 78. A visible run keeps the windows it opens within the screen's work area

*Answered · Dev-Workflows `1.0.0-rc.5`*

- **Need** — a visible run keeping the windows it opens within the screen's work area.
- **Related record** — [Dev-Workflows' request 30](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#30-a-visible-run-keeps-the-windows-it-opens-within-the-screens-work-area)
- **Answered in** — [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

<a id="dev-workflows-24-a-release-candidate-before-a-projects-first-stable-release-breaks-wherever-a-better-design-calls-for-it"></a>

## 77. A release candidate before a project's first stable release breaks wherever a better design calls for it

*Answered · Dev-Workflows `1.0.0-rc.4`*

- **Need** — every pack validating each package against a baseline, the safeguard Dev-Workflows' packages document
  sets out, as [the decision](decisions.md#every-pack-validates-each-package-against-a-baseline-or-declares-it-has-none)
  sets out.
- **Related record** — [Dev-Workflows' request 24](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#24-a-release-candidate-before-a-projects-first-stable-release-breaks-wherever-a-better-design-calls-for-it)
- **Answered in** — [Dev-Workflows `1.0.0-rc.4`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.4/CHANGELOG.md)

<a id="dev-workflows-22-a-release-candidate-takes-compatible-additions"></a>

## 76. A release candidate takes compatible additions

*Answered · Dev-Workflows `1.0.0-rc.4`*

- **Need** — a release candidate taking compatible additions.
- **Related record** — [Dev-Workflows' request 22](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#22-a-release-candidate-takes-compatible-additions)
- **Answered in** — [Dev-Workflows `1.0.0-rc.4`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.4/CHANGELOG.md)

<a id="dev-workflows-20-a-follow-up-goes-to-the-agent-that-did-the-work"></a>

## 75. A follow-up goes to the agent that did the work

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a follow-up going to the agent that did the work.
- **Related record** — [Dev-Workflows' request 20](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#20-a-follow-up-goes-to-the-agent-that-did-the-work)
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md)

<a id="dev-workflows-19-a-filtered-check-run-builds-once-and-starts-its-hosts-from-that-build"></a>

## 74. A filtered check run builds once, and starts its hosts from that build

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a filtered check run building once, and starting its hosts from that build.
- **Related record** — [Dev-Workflows' request 19](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#19-a-filtered-check-run-builds-once-and-starts-its-hosts-from-that-build)
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md)

<a id="dev-workflows-18-a-build-outside-ci-stamps-nothing-that-changes-with-each-commit"></a>

## 73. A build outside CI stamps nothing that changes with each commit

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a build outside CI stamping nothing that changes with each commit.
- **Related record** — [Dev-Workflows' request 18](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#18-a-build-outside-ci-stamps-nothing-that-changes-with-each-commit)
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md)

<a id="dev-workflows-17-a-batch-of-fixes-is-proven-in-two-builds"></a>

## 72. A batch of fixes is proven in two builds

*Answered · Dev-Workflows `1.0.0-rc.7`*

- **Need** — a batch of fixes proven in two builds.
- **Related record** — [Dev-Workflows' request 17](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#17-a-batch-of-fixes-is-proven-in-two-builds)
- **Answered in** — [Dev-Workflows `1.0.0-rc.7`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/CHANGELOG.md)

<a id="dev-workflows-16-a-release-publishes-only-the-packages-that-changed"></a>

## 71. A release publishes only the packages that changed

*Answered · Dev-Workflows `1.0.0-rc.3`*

- **Need** — each package taking the version of the release that last changed it, as
  [the decision](decisions.md#formas-packages-take-the-version-of-the-release-that-last-changed-them) sets out.
- **Related record** — [Dev-Workflows' request 16](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#16-a-release-publishes-only-the-packages-that-changed)
- **Answered in** — [individual package versions](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.3/README.md#individual-package-versions),
  Dev-Workflows `1.0.0-rc.3`

<a id="dev-workflows-14-a-change-set-too-wide-for-one-machine-lands-through-an-integration-branch"></a>

## 70. A change set too wide for one machine lands through an integration branch

*Answered · Dev-Workflows `1.0.0-rc.5`*

- **Need** — a wide change set landing through an integration branch whose integration run is its broad run, as
  [the decision](decisions.md#a-wide-change-set-lands-through-an-integration-branch) sets out.
- **Related record** — [Dev-Workflows' request 14](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#14-a-change-set-too-wide-for-one-machine-lands-through-an-integration-branch)
- **Answered in** — [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

<a id="dev-workflows-5-each-new-net-sdk-patch-reaches-dev-through-an-integration-run"></a>

## 69. Each new .NET SDK patch reaches `dev` through an integration run

*Answered · Dev-Workflows `1.0.0-preview.14`*

- **Need** — each new patch of the SDK band `global.json` names taken into `dev` through an integration run.
  `dev-workflows.json` at the root opts the repository in, and the taker's GitHub App bypasses "Pull requests" and
  "Pull requests into dev", the two rulesets that ask `dev` for a pull request.
- **Related record** — [Dev-Workflows' request 5](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#5-each-new-net-sdk-patch-reaches-dev-through-an-integration-run)
- **Answered in** — [the SDK taker](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-preview.17/README.md#the-sdk-taker),
  from Dev-Workflows `1.0.0-preview.14`

<a id="locali-4-a-run-checks-each-localization-package-it-bundles-not-the-core-alone"></a>

## 68. A run checks each localization package it bundles, not the core alone

*Answered · Locali `1.0.0-rc.1`*

- **Need** — Locali checking each localization package it bundles at its own version, since each of Forma's packages
  takes the version of the release that last changed it.
- **Related record** — [Locali's request 4](https://github.com/FormaUI/Locali/blob/v1.0.0-rc.1/docs/requests.md#4-a-run-checks-each-localization-package-it-bundles-not-the-core-alone)
- **Answered in** — Locali `1.0.0-rc.1`, which Forma takes.

## 67. A plugin's dialog without the shell's Insert

*Answered · `1.0.0-rc.5`*

- **Need** — for a second host: `FormaComposerDialog` drew Cancel and Insert beneath every plugin's body, and `ComposerInsertionRequest` had no way to leave Insert out, so a body that confirms the item a reader picks, as a list of tags writing the one pressed, offered an Insert that could only refuse, pressed with nothing picked.
- **Answered in** — [`1.0.0-rc.5`](../CHANGELOG.md#100-rc5): a request leaves Insert out with `ShowConfirmAction` now, and the dialog offers Cancel alone, as [the composer design](proposals/composer-design.md#34a-dialogs-and-insertion) sets out.

## 66. A composer dialog that fills a phone's screen

*Answered · `1.0.0-rc.5`*

- **Need** — for a second host: `FormaComposerDialog`, the shell every dialog the composer opens is drawn in, its own link, image, table, video and embed dialogs and a plugin's alike, drew its `FormaDialog` without `FullScreenOnPhone`, so on a phone, at 390 by 844, each stood inset at 352 by 760 with its form scrolling inside it, where the host's other dialogs that hold a form fill the screen.
- **Answered in** — [`1.0.0-rc.5`](../CHANGELOG.md#100-rc5): the shell fills a phone's screen now, as [the composer design](proposals/composer-design.md#34a-dialogs-and-insertion) sets out.

## 65. A breadcrumb's links a touch target each way

*Answered · `1.0.0-rc.4`*

- **Need** — for a second host: under a coarse pointer `FormaBreadcrumb` kept a segment it draws as a link `--target-size-md` tall, 32 pixels, and as wide as its name, so a finger climbing back up a trail had 32 pixels to press, where a segment drawn as a button, a `FormaButton`, stands a touch target's 44.
- **Answered in** — [`1.0.0-rc.4`](../CHANGELOG.md#100-rc4): each segment stands `--target-size-touch` tall under a coarse pointer now, its line in the middle, and as wide where its name is shorter.

## 64. A check box's label a touch target tall

*Answered · `1.0.0-rc.4`*

- **Need** — for a second host: under a coarse pointer `FormaCheckBox` grew its box to 24 pixels and gave its label no height of its own, so the row a finger taps stood 24 pixels high, where a `FormaRadioGroup`'s option and a `FormaToggleSwitch` stand a touch target's 44.
- **Answered in** — [`1.0.0-rc.4`](../CHANGELOG.md#100-rc4): the label stands `--target-size-touch` tall under a coarse pointer now, its box in the middle.

## 63. A freeze pane a finger pans along its axis

*Answered · `1.0.0-rc.4`*

- **Need** — for a second host: `FormaFreezePane`'s viewport took a finger's pan only across its axis: the inline pane's `touch-action: pan-y` left a sideways drag nothing to scroll, so a `FormaTabs`, `FormaLinkTabs` or `FormaCommandBar` strip too narrow for its items couldn't be scrolled under a touch screen, and the block pane's `pan-x` did the same to a drag up or down.
- **Answered in** — [`1.0.0-rc.4`](../CHANGELOG.md#100-rc4): every pane's viewport takes `touch-action: manipulation` now, so a finger's pan along its axis scrolls it, a pan across it scrolls the page, and a pinch zooms the page; a check drags each pane, in both directions, with a touch screen's touches.

## 62. A text field driven by a host's component tests

*Answered · `1.0.0-rc.6`*

- **Need** — for a host: a Forma text field sends what the reader types through its edits script, which a bUnit context doesn't run. The host asked for a package its component tests can type into those fields with, holding an edit unsent and then releasing it.
- **Answered in** — [`1.0.0-rc.6`](../CHANGELOG.md#100-rc6): the package `formaui-net.Framework.Browser.Testing` holds `TextFieldDriver`, which takes the script's place in a host's bUnit tests, as [its README](../src/Framework/Forma.Framework.Browser.Testing/README.md) sets out. It sends the edits a reader's typing makes to a `FormaNumberInput`, a `FormaTextBox` or any other text field, and holds an edit on its way until the test releases it. So a test presses a form's save while an edit is unsettled and checks what `EditContext.SettleEditsAsync` holds back.

## 61. One period where a hole's value ends in one and the text goes on with one

*Answered · `1.0.0-rc.5`*

- **Need** — for a second host: `LocalizedFormat` wrote each hole's value and the text after it as they stood, so `"Confirmed until {Time}."` read in Spanish "Confirmado hasta el 23 de diciembre de 2026, 5:19 a. m..", the time on a 12-hour clock ending in its designator's period and the text adding its own.
- **Answered in** — [`1.0.0-rc.5`](../CHANGELOG.md#100-rc5): where the text a hole writes ends in a period and the text right after the hole starts with one, it now writes one period, and every other character as it stands, so "¿A las 5 p. m.?" keeps both its marks, as [the localization README](../src/Framework/Forma.Framework.Localization/README.md#holes) sets out.

## 60. A composer dialog that writes text and closes itself

*Answered · `1.0.0-rc.4`*

- **Need** — for a second host, as [the suggestions design](proposals/suggestions-design.md#the-composer) sets out: a plugin's dialog answers a `ComposerInsertion`, and the rich text editor took a `ResourceInsertion` alone, so a body that collected a piece of text had nothing to answer; and a body's `IComposerDialogInteraction` confirmed its dialog but couldn't close it without an insertion. The host asked for a text insertion the rich text editor writes at the caret it kept as the dialog opened, and a body able to close its dialog as its own cancelling action does.
- **Answered in** — [`1.0.0-rc.4`](../CHANGELOG.md#100-rc4): both editors take a `TextInsertion` now, written as text at the selection frozen as the dialog opened, and `CancelAsync` closes the dialog as the cancelling action does, as [the composer extensibility README](../src/Framework/Forma.Framework.Composer.Extensibility/README.md) says.

## 59. Suggestions opened by a typed character

*Answered · `1.0.0-rc.5`*

- **Need** — for a second host: the host asks for a list of its own opened at the caret as a character it names is typed, narrowed by what is typed after it, each narrowing answered by the host, and the choice replacing what was typed with the text the host gives; and for the composer to show a stretch of its text the host matches by a label the host gives, the document keeping the text itself.
- **Answered in** — [`1.0.0-rc.5`](../CHANGELOG.md#100-rc5): `FormaTextBox`, `FormaTextArea` and the composer's editors offer a host's suggestions as a trigger is typed, and the composer's rich text editor shows a stretch of its text a host's plugin matches by the label the plugin gives, as [the suggestions design](proposals/suggestions-design.md) sets out.

## 58. A toast seen above an open modal dialog

*Answered · `1.0.0-rc.3`*

- **Need** — for a second host: a modal dialog stands in the browser's top layer, above every z-index, so a toast raised while one was open, as by a dialog's Test that keeps it open, stood under it, and on a phone, where the dialog fills the screen, couldn't be seen.
- **Answered in** — [`1.0.0-rc.3`](../CHANGELOG.md#100-rc3): `FormaToastContainer` stands in the top layer now, shown there again as each toast arrives, so the toast shows above the dialog. The dialog keeps the page outside it inert, the toast included, so the keyboard, the pointer and a screen reader can't reach that toast until the dialog closes, and one with a duration can leave before then, as [the feedback README](../src/Framework/Forma.Framework.Feedback/README.md#toasts) and [the decision record](decisions.md#a-toast-stands-above-a-modal-dialog-and-outside-its-boundary) say.

## 57. A data view's item that a press opens shown as one

*Answered · `1.0.0-rc.3`*

- **Need** — for a second host: every item of a data view kept the arrow, so a row a press opens, as a list of requests does, read as text.
- **Answered in** — [`1.0.0-rc.3`](../CHANGELOG.md#100-rc3): an item a press acts on now takes the pointer: one it selects or checks, a folder it opens, or one whose press reaches the host's `OnItemClick`, as [the data view design](proposals/data-view-design.md#selection) sets out.

## 56. A route view that keeps the page's layout while the next page is authorized

*Answered · `1.0.0-rc.3`*

- **Need** — for a second host: Blazor's `AuthorizeRouteView` draws its authorizing state and a refusal in its `DefaultLayout`, so in an interactive application whose page policies wait, as one reading a database does, each move between two pages of one layout takes the layout away and builds it again, losing its state. The host asks for a route view its `Router` draws in its place: it admits a page as ASP.NET Core authorizes the request for it, keeps the page on screen until the next is admitted, so an authorization a later one overtook changes nothing, draws a refusal in the layout the refused page names, and moves the focus once a page of another kind shows.
- **Answered in** — [`1.0.0-rc.3`](../CHANGELOG.md#100-rc3): `FormaAuthorizeRouteView`, in `formaui-net.Blazor.Authorization`, as [the authorize route view design](proposals/authorize-route-view-design.md) sets out.

## 55. A `.resx` locale file embedded as written

*Answered · `1.0.0-preview.32`*

- **Need** — for [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`: the build embedded each locale file through an item the SDK types by its extension, so it compiled a `.resx` locale file into a binary stream, and a format reading RESX's XML read binary.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): the build now embeds every locale file as written, as [the localization design](proposals/localization-design.md#the-build-embeds-every-formats-files) sets out.

## 54. The emoji picker's count in Hebrew and Spanish

*Answered · `1.0.0-preview.32`*

- **Need** — for [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`: the Hebrew and Spanish packs wrote `{Count} emoji found.` as an ICU plural, which the runtime doesn't read, so `FormaEmojiPicker` announced the expression as written and no count.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): both write it in Forma's plural form now, `[$ [Count] plural; one: …; other: …; $]`, as every other count in the packs is written.

## 53. A locale pack referenced as a project

*Answered · `1.0.0-preview.32`*

- **Need** — for [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`: the build recorded a pack in an application only through the build file the pack's package carries, so an application referencing the pack's project, as a host keeping a language for a library in its own solution does, recorded no pack, and its texts answered in the language their keys are written in.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): the localization package's build now asks each project whose assembly an application references whether it is a pack, and records and roots each one that is, before a publish that compiles nothing too, as [the localization design](proposals/localization-design.md#finding-a-pack) sets out.

## 52. A lookup answered from another format's locale files

*Answered · `1.0.0-preview.32`*

- **Need** — for [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`: `JsonStringLocaleFactory`, the one localizer that reads locale files, read through `JsonLocaleFileFormat` alone, so an application whose locale files are written in another format, which the build embeds, had every lookup answered in the source language.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): the runtime is a package of its own now, `formaui-net.Framework.Localization.Runtime`, registered with `AddFormaLocalization()`, which names no format, as [the localization design](proposals/localization-design.md#a-format-is-a-package-of-its-own) sets out. The build of an application, and of any other executable, records each format that reaches it with `LocaleFileFormatReferenceAttribute`, naming the implementation type and the extension, and every source reads its files through every recorded format, each file through the format its extension names, with no precedence between formats. A format reaches an application through a package's build files or a project reference; a package referenced without its build assets brings none, and neither does a project referenced without its assembly. A format whose assembly the project doesn't compile against fails its build, naming the project or the package to reference, and the runtime refuses a format whose `Extension` isn't its item's. [The locale file format checks](repository-structure.md#the-locale-file-format-checks), in every full run, hold a format written by a third party and packed against Forma's packages alone to be read with no line of the application naming its type: in an application referencing it directly or through another package, in a trimmed publish, a WebAssembly client and a Blazor Hybrid application, and with no JSON in an application whose files are all written in it.

## 51. A count chart's whole-number steps

*Answered · `1.0.0-preview.32`*

- **Need** — for a host: `FormaLineChart` and `FormaBarChart` stepped their value axis by a quarter of its span, so counts drawn with `ValueFormat="#,0"` that stayed at 0 had gridlines at 0, 0.25, 0.5, 0.75 and 1, labelled `0, 0, 1, 1, 1`.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): a scale's step is a whole multiple of the smallest power of ten the format writes apart from zero now, as [the charts design](proposals/charts-design.md#decision-summary) sets out, so a format of whole numbers steps by whole numbers: counts that stay at 0 read 0 and 1, and counts below four read 0, 1, 2 and 3.

## 50. Another format's locale files embedded by the build

*Answered · `1.0.0-preview.32`*

- **Need** — for [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`: a format other than JSON reads its files through `ILocaleFileFormat` and names itself to a tool through `LocaleFileFormatAttribute`, but the build gathered only `*.json` files, so another format's files reached no application through the build, and no locale pack carried them.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): a format now declares itself once, with a `LocaleFileFormat` item in its own project file giving the extension, the marker its locale files match and its implementation type, and the library's build finds, names and embeds every format's files alike, in an assembly and in a locale pack, as [the localization design](proposals/localization-design.md#a-format-declares-itself-once) sets out. The build writes the format's `LocaleFileFormatAttribute` and the item its package carries from that one declaration. Two declarations claiming the same files fail the build, and so does a declaration without an extension, a marker or a type the build reads.

## 49. A world map

*Answered · `1.0.0-preview.32`*

- **Need** — for a host: Forma had no map. The host asks for the world's countries, each shaded by a value it gives for the country's ISO 3166-1 alpha-2 code, on a scale drawn from the theme's tokens with a legend, a country without a value drawn plain. Hovering or focusing a country shows its name and its value in the host's format, the keyboard moves through the countries that hold a value, and assistive technology reads the values as a table, as the charts give theirs. It draws as SVG without a script, fills its container's width in every theme and scheme, and raises an event when a country is chosen.
- **Evidence** — the host's pre-test of `1.0.0-preview.32` found that on `FormaWorldMap` a reader could take a cluster's count, "21" in the Caribbean, where no country has a value, for a value. For `1.0.0-rc.3` a cluster writes its count after a plus sign, "+21", so it reads as countries gathered, as [the world map design](proposals/world-map-design.md) states.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): `FormaWorldMap`, which [the world map design](proposals/world-map-design.md) states, in [the catalog](component-catalog.md), is that component.

## 48. A grouped side navigation

*Answered · `1.0.0-preview.32`*

- **Need** — for a host: Forma had no component listing a section's pages beside the page under group headings. The host asks for one that marks the current page's link with `aria-current="page"`, draws a list without headings as one group, and can carry a short badge on an item, such as a count that needs attention. At a narrow width it folds into a menu above the page, whose button names the current page. It's a navigation landmark the host labels, it mirrors right to left, and its links are plain anchors that work in static and interactive rendering.
- **Answered in** — [`1.0.0-preview.32`](../CHANGELOG.md#100-preview32): `FormaSideNavigation`, in [the catalog](component-catalog.md), is that component.

## 47. A narrow item's actions reached by Tab

*Answered · `1.0.0-preview.31`*

- **Need** — for a host: a narrow `FormaDataGrid` row and a narrow `FormaDataList` item drew their own actions only while a swipe had shown them or the keyboard's focus was on the item, and took them out of the layout otherwise. Tab from the item gave up the item's focus before the actions could take it, so they left the layout first and the focus fell to the page's body.
- **Answered in** — [`1.0.0-preview.31`](../CHANGELOG.md#100-preview31): the actions stand out of sight now, where Tab still reaches them, and the focus they take draws them.

## 46. Load More's scroll and focus

*Answered · `1.0.0-preview.31`*

- **Need** — for a host: a grid's Load More, pressed from the keyboard, pulled the page down by each page of rows it brought, since the freeze pane it stands in kept its focused element in view by scrolling every ancestor; the pane moves its own content alone now. The focus stayed on the action, and fell to the page's body once the last page hid it. A press hands it on now to the first item the page brought, or to the last item where the page ending the run brought none, as [the data view design](proposals/data-view-design.md#sorting-paging-and-the-address) sets out.
- **Answered in** — [`1.0.0-preview.31`](../CHANGELOG.md#100-preview31)

## 45. A busy button named by its label alone

*Answered · `1.0.0-preview.31`*

- **Need** — for a host: `FormaButton` with a `BusyText` drew both its labels in one place and hid the one not shown by its opacity alone, so both named the button, and an idle Load More was read as "Load More Loading More".
- **Answered in** — [`1.0.0-preview.31`](../CHANGELOG.md#100-preview31): the label not shown is out of the accessibility tree now, so an idle button is named by its label alone and a busy one by its busy label.

## 44. A locale file inspected through the runtime's parser

*Answered · `1.0.0-preview.31`*

- **Need** — for [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`: the linter read JSON with a parser of its own, which had passed files the runtime refuses, and could read no other format.
- **Answered in** — [`1.0.0-preview.31`](../CHANGELOG.md#100-preview31): `JsonLocaleFileFormat` now implements `ILocaleFileInspector` through the one parser its read uses, as [the localization design](proposals/localization-design.md#inspecting-a-file) sets out: the file as written, every finding with an identifier a third party's format can extend, and whether the runtime accepts the file. Its assembly names it to a tool through `LocaleFileFormatAttribute`. Tests hold the inspection to the read for every kind of file the linter's reader passed and every locale file Forma ships, and the read takes the time and the memory it took before.

## 43. A language picker for editors

*Answered · `1.0.0-preview.31`*

- **Need** — for a host: Forma had no component choosing the one language an editor shows, so an editor whose text is written in several languages drew a box for each. The host asks for a drop-down menu of languages whose button shows the chosen one, each language marked by how much of the editor's text is written in it, all, part or none, by a shape and a word as well as a color, its name drawn in its own language and direction, any language markable read-only, the languages and their fill given as data, and a callback raised with the chosen language.
- **Answered in** — [`1.0.0-preview.31`](../CHANGELOG.md#100-preview31): `FormaLanguagePicker`, in [the catalog](component-catalog.md), is that component.

## 42. A culture-routed static page's own address

*Answered · `1.0.0-preview.30`*

- **Need** — for a host: on a static page served under a language segment, such as `/es/contact`, the culture routing rewrote the request's path to the route's, so `NavigationManager.Uri` read `/contact`: a named `EditForm` with no action posted to the primary language's page, and a page sending the browser back to `NavigationManager.Uri` landed there too. `FormaLinkTabs`, `FormaThemePicker` and `FormaDataView` read the address the reader asked for through `IRequestedAddressSource`, which a plain `EditForm` can't.
- **Answered in** — [`1.0.0-preview.30`](../CHANGELOG.md#100-preview30): `AddFormaCultureAddresses()` on `MapRazorComponents` renders each page at its culture address now: the segment joins the path base while the page renders, after routing, authentication and antiforgery read the application's, so `NavigationManager` reads `/es/contact` under `/es/`, a form posts there and a `NavLink` to it is current.

## 41. Addresses on a re-executed page, and a theme switch kept on the site

*Answered · `1.0.0-preview.28`*

- **Need** — for a host: a page a host re-executes a request at, a status code's page from `UseStatusCodePagesWithReExecute` or a failure's from `UseExceptionHandler`, built its addresses from its own, so a language menu on a page that wasn't found led to `/he/status/404` and a statically rendered theme picker sent the reader back there. `CultureSwitcher`, `FormaThemePicker`, `FormaLinkTabs` and `FormaDataView` build them from the address the reader asked for now, which `IRequestedAddressSource` gives, and which a host's own links, a skip link among them, can read too. `MapFormaThemes()` took a return address of a slash, a tab and another host's name for a path of the application's own, and a browser, stripping the tab, went to that host; it sends a return address holding a control character to the application's root now.
- **Answered in** — [`1.0.0-preview.28`](../CHANGELOG.md#100-preview28)

## 40. A multi-select's chosen values in view

*Answered · `1.0.0-preview.28`*

- **Need** — for a host: the host asked for `FormaMultiSelect`'s chosen values shown by their labels, each with a button removing it. The multi-select drew them so already, as tags beneath its trigger, each with a remove button named for its label, but removing one left the focus on the page's body.
- **Answered in** — [`1.0.0-preview.28`](../CHANGELOG.md#100-preview28): it hands the focus to the tag that takes the removed one's place now, else the one before it, else the trigger.

## 39. Options a host finds from the typed text

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaComboBox`, `FormaSelect` and `FormaMultiSelect` took their options as one list and filtered it in memory, the typed text kept to themselves, so a choice among thousands had the host hand over every one.
- **Answered in** — `1.0.0-preview.27` or earlier: `FormaComboBox` and `FormaMultiSelect`, which a reader types in, take an `OptionSearch` now, asked once typing pauses, saying while it searches and where more match than it answered, an option chosen from it shown for its value and the text offered to add only where none it found is named by it; all three take a `ValueLabel` naming a value no option holds.

## 38. A time zone's offset on each day

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaDateTimePicker` gave every day it can pick the one `Offset` it takes, so in a zone that changes its clocks a day picked across the change was kept an hour off.
- **Answered in** — `1.0.0-preview.27` or earlier: it takes a `TimeZone` now, whose offset on the day and at the hour entered the value takes, an hour the zone skips moving past the skip and an hour it tells twice keeping the offset of a value entered in it.

## 37. A count on a link tab

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: a `LinkTab` carried a title, an address and an icon, with nothing to draw a count beside its title.
- **Answered in** — `1.0.0-preview.27` or earlier: it takes a `Count` now, drawn after the title, and a `CountLabel`, which a screen reader reads as the link's description.

## 36. A refusal of the host's own

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FileRefusalReason` named a file's type, its size, its width and its height, so a host refusing a file for a reason of its own, such as access taken away while the dialog stood open, threw.
- **Answered in** — `1.0.0-preview.27` or earlier: a store answers `Other` now, and a refusal's `Message` carries its own words, which `FormaFileUploader` shows beneath the file in the reader's language.

## 35. A catalog filter a provider reads

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `CatalogResourceFilter` answered whether it accepted a resource, and kept the globs and content types it was parsed from to itself, so a provider answering a slice from a database couldn't turn it into its query.
- **Answered in** — `1.0.0-preview.27` or earlier: it gives them in `Globs` and `ContentTypes` now, and `AcceptsAll` answers whether it takes every item of a `CatalogItemKind`.

## 34. A row brought back by its key

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaDataView`'s `ScrollToItemAsync` moved a paged view to an index's page and no further, and nothing brought a row on screen with the focus by its key, so a reader coming back to a list landed at its top.
- **Answered in** — `1.0.0-preview.27` or earlier: `FocusItemAsync` gives the item a key names the focus once the items on their way have arrived, on the page shown, among the pages appended or among the items a virtualizing view draws, and answers whether it took it.

## 33. A sortable list in another's item

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: every `FormaSortableList` on the path of a press on a handle took it, so a press on the handle of a list nested in another's item lifted the outer list's item, and the inner list kept its order.
- **Answered in** — `1.0.0-preview.27` or earlier: the press is a route on the input router, as the handle's keys are, so the innermost list whose handle it is takes it alone.

## 32. The page's scroll over a data view

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaDataView`'s region, and the explorer's media and folder tree, contained their overscroll, which in Chromium ends a wheel's or a swipe's scroll at the box whether or not it has anything to scroll, so over a view growing with its page, or an explorer flowing in a phone's, the page didn't scroll.
- **Answered in** — `1.0.0-preview.27` or earlier: none contains it now, so a turn or a swipe the box can't take goes on to the page, as it does over the rest of the page.

## 31. A theme picker on a page kept for every reader

*Answered · `1.0.0-preview.27` or earlier, the code already meeting it*

- **Need** — for a host: `FormaThemePicker` drawn statically writes into each form the antiforgery token its request generates, and ASP.NET Core generates one only where the application calls `UseAntiforgery()`.
- **Answered in** — `1.0.0-preview.27` or earlier: in an application relying on its check of where a post comes from, by the Fetch Metadata a browser sends, the forms carry no token, so a page carrying the picker sets no cookie and can be kept for every reader, and `MapFormaThemes()` takes their posts from the application's own pages and refuses another site's. [The theme design](proposals/theme-design.md#a-statically-rendered-pickers-posts) and the server half's README say so, and the picker's and the endpoint's tests hold them to it.

## 30. A theme picker at one press

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaThemePicker` drawn statically was a form of lists with an Apply button, so in a header's menu a reader chose and then applied.
- **Answered in** — `1.0.0-preview.27` or earlier: its `ThemePickerLayout.Buttons` offers each theme and each scheme as a button that applies its choice as it's pressed, posted from a static page and switched in place on an interactive one, the choice in force pressed and checked.

## 29. A tag left open in sanitized markup

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `AllowlistHtmlSanitizer` copied a `<` that opened no complete tag as typed, so a rich text ending in a tag never closed, such as a `meta` refresh, reached the page whole and took the page's own markup after it as its end, keeping every attribute the policy refuses.
- **Answered in** — `1.0.0-preview.27` or earlier: it writes such a `<` as `&lt;` now, so the tag stays text.

## 28. A toast's action

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `IToastService.ShowAsync` took a message, a type and a duration, so a toast couldn't lead to what it announces, such as the request it says was sent.
- **Answered in** — `1.0.0-preview.27` or earlier: it takes a `ToastAction` now, a label with an address or a callback, drawn as a button within the toast's live region, and a toast with one stays until it's dismissed or its action is used.

## 27. The data view's Load More

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaDataViewMore`'s Load More was a ghost button, which read as text.
- **Answered in** — `1.0.0-preview.27` or earlier: now it is a secondary button, drawn as one.

## 26. A line chart's axis on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: at a phone's width `FormaLineChart` drew its value axis's labels over the series they measure.
- **Answered in** — `1.0.0-preview.27` or earlier: now both charts label their values in a gutter at the plot's inline start, as wide as the longest label, the marks and the time axis standing past it at every width.

## 25. The explorer on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaExplorer` was a box of `40rem` at most that scrolled inside the page.
- **Answered in** — `1.0.0-preview.27` or earlier: on a phone, a viewport under 40rem wide or under 40rem tall beneath a coarse pointer, it now has no height of its own, so its items are the page's own list, an infinite scroll appending each page as the page nears their end, its header staying at the top; a height the host gives it keeps it a box. The virtualizer follows what scrolls a list now, so a container that grows with its content leaves its list to the page.

## 24. Switches in a column

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaToggleSwitch` stood right after its label, so a column of switches was ragged.
- **Answered in** — `1.0.0-preview.27` or earlier: now, under a coarse pointer, the switch stands at its row's end, its label at the start.

## 23. A text area's grip under touch

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaTextArea` kept `resize: vertical` under a coarse pointer, whose grip a finger can't drag.
- **Answered in** — `1.0.0-preview.27` or earlier: now it draws no grip under a coarse pointer, a longer text scrolling within the area's rows.

## 22. The composer's toolbar on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: at a phone's width the composer's bars stood a row each, each scrolling with an overflow of its own.
- **Answered in** — `1.0.0-preview.27` or earlier: now, under a coarse pointer, the bars stand in one row a finger swipes.

## 21. A picker's prompt under touch

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaFilePicker` and `FormaImagePicker` took one `Prompt`, "Drop files here or click to browse" unless a host gives another, so a phone was told to drop where nothing can be dropped.
- **Answered in** — `1.0.0-preview.27` or earlier: now both take `TouchPrompt`, which a coarse pointer reads, speaking of choosing alone, the library's own or a host's.

## 20. One mark on a field that opens a list

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaSelect`, `FormaMultiSelect`, `FormaDateBox` and `FormaDateRangePicker` drew a `▾` character at the extra-small type size, where `FormaComboBox` draws the chevron icon in a button, so two fields side by side carried two marks.
- **Answered in** — `1.0.0-preview.27` or earlier: now every field that opens a list draws the combo box's chevron icon.

## 19. Tabs on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaTabs` and `FormaLinkTabs` scrolled sideways behind arrows at every pointer, so at a phone's width a title was cut mid-word under an arrow.
- **Answered in** — `1.0.0-preview.27` or earlier: now, under a coarse pointer, the freeze pane's arrow form they scroll in scrolls by a swipe, a title cut at an edge fading out, and the arrows stay with a fine pointer.

## 18. The data view on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: at a phone's width a grid kept every column its priority held, its check box and actions columns among them, so a cell was left a few letters wide and its text wrapped a letter or two a line.
- **Answered in** — `1.0.0-preview.27` or earlier: built as the maintainer set it out, as [the data view design](proposals/data-view-design.md#at-a-narrow-width) holds it: at a narrow width a row is stacked into two lines, or three where its detail needs them, the item's picture at its start where it has one, its name on one line and its detail beneath, cut short rather than wrapped, and no other columns; in place of the actions column one menu of three dots offering Select and the host's commands, Edit and Delete among them, each enabled by what is selected and by the host's context, a disabled one saying why; a row's own actions from a swipe toward its inline start and from a command the keyboard and a screen reader reach; and selection on demand, from a long press or a command, a row's box appearing at its start and pushing its content toward its end, and a card's mark on its thumbnail.

## 17. A path per culture

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: the culture router gave a page one path in every culture.
- **Answered in** — `1.0.0-preview.27` or earlier: a host now declares [a page with a path in each culture](proposals/culture-design.md#pages-with-a-path-in-each-culture), `/es/noticias` and `/en/news` one page, with a fallback where a culture lacks it, and the router's links, the alternate addresses, a switch, a web view following its application, the server's redirect and an interactive landing all read the declaration, a host's resolver still asked first.

## 16. A disabled control's reason

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: a disabled control left the tab order and the pointer's reach, so a reason attached to it was never met.
- **Answered in** — `1.0.0-preview.27` or earlier: [The tooltip design](proposals/tooltip-design.md) adds `FormaTooltip`, and `IDisableable`, which the buttons, the inputs, the menus, the toolbars, the sortable list and the composer implement, each showing its `DisabledReason` as its tooltip; the data view's items show theirs through `ItemDisabledReason`, the explorer's catalog items among them, and a region, the frame, the chrome and the window, makes its content inert whole, its content's controls saying why.

## 15. A multi-select's search by every word, without accents

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaMultiSelect` matched the text typed by case alone.
- **Answered in** — `1.0.0-preview.27` or earlier: it finds an option by every word typed, ignoring case, accents and width, ranks the options as `FormaComboBox` does, and offers to add the text only where no option holds that name.

## 14. An image picker's types

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaImagePicker` set `Accept` to `image/*` whatever the host gave.
- **Answered in** — `1.0.0-preview.27` or earlier: it takes the image types the host names, and every image type where it names none.

## 13. A stepper's current marker apart from its marks

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaStepper` filled its current marker in the active color its completed steps' marks take, and no one shade fills the marker deep enough for its number and draws the marks light enough on a dark band.
- **Answered in** — `1.0.0-preview.27` or earlier: the current marker takes its fill from `--forma-stepper-current-marker-bg-color`, the active color where it's unset.

## 12. A stepper on a static page

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: a statically rendered stepper, measured by no renderer, cut each name short at a phone's width.
- **Answered in** — `1.0.0-preview.27` or earlier: the page's script measures it, so its steps not current show by their numbers.

## 11. A list as wide as its field

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: the combo box's, the select's and the multi-select's lists were as wide as their options, narrower than a wide field.
- **Answered in** — `1.0.0-preview.27` or earlier: each is now at least as wide as its field.

## 10. The share menu's commands on a static page

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: Copy Link, Print and the device's share were drawn disabled on a page rendered statically.
- **Answered in** — `1.0.0-preview.27` or earlier: the page's script enables each the browser can run and runs it.

## 9. A role's color as text in a dark theme

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: a role's `-emphasis-color` was both the hover fill under white text and the role's color as text on the paper, which no one dark value serves.
- **Answered in** — `1.0.0-preview.27` or earlier: each role now has an `-ink-color` for text, the emphasis in the light theme, which a dark theme sets apart.

## 8. Sharing from a static page

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaShareMenu`'s trigger was disabled on a page rendered statically.
- **Answered in** — `1.0.0-preview.27` or earlier: it opens the browser's own popover there, its networks, email and download links and the commands a script runs disabled.

## 7. A row removed under the focus

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: a command removing the row it was run from, as a row's menu deleting the row does, left the focus on the page's body. The data view hands it to the item after it, else the one before, else the first control of its empty state. A command that confirms first left it there too, the dialog handing it back to the row's trigger, which had gone with the row; a dialog or a popover whose opener went with an item now hands the focus to the same heir.
- **Answered in** — `1.0.0-preview.27` or earlier

## 6. The explorer's toolbar in a bounded height

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: the header keeps its height in an explorer held short, but an open upload panel kept its full height and pushed the media out of the explorer.
- **Answered in** — `1.0.0-preview.27` or earlier: the media now give way first, and the panel then scrolls what it holds.

## 5. The canvas under a dark scale

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `--backdrop-canvas-bg-color` is a step toward ink on the gray scale, so a theme reversing the scale drew the canvas lighter than the backdrops laid on it.
- **Answered in** — `1.0.0-preview.27` or earlier: the theme contract, in the README and the token stylesheet, names the canvas among what a dark theme sets, since its scale holds no step below the paper, and the emphasis of each role it uses whose emphasis mixes toward black.

## 4. A badge's colors from a theme

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `StatusBadgeStyle` took its colors as `CssColor` values.
- **Answered in** — `1.0.0-preview.27` or earlier: it takes `CssColorValue`s, a literal color or a custom property a theme defines, rendered as `var(--name)`.

## 3. Tabs past their width

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaTabs` wrapped its tabs onto a second line once they ran out of width.
- **Answered in** — `1.0.0-preview.27` or earlier: its strip keeps one line and scrolls behind an arrow at each end, and a freeze pane keeps the focused element in view as an arrow appearing narrows it.

## 2. A select option's mark

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: a `SelectOption` was a value and a label.
- **Answered in** — `1.0.0-preview.27` or earlier: it carries an optional `Icon`, drawn ahead of the label in the select's and the multi-select's lists, trigger and tags, and an `IconLabel` describing the option to assistive technology.

## 1. A read-only text area

*Answered · `1.0.0-preview.27` or earlier*

- **Need** — for a host: `FormaTextArea` had no `ReadOnly`, which the text box and the number, currency, date and time fields have.
- **Answered in** — `1.0.0-preview.27` or earlier: it takes one now, and every labeled field draws a read-only element with the read-only fill, its hook `--forma-input-readonly-bg-color`.
