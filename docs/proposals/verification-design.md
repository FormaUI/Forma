# Forma Verification Design

Forma's code is checked by tests of five kinds, run by two gates. This design states what each kind proves,
where its suites live and what they are named, where the helpers they share live, which gate runs what and
when, and how a commit goes from the integrated work to a release.

## Kinds of test

Every test is one of five kinds, and its kind decides where it lives, what its suite is named and which gate
runs it. A check is classified by what must work for its assertion to pass, rather than by what it uses: a
detailed culture transition belongs in E2E even when it runs through an example host, comparing a README's text
with an example's is a unit check though it reads both from disk, and verifying that a Forma operation created
the expected file on disk is an integration check.

- **Unit.** Every test of no other kind: an isolated behavior exercised in process on ordinary inputs, fakes
  optional.
- **bUnit.** A component rendered by bUnit and driven through its markup.
- **Integration.** Several parts tested together through real things, such as a file system whose state the
  test verifies, short of a complete host running end to end.
- **Smoke.** A complete host runs and briefly works: a consumer builds an example from Forma's packed packages,
  starts it and uses a Forma component. On an interactive host a smoke check performs one action and verifies
  its visible result, which catches a host that renders its first screen but never becomes interactive.
- **E2E.** A complete host not only runs but behaves correctly end to end: each component's interactions in
  every runtime, a culture's transitions, the download a client costs.

## Layout

```text
eng/
examples/
src/
  AddOns/
  Blazor/
  Framework/
  Locales/
tests/
  bunit/
  e2e/
  integration/
  scripts/
  smoke/
  support/
  unit/
    AddOns/
    Blazor/
    Examples/
    Framework/
```

- `examples/` holds the consumer examples, built from Forma's packed packages under build and package
  configuration of their own.
- `src/` groups the product by what it is. `Forma.Blazor.Showcase`, Forma's maintained component gallery,
  stays in `Blazor/`.
- `tests/unit/`, `tests/bunit/` and `tests/integration/` repeat `src/`'s grouping wherever there are suites to
  put in it, so the bUnit tests of a Framework component live in `tests/bunit/Framework/`, and the unit tests
  of the examples sit in `Examples/`.
- `tests/e2e/` groups by scenario: a component's check pages and the hosts that render them sit together, as
  do the minimal and full clients a download budget measures, so whoever investigates a failure finds what it
  ran on beside it.
- `tests/scripts/` holds the unit tests of the JavaScript Forma ships, its test files grouped by the assembly
  whose modules they cover.
- `tests/support/` holds the shared support projects.
- `eng/` holds the analyzers' tests beside the analyzers, and `scripts/` the task programs' tests beside the
  programs: a single-file test program that names its packages in its own header and includes the code it
  tests.

## Names

There is one test project per production assembly and kind, where that pairing exists:

- `X.Tests` holds the unit tests of `X`.
- `X.BUnit.Tests` holds its bUnit tests.
- `X.Integration.Tests` holds its integration tests.

A suite that exercises a complete host or spans several assemblies is named after the scenario it verifies,
as `Forma.Examples.Smoke.Tests`. Every test assembly's name is unique, so a failure reported in CI or an IDE
names its kind as well as its subject, and `InternalsVisibleTo` grants a production assembly's internals to
exactly the suites that need them. A production assembly's name and its static asset paths don't follow the
layout.

## Support

A helper lives in its owning project's `Support/` folder until a second project needs the same behavior, and
then moves to the shared support project: two genuine consumers are enough. The rule applies per type, since
two projects importing one support namespace may use entirely different helpers. A helper that needs bUnit
lives in the bUnit support project, so a plain suite keeps its smaller dependency set, and a Framework
component's tests use bUnit while the Framework's plain tests keep their isolation.

Smoke and E2E keep fixture lifetimes and assertions of their own and share the operations a host's lifecycle
needs: publishing it, launching it, waiting until it is ready, stopping it and cleaning up after a start that
failed, so a fix to a host's startup reaches both.

## Determinism

**A test fails only for a bug or a change.** Its outcome doesn't depend on how fast the machine is, what else runs on
it, or which tests ran before it, so a failure is investigated as a defect, and a test passing on a second run says
nothing about why it failed on the first.

