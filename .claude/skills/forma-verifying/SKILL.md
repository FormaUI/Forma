---
name: forma-verifying
description: The build and verification gate — the build, tests, format check, script tests and browser check all passing with warnings as failures, the sweep for undocumented public API, rebuilding and running the showcase without serving stale code, inspecting every culture, driving browser checks in a visible browser window and the gate's own headless, and the shape of a task script. Use when building, testing, formatting, running the showcase, verifying a change in a browser, or adding a task script.
---

# Build and verification

How a change is checked in any project, its affected set, its stages, the snapshot it runs on, a failure outside it,
waits on signals and a visible browser, is `dev-workflows-verifying`'s; this skill holds what Forma adds.

Verification answers three questions, each at its own point. While implementing, targeted checks show the fix works where the bug occurred. The **development gate** closes a change set: the checks of everything its commits affect, run against the exact commit being closed. The **full gate**, every check the repository's verification design sets out on every platform it requires, holds the merge of `dev` into `candidate` and a release. The showcase is checked for anything that renders, and the repository's build documentation lists the commands. What to do when the machine gets in the way, a locked file, a rewritten solution, a stale showcase or a filling disk, is in [troubleshooting.md](troubleshooting.md).

Every warning, the compiler's or MSBuild's, is a build failure: warnings are errors for source, tests and the examples alike, the `.editorconfig` severity table decides what the compiler reports, and the answer to an unwanted diagnostic is that table, never a local suppression.

No project generates a documentation file, so nothing reports an undocumented public member. Turn `GenerateDocumentationFile` on for one throwaway, non-incremental build and filter its output for `CS1591`.

- Do require build, tests, and the format check to pass before offering a component for review.
- Do run the `CS1591` sweep after adding or changing public API, and ignore the hits under the test projects, which are test method names.
- Do run the format check rather than trusting the build: it catches using-directive ordering and line endings that compilation ignores, and it does not read `.razor` files at all, so a misordered `@using` has to be caught by eye.
- Do start the showcase through the repository's showcase script, which builds first and listens on the port it is given, stopping the one already listening there.
- Do confirm the running showcase contains the change before interpreting anything in the browser: it runs a compiled binary with no hot reload, so a stale process silently serves the old code and every experiment against it is void.
- Do inspect the component in every culture the library ships through the showcase.
- Do know the gate's browser check runs headless, since the gate runs on machines without a display, and `browser.ps1 -Visible` opens it in a window to watch.
- Do make a browser check assert the route it landed on and an element that identifies the page, beside the renderer it waits for, so the headless gate catches a check exercising the wrong page on every later run.
- Do delay a circuit's inbound events on the server to check a slow connection; Chrome's emulated latency doesn't reach a circuit's WebSocket.
- Don't pipe the showcase's output into `Select-String`, `Select-Object`, or another filter; closing the pipeline terminates the server.
- Don't present a component as complete while build, tests, accessibility, touch, or direction checks remain unresolved.

## The build

The build has one entry at the repository's root, with a module and a wrapper script for each narrower loop
beside it, as the repository's build documentation sets out with every command and parameter.

- Do run the early runs of the components in a change's affected set, `browser.ps1 -Early` with the set's filter, in its
  development gate; the full gate runs every component's.
- Do land every change through Dev-Workflows' `Complete-Landing`, which runs the check map's affected set,
  `.config/checks.json`, in its snapshot, `.sandbox/worktrees/landing`: the fast gate, and what the change reaches of
  the rest of the gate on this machine and in the Linux tier, as `scripts/build/select.ps1` selects it and
  `scripts/build/reached.ps1` runs it; while it's made, run its targeted checks and the probe proving a fix.
- Do run the steps a change reaches while it's made, in your own slot, rather than every step of `build.ps1 DotNet`:
  `affected.ps1` to list them, `compile.ps1`, `test.ps1 DotNet -Project <names> -NoBuild` for the test projects it
  names, `format.ps1` where C# changed, the locale lint where strings changed, the build's own tests where a build
  script changed and `tasks.ps1` where a task program did.
