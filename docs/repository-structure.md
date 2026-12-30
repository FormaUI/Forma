# Forma Repository Structure

This document maps the Forma repository for someone working in it. The working rules in `CLAUDE.md` point to it.
It sets out:

- what the solution is made of, and where each kind of file lives;
- how the repository is built and verified, and how a release is made;
- where the components' designs come from, and who consumes the library.

Forma is a reusable Blazor component library: .NET 11, C# latest, Razor Class Libraries whose components render
under static server rendering, Interactive Server, WebAssembly and Auto, and in Blazor Hybrid's web view. It is
JS-free by default.

Other documents cover what this one doesn't:

- [The roadmap](roadmap.md) says where the project stands and what comes next, [the decision record](decisions.md)
  each decision in force, and [the requests record](requests.md) the requests between Forma and other projects.
- [The changelog](../CHANGELOG.md) says what each release changed, and [the feature history](../FEATURE-HISTORY.md)
  what each month added before the first release.
- An area with a technical design takes two documents in `docs/proposals/` while it is being built: `{area}-design.md`,
  the design alone, and `{area}-implementation-plan.md`, the steps and what has landed. The plan is retired once
  every step has landed and nothing is open, so a finished area carries its design alone.

In this document:

1. [Solution structure](#solution-structure)
2. [Components](#components)
3. [The Showcase](#the-showcase)
4. [Tests](#tests)
5. [Build and verification](#build-and-verification)
6. [Branches and releases](#branches-and-releases)
7. [The sandbox](#the-sandbox)
8. [Origins](#origins)
9. [Consumers](#consumers)

## Solution structure

Every project is named for its family and its concept: `Forma.Framework.Icons`, `Forma.Framework.JavaScript.Interop`,
`Forma.AddOns.Emojis.Twemoji`, `Forma.Blazor`, `Forma.Framework.Composer`. The family is `Framework`, `AddOns`, or
nothing for the product, and it says what a project is:

- **Framework** is what Forma builds on, whether or not the product itself uses every piece of it, and so is a
  project that connects a Framework assembly to a platform, a backend or another library's contracts, as
  `Forma.Framework.Browser.Maui` connects the browser layer to MAUI, `Forma.Framework.Localization.Json` the
  localization to its JSON files, `Forma.Framework.Localization.StringLocalizerAdapter` to Microsoft's
  `IStringLocalizer` and `Forma.Framework.Browser.Testing` the browser layer to bUnit. Localization's runtime,
  `Forma.Framework.Localization.Runtime`, and each of its formats, `Forma.Framework.Localization.{Format}`, are
  packages of their own.
- **An AddOn** adds content or a capability a host chooses, built on a Framework assembly it extends: artwork,
  share destinations, document converters, a composer plugin. Optional alone makes nothing an AddOn.

Every project sits under `src/` in the folder of its group:

| Folder | Holds |
|--------|-------|
| `src/Framework/` | The Framework family |
| `src/AddOns/` | The AddOns family |
| `src/Blazor/` | The product, its render-mode halves, the components that are their own projects, and the Showcase, which name no family |
| `src/Locales/` | The locale packs, grouped as a family is, since they are many and alike |

### Kinds of project

**`Forma.Blazor` is the product, the components.** It references the feature assemblies its components need and no
more; anything a component works without belongs behind a package a host opts into. Infrastructure that is not a
component but serves several, such as the emoji sprite loader, lives under `Features/{Name}/` in the namespace
`Forma.Blazor.Features.{Name}`.

**`Forma.Blazor.Server`, `Forma.Blazor.WebAssembly` and `Forma.Blazor.WebView` are the product's render-mode
halves.** Each holds what only a server, only a WebAssembly client or only a Blazor Hybrid application needs beside
the components, such as `FormaPageHead` and the registration of the circuit's integrations on the server's side.
Each sits in `src/Blazor/` and builds on the product. The product references none of them, so the components load
in every runtime.

**`Forma.Blazor.{Component}` is a component big enough to be its own project and its own package**, such as
`Forma.Blazor.Explorer` and `Forma.Blazor.Composer`. Each sits in `src/Blazor/`, is laid out as `Forma.Blazor` is and
builds on it. The product never references any of them, so the library stands complete without them.

- One may depend on another when its own markup composes it.
- One may carry a framework dependency no other assembly takes, as `Forma.Blazor.Authorization`, the authorize route
  view, alone references Blazor's authorization, so a host that authorizes nothing inherits no reference to it.
- A capability that joins two components which otherwise stand apart is an AddOn instead, so that neither depends on
  the other, as browsing stored files joins the composer to the explorer.

**`Forma.Blazor.Locales.{Language}` is a locale pack**, such as `Forma.Blazor.Locales.Hebrew`: an assembly of locale
files alone. It compiles no code, and it carries the files of the assemblies it localizes rather than of itself.

- A pack extends no Framework assembly, so it isn't an AddOn. It is named for the product family it carries, as a
  component that is its own project is, and the packs sit together in `src/Locales/`.
- Forma's own packs are one per language and carry every assembly the library localizes, since Forma owns all of
  them. That naming is this repository's convention; the library reads nothing out of a pack's name.
- An application references a pack and a library never does, since which languages ship is the application's
  decision.

[The localization design](proposals/localization-design.md) is authoritative for what a pack holds and how it is read.

**`Forma.Framework.*` is what other Forma assemblies build on:** contracts, defaults, base shells, design vocabulary
and horizontal concerns, visual or not. A Framework assembly references only Framework, and is one of two kinds:

- a default shipped beside its contract, named for the contract plus what it supplies,
  `Forma.Framework.{Concept}.{Supply}`, such as Unicode emoji or the library's own artwork;
- a concept of its own, such as input routing or culture routing.

The product need not reference every Framework assembly: `Forma.Blazor` does not reference
`Forma.Framework.Localization.Runtime`, which a host registers. The contracts the components speak live in Framework assemblies too.

**`Forma.AddOns.*` is a host opt-in that depends on a Framework assembly and extends it:** an artwork pack over the
emoji or icon contracts, destinations over the share contracts, converters over the resource contracts.

- The host references and registers an AddOn itself, and every AddOn ships as its own NuGet package rather than
  inside the product's.
- An AddOn whose markup composes a component depends on that component's package too.
- Nothing inside Forma references an AddOn; the Showcase and the tests demonstrate them.

**A contract stays with the feature that owns it**, however many projects reference it, as `IToastService` stays in
`Feedback`.

### Namespaces and identities

**Every assembly has one root namespace unique to it, its project name.** `Forma.Blazor` holds `Forma.Blazor.*`, and
`Forma.Framework.Icons` holds `Forma.Framework.Icons.*`. The test support projects' are `Forma.Tests`, for the
bUnit support `Forma.Tests.Blazor`, for the hosts' lifecycle `Forma.Tests.Hosts`, and for the MAUI fakes
`Forma.Tests.Maui`. A locale pack compiles no code, so it owns no namespace.

**A folder and its namespace stay in step**, so `Forma.Blazor/Components/Symbols/` holds
`Forma.Blazor.Components.Symbols`. The group folder a project sits in, such as `Framework/` or `Blazor/`, stays out of
that correspondence, since it groups projects rather than naming one.

Three kinds of assembly borrow the namespace of what they extend or split from:

- **A contracts assembly split from the engine that implements it** shares the engine's namespace, so
  `Forma.Framework.Composer.Extensibility` compiles into `Forma.Framework.Composer`. The split is a packaging boundary
  rather than a second concept, and a type moving across it must not change a caller's `using`.
- **An AddOn** maps to what it extends: `Forma.AddOns.Share.Targets` compiles into `Forma.Framework.Share.Targets`.
  `AddOns` appears in code only in the AddOn's static asset base path and in its test project's namespace.
- **A component that is its own project** borrows the product's namespace, so `Forma.Blazor.Composer/` holds
  `Forma.Blazor.Components.Composer` and a host reaches it through the lines it already writes. The product's
  render-mode halves borrow `Forma.Blazor` itself, so `FormaPageHead` stays in `Forma.Blazor.Components.Page` and
  every registrar is reached through `using Forma.Blazor;`.

**Three identities stay in step:**

| Identity | Form | Example |
|----------|------|---------|
| Assembly and namespace | The one name both carry | `Forma.Blazor` |
| Package | That name under the reserved prefix, without the product's own | `formaui-net.Blazor` |
| Static asset base path | `_content/{assembly name}` for a product, a component that is its own project or an AddOn; `_content/forma/{name}` for an interop assembly | `_content/Forma.Blazor` |

The root targets file derives the package name for every packable project, so none declares a `PackageId`.
`AssemblyName` is never set where it would repeat the project name. The packages publish under the `FormaUI`
organization, whose prefix the identifier carries and whose name the package metadata states.

### Packaging

**Every project under `src/` but the Showcase is a package:** the product, every component that is its own project,
every AddOn, every locale pack and every Framework assembly, a new one included.

- A Framework package provides a reusable capability, an engine such as the composer's or the explorer's among them.
  A product package composes those capabilities and supplies the product's integration and defaults.
- Which types a host may name is decided by their visibility, never by how an assembly ships, so what no caller names
  stays internal.

**A locale pack depends on `Forma.Framework.Localization` and on the format its files are written in, and on nothing
else.** The targets file in its package stamps a referencing project with that assembly's attribute. A pack never depends on the assemblies it localizes, since a host
installs a pack beside whichever of them it already has, and nothing it holds is reached by name.

**A feature whose contracts something outside it extends keeps those contracts in an assembly named for their
role**, as `Forma.Framework.Composer.Extensibility` stands beside the engine `Forma.Framework.Composer`. An extension
then depends on the contracts alone, never on the engine. Such a package carries no registrar and constructs nothing.

**A model two surfaces browse alike is a feature assembly of its own**, named for the model and rooted in its own
namespace, as `Forma.Framework.Catalog` is beside the explorer's engine. It takes what a host or a second surface
reuses: the items, how they arrive, what the host is asked, and the bookkeeping every surface repeats. A surface's
settings, and what that surface's parts read, stay in each surface's engine. Two surfaces then share the package
without either depending on the other.

**A package depends on packages alone** and declares each one its own code requires, never one it reaches only
through another. A component that is its own project depends on the product's package, and on another component's
where its markup composes it. Each package ships at the version of the release that last changed it, as
[Branches and releases](#branches-and-releases) sets out, and depends on the others at the versions it was built with,
exactly while the release is a pre-release. A package that stands in for another's script, as
`Forma.Framework.Browser.Testing` stands in for the edits script of `Forma.Framework.Browser.Interop`, depends on that
package exactly always, its reference marked `ExactVersion`.

**A Framework assembly that talks to the browser does so through an interop assembly.** An interop assembly is a
package like any other that ships its scripts under its own static asset base path, so a script keeps its address
whichever package brings it to a host.

### Registration

**A feature with services to register has a `ServiceCollectionExtensions` at its project root**, registering with
`TryAdd`. Its method is named for what lands in the container: an artwork package adds a pack named for its source,
`AddFormaTwemojiPack()`, and a feature whose defaults are services is `AddFormaFeedbackServices()`. The exceptions:

- Culture routing registers through `CultureRoutingExtensions`.
- The product's server half registers on the host's builder through `HostApplicationBuilderExtensions`, its
  WebAssembly half through `WebAssemblyServiceCollectionExtensions` and its WebView half through
  `WebViewServiceCollectionExtensions`. All three borrow the product's namespace, whose `ServiceCollectionExtensions`
  a second class of that name would collide with.
- A share destination the host switches on one by one, `AddFormaDiscordSharing(configure)`, is added rather than
  tried.

**`Forma.Blazor` ships one aggregate registrar, `AddFormaUIServices()`**, fanning out to every default a component needs in
any render mode. Each render-mode half ships one more that calls it and adds its render mode's halves, so a host
makes one call on each side: `AddFormaServerIntegration()` on the host's builder, `AddFormaWebAssemblyIntegration()` and
`AddFormaWebViewIntegration()`. A Framework half that serves a render mode or a platform names its registrar for it: `AddFormaCultureServerIntegration()`,
`AddFormaCultureWebAssemblyIntegration()`, `AddFormaCultureWebViewIntegration()`, `AddFormaBrowserServerIntegration()` and
`AddFormaBrowserMauiIntegration()`.

**A component whose optional contract is unregistered falls back to a default the library carries**, as `FormaIcon`
does with the library's own glyph artwork. A contract carrying data nobody can synthesize, such as an emoji catalog,
leaves the component in its empty state instead.

## Components

Components live in `src/Blazor/Forma.Blazor/Components/{Category}/`, where a category names a UI role: `Bars`,
`Feedback`, `Inputs`, `Navigation`, `Layout`, `Windows`. A component with supporting types of its own may take a
folder inside its category, as `Debugging/InputInspector/` does.

A component large enough to grow sub-components and ship as its own package, such as `Explorer` or `Composer`, is
instead its own project in `src/Blazor/`. It is laid out the same way but with no `Components/{Category}/`
wrapper, since the project itself is the category.

A component is a file set:

```text
Components/{Category}/
├── FormaX.razor          # markup
├── FormaX.razor.cs       # logic
└── FormaX.razor.css      # isolated stylesheet
```

Every component derives from one of three bases in `src/Blazor/Forma.Blazor/Components/`, which
[the component foundations design](proposals/component-foundations-design.md) sets out:

| Base | For |
|------|-----|
| `FormaElementBase` | A component that draws a root its host addresses |
| `FormaInputBase<TValue>` | A form input |
| `FormaComponentBase` | Every other component: a part inside its owner, or one without a root of its own |

### Strings

The library ships three cultures: `en` as the source language, `he` and `es`. A component's strings are a section of
its category's file in each language's pack, keyed by the English source text:

```text
src/Locales/Forma.Blazor.Locales.{Language}/Forma.Blazor/Components/{Category}/{culture}.json
```

A component that is its own project has a folder of its own in each pack, named for its assembly.
[Locali](https://github.com/FormaUI/Locali), a repository of its own, ships `locali`, which checks locale files
against the `L[...]` call sites that key them.

### Scripts

Scripts ship with the project that owns them:

- **A product built on the component library** ships the scripts only it uses itself, under its `wwwroot/scripts/`,
  with their wrappers in its `Interop/` folder, served as `_content/{Product}/scripts/`. `Forma.Blazor.DataView` ships
  its selection, column-fit, height and card-grid behaviors, `Forma.Blazor.Explorer` its layout tier, and
  `Forma.Blazor.Composer` the rich text editor and the behaviors around its canvas.
- **`Forma.Framework.JavaScript.Interop`** holds the interop bases, `JSModule`, `JSInterop` and the `IJSEnvironment`
  they take, and `JSTransfer`, a value the browser sends .NET through the transfer. It also holds the scripts every
  other script builds on: the report to a .NET owner, the transfer that carries a large value to .NET, the selectors
  of the controls a list leaves alone, the frame scheduler, the reading direction, the scroller lookup and the markup
  sanitizer.
- **`Forma.Framework.Browser.Interop`** holds the browser capabilities the component library's components use or
  several products share. The DOM watcher and engine sit at its root, and each capability area in a folder of its own,
  such as `Scrolling`. Until their areas replace them, behaviors, operations and component scripts sit under
  `wwwroot/scripts/behaviors/`, `operations/` and `components/`, with wrappers in the matching `Behaviors/`,
  `Operations/` and `Components/` folders. `Forma.Framework.Browser.Blazor.Server` connects it to an Interactive
  Server circuit. Its abstractions, which hold no script, are `Forma.Framework.Browser`'s: the observations of an
  element and the options and states they take and report, the options of what the browser does to an element, the
  registrations an owner's session holds, and `INativeOperations`, all in one namespace.
- **A Framework feature with scripts of its own** ships them in `Forma.Framework.{Feature}.Interop`, scripts directly
  under `wwwroot/scripts/` and wrappers at the assembly root, as `Forma.Framework.Input.Interop` serves
  `scripts/InputRouter.js` beside `InputRouter.cs`.

The interop assemblies are served side by side as `_content/forma/core`, `_content/forma/browser`,
`_content/forma/input`, `_content/forma/state-sync` and `_content/forma/culture`. A script reaches another
assembly's script by climbing to the content root, so the import survives a host path base:

| From | Import |
|------|--------|
| A behavior | `../../../core/scripts/FrameScheduler.js` |
| A product's script | `../../forma/core/scripts/FrameScheduler.js` |

**DOMQL**, the query language the DOM watcher and engine are designed to take, lives in its own repository,
[DOMQL](https://github.com/FormaUI/DOMQL). It is a JavaScript library published as the package
`formaui-net.DOMQL`, whose one bundled file a host serves as `_content/domql/domql.js`. **DOMQL.NET**, DOMQL's own
.NET host, through which the watcher and engine reach DOMQL from C#, lives in its own repository too,
[DOMQL.NET](https://github.com/FormaUI/DOMQL.NET), published as the package `formaui-net.DOMQL.NET`.
[Replacing Forma's JavaScript with DOMQL](proposals/dom-watcher-engine-implementation-plan.md#replacing-formas-javascript-with-domql) sets out what each script becomes.

**`FormaComposer` is the one component allowed external JavaScript libraries**, each to be confined to its own
`Forma.AddOns.Composer.{Capability}` package behind a plugin contract, as [the composer design](proposals/composer-design.md)
lays out.

### Stylesheets

Shared stylesheets live in `src/Blazor/Forma.Blazor/wwwroot/`:

| File | Purpose |
|------|---------|
| `forma-tokens.css` | Every design token; values only |
| `forma-reset.css` | Cross-browser normalization |
| `forma-base.css` | The opt-in look of HTML elements |
| `forma-input.css` | The one input box every field draws |
| `forma-prose.css` | The look of a document the composer authored |
| `forma-high-contrast.css` | Forma High Contrast, a theme of its own |

Component-specific rules belong in each component's isolated stylesheet.

## The Showcase

`src/Blazor/Forma.Blazor.Showcase` is the review surface. It has one interactive page per component, under
`Components/Pages/{Category}/FormaXPage.razor`, rendering every state the component can enter in all three
cultures; the data view's, the composer's and the explorer's pages sit under `Features/`. A page's strings are a
section of its category's locale pair.

A page opens with:

```razor
@page "/x-component"
@attribute [ShowcasePage("FormaX")]
@rendermode InteractiveServer
@inherits ShowcaseComponentBase
```

`ShowcaseComponentBase` gives the page its strings, `L`, read in the culture state's cultures, and renders it again
on each change of the state. A page that shows nothing interactive leaves the render mode out.

A page is structured as `<h1>` plus `<p class="description">`, then one `demo-section` with `<h2>` and `demo-box` per
scenario.

The Showcase runs a compiled binary with no hot reload:

```powershell
dotnet run --project src/Blazor/Forma.Blazor.Showcase
```

- **Stop it before a rebuild.** A running Showcase holds its `bin` DLLs open.
- **Check the rebuild reached it.** `src/Blazor/Forma.Blazor.Showcase/bin/Debug/net11.0/Forma.Blazor.dll` being newer
  than the sources is the proof.
- **`scripts/Start-Showcase.ps1` does both**, with `-Force` stopping the one already listening and `-Port` choosing
  where. It sets the address and the environment itself rather than leaving them to the launch profile, which is not
  checked in and so exists only where a project has been run from an editor.
- **It builds as a heavy run, then serves.** The build runs through `Invoke-HeavyRun`, of the tooling of the
  Dev-Workflows release the repository follows, which starts it once the machine has room, and ends before the
  Showcase starts, so a Showcase left running is part of none.

## Tests

### Where tests live

The tests sit under `tests/` in a folder for their kind, as [the verification design](proposals/verification-design.md#layout)
sets out:

| Folder | Holds |
|--------|-------|
| `tests/unit/` | Unit tests |
| `tests/bunit/` | bUnit tests |
| `tests/integration/` | Integration tests |
| `tests/smoke/` | Smoke checks |
| `tests/e2e/` | End-to-end checks |
| `tests/scripts/` | The JavaScript tests |
| `tests/support/` | The support projects |

A unit or bUnit suite sits in the group folder of the assembly it tests, `AddOns/`, `Blazor/` or `Framework/`. Three
suites sit elsewhere:

- The examples' tests sit in `tests/unit/Examples/`, since they hold the README's blocks to the examples' files.
- The analyzers' tests sit in `eng/`, beside the analyzers.
- The glyph drawing rules' tests sit beside the rules, in `scripts/cs/GlyphParserTests.cs`, a single-file test
  program the gate's task step runs.

### Test projects and their names

**Every production assembly has one test project for each kind of test it has**, named after it and the kind, as
[the verification design](proposals/verification-design.md#names) sets out:

| Kind | Project |
|------|---------|
| Unit | `X.Tests` |
| bUnit | `X.BUnit.Tests` |
| Integration | `X.Integration.Tests` |

Each mirrors the source paths, so component tests live under
`tests/bunit/Blazor/Forma.Blazor.BUnit.Tests/Components/{Category}/`, as `FormaXTests.razor` with a
`FormaXTests.razor.cs`. A component that is its own project takes suites named after it.

**Some assemblies are covered from elsewhere:**

| Assembly | Covered by | Because |
|----------|------------|-------|
| `Forma.Framework.Share` | `tests/unit/AddOns/Forma.AddOns.Share.Targets.Tests` | A contracts assembly's behavior shows only through what extends it |
| `Forma.Framework.Composer.Extensibility` | `tests/unit/Framework/Forma.Framework.Composer.Tests`, the engine implementing it | The same reason |
| `Forma.Framework.Browser` | `tests/unit/Framework/Forma.Framework.Browser.Interop.Tests`, the interop assembly implementing it | The same reason |
| `Forma.Framework.Media`, `Forma.Framework.Toolbar` | The components that use them, in `tests/bunit/Blazor/Forma.Blazor.BUnit.Tests` | |
| The locale packs | The component tests, whose bUnit context reads the packs as an application does | A pack compiles no code |
| The scripts of `Forma.Framework.Browser.Interop` and the products | The script test project | |

The wrappers of `Forma.Framework.Browser.Interop`'s kind folders are driven from the tests of the components and
features that own them.

### Test support

- **`FormaBunitContext`**, in `Forma.Tests.Support.Blazor`, is the shared test context of every bUnit suite. It
  registers localization, the Twemoji pack, `AddFormaUIServices` and, as its `Clock`, a `FakeTimeProvider` that moves
  only as a test advances it, so no wait a component starts ends in the middle of a test. That project holds what a
  component test needs and a Framework test must not pull in, bUnit and the product itself, so `Forma.Tests.Support`
  stays free of both and every test project can reference it.
- **`TextFieldDriver`**, of the package `Forma.Framework.Browser.Testing`, is how a bUnit suite types into a text
  field, as a host's tests do, so the stand-in for the edits script exists once. A suite that types references the
  package itself.
- **A fake, fixture or utility one suite uses** lives in that suite's `Support/` folder, under its `Support`
  namespace, as `Forma.Blazor.BUnit.Tests.Support`. It moves to `tests/support/Forma.Tests.Support` once a second
  suite uses it.
- **In `Forma.Tests.Support`**, the types sit in a folder mirroring the production area they serve, such as
  `Interop/`, `Culture/` and `Browser/`, with `Shared/` for what no area owns and the namespace following the folder:
  `Forma.Tests.Interop`, `Forma.Tests.Culture`, `Forma.Tests.Shared`. `FakeJSRuntime` and `FakeJSObjectReference`
  drive interop wrappers, `FakeLoggerFactory` reads what was logged, and `StubStringLocaleFactory` reads what strings
  were asked for. `Localization/Rooted/` stays there with one consumer, since its types' strings sit in that assembly
  under a root its own locale config declares, which is what the JSON localization tests read.
- **`tests/support/Forma.Tests.Support.Hosts`** holds the operations a host's lifecycle needs, which the smoke and E2E
  suites share, each keeping its own fixtures and assertions:
  - `WebHostProcess` starts a web host, published or from its build output, on a port the host chooses as it starts
    listening and reports, so no other process takes it first, waits until it answers and stops it, cleaning up after
    a start that failed.
  - `WebViewApplication` starts a Blazor Hybrid application from its publish with WebView2's DevTools open on a port
    its browser chooses and writes in its data folder, and connects to its web views. Where a WebView2 policy supplies the
    browser's arguments instead, as CI's does for the examples, it reads the port from the data folder the browser's
    command line names and clears that folder once the application stops.
  - `AndroidDevice` reads the build a run checks, installs, starts and reads an application on the Android device or
    emulator adb reaches, the one `ANDROID_SERIAL` names where it names one, and connects to its web view.
  - Each host starts through one process that keeps what the host writes, for a failure to report, and on Windows
    joins a job of the checks' process, which ends the host if that process ends first.
- **`tests/support/Forma.Tests.Support.Maui`** holds the fakes of MAUI's share sheet, file system and device that the
  suites of `Forma.Framework.Browser.Maui` share, so `Forma.Tests.Support` takes no MAUI package into the suites
  that reference it.

### Script tests

`tests/scripts` runs the `wwwroot/scripts/` modules of every assembly that ships scripts, under Vitest and
happy-dom. It reaches each assembly through an alias named for the assembly's concept, and holds that assembly's
tests in a folder of the same name, laid out as its `wwwroot/scripts/` is:

| Alias | Reaches |
|-------|---------|
| `#core/`, `#browser/`, `#input/`, `#culture/` | The interop assemblies |
| `#composer/`, `#dataview/`, `#explorer/`, `#showcase/` | The products and the Showcase |

`Determinism.test.js`, at the project's root, reads every script of the project and refuses a wait on time: a timer,
a turn, a frame or a microtask a script schedules, a promise one settles, a poll of `vi.waitFor`, `vi.waitUntil` or
`expect.poll`, and an await of nothing. A wait that has to names itself, with its reason, in a `// Waits on time:`
comment on its line or the line before it.

### The browser check

The browser check drives the components in a real browser, headless, in each runtime a Web App renders them in.

**Its projects:**

| Project | What it is |
|---------|------------|
| `tests/e2e/Forma.Blazor.Browser.Tests` | The check itself: an xUnit program the gate's browser step runs after it publishes both clients in Release, never `dotnet test` |
| `tests/e2e/Clients/Forma.Blazor.Browser.Host` | A Web App with a Server, a WebAssembly and an Auto page |
| `tests/e2e/Clients/Forma.Blazor.Browser.Host.Client` | Its client, the minimal one a host builds: the components and their WebAssembly half alone |
| `tests/e2e/Clients/Forma.Blazor.Browser.Full` | A standalone client referencing every package a client can load |
| `tests/e2e/Components/Forma.Blazor.Browser.Components.Checks` | The component checks' pages, a Razor class library |
| `tests/e2e/Components/Forma.Blazor.Browser.Components` and its client | The Web App hosting the check pages |
| `tests/e2e/Components/Forma.Blazor.Browser.WebView` | The WebView check host, a WPF application |
| `tests/e2e/Components/Forma.Blazor.Browser.Android` | The Android check host, a MAUI application for Android |

#### What a check leaves behind

A check ends what it opened, a page's context, a web view or an application, however it ends, so nothing of it runs on
into the checks after it:

- A page whose opening fails closes with its context.
- A check still running five minutes after it opened its first page or application has what it opened ended from
  outside, which fails the call it was waiting on, passes its turn in a web view on and cancels its cancellation
  token, which every wait outside Playwright observes, a turn, a shared start, a process or a host it waits on; it fails
  saying it passed its limit, beside what it was waiting on, and the run goes on.
- Each step of a check's end in a web view, WebView2's or Android's, is bounded, and a step that fails is reported
  beside the check's own failure, never in its place; the check host whose end failed starts anew for the next check.
- What the checks share for speed is checked before each use: a host whose process exited, a browser that
  disconnected, or a WebView or Android check host that stopped answering, starts anew for the next check that asks
  for it, whose output says so and what a host last wrote.
  The examples' smoke checks do the same with their Web Apps and their browser.
- A host stops once its process has exited, or once it has neither answered at its ready address nor finished a
  request, as its log says, for 30 seconds, the run's stall window, so one a busy machine slows goes on taking checks
  however long a single answer takes, and one that takes requests and finishes none is caught. A host that stopped
  takes no new check, and each check on it fails, the failure naming the host and what it last wrote; one that exited
  starts anew for the next check that asks, and one still running starts anew once the last check on it has ended,
  while the checks on the other hosts run on.

#### Download budgets

The check holds each client's compressed download, by dependency group, to the budgets in its `budgets.json`, which
a reviewed change raises when a package grows on purpose. It also records which assemblies the publish trims.

The full client is published to measure what each optional package adds, and served as a standalone app, its files
as a static host serves them. The components host is apart from the minimal client, whose download stays what a host
using no component pays.

#### Culture checks

The culture checks run against the host started in several modes:

- islands and an interactive router switching through culture addresses;
- islands switching the culture state alone, rendering every request in a named culture and, apart, in the
  invariant culture, so no check rests on the culture of the machine it runs on;
- islands persisting a switch in the culture cookie, which request localization reads back;
- islands beside a client culture each WebAssembly runtime keeps as its own, with culture capture off, the host
  handing the runtime its arrangement through an environment variable at `Blazor.start`;
- a recording router in each runtime, for the navigation checks.

They also run against the full client, served as a standalone app.

#### Component checks

**Check pages.** The checks' Razor class library holds a check page per component, with the services the checked
components need. The components host and its client render the pages, and the WebView check host renders them too.
Beside every page, the router renders a round trip a check makes through the runtime before it reads that something
didn't happen, and a reset a check in a web view's runtime makes as it opens, putting the application's theme choice back
to its default.
A page's address names the runtime:

- `server`, `webassembly`, `auto`, `webview` or `android`, which the host's `App` renders the interactive router in;
- `static`, which it renders statically.

**Interactive checks.** A test class per category, in the check's `Components/` folder, drives each component's
interactions, every call it makes to a script and every call a script makes back among them. It runs them in each
runtime, and each case asserts the runtime it ran in:

- in the Server;
- in WebAssembly;
- in Auto twice: on a first visit, which runs on the Server, and once WebAssembly has downloaded, which runs there;
- in the web view, WebView2's and Android's.

**The static check** renders every check page statically. It holds each page to show its state, raise no error, show
nothing waiting on a script and offer no enabled control whose action needs interactivity.

**The inventory** holds every component the catalog lists to a check page, and every check page to a check that runs
in every interactive runtime.

**The `Runtime` trait.** Each runtime's row of a component check carries its runtime as the `Runtime` trait. The
browser step filters on it to run the Android rows after the rest, in a run of their own, on a device whose screen
holds a check's 1280 by 720 page.

#### The WebView check host

`tests/e2e/Components/Forma.Blazor.Browser.WebView` is a WPF application whose native windows each render the
components to a web view.

- It registers through the product's WebView half, before or after the platform's registrar, as an environment
  variable says, and embeds culture routes and strings of its own.
- It renders every component's check page. Each component check opens a native window of its own at its page and
  closes it as it ends, one at a time.
- Its web views share one profile and one set of the application's choices, so before each check's page opens, what
  the application's pages stored and its theme choice are put back as it started with them, through scaffolding every
  check page renders, and the check's end takes back the routes and permissions it added.
- The browser step publishes it on Windows, the one platform WebView2 runs on. Elsewhere its checks report themselves
  skipped.
- Each of its checks starts an application of its own and drives its web views through WebView2's DevTools. They run
  alone, once every other check has run, since a whole application would compete with the timing of the checks
  beside it.

#### The Android check host

`tests/e2e/Components/Forma.Blazor.Browser.Android` is a MAUI application for Android whose one web view renders every
component's check page.

- It registers through the product's WebView half, and is listed in a solution of its own beside it, since it builds
  against the `maui-android` workload.
- The browser step builds it where `-Android` asks for it. Without it, the Android checks report themselves skipped.
  A filtered run builds it untrimmed, with no ReadyToRun images, compressed assemblies or app bundle, as a plain
  package, which takes a third of the time and changes nothing a component check reads; an unfiltered run builds it
  as it ships.
- Each component check connects to its web view afresh through the DevTools socket adb forwards and loads its page
  there, one at a time. It closes the connection as it ends, which takes back what the check added to the page.
- Each check finds the application answering, its process the one started and its web view's DevTools listing its
  page, or starts it afresh, its data cleared; so does the check after one whose end failed. Before the check's page
  loads, what the application's pages stored and its theme choice are put back as it started with them, and the
  pointer moves off the page, where the web view would keep it from the check before. The check's end takes back the
  permissions it granted.

The Android checks and the MAUI example's smoke check on Android reach the device through `AndroidDevice` in
`tests/support/Forma.Tests.Support.Hosts`.

#### The Android environment

The Android checks run in an environment the repository declares, on every machine alike, so they never depend on
whatever JDK the Android tooling finds or whichever device another project left attached.

- `.config/android.json` declares it: the Eclipse Temurin JDK the Android builds run with and the SHA-256 of its
  package for each platform, the Android SDK's packages the checks need beside the `maui-android` workload's, and the
  emulator they run on, its system image, its device profile, its screen of 1280 by 800 points and its console port,
  which names its serial.
- `scripts/Install-Android.ps1` installs it: the JDK, downloaded from Adoptium's release on GitHub and checked against
  the SHA-256 the declaration pins for the machine's platform, into the repository's ignored `.sandbox/android`,
  beside the emulator's virtual device; and whichever declared package the Android SDK lacks into that SDK, which the
  workload installs. It records what it installed, so `-Clean` removes that and nothing else, and `-Upgrade` moves an
  environment installed from an earlier declaration to the current one.
- The browser and mobile steps build the Android projects with its JDK, boot its emulator where it isn't running, and
  run the Android checks on that emulator alone. An emulator a run boots is stopped once the run ends, passed or
  failed, since one left running holds a core of the machine however idle it stands; one the run found running is
  left running. CI installs it through the same script before its Android jobs boot the emulator.

### Example hosts and smoke checks

`examples/` at the repository's root holds the example hosts:

- a Web App and its client for each culture arrangement;
- an application for each Blazor Hybrid host: WPF, Windows Forms and MAUI on Windows.

Each is set up as the library's README sets a host up, behind build files of its own, so the examples reference
Forma's packages and take nothing from the repository's build. They are listed in a solution of their own,
`examples/Forma.Examples.slnx`, which restores once the browser or mobile step has packed the packages.

**The examples restore into a packages folder of their own**, `artifacts/r`, which their build properties name over
a machine's `NUGET_PACKAGES`, so the machine's package cache never holds what the repository packed. Its name is one
letter, since a package's longest file lies 163 characters below it, and where Windows' long paths aren't enabled
MSBuild finds no file past 259 characters, skipping a package's build file there as missing; a checkout too deep for
that, as a worktree under `.sandbox/worktrees` can be, fails the browser and mobile steps once the examples have
restored, naming the path. The browser step packs the solution at the version the root properties file declares,
clears that version from the examples' packages folder, publishes the examples and drives them. On Windows, where
every example publishes, it lints their solution's locale files once they have published, as the locale lint below
sets out.

**Each Blazor Hybrid example keeps its settings**, the reader's culture among them, in `culture.txt` in the user's
application data, or in the folder `FORMA_EXAMPLE_SETTINGS` names, which the smoke and browser checks set to a folder
of each check's own, so no check, and no run sharing the machine, reads what another saved.

**The smoke checks** start each example and use it once:

- `tests/smoke/Forma.Examples.Smoke.Tests` is an xUnit program the browser step runs before the browser check. Each
  Web App's page turns a page of the library's pagination in its Server island and its WebAssembly island. Each
  Blazor Hybrid application loads the library's stylesheets from its published assets and turns a page in its web
  view.
- `tests/smoke/Forma.Examples.Maui.Smoke.Tests` drives the MAUI example on Android, run by the mobile step. Its checks run
  one at a time, since they share the one device and each starts and stops the example on it.

**`tests/unit/Examples/Forma.Examples.Tests`** holds each README block tagged with an example's file to that file.

### The locale file format checks

**`tests/integration/Framework/Forma.LocaleFileFormats.Integration.Tests` holds the guarantee the localization
design gives a format Forma doesn't ship:** a developer declares a format of locale files in a package of their own,
and an application the package reaches finds, registers, embeds and reads it, with no line of the application naming
the format's type. The suite is an xUnit program the browser step runs after the examples' smoke checks, from the
packages it packed for the examples, never `dotnet test`.

**Its `Fixtures/` folder is that developer's repository.** It has build files, a NuGet configuration and package
versions of its own, takes Forma's packages from the folder the browser step packs them into, at the versions the step
packed them at, a package a release carries forward from nuget.org, and references no Forma project; it reads only the
platform's package versions from the repository, as the examples do. It holds:

- a format package, `Contoso.Localization.Lines`, and a second claiming the same files, `Fabrikam.Localization.Lines`;
- a library whose locale files are in that format, `Contoso.Widgets`;
- applications taking the format directly, through the library, beside the JSON format, in a WebAssembly client and in
  a Blazor Hybrid application;
- an application excluding the format package's build assets, which takes no format from it, and one referencing both
  format packages, whose build fails.

**Each run packs the fixture's packages afresh** into `artifacts/browser/formats`, where the fixture builds, and
clears them and each Forma package at the version the browser step packed it at from the examples' packages folder, so
no package restored before stands in for one just packed. The fixture's packages are prereleases, since a package depending on a prerelease of Forma's must be
one.

### Known failures

What the code does today is a plain check. A requirement it doesn't meet yet is a known failure, carrying the `Kind`
trait `KnownFailure`. A known failure passes while the requirement fails and fails once it is met, so the change that
meets it makes it a plain check.

## Build and verification

### The gate

**`build.ps1` at the root runs the gate**, so a person and a machine run the same checks:

| Command | Runs |
|---------|------|
| `./build.ps1` | The full gate |
| `./build.ps1 Fast` | The fast gate |
| `./build.ps1 DotNet`, `Scripts` or `Browser` | That part of the gate |
| `./build.ps1 -Clean` | Deletes build output and the runs' temporary folders, alone or before a run |

The gate covers every command below but the last. It also builds the task programs written in C#, which no other
step reaches, and checks each task script's shape. The build holds the code to the code style, warnings failing
it, so the format check reads only what no compiler reports, each tracked C# file's whitespace, line endings,
final newline and charset, without compiling:

```powershell
dotnet build Forma.slnx
dotnet test Forma.slnx --no-build
dotnet format whitespace . --folder --verify-no-changes --exclude <what git ignores>
dotnet tool restore
dotnet locali --path Forma.slnx --severity warning
npm test --prefix tests/scripts
npm test --prefix tests/scripts -- --sequence.shuffle.tests --sequence.seed=<the commit's first eight hex digits>
./scripts/build/browser.ps1
dotnet run --project src/Blazor/Forma.Blazor.Showcase
```

[The verification design](proposals/verification-design.md#gates) sets out which gates a change runs before its commit, and
what it leaves to the full runs in CI.

**The browser step builds its checks and hosts once.** It builds the browser checks, the examples' smoke checks,
the locale file format checks and the host and the components host they start in one build, through a solution
filter of the run's own, and the listing, the publishes and the runs read that build. A filtered run,
`browser.ps1 -Filter`, starts the host and the components host from that build, each serving the libraries' static
files from where the build left them, and publishes only what the checks it selects read as published files:

- the full client for the culture checks, which serve it as files;
- every host into emptied folders for a download check, which counts a client's files;
- the example hosts where it selects a smoke check, a locale file format check or a check that opens an example,
  which it packs the solution for;
- the WebView check host for a check in the web view.

`Runtime=server` in the filter narrows the checks to one runtime. An unfiltered run, which the gate makes, publishes
every host from that build.

**The fast gate** builds the solution and every task program, so a change that breaks the Showcase, a check host or
a task program fails it, and runs the unit and bUnit suites from that build, through a solution filter it writes under
`artifacts/fast/`. It also runs the script tests, in their order alone, and the task programs' tests, for feedback
within minutes. The examples and the locale file format checks, which build from the packed packages, stay with the
browser check.

**The documents check is Dev-Workflows'.** The gate's `documents` step, in the fast gate too, runs the documents check
of the Dev-Workflows release the repository follows, which `.claude/dev-workflows.json` names, out of its checkout in
the machine's Dev-Workflows home, `~/.dev-workflows/<tag>`. It reads the repository's Markdown documents that git
doesn't ignore, past the sandbox, the build output and the installed packages:

- every relative link and anchor they give resolves, through `Test-DocumentLink`;
- every Mermaid diagram they hold parses, through `Test-DocumentDiagram`, by Mermaid's own parser, which Node.js 20.19
  or later runs, installed into `.sandbox/tools` the first time.

A machine without that checkout fails the step, naming the command that makes it, and so does every script that runs
a heavy run through its tooling: `linux.ps1`, `loop.ps1`, `Start-Showcase.ps1`,
`Invoke-SecurityScan.ps1` and `Test-PackageValidation.ps1`. In CI each workflow's `documents` job runs the release's
`actions/documents` on the same documents, and a CI machine's gate leaves the step to that job.

**The full gate runs every check the machine can.** On Windows that includes WebView2's checks. Where the Android
environment is installed as `.config/android.json` declares it and the `maui-android` workload is installed, it
includes the components in Android's web view and the MAUI example's smoke check on Android, through the steps
`browser.ps1 -Android` and `mobile.ps1 -Platform Android` run. It names each platform check the machine can't run,
with the reason and the command that makes it run, before its first step and again in its summary.

**The full gate shuffles the script tests.** Once they pass in the order each file declares them, its `shuffle` step
runs them again with each file's tests shuffled on a seed taken from the commit, its first eight hexadecimal digits, so
the same commit runs the same order and each new one tries another. The step names the seed and the
`test.ps1 Scripts -Shuffle -Seed` command that replays it, and a tree with no commit, such as an export, takes a seed
the runner picks and reports.

**On Windows, the browser step also drives the Blazor Hybrid example hosts.** It publishes them and drives them
through WebView2, closing a native window as its close button does. The MAUI one builds against the `maui-windows`
workload, which a Windows machine installs once, from an elevated shell, with `dotnet workload install maui-windows`,
and which CI's Windows run installs itself. The step stops at once, naming the command, where the workload is
missing.

**The gate reports its progress.** The test step shows each test project as it finishes, with how many have finished
and the time left against the run before, and closes with the totals and the failing tests by name. The browser and
mobile steps name each phase as they start it and show each check as it finishes, with how many of the run's have
finished, a failed one with its message and stack, and once the checks have run they list each that failed. Every
step's heading gives the time it took the last time it passed, kept under `artifacts/build/`.

**Every run records its progress for a watcher.** The gate and each build script write a feed of their own under
`artifacts/progress/`, keeping the twenty runs started last: the steps planned, each step and phase as it starts and
ends, the test projects as they finish, each browser or mobile check as it starts and finishes, by class and runtime,
and what the checks' process spent beside its checks, its own start, each browser's launch and each host's start, which
it writes among the runner's messages as a `forma-timing` line. `scripts/Watch-Build.ps1` shows the feeds as a page.

**Every build starts build processes of its own.** `Directory.Build.rsp` at the root turns MSBuild's node reuse off
for every project or solution built from the command line in the repository, by the gate or by hand, and that keeps
the build off MSBuild's server too, so its processes end with it. A task program, a single file the `dotnet` command
builds in its own process, reads no response file and has no static web assets. A server or a worker node kept from an
earlier build holds each project under the path as that build spelled it, and a build spelling the drive letter in the
other case lists a JS initializer twice and stops in its compression.

**The Showcase stays a check made by hand**, started through `scripts/Start-Showcase.ps1`, since it never exits.

### CI

| Workflow | Runs | When |
|----------|------|------|
| `fast.yml` | The fast gate, on Linux, and the documents check | A pull request into `dev` from a fork, and a run dispatched by hand; a push runs nothing, its landing having run the change's affected set first |
| `full.yml` | The full gate on Linux and on Windows, through the checks of `checks.yml`, which it calls with the commit it checks, and the nightly run with `dev`'s own `checks.yml`; and once the nightly run passes, or a run dispatched with `tip` asks, a tip build of the solution's packages and the theme's MAUI part at `X.Y.Z-0.tip.YYYYMMDD.N`, published to the organization's GitHub feed alone | A push to the SDK taker's `integration/sdk-` branch, to a long-term line's `release/` branch and to `candidate`; nightly on `dev`, the checks only where `dev` moved to a commit no run settled and the dependency check every night; and a run dispatched by hand for the reason it gives, which can repeat the shares and the examples' checks and narrow the shares by a filter |
| `checks.yml` | The full gate's checks, every one on every run: each platform's gate with its browser check beside it, one job building it and publishing its hosts, six shares of its checks on Windows and three on Linux run on that build side by side, the components' early runs in two more on Linux, and one job packing the solution and running the examples' checks and the locale file format checks; the MAUI example's build and smoke check on Android, and the components in Android's web view in two shares, each on an emulator of 1280 by 800 points; every package checked for known vulnerabilities; a report naming what failed in the run's summary, which files each failing check as an issue on the nightly run alone; and the documents check. Every run decides each package's version in a job of its own, packs the theme's MAUI part beside the examples' pack, and writes the release manifest; on a push to `candidate` or to a `release/` branch, it keeps the packages and the gate's record, which the release check reads | Called by `full.yml`, never by an event of its own |
| `canary.yml` | The full gate on Linux against the newest preview SDK in place of the pinned one, then the list of packages with newer versions, as a report alone | Every Monday at 06:00 UTC, and a run dispatched by hand |

**Every run that checks a commit runs every job.** A push to `candidate` packs the release's packages beside its
checks. The nightly run resolves `dev` to one commit, and Dev-Workflows' `actions/schedule-plan` decides whether a run
settled it, so a night `dev` didn't move runs the dependency check alone. Each workflow's last job, `Gate`, gives its
one status: every job it ran passed.

**`dev-workflows.json` at the root names the Dev-Workflows jobs the repository takes,** which run in the
maintainer's automation through Dev-Workflows' GitHub App, and how its packages are released and published, in
[the format Dev-Workflows sets](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md#a-projects-dev-workflowsjson):

- **The CI watcher** reads the repository's recent CI runs every six hours and reports a failed run, or a scheduled
  workflow overdue, in an issue labeled `ci-watch`. The file names the scheduled workflows with their periods,
  `full.yml` nightly and `canary.yml` weekly.
- **The SDK taker** moves the SDK `global.json` pins to each new patch of its band through an integration branch, and
  lands it on `dev` once that branch's full run passes. It takes no setting, so the file names it with `{}`.
- **`release`** gives the values `release.yml` is rendered from, and **`publishing`** the destinations a release
  publishes to, nuget.org and the organization's GitHub feed.

The MAUI example's Apple builds, for iOS and Mac Catalyst, need a Mac whose Xcode is the one their workloads name,
which no hosted Mac carries yet.

### Narrower loops

Beside the build's module, `scripts/build/` holds one lowercase script for each part of the gate, so a run that only
needs one project's tests doesn't wait for the whole gate:

| Script | Does |
|--------|------|
| `compile.ps1` | Builds the solution, without tests or the format check, and builds nothing where the build on disk is the solution's build of what the working tree holds, which passed |
| `test.ps1` | Runs the tests: the solution's, the script tests, or both |
| `format.ps1` | Verifies formatting |
| `tasks.ps1` | Builds the task programs written in C# |
| `browser.ps1` | Builds the browser checks and their hosts once and drives them in a browser; `-Visible` in a window a person can watch, and `-Android` on the Android check host's web view too, on the Android environment's emulator |
| `loop.ps1` | Reruns the browser checks `-Filter` selects against the components host it keeps running between runs, building only what changed since its last build; `-Stop` stops the host |
| `affected.ps1` | Lists the .NET test projects and the browser checks a change set reaches since `-Base`, `dev` by default, each with why, and the packages whose files it can change, and `-Run` runs those test projects, checks those packages' files, then runs the checks through the loop with their early runs |
| `select.ps1` | Prints the items of the check map's Reached check that the paths `-Path` gives reach, as the map's select command: the gate's steps beyond the fast gate, the test projects, the packages and the browser checks a change reaches, on this machine and in the Linux tier |
| `reached.ps1` | Runs the Reached check's items `-Selection` names, every one of them whichever fails, or every item where none is named |
| `mobile.ps1` | Builds the MAUI example host from the packed packages for `-Platform` `Android`, `iOS` or `MacCatalyst`, and drives the Android build on the Android environment's emulator, where the environment is installed |
| `linux.ps1` | Runs the browser checks, a test project or the fast gate on Linux, in a container, from the working tree as it stands |
| `clean.ps1` | Deletes build output and the runs' temporary folders |

`mobile.ps1` reaches what no other step does: each platform needs its MAUI workload, and Apple's need a Mac. CI's full
workflow runs it on Linux for Android.

**`test.ps1` narrows and repeats a .NET run, and shuffles a script run:**

| Parameter | Does |
|-----------|------|
| `-Target` | Chooses the tests: `DotNet`, `Scripts`, or both |
| `-Project` | Runs the test projects it names, rather than spelling each out as a path, several through a solution filter written to `artifacts/test/` |
| `-Filter` | Narrows which tests run, as `dotnet test` takes it; a filter that runs no test fails the run |
| `-NoBuild` | Runs against the output already on disk; a run without it takes that output anyway where it's the solution's build of what the working tree holds, which passed |
| `-Times` | Repeats the run, continuing past a failure, so a test failing sometimes shows as a rate |
| `-LoadWith` | Runs other test projects over and over beside it, to load the machine |
| `-Shuffle` | Runs each script test file's tests in a shuffled order, on a seed the runner reports, so a test that passes only after the one before it fails |
| `-Seed` | Orders a shuffled run by the seed it names, such as one a shuffled run reported |

**`browser.ps1` narrows and repeats the browser check the same way.** Each run writes its results to
`artifacts/browser/results`, and the step ends by listing each check that failed, with how many of the runs that
ran it failed it:

| Parameter | Does |
|-----------|------|
| `-Filter` | Narrows the examples' smoke checks, the locale file format checks and the browser checks, as `dotnet test` takes a filter; a filter that selects no check is refused before anything is published |
| `-Times` | Repeats the checks on the hosts the run built or published once, continuing past a failure |
| `-LoadWith` | Runs test projects over and over beside the checks, from the output already on disk, to load the machine |
| `-Publish` | Builds the checks and publishes every host an unfiltered run publishes, side by side, archives them with what a share reads beside them in `artifacts/browser/shared-build.tar`, and runs nothing: the build a split run's shares run on |
| `-Shard` | Runs one share of the checks, as `2/5`, on the build and the publishes on disk, unpacking the archive first where it's handed over, building and publishing nothing; each share takes whole classes of checks, the largest first, to the share holding the fewest, and the shares together run every check but the ones opening an example. With `-Early`, the early runs count among the checks a share takes; with `-Android`, a share builds as a filtered run does and runs its share of the Android checks alone |
| `-Examples` | Packs the solution, publishes the example hosts from it, lints their locales on Windows, and runs the examples' smoke checks, the locale file format checks and the checks of the example hosts |


**`loop.ps1` keeps what a rerun would start again.** It keeps a build of the browser checks, of the components host and
of the host the culture checks start, and the components host itself running from a copy of its build, on a port of its
own. Each run reads from Git what changed since its last build and builds the checks first where a change reaches
them, their project alone, unrestored and without its references, where a check alone changed; it lists the checks the
filter selects, reads off the checks' sources which hosts they open, and builds a host a change reached only where a
check selected opens it, leaving the other waiting until a run needs it. A build compiles a file only where it's newer
than what it built, so the loop first gives the current time to each changed file dated before the build on disk, its
last or a later Release build's, such as one a copy put back with its source's time. Like the checks' project alone, the hosts build
in one build process, since a parallel build compiles the localization's build tasks and evaluates the projects again in
each of its processes, unless the build restores, as the first does, which builds every project in parallel. It starts
the components host again where its
build changed or it stopped answering, and runs the checks against it; the checks start everything else as in any run,
the browsers among them. Each run, from its build to its checks' end, is a heavy run through the tooling of the
Dev-Workflows release the repository follows, which starts once the machine has room, and the host it keeps between
runs is part of none. The host stops itself once it has answered nothing for half an hour, and `loop.ps1 -Stop` or a
clean stops it at once. A filter selecting a web view's or an Android device's row, or a check that reads a published
host, the full client or the examples, is refused, since `browser.ps1` runs those. The loop writes its state, its copy
of the host and its results under `artifacts/loop/`, and takes `-Early`, `-Visible` and `-Times` as `browser.ps1` does.

**`affected.ps1` computes a change set's test projects and browser checks.** It reads the files the change set changed
since its common ancestor with the base, the working tree's among them, and follows each to what it reaches. A .NET
test project, one referencing the test SDK, is reached by a change inside a project it's built from, directly or through
another, and by a change at or under a path from the repository's root that the code of a test finding the repository's
folder through `RepositoryFolder` names, in a string literal or in the literals `Path.Combine` takes one after another;
a change to what the build reads reaches every test project. It lists each with why and the `test.ps1 DotNet -Project`
command that runs them, and `-Run` runs them first; a change reaching every test project runs none of them here, since
the fast gate and the landing's affected set run them. Each browser check is reached as follows. A file of the
product reaches the types it changes: a component by its markup, code, stylesheet or script, a type by the code
declaring it, and a script by the code naming its file, an interop wrapper's among it; each type reaches every type
whose code names it, and a service reaches the code naming an interface it implements, outward; a check page or a
host's code naming a type reached reaches the checks opening that page or host. A check's own file reaches its checks,
a check page the checks opening it, and a file declaring no type the types of its folder, or every check opening a
host built from its project where its folder holds none; the root build properties file changed in its version alone,
and `eng/package-files.txt`, reach the checks opening the example hosts; a support project, a file the root build files
import or one such an import reads beside it, and any other build file outside the projects reach every check, and the
documents, the workflows, the script
tests, the build's own scripts and the task scripts none, but for a file a check reads, naming each segment of its
path in a string literal, as the inventory reads the component catalog, which reaches that check.
What each check opens is read off the checks' sources, member by member: the hosts its members reach and the pages its
string literals name, a theory's data among them. It lists each check with the chain that reached it, then the filter
selecting them all, and names the checks the loop doesn't serve, and the web view's rows of the checks that have them,
with the `browser.ps1` command that runs them. A change set whose checks hold more than 50 facts and theories, or that
reaches every check, is told that the landing's affected set runs them, and `-Run` runs none of them.
It also names each package of the solution's whose files the change set can change: one whose project file, or a
properties or targets file in its folder, changed; whose project gained, lost or renamed any other file but code that
compiles; or whose files in `eng/package-files.txt` changed. `-Run` packs each such package alone, with no package
validation, into `artifacts/browser/affected-packages/`, and compares its files with the list once the test projects pass
and before any browser check runs.

**The check map, `.config/checks.json`, gives the landing what `affected.ps1` computes.** Dev-Workflows'
`Complete-Landing` reads it and runs a change's affected set in its snapshot before `dev` moves, and
`Get-AffectedSet` lists that set. Its Fast check, the fast gate, runs always. Its Reached check runs what the change
reaches of the rest of the gate: `select.ps1` selects the items from the paths the change holds, the format check, the
locale lint, the task scripts' contract with the build's own cases and the shuffled script tests where the change
touches what each reads, and the test projects, the packages and the browser checks `affected.ps1` names, on this
machine and in the Linux tier, every item where the change reaches every test project and every check; and
`reached.ps1` runs them in that order, up to the first that fails, the browser checks with the components' early runs,
in the Linux tier but for the web view collection's. Its checks for Android, for iOS and Mac Catalyst, and for the
examples and packages run in CI alone, and the landing names each one the change reaches.

**`linux.ps1` runs the Linux tier,** which [the verification design](proposals/verification-design.md#the-linux-tier) sets out,
in Docker. It runs the Windows run's own script in a container of `mcr.microsoft.com/playwright/dotnet` at the tag of
the checks' Playwright package, four cores and 16 GB, once the machine has room, and it takes one of three runs:

| Parameter | Does |
|-----------|------|
| `-Browser` | Runs the browser checks, as `browser.ps1` does, with Google Chrome installed in the container; `-Filter`, `-Early` and `-Times` shape them as they shape `browser.ps1`'s |
| `-Project` | Runs one test project, named as `test.ps1 -Project` names it; `-Filter` narrows its tests |
| `-Fast` | Runs the fast gate, as `build.ps1 Fast` does |

The SDK `global.json` pins is installed into the volume `forma-linux-dotnet-<tag>` the first time, over the image's
own .NET, and NuGet's packages are kept in `forma-linux-nuget`. The working tree is copied in as git lists it, what it
tracks or would track and nothing it ignores, and synced into the copy the volume `forma-linux-build-<hash>`, named for
where the working tree stands, keeps with the build output beside it: a file changed is copied, a file the tree no
longer holds is deleted, and the build output is left alone, so the build is incremental. The volume also keeps the
user's data folder, where Linux builds the task programs, and, for the fast gate's script tests, the Node the fast
workflow sets up, installed the first time. A fast run mounts the checkout of the Dev-Workflows release the repository
follows, read-only, for the documents check. The run's progress is copied
into the run's feed as it goes, and the browser checks' results are copied to `artifacts/browser/results`. The
container is removed however the run ends, and the volumes and the image are kept. As a run starts, it removes the
build volume of each working tree git no longer lists, and the .NET volume and the image of each Playwright tag no
listed working tree names; a volume or an image a container still uses stays, with a warning.

**Each script is a wrapper.** What an action does lives in `scripts/build/Forma.Build.psm1`, so the gate and a single
action can't disagree about what a build is.

### How the build is tested

**Every action understands `-WhatIf`.** That lets `scripts/build/build.tests.ps1` assert what each script does by
running it without doing it, since a step that quietly ran nothing would otherwise look exactly like a step that
passed.

**Steps whose bodies can be wrong also run for real there**, against folders made for the purpose, since a step whose
body is wrong describes itself perfectly. Cleaning and the progress feed are among them.

**The gate's tooling step** reads every script in `scripts/` for the shape one keeps there, and exercises those it can
run without a side effect, through `scripts/Test-TaskScript.ps1`. It then runs `scripts/build/build.tests.ps1`. A
script added and covered by nothing fails there, so it is covered, or it belongs under `.sandbox/` as nobody's to
maintain.

### Package contents

The browser step compares each package's files with the list `eng/package-files.txt` keeps of them, and fails on a
file missing or unlisted, so a package gains or loses a file only by a change to that list. It writes what it found to
`artifacts/browser/package-files.txt`, in the list's form.

### Analyzers and the locale lint

- **Warnings are errors.** `TreatWarningsAsErrors` is on for `src` and `tests` alike. The `.editorconfig` severity
  table decides what the compiler reports, and the root file and the per-project files beneath it, such as
  `src/Blazor/Forma.Blazor/.editorconfig`, differ deliberately.
- **Components can't read or set the ambient culture, or read the machine's clock.** A component project imports
  `eng/ComponentAnalyzers.targets`, which bans the members that read or set the ambient culture, and those that read the
  machine's clock or stopwatch, through `eng/BannedSymbols.Components.txt`. A component that reaches for
  `CultureInfo.CurrentCulture` or `DateTime.Today` fails the build, with the culture state or `TimeProvider` member to
  use instead.
- **bUnit tests can't wait on the clock.** A bUnit test project imports `eng/BUnitTestAnalyzers.targets`, which bans
  bUnit's `WaitForState` and `WaitForAssertion`, and the support project's waits that record themselves, through
  `eng/BannedSymbols.BUnitTests.txt`. A test asserts what its render, an action it awaits or a release through
  `ReleaseAsync` drew.
- **Browser checks can't wait on time.** The browser check and the examples' smoke checks import
  `eng/BrowserCheckAnalyzers.targets`, which bans `Task.Delay`, `Thread.Sleep`, `WaitForTimeoutAsync` and the deadline
  an expectation's options carry, through `eng/BannedSymbols.BrowserChecks.txt`. A check waits for a state the page
  shows, and its expectations wait the one deadline the run sets. The limit a check runs within keeps its wait, in a
  file `tests/.editorconfig` excepts. The list bans Playwright's own navigations, its waits for a load or an address
  and its wait for a function too, whose deadline is fixed, so a check navigates through `PageNavigations` and waits
  for a state in the page through `PageStates`, each for as long as the page goes on progressing.
- **Browser checks can't act on a control before it answers.** The same list bans Playwright's own focus and press,
  which wait for no state of the element, so a check focuses a control or presses a key on it through
  `ComponentChecks.FocusWhenEnabledAsync` and `PressWhenEnabledAsync`, which wait for it to stand enabled, as a control
  whose keys a script answers stands once that script has attached, or through `FocusDisabledAsync` and
  `PressDisabledAsync` for one disabled with a reason, which stays in reach and refuses the key. The file holding them,
  `ComponentChecks.Keys.cs`, is the other file `tests/.editorconfig` excepts.
- **WebAssembly libraries keep their types once trimmed.** Every library a WebAssembly client loads builds with
  Forma's own analyzers in `eng/Forma.Analyzers`, tested by `eng/Forma.Analyzers.Tests` and shipped in no package.
  Their rules keep each type that crosses the interop boundary serializable once trimmed. Their generator keeps every
  annotated type's members with its library, since the trimmer applies an annotation only where code asks a value
  typed as that type for its type.
- **The locale lint** restores `locali`, pinned in `.config/dotnet-tools.json`, and runs it over the solution, so a
  machine without it fetches the pinned version rather than skipping the step.
- **The examples' locale lint** runs `locali` over `examples/Forma.Examples.slnx` in a run of its own, since a run
  given a solution reads the files of the projects it loads alone. The examples restore only once their packages
  are packed, so the browser step makes the run, after it has published every example. It runs on Windows alone,
  where the Blazor Hybrid examples publish, and elsewhere the gate names it among the checks the machine couldn't
  run. It reads `examples/.locali.json`, the linting configuration nearest the examples' solution, which allows the
  locale files each example's build embeds.

No project sets `GenerateDocumentationFile`. A throwaway build lists the undocumented public members:

```powershell
dotnet build Forma.slnx -p:GenerateDocumentationFile=true --no-incremental -v:q -nologo |
    Select-String CS1591
```

### Scripts

**Whether the build runs a script decides what it is.** A script the gate would run belongs to the build. One that
fetches artwork, generates a checked-in asset or drives a browser against a running Showcase is a task script.

**Build scripts.** The build is entered through `build.ps1` at the root, with its module and its wrapper scripts under
`scripts/build/`. A build script is named for its action in lowercase, `compile.ps1` and `test.ps1`, because it is a
command someone types rather than a cmdlet they discover. The functions inside the module take `Verb-Noun` with an
approved verb, as PowerShell requires of anything a module exports.

**Task scripts.** Everything else in `scripts/` is a task script: PowerShell 7, cross-platform, named
`Verb-Noun.ps1`, such as `Get-TwemojiPack.ps1`, `Build-GlyphPack.ps1` and `Update-PluralRules.ps1`. `BrandMarks.psm1`
beside them is the module the brand-artwork scripts share.

**`Update-CheckIssue.ps1`** is the full run's report, which CI runs: it reads every run's results and, on the nightly
run alone, files each failing check as an issue, as [the verification design](proposals/verification-design.md#branches-and-releases)
sets out. `-Event` names the event that started the run, and any but the nightly run's, `schedule`, names what failed
and files nothing; either way the report says which it did and why, in its output and in the Markdown file `-Summary`
names, the run's summary in CI. `-WhatIf` describes what it would file without reading or changing an issue.

**`Test-Dependencies.ps1`** checks every NuGet package the solution restores, transitive ones included, and every npm
package of the script tests against the advisories as they stand when it runs, failing on any vulnerability and naming
each package, its version, the advisory and its severity. The full gate runs it on every run, the nightly one among
them, as [the security design](proposals/security-design.md#dependencies) sets out. `-NuGetReport` and `-NpmReport` read a report
already written in place of listing the packages.

**`Test-PackageValidation.ps1`** proves with real packs each behavior of the SDK's package validation that Forma's packs
rest on, as [Branches and releases](#branches-and-releases) sets out:

- a break fails, a suppressed one passes, one beside a suppressed one still fails, and an obsolete suppression fails;
- a pack given a new baseline, over the same build output, validates against it;
- the comparison pack and a package that declares it has no baseline pass, a pack with neither fails, and a pack with
  validation off passes;
- a baseline that can't be found fails, and a package passes against its version in the latest release;
- the theme's MAUI part, packed for each platform alone and, on Windows, for both, passes against the latest release,
  and a one-platform pack still fails a break in the target it builds.

It makes the breaks with a package of its own, written into the temporary folder, so they don't depend on what the
repository's packages break. It's a heavy run, which starts once the machine has room. It needs the `maui-android`
workload, and on Windows `maui-windows` too, and reads the latest release through `gh`. The full gate's package validation job runs it on every
run, on Windows.

**`Invoke-SecurityScan.ps1`** scans the running Showcase with OWASP ZAP, as
[the security design](proposals/security-design.md#a-scan-of-the-running-showcase) sets out. It's a check made by hand, which
needs Docker and runs for hours:

- It starts the Showcase through `Start-Showcase.ps1`, on port 5080 unless `-Port` names another, and runs ZAP's
  automation plan `zap/ScanShowcase.yaml` against it in a container of ZAP's official image, pinned by version and
  digest.
- It keeps under `artifacts/security/` ZAP's report in HTML and JSON, ZAP's own log, the server errors ZAP's recorder
  `zap/ServerErrorRecorder.js` noted as they came, every address ZAP reached, the addresses the Showcase's home page
  links to, and the Showcase's log and error output.
- It fails on an alert of Low risk or above, a response of 500 or above, or an error the Showcase logged, unless the
  design explains its kind, and on a page the home page links to that ZAP didn't reach. `-Results` judges a run already
  kept in place of scanning.

**`Watch-Build.ps1`** serves a page that shows the build's runs as they go, from the feeds every run records, and
opens it in the browser:

- It lists the runs started last, in the repository and in each worktree under `.sandbox/worktrees/`, and follows the
  newest as it starts.
- It shows the run's steps against the time each took last, the phase a step is in, the test projects as they
  finish, and the browser checks: each suite's progress and the time it has left at its rate, the checks running now
  and how long each has run, the failures with their messages, and every check by component and runtime.
- It serves the page in `scripts/watch/` on the loopback address alone, on port 5199 unless `-Port` names another,
  until Ctrl+C; `-NoBrowser` serves it without opening it, and a watcher already on the port is opened rather than
  started again.

**`Stop-MsBuild.ps1` and `Stop-DotNet.ps1`** are for a build that fails to copy a file nothing appears to be using.
MSBuild keeps its workers alive between builds, and they hold what they last built.

- `Stop-MsBuild.ps1` stops those workers. `Stop-DotNet.ps1` goes further and stops whatever is running out of the
  repository too.
- Both ask for the supported shutdown before stopping anything.
- `Stop-MsBuild.ps1` never reaches the language server an editor runs for C#. `Stop-DotNet.ps1` reaches it only under
  `-All`, which stops every other .NET process on the machine too.

**C# programs.** Work a script can't do in PowerShell without writing C# through it, browser automation and glyph
geometry so far, is a file-based C# program under `scripts/cs/` that the script runs: `Test-ComponentScale.ps1` runs
`cs/CheckComponentScale.cs`.

- **A check built around a tool of its own** keeps everything for that tool in a folder named for it, its program
  included, beside the script that runs it: `Test-ScreenReaderSpeech.ps1` runs `nvda/CheckScreenReaderSpeech.cs`,
  with the speech recorder NVDA loads from the same folder.
- **A program is named for what it does**, in PascalCase without the hyphen a cmdlet name carries, since it is a file
  rather than a command. The script that runs it keeps the approved verb.
- **A program declares the packages it needs in its own header**, which is why central package management stops at
  `scripts/` rather than reaching into it.
- **A program that is an entry point opens with a shebang**, and the gate builds each one, since nothing else
  compiles them.
- **A file included into a program rather than run** takes a plain noun for a name, as `GlyphParser.cs` does. Logic
  in a program that is worth testing moves into such a file, which the program includes and a test program beside it
  includes too. The test program is named for what it tests with `Tests` after it, as `GlyphParserTests.cs` is, and
  the gate's task step runs it once it has built it.

**Task programs build outside the repository**, in the SDK's own place in the system temp directory, and every edit
and rename leaves the folder before it behind there. `clean.ps1 -All` sweeps those too. It checks that a folder holds
nothing but what the SDK put there rather than trusting its name, and it reaches past this repository to anything
else run from a single file on the machine.

## Branches and releases

Work lands on `dev`, and a release moves `main` to a tested candidate's exact commit, as
[the verification design](proposals/verification-design.md#branches-and-releases) sets out after
[Dev-Workflows' rules](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md).

**Each package ships at the version of the release that last changed it,** as
[Individual package versions](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md#individual-package-versions)
sets out. The root properties file holds the product version, which a commit on `dev` sets before the candidate's
final run. A release publishes each package that changed at that version, and carries every other one forward at the
version of the release that published it. Its release manifest lists each package's version.

**Every pack validates each package against the package's own previous version,** where that version is a release
candidate or a stable release, through the file `Write-PackageBaselineFile` writes:

- **A release's pack** reads each package's previous version from the versions job's decisions, as the examples job
  of every full run packs, the integration run's included.
- **Every other pack of Forma's own,** in CI or on a machine, reads it from the latest release at or below the product
  version, which is the product version's own once it's released: the examples job's other runs, the MAUI part's job
  where its pass decided nothing, the mobile job, the full workflow's tip build, and the browser, mobile and Linux
  checks' packs on a machine. The Linux tier's host writes the file, which its container reads. A break the validator
  finds therefore fails the first pack that carries it.
- **A package with no such version declares in the file that it has none,** one new since that release among them,
  and so does one a release carries forward, which its pack rebuilds at the version it's carried at. A baseline at a
  release candidate or later whose GitHub release holds no release manifest is refused.
- **`Directory.Build.targets` fails a pack that names no baseline and declares none,** unless it's the comparison
  pass's, so a missing baseline never passes as none. The stamp it touches is among validation's inputs, so each pack
  validates again, against the baseline it was given.
- **A pack of the theme's MAUI part for one platform** validates the target it builds, and leaves the baseline's
  target for the other platform out, as its project names it.
- **A consumer's pack of Forma's source,** which only builds packages to build against, turns validation off with
  `-p:EnablePackageValidation=false`, and so needs no baseline. It publishes nothing, and every pack Forma makes
  validates.
- **`scripts/Test-PackageValidation.ps1` proves the validator's behaviors these rest on** with real packs, and the
  full gate's package validation job runs it on every run, so another .NET SDK that changes one fails there.

Until `1.0.0`, a release may break the contract wherever a better design calls for it, as
[the decision record](decisions.md#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it) sets out,
and a deliberate break passes validation this way:

1. **The change generates its package's suppressions,** packing the package against the latest release, as every pack
   does:

   ```powershell
   Import-Module ./scripts/build/Forma.Build.psd1
   $baselines = Write-LatestPackageBaselineFile -Context (Initialize-BuildContext)
   dotnet pack <project> -c Release $baselines -p:ApiCompatGenerateSuppressionFile=true
   ```

   `Write-LatestPackageBaselineFile` reads each package's previous version from the latest release's release manifest
   on its GitHub release, through `gh`, answering the `-p:FormaPackageBaselines=<file>` the pack takes. The file sets
   each version for its package alone: a global `-p:PackageValidationBaselineVersion` reaches every project the package
   references, whose restore then fails for a baseline version it never had.
2. **It commits the project's `CompatibilitySuppressions.xml`** with the change and the changelog line that says how
   to migrate, so the break is reviewed with both. Any break the file doesn't name still fails the pack.
3. **The first change landed after the release that carries the break removes the file,** since that release is then
   the baseline, and an unnecessary suppression fails the pack.

A pack without a baseline, the comparison pass's or one for a package that declares it has none, permits unnecessary
suppressions, since it compares nothing and a break's suppressions answer nothing there. A pack against a baseline
fails on one.

The validator doesn't find every break, such as an interface member losing its default implementation, or a change of
behavior, so the changelog and the change's review are the record of what breaks.

A release takes these steps:

1. **`candidate` fast-forwards to the candidate**, whose push runs the full workflow. Its versions job decides each
   package's version through Dev-Workflows' `actions/comparison-pass`, against the latest release's release manifest.
   Its Linux examples job then keeps the packages the release publishes, which the browser step packed at those
   versions, built the examples from and checked. Beside it, a Windows job packs the theme's MAUI part, which targets
   each platform it reaches, for Android and Windows, deciding its version from the versions job's decisions. The
   examples' Windows run, which packs none of the release's packages, runs beside them.
   The packages job installs the complete set, every package the release manifest lists at its version, into a
   consumer of its own for Windows, the one platform every package has an asset for, through `Test-PackageSet`, and
   checks what it resolved through Dev-Workflows' `Test-PackageResolution -Complete`. The run keeps the packages as the
   artifact `packages`, with the release manifest `actions/release-manifest` writes beside them, and the gate's record, which
   `actions/gate-record` writes: the commit checked, the version it declares, and each file's name and SHA-256 digest.
2. **Each known consumer that uses what the candidate changes pre-tests it from the candidate's feed.** The feed is
   filled in the main checkout's `.sandbox` from the `packages` artifact of the candidate's full run, through
   Dev-Workflows' `New-CandidateFeed`, which adds each package the release carries forward, taken from the GitHub
   release that published it and checked by its digests. A consumer upgrades to the feed in a snapshot worktree of its
   own, through `Update-ProductRelease -Feed`, as
   [Individual package versions](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md#individual-package-versions)
   sets out:

   ```powershell
   gh run download <run> --repo FormaUI/Forma --name packages --dir .sandbox/gate/<version>
   New-CandidateFeed -Repository FormaUI/Forma -Version <version> -Packages .sandbox/gate/<version> -Path .sandbox/feed/<version>
   ```

3. **The maintainer's release command moves `main` and tags the candidate.** Dev-Workflows'
   [`commands/New-Release.ps1`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.11/README.md#the-release-command),
   run from a checkout of the Dev-Workflows release Forma follows, holds the release to the rules and to the gate's
   record, signs the annotated tag `vX.Y.Z` on the candidate's exact commit, and pushes `main` and the tag in one atomic
   push.
4. **The tag starts `release.yml`,** Dev-Workflows' release workflow rendered from `dev-workflows.json`'s `release`
   by the install command. Its publishing jobs run in the GitHub environment `release`, whose deployment rules
   admit only `main` and tags `v*`. Its release check holds the tag to the gate's record and the
   release manifest, and each carried-forward package to its copy at every destination. It attaches the candidate's
   packages and the release manifest to the tag's GitHub release with their digests, then publishes the packages the
   release publishes, each after the packages it depends on, to every destination `dev-workflows.json`'s
   `publishing` lists: nuget.org through its trusted publishing, and the organization's GitHub feed.

A publication that stops partway runs again for the same tag and publishes what the destinations lack, so a tag marks
exactly the commit its packages were built from. A destination `publishing` lists later is filled with a released
version's packages by the workflow's fill job, dispatched by hand on the default branch.

## The sandbox

What a checkout keeps that the repository doesn't lives under `.sandbox/`, ignored in its entirety. One ignored root
takes the place of a rule per directory, so something new that is nobody else's business needs no rule at all, and
nothing kept there can be staged by accident.

**A person's own work** lives there: the benchmarks, the spikes, and a document written for a piece of work rather
than for the repository itself.

**The environments the checks install** live there too: in `.sandbox/android/`, the Android environment
`Install-Android.ps1` installs, and in `.sandbox/screen-reader/`, what the screen reader check installs. Removing a
checkout removes them with it.

**A run's temporary folders live in `.sandbox/tmp/`**, never in the system's temp directory, so what the build, the
tests and the task scripts make for a run stays inside the repository. A run removes the folders it made when it ends,
and `clean.ps1` removes whatever is left, from a run stopped partway or one that kept its folder to be looked at. A
folder a test builds projects in writes build files of its own, which MSBuild reads before the repository's, so a
project built there builds as it would outside the repository.

## Origins

Every component derives from the legacy admin application, which sits outside the workspace in a repository of its
own:

| What | Where |
|------|-------|
| Admin design system | `App_Themes/Cms/css-3.6.5.css`, `fa-3.6.5.css`, `global-3.6.5.css`, `responsive-3.6.5.css` |
| Page markup | `admin/*.aspx` and `admin/pops/*.aspx` |
| Behavior and rendering helpers | Matching `*.aspx.cs` files |
| Replaced jQuery widgets | `admin/Client/{toggle,date,cp,modal,Tabs,jcrop,minibar}` |

The legacy admin's boxy gradient toggle becoming a token-driven iOS-style `FormaToggleSwitch` is the intended level of
fidelity: the real states, vocabulary, edge cases and required behavior survive; the visuals are Forma's.

## Consumers

The current consumers are the admin application Forma first served and a sports news site, brought in by project
reference or local NuGet. Each consumer's own documentation lists the subset it requires and tracks its status.
