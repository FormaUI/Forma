---
name: forma-testing
description: The test standard — one test project per assembly and kind, the kind a test belongs to, and where a contracts assembly is tested, the bUnit + xUnit v3 file shape with a nested class per subject, naming and Arrange/Act/Assert conventions, rendering form inputs in a fake form host, where a fake lives, with its suite until a second suite needs it, driving interop wrappers through the fake runtime, and the separate Vitest runner for script modules. Use when writing or changing any test, adding a test fake, or testing a JS behavior, operation, component or service module.
---

# Tests (bUnit + xUnit v3)

Every production assembly has one test project for each kind of test it has, named after it and the kind: `X.Tests` holds its unit tests, `X.BUnit.Tests` its bUnit tests and `X.Integration.Tests` its integration tests, and it is never tested from a project named after another assembly. A suite that runs a whole host or spans several assemblies is named for the scenario it verifies, and every test assembly's name is unique, so a failure names its kind as well as its subject. A contracts assembly whose behavior only shows through what extends it is the exception: it is exercised through the test project of what extends it. Mirror source paths within a test project, so a component's tests live in the category folder matching the component's, as `FormaXTests.razor` with `FormaXTests.razor.cs`.

- Do keep `.razor.cs` to `public sealed partial class FormaXTests;`.
- Do start `.razor` with `@inherits` naming the shared bUnit context and place `[Fact]` methods in a nested `public sealed class Component`; the context registers localization, the bundled artwork and the aggregate registrar, so a test class registers nothing of its own for those.
- Do register a `StubStringLocaleFactory` or a `FakeLoggerFactory` from the support project after the context is made, with `AddSingleton`, when a test must observe the strings a component asked for or what it logged.
- Do name tests like `Should_render_checked_when_value_is_true` and use explicit `// Arrange`, `// Act`, and `// Assert` comments.
- Do put the subject a test is about on a nested class named for it, and start the method with `Should_`: `ManagerTests.Registration.Should_place_each_new_window_at_the_front`, `PluginTests.Typography.Should_dispatch_typography_commands`, `ShareTests.Dropbox.Should_ask_the_api_to_save_the_resources_address`. A nested class is named for the concept, without a `Plugin` or `Share` suffix that would shadow the production type it exercises.
- Don't prefix the subject onto the method name (`TypographyPlugin_should_dispatch_typography_commands`, `Dropbox_should_ask_…`) or write a test name in PascalCase (`RegistersTheDefaultInputPolicy`).
- Do name a test helper by the same rules as any method: `CreateItems()`, `CreateRouter()`, `GetTitles(windows)`, `GetSelector(window)`, never a bare noun such as `Items()` or `Router()`.
- Do point `[MemberData]` at the outer class with `MemberType = typeof(OuterTests)` when the source lives there and the test sits in a nested class.
- Do create the context with `using var ctx = new FormaXTests();` and render with `ctx.Render(@<FormaX ... />)`.
- Do render form inputs inside `FakeFormHost` with a `FakeModel` and `EditContext`.
- Do assert rendered markup, attributes, and callback invocations rather than private state.
- Do assert exact text when a component can render more than one message through the same element or class, such as an empty-list notice versus a no-search-matches notice; finding the element only confirms *a* message rendered, not which one.
- Do put a service's tests beside the category that owns it, because the test path mirrors where the production type lives.
- Do file a test by what must work for its assertion to pass: a decision checked through fakes is a unit test, a rendered component a bUnit test, and a result that several parts produce together through real things, such as a file read back from disk, an integration test, even beside unit tests of the same type.
- Do put a test fake, fixture or utility one suite uses in that suite's `Support/` folder, under the suite's `Support` namespace, and move it to the shared support project once a second suite uses it, into a folder mirroring the production area it serves, with what no single area owns in `Shared/`; the rule applies per type, so two suites importing one support namespace share only the types both use.
- Do keep a fixture in the shared support project, whatever its consumers, where its assembly is part of what a test exercises, such as a type whose strings that assembly's own locale config roots elsewhere.
- Do put what needs bUnit or the components assembly, such as the shared bUnit context, in the bUnit support project beside it, which only bUnit suites reference, so a Framework test never restores bUnit or the product.
- Do start, wait on and stop a host in a smoke or E2E suite through the hosts' support project, so a fix to a host's start reaches every suite that starts it, and keep each suite's fixtures and assertions its own.
- Do drive an interop wrapper in a test through `FakeJSRuntime` and `FakeJSObjectReference` from the support project's interop folder, wrapped in a `JSEnvironment` over a `FakeLoggerFactory` logger, so the test reads what the wrapper returned and what it logged.
- Do let the namespace follow the support folder, and reference the support project from each test project that uses one.
- Do write a test's temporary files into a `TempDirectory` from the shared support project, named for what made it and disposed with the test, which keeps them in the repository's ignored folder for a run's temporary files rather than the system's temp directory; a folder a test builds projects in also gets build files of its own, so the repository's never reach them.
- Do test only the public surface and keep shared usings in `_Imports.cs` or `_Imports.razor`.
- Don't test a type from a project other than the one named after its assembly, or — for an assembly holding only a feature's contracts, as the composer's extensibility package does — the one named after the engine that implements them.
- Don't couple tests to implementation details or private fields.
- Don't keep a support type in two places, or move one to the shared support project before a second suite uses it.