- **Order, not time.** A test acts once what it acts on can take it, and asserts once what it asserts about has
  happened, each through a signal: a fake the test holds and releases, a promise the code returns, a hook a module
  exposes, a state the page shows. It never waits a duration, counts turns or frames, or retries, and the bUnit tests,
  the browser checks and the script tests refuse such a wait where one is written. The one wait the browser checks
  keep is the limit each check runs within, which a file of its own sets apart from the rule.
- **A race is forced, never sampled.** An ordering the product must survive, such as an input before a script
  listens or a key before a registration, is checked by holding the event that comes second, so the losing order
  happens on every run.
- **The build names its toolchain.** `global.json` names the SDK patch CI installs, and lets a machine build with any
  later patch of the same feature band, never another band or major version. Every warning is an error, so a new
  band's compiler and analyzers would fail code nobody touched, while a patch is a servicing fix Microsoft installs on
  a machine by itself, replacing the one before it. A daily workflow moves the pin to each patch of the band Microsoft
  publishes, through an integration run like any change, so CI takes it within a day.
- **A check pins what it would read from the machine.** Every Chromium the checks start, a web view's among them,
  resolves no address for the host its spelling dictionaries download from, so it holds no dictionary and checks no
  spelling in a page's renderer, whatever the machine's network let it download. It also connects from the port the
  system assigns, whatever the machine's version of Windows: Chromium on Windows 11 and Windows Server 2025 otherwise
  picks a random local port, and now and then a request fails with `net::ERR_NO_BUFFER_SPACE`. The Playwright the
  checks take disables that in the Chromium it launches, and a web view takes the switch in its browser arguments.
- **A deadline guards against a stall.** A browser check's expectations wait 30 seconds, one deadline set once for the
  run, for a page that has stopped, so a correct page slowed by load still passes. A wait the checks' own helpers
  make, on a state the page reaches or on a navigation's load, fails only once nothing has moved for those 30 seconds,
  the page's renders and its requests counting as moves, however long a busy machine makes it. A page whose main
  thread doesn't answer at all for a minute has stalled however busy the machine, and the wait fails saying so; a
  check that has to explain a held thread attaches the debugger as its Chromium page opens, and the failure names the
  stack holding it. Speed is checked where it is the subject, by a budget such as a client's download.
- **A failure says what was lost.** A check of several steps waits on each step it depends on, so a failure names the
  step that didn't happen and what the page held. A check that fails after a Playwright action or expectation timed
  out, or after a wait of the checks' own found a page stopped, also says how each page it held open answered then:
  whether it answered a script within five seconds and whether its document stood visible, how many animation frames
  it drew in two and, where it drew none while visible, how long its next frame took, up to 20 seconds, in Chromium
  how much of a core its renderer ran, and in WebKit on Windows how much each of WebKit's processes ran, so a page that
  stopped reads apart from a held script, a page whose frames each wait out a timeout reads apart from one whose
  drawing stopped, and both read apart from a check waiting on a state that never came. Any check that fails also says
  what Forma logged while it ran, on the host it held, in the web view application whose turn it took and in the
  consoles of its pages. Every check host logs Forma's categories at `Debug`, so the failures the library absorbs by
  design, a command the composer dropped among them, are named where they happened.
- **A test leaves nothing behind.** Its cleanup runs whether it passed or failed, in a `finally` or its fixture's
  disposal, and a cleanup that fails is reported beside the test's own failure, never in its place. What tests share
  for speed, a host, a browser, an application, is checked before each use and restarted where it isn't healthy, and
  a check that hangs fails with what it waited for and frees what it holds. A suite whose tests run in order, as the
  culture assemblies' do, gives each test that awaits work it holds a timeout of 30 seconds, so a hung test fails
  rather than holding the run.
- **A fix is proven by the failure it removes.** A test made to meet the losing order, the forced delay or the state
  left behind fails before the fix and passes after. Repetition under load confirms a fix, and never proves one.

## Gates

