# Forma Verification Implementation Plan

The steps that bring every test to [the verification design's determinism](verification-design.md#determinism), in
order. An audit of the checks, the script tests and the component and unit tests found where each depends on timing,
on load or on the tests before it, and each step below takes a part of what it found.

## Steps

1. ✅ **The two checks the browser suite failed.** The host route's check in `server-early`, a key pressed before a
   plain input scope or its host routes are in place, and the paste of megabytes into the rich-text editor in the web
   view. Each is fixed at the ordering that lost its input, with a check forcing that ordering, and the same mechanism
   fixed in the input scope's and the debugging inspector's checks.
   - ✅ The paste was slow, not lost: a text streamed to .NET is read 64 KB at a time, where a web view pulled it a
     kilobyte at a time.
   - ✅ A scope holds the keys its routes take in until it registers, and the host's routes reach the page ahead of the
     render that first draws a Forma component, through the router's entry the startup module installs.
   - ✅ The data view's tab order check in WebKit, which the next full run failed, was slow too: a page of hundreds of
     items is waited for through each step it takes, for as long as it goes on changing.
2. ✅ **One failure reaching no other check.** The browser checks' harness closes a page whose opening failed, checks
   its hosts, browsers and applications before each use and restarts one that isn't healthy, fails a check that hangs
   and frees the turn it holds, reports a cleanup that fails beside the check's own failure, and gives the checks no
   shared clipboard, culture or port. Every run's expectations wait one deadline, 30 seconds, set once for the run.
   - ✅ A page whose opening failed closed, a check that hangs ended at five minutes with its turn passed on, a crashed
     host or a disconnected browser started anew, the Android check host checked before each check, a hybrid host's
     storage, cookies and theme put back before each check's page opens, the share menu's copies recorded in the page,
     every host and web view on a port its own process binds, a held culture switch keyed to its check, and the one
     deadline.
   - ✅ Each example's settings, the reader's culture among them, kept in the folder an environment variable names,
     which each check sets to a folder of its own, where every run on the machine shared the user's application data.
   - ✅ CI's WebView2 policy letting the browser choose its DevTools port, which the checks read back from the data folder
     the browser's command line names and clear once the application stops, where CI pinned the ports.
   - ✅ A host that stopped, its process exited or neither answering nor finishing a request for the stall window,
     taking no new check, each check on it failing with the host named and the host started anew once they have ended,
     where it was left running for the checks still on it; a host a busy machine slows goes on taking checks.
   - ✅ Every wait outside Playwright, the harness's and the checks', ending with the check's cancellation token, so a
     check stuck on one ends at its limit and the run goes on, where its pages and turn were freed though the run couldn't
     finish.
3. ✅ **The early runs released by the check.** The scripts an early run holds are released by the check once it has
   acted, in place of a timer, so the ordering an early run exists for happens on every run.
4. ✅ **The script tests isolated, and off real time.** Every test's state reset after it, mocks and globals restored,
   handles disposed whether it passed or failed, an install a test can undo, and the waits on elapsed time replaced by
   fake timers or the promise the code returns.
   - ✅ The URL, history, selection and body reset after each test, mocks and stubbed globals restored, every
     handle disposed through `disposeEach` and `cleanUp`, an `uninstall()` for the tooltip, the share menu and the
     stepper, the twelve waits on elapsed time and the waits guarding a negative assertion in the files converted, and
     a completion each test could not observe: a paste's, a submission hold's, a page state request's and an asset's.
   - ✅ The input router's module state, which a swallowed click left for the next test in a shuffled order, cleared as its
     last scope goes, its `install()` undone by `uninstall()`, and its replay of held keys awaited through `replayed()`.
5. **The component and unit tests off the clock.** ✅ Each wait on the clock for work the test controls replaced by a
   hold the test releases, a `TimeProvider` for the code under test that waits on time, and every state a test changes
   restored whatever its outcome.
   - ✅ Of the component tests' 543 waits for a state, 541 found it already drawn under load and alone, so each becomes
     the assertion it waits for. The two that waited, the composer's slow plugin and the data view's cancelled load,
     hold their work on a gate the test releases, the explorer's gate made a shared helper beside `ReleaseAsync`. A
     bUnit test project refuses `WaitForState` and `WaitForAssertion` at build.
   - ✅ The two script calls a test meant to leave unanswered, the checkbox's and the window's focus, which bUnit fails
     after a second, held instead.
   - ✅ A `TimeProvider` for the calendar, the date range picker and the file uploader's batches and progress, which read
     the day and the elapsed time from the machine, and the clock and the stopwatch refused in components as their
     other banned members are.
   - ✅ The application theme coordinator's store writes run where a test can complete them, an exception on the web
     view tests' thread failing its test rather than ending the run, and one guard for a hung test in place of the
     unbounded waits of the two culture assemblies that run in order. Departure: the guard is a timeout of 30 seconds
     on each of those assemblies' tests that awaits work it holds, which its awaits observe.
6. ✅ **The checks waiting on signals.** Each check acting before what it acts on can take it waits for a signal the
   product shows: an input scope's routes in place rather than the scope registered, a settled router, DOM engine and
   DOM watcher before a check reads that something didn't happen, a component's attach for the virtualizer, the radio
   group's keys, a frame's keys and a window's focus trap, a popover's and a tooltip's placement, a static page's
   enhancements, the culture and theme coordinators settled, and the clocks a check page runs on, its toast's and its
   search's, under the check's control. A check of several steps waits on each, failing with what the page held.
   - ✅ A settle point on each script channel, the input router's, the DOM engine's and the DOM watcher's `delivered()`,
     which `ComponentChecks.SettleAsync` awaits after its round trip before a check reads that something didn't happen;
     `ComponentChecks.WaitInPageAsync`, failing with what the page held, for every wait on a page function in the
     component checks; a route or a reader-visible signal awaited in place of a scope's registration; a drag's steps
     awaited each in turn.
   - ✅ A frame's drag region drawn out of the tab order until its script has attached, the state a watch last measured in
     the DOM watcher's description, which the freeze pane's check awaits while its circuit is away, and checks holding a
     frame's and a virtualized list's attach and a combo box's edits, so a key, a scroll and a leave reach each before
     what answers them on every run.
   - ✅ The clocks and holds: the check pages' components measure time on a clock a check holds and advances, the toast's
     duration and the combo box's search among them; a list's type-ahead takes its pause from the host's services, and a
     check page from its address; a script's own delay, the tooltip's, the long press's and the rich text canvas's
     pause, is held in the page until the check runs it, Blazor's timers left alone; a value's transfer on its way to .NET
     is held until the submission it must survive has been made; and a popover and a tooltip are marked once they stand
     where they are placed. Departure: Playwright's clock isn't used for a page's delays, since it replaces Blazor's
     timers too and, in a web view, outlives the check on the context every web view shares.
   - ✅ The hosts and the runtimes they start: a runtime's start, a component check's renderer among them, awaited for as
     long as the page goes on changing and answering, a main thread that doesn't answer for a minute failing as held,
     the megabytes' transfer naming the stack that holds it through the debugger its page opens with, a check that
     fails after a Playwright timeout saying how each page it held open answered, read before the page closes, and an Auto
     page's framework download ended where Blazor records its resources'
     hash; a host asked its ready address once it says it has started, a WebView2 browser's DevTools port read as the
     file system reports it written, and a web view's page found for as long as its application writes lines or its
     pages open or change; the native windows of the WebView check host and the examples read as Windows reports them
     made, gone or retitled, and an Android application started through the activity manager, its share sheet found by
     the input focus the device logs. A static page's enhancements are awaited on `data-forma-installed`, the runtimes
     registered with the culture coordinator on `data-forma-culture-registered`, a runtime's navigation log in the page,
     and each value a web view's control binds before another web view acts; the culture checks hold each order they
     depend on, a switch's timeout on a host of its own, a slow route until a newer navigation cancels it, rapid
     switches at their routes and an offline switch's connection; and a hybrid application's theme is put back once the
     web view's document follows the change.
7. ✅ **The remaining script-test waits.** The waits on a turn, a frame or a count of microtasks, which the event loop
   orders but a change in a module's depth of awaits breaks, replaced by what the test asserts about, the input
   router's held keys among them.
   - ✅ The waits that read a module's reaction to an answer a fake gave as many microtasks later as the module took
     then, which a deeper chain of awaits in the module failed or left passing over the bug, replaced by a hook the
     module exposes: the state delivery's `answerTaken()`, the theme coordinator's `switchesApplied()` over the page
     state synchronizer's `workCompletion`, and the culture coordinator's `readdressed()`, which settles the readdresses
     a follow from .NET starts without waiting for them.
   - ✅ The negative reads with nothing to settle on: a superseded switch's late landing read by the newer switch's
     timeout still running, a switch's wait for its state's apply read by the apply's failure failing it, and a timed
     out switch's outcome read before anything could have settled it, dropped.
   - ✅ The selection interaction's range past the transfer's budget drawn in thirty rows, under a budget the test
     stands in for the transfer's, where six thousand rows took most of a test's five seconds, so a slower or busier
     machine timed it out; the guard reads the project's scripts side by side, since opening each in turn waited on a
     busy disk for a second.
8. ✅ **A guard against the patterns coming back.** The script tests and the browser checks refuse a wait on elapsed
   time where one is written, and a run in a shuffled order within each file proves no test depends on the one
   before it.
   - ✅ The script tests refuse a timer, a turn, a frame or a microtask a script of theirs schedules, a promise one
     settles, a poll of `vi.waitFor`, `vi.waitUntil` or `expect.poll` and an await of nothing, through
     `Determinism.test.js`, which parses every script of the project; a wait that has to names itself, with its
     reason, in a `// Waits on time:` comment.
   - ✅ The browser checks and the examples' smoke checks refuse `Task.Delay`, `Thread.Sleep`, `WaitForTimeoutAsync`
     and a deadline of an expectation's own, through `eng/BannedSymbols.BrowserChecks.txt`. Departure: the limit a
     check runs within keeps its wait, in a file `tests/.editorconfig` excepts.
   - ✅ `test.ps1 Scripts -Shuffle` runs each file's tests in the order of a seed the runner reports, which `-Seed`
     replays; the suite passes in order and shuffled on seeds 1 to 6.
   - ✅ The full gate and the nightly run take the script tests once in their order and, once they pass, again shuffled
     on a seed taken from the commit, its first eight hexadecimal digits, which the step names; the fast gate keeps to
     their order.