## What bUnit cannot see

bUnit renders markup and drives its own synchronous JS interop, so a green suite is not evidence about CSS, about pointer behavior, or about anything whose timing depends on a real interop round-trip.

- Do verify stylesheet-dependent states, touch targets, gestures, direction and every render mode in a real browser instead — the `forma-checking-components` skill covers how.
- Do give every call a component makes to a script, and every call a script makes back, a browser check in each interactive runtime, the web view's included, that asserts what the call did, since a call that fails only once trimmed, only on WebAssembly's timing, or only in a web view, fails nowhere else; a call nothing in the library makes is removed rather than checked.
- Do stand in for what a headless browser lacks, a share surface, a print dialog, the browser filling a field, a file dragged from the desktop, through a script the page runs or an event the check dispatches, and assert the call the component made to it.
- Don't read a passing bUnit test as proof that the component works in the showcase.

## Time and completion

A test fails only for a bug or a change, as the verification design's determinism sets out. A test that passes alone and fails under load is broken, not unlucky: its assertion depends on how quickly a continuation is scheduled. Load only exposes the race, so a failure is never called intermittent and closed because a later run passed.

- Do act only once what the test acts on can take it, and assert only once what it asserts about has happened, each through a signal: a fake held and released, a promise the code returns, a hook a module exposes, a state the page shows. In a browser check that signal is one a reader could see or the product exposes for it, a control enabled or a route in place, never Playwright's actionability alone where a control shows before its script attached.
- Do check an ordering the product must survive by holding the event that comes second, through the browser checks' `InteropHold` or an early run's script hold the check releases, so the losing order happens on every run; never leave it to scheduling or repeat a check to sample it.
- Don't read that something didn't happen until everything that could make it happen has settled: a round trip orders Blazor's own events, and what a script sends .NET can still be on its way after it, so a browser check settles through `ComponentChecks.SettleAsync`, which makes the round trip and then waits for what the input router, the DOM engine and the DOM watcher delivered to be answered.
- Do wait in the page for a state a browser check reads through `ComponentChecks.WaitInPageAsync`, naming what the page holds in its place, so its failure says where the page stood rather than that a function timed out.
- Do wait on each step a check of several steps depends on, so its failure names the step that didn't happen and what the page held, rather than one timeout at the end.
- Do put every cleanup a test needs in a `finally`, its fixture's disposal or `afterEach`, never after the assertion, and restore whatever it changed that outlives it — a culture, a static, an environment variable, a global, a spy, a file, the clipboard — so a test that fails leaves nothing for the next.