- **Fast,** `./build.ps1 Fast`: every link and anchor the documents give and every Mermaid diagram they hold, through
  Dev-Workflows' documents check, every unit and bUnit test, the JavaScript unit tests and the task programs' tests. It
  restores and builds the whole solution and every task program once, analyzers on, so every commit leaves everything
  the solution holds compiling, then runs the unit and bUnit tests without rebuilding, leaving out packaging, the
  examples and the locale file format checks, which build from the packages, and every check that needs a published
  host. The landing runs it before `dev` moves, as the check map's Fast check, and CI runs it on a pull request into
  `dev` from a fork. A build of the solution that passes records what it
  was built from, the working tree, the SDK and when it ended, in `artifacts/build/solution-build.json`, and a build
  where the working tree and the SDK are still those and no project's assembly was written since builds nothing, and a
  test run that would build first runs on that build. A build where the record doesn't hold first gives each file
  changed since the recorded build and dated before the build on disk the current time, as the check loop does, since
  the compiler would otherwise pass it over. The build on disk is the later of the recorded build and the newest
  assembly a build wrote since, as one that failed or a test run's. The build and the test runs name the Debug configuration, whatever the environment sets,
  since that's the one the record vouches for. It returns feedback in a few minutes: two where practical, five
  or six acceptable, and a routine push rarely tens. A selected suite that needs another platform than Linux runs in a
  job that can run it.
- **Full,** `./build.ps1`: everything, packaging, integration, smoke, the browsers, WebView2 and Android's E2E
  among it. It runs every check the machine it runs on can execute, naming each platform check it couldn't, as
  WebView2's away from Windows or Android's where the Android environment the repository declares isn't installed.
  Android's checks run in that environment alone, its JDK and its emulator, on every machine and in CI alike. A full
  run in CI passes only once every required job has passed for the same SHA: Linux's, Windows' with WebView2, each
  platform's browser check, every share of it among them, and its examples, Android's E2E in each of its shares, and
  the components' early runs on Linux in each of theirs. The MAUI example's builds for iOS and Mac Catalyst, on a
  hosted Mac, are reported beside them and hold nothing. A local full run leaves each required platform it names as one
  it couldn't run to CI's full run of the same SHA, which a release waits for. The nightly run on `dev` holds the same
  coverage as a candidate's. It runs the JavaScript unit tests once in the order each file declares them and, once they
  pass, again with each file's tests shuffled on a seed taken from the commit, its first eight hexadecimal digits, which
  the run names: a test passing only after the one before it fails, the same commit runs the same order again and
  `test.ps1 Scripts -Shuffle -Seed` replays it, and each new commit tries another order. The fast gate runs them in
  their order alone.

### Tiers and their budgets

Each tier answers a question at its own point, and each has a budget it is held to on an ordinary machine, the time
spent beside the checks themselves, which a check's own time adds to:

| Tier | Command | Answers | Budget |
| --- | --- | --- | --- |
| The check loop | `scripts/build/loop.ps1 -Filter` | Whether the checks being worked on pass, rerun as the work goes | 30 seconds after a change to the checks alone; after a change to a component, the incremental build of what it reaches |
| A change's affected checks | `scripts/build/affected.ps1 -Run` | Whether every .NET test project and browser check a change reaches passes | Minutes: the loop's budget and the checks the change reaches |
| The development gate | the steps a change set reaches, in your own slot | Whether a change set is ready to land | The affected checks' time and the steps beside them |
| The fast gate | `./build.ps1 Fast` | Whether a change left everything compiling and its unit tests passing | Two minutes where practical, five or six acceptable |
| The landing's affected set | Dev-Workflows' `Complete-Landing`, over the check map | Whether every check the machine can run that a change reaches passes, before `dev` moves | The fast gate's and the checks the change reaches |
| The full gate in CI | `full.yml` | Whether `dev`, nightly, or a candidate holds every platform | 20 minutes, from its first job's start to its last's end |

- **The loop keeps what a rerun would start again.** It keeps a build of the browser checks and of the hosts they start,
  and the components host itself running, and each run builds only what the files changed since its last build reach,
  read from Git, and of the hosts only those the checks it runs open, and starts the host again only where its build
  changed or it stopped answering. A change to the checks alone builds their project alone. The host it keeps listens on
  a port of its own, as every host does, and is checked before each run and before each check takes it, as every shared
  host is, so a run never takes a host that stopped.