- Don't run two checks on the one Android emulator at once.
- Do run `loop.ps1`, `linux.ps1`, `Start-Showcase.ps1`, `Invoke-SecurityScan.ps1` and `Test-PackageValidation.ps1` as
  they are: each runs its heavy part alone through `Invoke-HeavyRun` itself, so a Showcase left serving waits on
  nothing, and wrapping one in another heavy run adds nothing.
- Do leave a check the machine can't run, which the check map names as a `ci` check and the landing names where the
  change reaches it, to CI's nightly run of `dev` and the candidate's run: a run passes only once every required
  platform's job has passed, and a release waits for the candidate's; a platform the verification design marks as
  reported rather than required holds nothing.
- Do narrow a test run to one project, a filter or the build already on disk, and hunt a test that fails
  sometimes by repeating the run past its failures, so the failure shows as a rate; run other test projects
  beside it to load the machine, so a race a busy machine exposes shows here too, and record the waits made
  with diagnostics to list which found their state only after waiting for it.
- Do hunt a browser check that fails sometimes the same way, filtered, repeated and under load, on hosts
  built once, so the run ends with each failing check's rate, and run the check with the others it runs
  beside in the gate, since some checks fail only after their neighbors have run; a failure that shows only in a
  published host, such as one trimming causes, is reproduced by the unfiltered run, which publishes them.
- Do name a build script for its action in lowercase, since it is a command someone types; the functions
  in the module take `Verb-Noun` with an approved verb, as PowerShell requires of anything a module
  exports.
- Do put what an action does in the build's module and keep the script a wrapper, so the gate and a single
  action cannot disagree about what a build is, and name the function in the module's manifest, so the
  build's surface grows deliberately.
- Do give every action `SupportsShouldProcess`, so `-WhatIf` describes the run rather than making it.
- Do add a case to the build's own tests for a build script or an argument you add, and to the task scripts'
  contract check for a task script; a step that quietly ran nothing looks exactly like a step that passed,
  and the gate's tooling step runs both and reads every task script, so one nothing covers fails there.
- Do decide, for a script nothing can reasonably cover, that it is nobody's to maintain and move it to the
  repository's ignored folder for personal work rather than leaving it among the task scripts to rot
  unnoticed.
- Don't let an argument one action reads be ignored by another; refuse it instead.

## Task scripts

Every tooling script the build does not run is a task script: PowerShell 7, cross-platform. What decides which a thing is, is whether the build runs it, so a script that fetches artwork, generates a checked-in asset or drives a browser against a running Showcase is a task script however build-like it sounds.

- Do name a task script `Verb-Noun.ps1` with a verb from PowerShell's approved list (`Get-Verb`) and one PascalCase noun, so `Get-ArtworkPack.ps1` and `Update-PluralRules.ps1`; a second hyphen or a lowercase `fetch-` style name is wrong. A build action is the exception and is lowercase, because it is a word someone types rather than a cmdlet they discover.
- Do open a script with a shebang and `#Requires -Version 7`, run it under `Set-StrictMode -Version Latest`, and give it comment-based help rather than a bare comment, so `Get-Help` answers for it.
- Do write a generated file with the endings it is stored with rather than the machine's, so the same run on another platform produces the same bytes.
- Do reach for PowerShell's own way of doing a thing: a here-string builds a file, not a `StringBuilder` appended to a line at a time.
- Do write a generated data asset compact by default, and take a `-Format` switch that writes it indented for a person reviewing it.
- Do make a script that generates an asset validate its inputs and fail loudly, so a stale or malformed asset cannot be produced silently.
- Do make a run's temporary folder, a script's or a build action's, in the repository's ignored folder for a run's temporary files, the build context's temporary folder where the build module is loaded, and remove it when the run ends, so what a run makes for itself stays inside the repository and the clean step reaches what a stopped run left.
- Don't introduce another runtime for tooling; a script needs only PowerShell and the .NET SDK.