- Do hold a component's asynchronous work in a fake the test controls, or a script's answer in the bUnit support project's `HeldCallHandler<TResult>` or `HeldVoidCallHandler`, and let it go through `cut.ReleaseAsync(...)` from the same project, which runs the release on the renderer and then takes a second turn there, so the component has acted once it returns and the test asserts directly after.
- Don't hold a script's answer in a handler bUnit sets up, `Setup` or `SetupVoid` left without a result: bUnit fails each call such a handler holds once `BunitContext.DefaultWaitTimeout`, a second, has passed, so on a loaded machine the component meets a failed call where the test meant a held one.
- Do give such a fake a plain `TaskCompletionSource`, which runs the component's continuation inline in the release; one created to run its continuations asynchronously queues it on the renderer, which only the second turn waits out, so a release made any other way than through `ReleaseAsync` races it.
- Do hand a fake's answer on through a continuation that runs synchronously, `ContinueWith` with `ExecuteSynchronously`, where it has to convert it; an await with `ConfigureAwait(false)` completing under the renderer's context is queued to the thread pool, and the component's continuation with it.
- Do await the handler's own task, from `ClickAsync` or `TriggerEventAsync`, where the component's work passes through a library that awaits with `ConfigureAwait(false)`; that work leaves the renderer, and nothing done on the renderer can wait for it.
- Do give a component a contract to inject, as `IEmojiSpriteLoader` beside `EmojiSpriteLoader`, when a test needs to hold its work and the only way in was a pending script call.
- Don't wait on the clock for a completion the test controls: no `Task.Delay`, and never a widened timeout or a retry, which hide the race rather than remove it. A bUnit test asserts what its render, an action it awaits or a release drew, directly; a bUnit test project refuses `WaitForState` and `WaitForAssertion` at build, and a browser check project `Task.Delay`, `Thread.Sleep`, `WaitForTimeoutAsync` and a deadline of an expectation's own.
- Do wait in the page, with `WaitForFunctionAsync` reading the DOM, for a state a browser check's page of hundreds of items has yet to reach, and assert once it has. An assertion that finds its state not yet reached describes the element it reads on every poll, the whole view on such a page, which holds the page from drawing the answer it waits for, for seconds in WebKit under load.
- Do wait for such a page to stand ready through `ComponentChecks.WaitForPageStateAsync`, which reads the state in the page and fails only once the page stops changing, naming the step it stopped short of, since its renders and its scripts' answers take as long as the machine's load makes them.
- Do prove a fix by the failure it removes: a test made to meet the losing order, a forced delay or the state left behind fails before the fix and passes after. Then repeat the project while something else loads the machine, as confirmation, never as the proof.

## JavaScript tests

The script test project runs the `wwwroot/scripts/` modules of every assembly that ships scripts under Vitest and happy-dom. It reaches each assembly through an alias named for the assembly's concept, `core` or `dataview`, and holds that assembly's tests in a folder of the same name, laid out as the assembly's `wwwroot/scripts/` is.

- Do add a `{Name}.test.js` beside its siblings whenever you add or change a behavior, operation, component or service module.
- Do drive it with `npm test` from that project; it is a separate runner and `dotnet test` does not reach it.
- Do exercise `dispose()` in a behavior's tests, since a leaked listener is exactly what the handle contract exists to prevent.
- Do dispose every handle a test makes in `afterEach`, through the project's `disposeEach` and `cleanUp`, which run every step and report their failures together, so one dispose that throws doesn't skip the rest; the project resets the URL, the history, the selection and the body after each test, and restores mocks and stubbed globals, so a test leaves only what a module keeps itself, which the module's own undo, `uninstall()` or the last disposal, clears.
- Do wait for what a test asserts about: the promise the module returns, a hook it exposes, the records `recordMutationObservers` hands a test's observers, or fake timers advanced past the module's own; never a real `setTimeout`, a counted number of microtasks or frames, or `vi.waitFor`. A module whose completion a test can't observe gains the hook rather than the test a wait, and a module's reaction to what a fake answered is read through such a hook, never as many microtasks after the answer as the module takes today. `Determinism.test.js` refuses those waits as the suite runs; the rare wait that has to names itself, with its reason, in a `// Waits on time:` comment on its line or the line before it.
- Do run `test.ps1 Scripts -Shuffle` after changing what a test file's tests share, its module state, its `beforeEach` or its `afterEach`: each file's tests run in the order of a seed the runner reports, so a test that passes only after the one before it fails, and `-Seed` replays that order.
- Don't spy on `localStorage` or `sessionStorage`: the test DOM's storage keeps a spy past its restore, so stand a whole storage in with `vi.stubGlobal`.
- Don't read the no-npm rule as covering this project; that rule governs what the library ships to a browser, not the dev-time test runner.