- **The affected checks are computed, never guessed.** The command reads the change set from Git and follows each
  changed file to the checks it reaches, as [what a change runs](#what-a-change-runs) sets out, naming each check with
  why it was chosen, and widens to every check where a file's reach isn't mapped.
- **The full gate's browser check runs beside its gate, split.** On each platform one job builds the checks and
  publishes the hosts as an unfiltered run does, side by side, and archives that build; shares of the checks then run on
  it on machines of their own, each taking whole classes of checks, the largest first, to the share holding the fewest,
  and another job packs the solution, publishes the examples from it and runs the checks that open an example. The
  components' early runs split the same way on the Linux build, and the Android checks too, each share building its
  check host and running on an emulator of its own. A run passes once every share has, as it passed once the one
  browser step had.

### What a change runs

**Verification follows the change, not the product.** It aims at the most useful verification with the least redundant
work, serial waiting and contention for the machine. A change runs the checks of what it changed and of what depends on
it, at three points: targeted checks while it's implemented, the landing's affected set once its change set is complete,
and the full gate in CI, nightly and at release.

**The affected set** is what a change reaches: the projects, components and behaviors it changed and everything that
depends on them, transitive dependencies and shared foundations included. A change to the component bases,
`FormaField`, the input router, the DOM watcher and engine, `FormaFreezePane`, the tokens or a shared stylesheet reaches
every component resting on it; one to the bases, the hosts or what the build reads reaches every component. Where what
a change reaches can't be determined reliably, the set widens until it can be trusted. The command that computes it,
`scripts/build/affected.ps1`, names why it chose each check: a change to a component reaches the components using it and
each check opening a page that uses any of them, a change that is no one component's reaches every check opening a host
built from it, and a change to what every check reads, or to what the build reads, reaches every check.

**The affected set names the .NET test projects a change reaches,** each with why, and `affected.ps1 -Run` runs them
through `test.ps1` before any other stage. A test project is reached by a change to a project it's built from, its own
among them, directly or through another, and by a change to a file its tests read as source. A test reads the
repository's files through `RepositoryFolder`, and what it reads is the paths its code names from the repository's
root: a string literal, or the literals `Path.Combine` takes one after another, whose first segment is an entry at the
root, as `"src"` names every file of the library and `"README.md"` one file. A change to a file at or under such a path
reaches the test project. A test whose reading can't be read from its code that way names what it reads, as the example
test asserts that each file the README names is an example's, and the build's own cases fail for a project whose code
finds the repository's folder and names no path beyond the support project's. A change to what the build reads
reaches every test project, which the fast gate and the landing's affected set run, so `-Run` runs none of them
here. The browser checks and the checks built from the packages aren't among the test projects, since
the browser coverage and the full gate run them.

**A change to the packages alone reaches the checks opening the example hosts.** Two changes to what the build reads
reach nothing else, and their reach is read from the change itself:

- a change to the root build properties file that sets the version alone, since the packages carry the version and
  nothing else the build makes reads it;
- a change to the list of each package's files, `eng/package-files.txt`, which only the examples' pack reads.

A release's version advance then lands with the checks of the change it opens, rather than every browser check. The
examples' smoke checks, the locale file format checks and the MAUI example's check build from the packages too, and
run in the full gate, as they do for a change to an example. A file the root build files import, as they import the
localization targets, and a file such an import reads beside it, as the targets read their build tasks' code, reach
every check, since every project's build reads them.

**A change that can change a package's files checks them before it lands.** A package of the solution's can change
its files where a change set changes its project's file or a properties or targets file in its folder, adds, removes
or renames any other file there but code that compiles, or changes its files in the list. Such a package is packed
alone and its files compared with the list, about a minute for a package. `affected.ps1` names each such package, and
`-Run` checks it first, whether or not the loop runs the change's browser checks, so a file missing from the list fails
before the change lands rather than in the full gate's examples. A package the solution doesn't hold, as the
MAUI themes' is, is packed and checked by the examples' step alone.

**A change to the build's own scripts reaches no browser check.** The build's own cases and the fast gate check it,
and the full gate runs every check through it, nightly and on the candidate. Its scripts drive the checks rather than
build what they check: the build's own cases hold each step to what it says it does.

**The landing runs the check map's affected set, however much the change reaches.** The check map,
`.config/checks.json`, names Forma's checks for Dev-Workflows' `Complete-Landing`, which runs the affected set of a
change's tip in its snapshot before `dev` moves to it:

- **Fast** runs always: the fast gate, `build.ps1 Fast`.
- **Reached** runs what the change reaches of the rest of the gate, as `scripts/build/select.ps1` selects it from the
  affected set above and `scripts/build/reached.ps1` runs it:
  - the format check, the locale lint, the task scripts' contract with the build's own cases, and the shuffled script
    tests, each where the change touches what it reads;
  - the test projects the fast gate doesn't run;
  - the packages whose files the change can change;
  - the browser checks, with the components' early runs, on this machine, on Android where an emulator is installed,
    and in the Linux tier, but for the checks in the web view collection, which run in WebView2 alone, on Windows.

  A change that reaches every test project and every browser check runs every item. The items run in that order, and
  the check stops at the first that fails.
- **Android, iOS and Mac Catalyst, and the examples and packages** run in CI alone. The machine has no Android emulator
  installed and no Mac. CI packs the release's packages, runs the examples' smoke checks, the examples' locale lint and
  the locale file format checks on them, and compares them with their published versions and checks them, for the
  release to publish. The landing names each of these the change reaches, and the nightly run and the candidate's run
  verify it.

A pass recorded on the same inputs skips a check, so a landing after an earlier run of the same tip runs nothing again.
The 50 facts and theories, about 300 checks once each runs in its runtimes, bound what the check loop runs while a
change is made, and `affected.ps1 -Run` leaves a wider set to the landing.

**The checks run in stages the work chooses and orders, and stop at the first failure.** Each stage runs only once the
one before it passes; a stage that fails short-circuits the cycle, the failure is fixed, the fix passes that stage, and
the cycle goes on from there. The stages run by priority, the cheapest and nearest to the work first: unit tests, a component's
bUnit tests among them, before integration tests, integration tests before a host, and the host, engine or platform the
work is about before any other, the one a bug was found in or a feature is built for. A bug found in one host alone runs
its focused reproduction there as soon as the cheapest relevant checks pass, ahead of a broader integration run, so the
original failure is answered first. A stage runs only where the work reaches it, so the context decides
how far the cycle goes: a fix to a service is proven in the one host it runs in and the cycle stops there, while a change
to how a page behaves goes on, one host, render mode, engine or platform at a time, as far as the change applies.

**The browser coverage follows what the change affects.** A change to how a component behaves or looks runs its browser
checks, through the check loop, `scripts/build/loop.ps1 -Filter`, or through `scripts/build/browser.ps1 -Filter` where a
check reads a published host, the examples or a web view, in the one host the work is about first. Its reach adds the
others:

- culture routing, navigation, hydration and render-mode-specific behavior add the render modes they differ in, the
  static render, both Auto runtimes and the web view;
- browser interop adds the other engines, WebKit's among them;
- mobile-specific behavior adds the platform, Android's emulator or its web view;
- behavior Linux can change, a browser's there, the file system's or the culture data's, adds the Linux tier.

A change with no UI, a service's or a script's that nothing renders, runs no browser check.

- **Targeted checks while implementing** are the quick tests of what's being changed, by filter, for feedback within
  minutes, the browser checks among them through the check loop. They may run in the working tree where that's safe,
  nothing else editing or building what they read.
- **A coherent change is committed once its checks pass.** Each commit is one change, made as it's completed, never
  accumulated with unrelated changes and split from one working tree afterward.
- **The landing's affected set** closes a change set. `Complete-Landing` runs it against the exact commit that lands,
  from the set's common ancestor with `dev`, so it holds what every commit in the set reaches, not the last commit's
  alone: the fast gate, and each of the check map's checks the set reaches. A change set isn't finished until it
  passes. An earlier pass counts only where its inputs and its configuration are the same, as Dev-Workflows' record of
  passes holds them; where they changed, the check runs again, since a check whose own code is unchanged still reads a
  coordinator, a published host or a shared build property that may have moved beneath it.
- **An authoritative gate runs on an immutable snapshot,** a worktree of the commit, with its own build output and its
  own resources where they'd collide, never on the tree being edited, so the next change is made while it runs. The
  landing's snapshot, `.sandbox/worktrees/landing`, is kept for it, locked so the cleanup keeps it, and moved to each
  tip it lands, so its build is incremental rather than the whole solution's from nothing. The machine's one Android
  emulator is never shared by two runs.
- **A failure outside the change is recorded and investigated independently,** preferably by another agent in a
  worktree of its own, and blocks the work only where it invalidates the change's verification.

**The full gate runs in CI, nightly and on the candidate.** Every component in every render mode, browser, language and
platform is checked nightly on `dev` where it moved, on each push to `candidate`, and locally where a failure CI found
is being reproduced. A push to `candidate` runs every job and packs the release's packages, so every commit a release
carries stands behind a full gate that passed. The nightly run files what fails, so an intermittent failure, a
regression a narrower run missed or a failure on a platform the machine can't run comes back as an issue before a
candidate is selected.

### The Linux tier

**Linux has a tier the developer runs locally.** Forma is developed on Windows and checked on Linux too, where some
failures show alone, so `scripts/build/linux.ps1` runs the browser checks, a test project or the fast gate on Linux
and finds such a failure in minutes rather than in CI's full run. It runs them in a container of Microsoft's
Playwright image for .NET, at the tag of the checks' Playwright package and on the Ubuntu CI's Linux runner runs,
sized as that runner is, four cores and 16 GB, so a run that outgrows the runner fails here first.

- **It checks the working tree as it stands,** uncommitted changes among it: what git tracks or would track is copied
  in and built there, never into the Windows build's output.
- **Its build is incremental.** Each working tree's copy and the build output beside it are kept in a Docker volume of
  its own, and each run makes the copy match the tree exactly: a file changed is copied, a file deleted from the tree
  is deleted from the copy, and the build output is left alone, so the build takes in what changed since the last
  run. The SDK `global.json` pins is installed into another volume once, NuGet's packages are kept in a third, and
  the image stays, so a run's time goes to what changed and to checking it.
- **It keeps only what a run uses.** As a run starts, it removes the volume of each working tree git no longer lists,
  and the .NET volume and the image of each Playwright tag no listed working tree names, so a working tree that's
  gone leaves no copy behind. Where a working tree's tag can't be read, every .NET volume stays.
- **It is a heavy run,** so it starts once the machine has room. Its progress shows in its run's feed as it goes,
  and the browser checks' results are written where a Windows run writes them. The container is removed however the
  run ends.

### Early runs

**An early run checks a component as a reader meets it on a page still loading.** A component's checks run a second
time in the Server's and WebAssembly's runtimes, as `server-early` and `webassembly-early`, in Chromium. The page becomes
interactive as in any run, but the Forma scripts a component imports as it attaches are held back: the DOM watcher's
and engine's, and each component's own. The input router isn't, since its startup module installs it as Blazor starts,
and it has the host's routes before any Forma component is drawn interactive. The check acts as a reader does, on a
control as soon as it shows it can act, and expects what its plain run expects. A component shows a control it can't act
on yet as unavailable until its script has attached, as [render modes](component-foundations-design.md#render-modes)
sets out, and a text a field took before its edits listened reaches the component once they do.

- **What is held.** Every request for a Forma script made once the runtime starts connecting, the Server's circuit or
  WebAssembly's runtime, but for Forma's JavaScript initializers and the scripts they import, directly or through
  another. Those pass, since Blazor starts only once they have loaded, WebAssembly's as its runtime loads. Each loads
  as the browser asks for it, an import told by the script the browser names as its referrer, so the page starts on
  the browser's own requests alone.
- **When it's released.** The check releases them: it acts while they're held, releases them, then expects what its
  plain run expects, so what a reader did before the scripts listened is done before they do on every run. By default
  the scripts are released once the check's first action has landed. A check whose word typed and key after it must
  both land while the scripts are held says where it releases them, and a check that acts on nothing releases them as
  it opens. From then on the page's scripts load as in a plain run.
- **What a check waits for.** What a reader sees: a control enabled, a data view no longer busy, a surface's layer, an
  item in view. A wait for a component's script itself, a scope or a route the input router registers, an interaction
  the DOM engine installs, an observation the DOM watcher delivers, returns at once while the scripts are held, since a
  reader can't see it. Since the page's scripts load once the check releases them, what a check expects is waited for
  as long as a script's first answer is.
- **Where it runs.** A change's landing runs the early runs of the components in its affected set, and the full
  gate runs every component's, in a job a full run in CI requires as it requires each platform's. A component losing
  what a reader did before its script listened is caught in the gate, before a release, rather than by a host after one.
- **What a failure means.** A check failing in its early run alone is a component that showed a control as ready
  before its script could answer it, or lost or misread a text the reader typed before its edits listened. It's fixed
  in the component, with a component test holding the same script, never with a wait for the script in the check.
  Every early run writes to its check's output when the page took its first input, when its scripts were released and
  which were still loading as the page closed, so a failure shows where the page stood.
- **What can't run early.** A gesture, a drag, a drop or a wheel turn, goes to the script listening as it begins, so a
  check of one skips its early runs. So does a check standing in for the browser with an event only a listener hears,
  as an autofill's animation, since what the browser did earlier reaches the script through the element's own state,
  such as `:autofill`.

## Branches and releases

Forma follows [Dev-Workflows `1.0.0-rc.11`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md): its [branches](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/docs/branches.md)
set out how work lands on `dev` and how a candidate is stabilized on `candidate`, and its
[releases](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/docs/releases.md) how the release command moves `main` to the candidate's tested commit and how its
tag is released. What Forma adds is when each of its gates runs. CI runs the full gate on the occasions the table lists
alone, and the fast gate on a fork's pull request; a push to `dev` or to a fix or feature branch runs nothing, since the
landing ran the change's affected set before `dev` moved. Every run that checks a commit runs every job, so what CI
verifies never depends on a pattern that may miss a path. Each workflow's last job, `Gate`, gives its one status. The
full gate's jobs live in `checks.yml`, which `full.yml` calls with the commit it checks. The nightly run, which GitHub
schedules from the default branch's workflow, resolves `dev` to one commit, and Dev-Workflows' `actions/schedule-plan`
decides whether a run settled it, so a night `dev` didn't move checks nothing beyond the dependency check, a light job
of its own. It calls `dev`'s own `checks.yml`, so a change to a check reaches the nightly run before its release.
The default branch's `full.yml` and a long-term line's call that `checks.yml` too, since GitHub loads a called workflow
even for a job it skips, so its inputs and the permissions its jobs ask for change only by addition: a new input is
optional, and no job asks for a permission `full.yml` doesn't grant. A run dispatched by hand checks the branch it's
dispatched on.

| Event | What runs |
| --- | --- |
| A push to `dev` or to a fix or feature branch | Nothing: the landing ran the change's affected set before `dev` moved. |
| A pull request into `dev` | The fast gate, its required check, where the pull request comes from a fork; one from the repository's own branches skips it, which the required check takes as passed, its author having run the gate before pushing. |
| A push to the SDK taker's branch, `integration/sdk-<version>` | The full gate on the SDK patch, since no machine verifies the automation's patch, before `dev` moves to it. |
| A push to a long-term line's branch, `release/X.Y` | The full gate on the patch it takes, its packages kept and recorded as a candidate's are. |
| Nightly on `dev` | The full gate on each commit once, Android's E2E included, so an integration regression surfaces before a candidate is selected: on `dev`'s commit where no run of `full.yml` settled it, by passing or failing on it, by a nightly run skipping it as settled, or by ending on it twice without a verdict, cancelled or failed in the infrastructure. Once it passes, a tip build of the release in development, `X.Y.Z-0.tip.YYYYMMDD.N`, is published to the organization's GitHub feed alone. The dependency check runs every night. Every job keeps its checks' results. |
| A run of `full.yml` dispatched by hand | The full gate on the branch it's dispatched on, for the reason it gives, which can repeat each share of the browser checks and the examples' checks, each run on a runner of its own, and narrow the shares by a filter, so a check that fails sometimes shows as a rate. |
| A push to `candidate` | Every job of the full gate; its versions job decides each package's version, and its Linux examples job keeps the packages the release publishes, which it packed, built the examples from and checked, and the run writes the release manifest and records the commit, the version it declares and each file's digest, which the release command and the release check hold the release to. |
| A release tag | Dev-Workflows' release check, which holds the tag to that record and its release manifest, then the candidate's packages and the release manifest attached to the tag's GitHub release, and the packages the release publishes published from there to every destination `dev-workflows.json` lists, nuget.org and the organization's GitHub feed. |

**The nightly run files what fails.** A last job reads every run's results together and opens or updates one issue
for each failing check, labeled `nightly`. Each run's results are CTRF reports, which the browser checks, the gate's
tests, its script tests and the build's own cases each write, so a failure in any of them names its check. It's labeled `flaky` where the check passed in some runs of the commit and
failed in others, and `regression` where it failed every run that ran it, unless an earlier night showed it
intermittent. Each later night it fails comments on the issue with the commit, the machine, the runtime, its rate, its
first error and the run. A check an unreachable Android device interrupted counts as not run, and the night's
interrupted checks make one issue labeled `infrastructure`, as does a job that failed with no failing check of its own.
Every other run files none: its failures are read in its own results by whoever started it, so its report names them
in the run's summary, beside why it filed nothing.
