# Forma Static Rendering Implementation Plan

The plan for building what [the static rendering design](static-rendering-design.md) states, and the record of what
has landed. The probes come first, since several of the design's choices rest on their answers. Each phase names the
steps of [the DOM watcher and engine's plan](dom-watcher-engine-implementation-plan.md) it depends on, and its effort:
S up to 2 hours, M 2 to 6, L 6 to 16, XL over 16, of implementation and tests.

## Status

The maintainer approved the design and this plan on December 27, 2026, with each question decided as its
recommendation stood. Phase 0 has landed, and its answers stand under [the probes](#0-the-probes). P4 refuted D2 as
written, and P9 refuted D1 for the popover, and the maintainer decided both again the same day, as D1 and D2 now
state. Phases 1 to 14 wait for the maintainer's word while Forma takes fixes alone, as
[the decision](../decisions.md#static-renderings-phases-wait-with-every-new-feature-while-forma-takes-fixes-alone)
holds, and P11 still runs before phase 7.

## Probes

Each probe is a small page in the components host or a script test, run on the platforms it names, whose answer
settles a choice before the phase that rests on it starts.

| # | Question | Runs in | Settles |
| --- | --- | --- | --- |
| P1 | Does the first interactive render replace the prerendered elements of an interactive root, on the Server, under WebAssembly and on both of Auto's runtimes? Does an attribute a script wrote, a listener it holds and text the reader typed survive it? | Chromium and WebKit | Whether adoption takes a declared handle in place or by key alone; whether a field's prerendered text is lost today |
| P2 | Does `enhancedload` fire after each streamed update, and after an enhanced form post's response? | Chromium and WebKit | Whether the attacher needs a hook on streamed updates |
| P3 | Does an enhanced update's merge keep a field's live `value` the reader edited, remove an attribute a script wrote, and keep a popover the browser opened, or a modal dialog, open on an element it keeps? | Chromium and WebKit | The script-owned attribute rule, and what the attacher writes again after an update |
| P4 | Does a named form rendered through a `SectionContent` into a `SectionOutlet` at the body's end, inside a `FormMappingScope` named by the component's `Id`, receive its post, and does `[SupplyParameterFromForm]` bind inside it? Does a submit button associated by its `form` attribute post it, through enhanced form handling too? | Chromium | Whether the command form's outlet works, decision D2 |
| P5 | In a post to a page that holds both a host's `EditForm` and a component's command form, which handler runs, and in what order against the host's bound model? | Chromium | Whether a command inside a host's form can post through the host's form instead |
| P6 | Does the framework's form mapping bind an `IParsable<T>` type, `DateTimeOffset` in a time zone's companion field, `ComposerDocument` and `IBrowserFile`, from a static post? | A host test | The composite fields' posts and the file pickers' |
| P7 | What does a static page weigh, and how long until its first paint, with a menu of 10, 100 and 1,000 items drawn while closed? | Chromium | Decision D3 |
| P8 | Can an interactive owner hide and show a popover the browser opened through `popovertarget`, on the same element, with the router's scope taking over? | Chromium and WebKit | The popover's adoption in place |
| P9 | Which of popover with `popovertarget` on a manual popover, invoker commands, CSS anchor positioning, `closedby`, `hidden="until-found"`, `content-visibility` and `::details-content` does each supported engine ship, by Baseline's status and by a run in Firefox, Chromium and WebKit? | Lookup, then a check page in each engine | The browser rule's first list, decision D1 |
| P10 | Does Playwright's Firefox run the components host's static pages on this machine and on CI's runners? | Firefox | Whether the static rows can take Firefox |
| P11 | Does a section of each component's own, named by its `Id`, which an outlet draws through one `SectionOutlet` for each name a registry of the request's scope holds, render every component's command form, one a streamed update brings among them? | Chromium | The command form's outlet, decision D2 |

## Phases

| Phase | Work | Depends on | Effort |
| --- | --- | --- | --- |
| 0 | The probes, P1 to P10 ✅ | Nothing | M |
| 1 | The supported browsers rule; the attacher; readiness; the static early run and the scripts-off pass | P2, P3, P9, P10 | L |
| 2 | Presentation behaviors, one script in every mode | Phase 1 | XL |
| 3 | The address convention | Nothing | L |
| 4 | Lists a static render draws | Nothing | M |
| 5 | Scopes from markup and the static popover contract | Phase 1; engine step 6 for adoption | L |
| 6 | Menus on the static popover | Phase 5; engine step 7 for adoption | L |
| 7 | The form-post convention | P4, P5, P11 | L |
| 8 | Dialogs and the command palette | Phases 5 and 7; engine step 10 for adoption | M |
| 9 | Composite fields and pickers | Phases 1 and 7, P6 | XL |
| 10 | Adoption at interactive start | P1, P8; engine steps 6, 7 and 10 | L |
| 11 | Ranking in the browser | Nothing | L |
| 12 | The explorer's static browsing | Phases 3 and 6 | XL |
| 13 | The composer's document on a static post | P6 | S |

Phases 2, 3 and 4 run beside phase 1's later parts, since they touch different components. Phases 5 to 8 land the
static path first, with each popover and dialog taking the state its parameters give as the page turns interactive,
and phase 10 adds adoption as the engine's steps land. Altogether about 160 to 240 hours, phases 2 and 9 about 40 each.

### 0. The probes

The probes P1 to P10 above, each as a page or a test the later phases keep as a check where it proves a contract. Each
stays as a check of what the platform does: the browser checks' `Probes/` folder holds P1 to P5 and P7 to P10, and
the integration tests of `Forma.Blazor` hold P6. A phase that changes what a probe observes changes its check with it.
The answers:

- **P1 ✅** The first interactive render replaces the prerendered elements in every runtime and both engines, on the
  Server, under WebAssembly and on both of Auto's runtimes. A script's attribute, its listener and the text the reader
  typed are lost with them. Adoption takes the element by key, and a prerendered field loses the reader's text today.
  A `<script>` a `MarkupString` renders runs again after the interactive render inserts it, which the sanitizer's step
  weighs.
- **P2 ✅** `enhancedload` fires once for each streamed update, after an enhanced navigation's first response and after
  an enhanced form post. A render just before a stream completes repeats its update, which attaching once covers. The
  attacher needs no hook of its own.
- **P3 ✅** An enhanced update's merge, in both engines:
  - sets a field's `value` back to what the server rendered, even where the server's value didn't change, so the
    reader's typing is lost on any enhanced update;
  - removes an attribute a script wrote;
  - keeps a popover the browser opened through `popovertarget` open;
  - removes a modal dialog's `open`, while the dialog still matches `:modal`.

  The attacher writes its state again after each update, and the dialog's behavior repairs a dialog the merge
  reached, unless `data-permanent`, which no probe tried, keeps it out of the merge.
- **P4 ✅** A named form in a `FormMappingScope` named by the component's `Id` receives its post, and
  `[SupplyParameterFromForm]` binds inside it. Its content takes a cascade from where it stands, and a button names
  it through its `form` attribute, under enhanced form handling too. Several components' `SectionContent` into one
  `SectionOutlet` renders only the last one's, which refutes D2 as written. A section for each component, named by
  its `Id`, with an outlet rendering one `SectionOutlet` for each name a scoped registry holds, needs a probe of its
  own for a component that appears in a streamed update. No probe placed the outlet in `App.razor`.
- **P5 ✅** A command form's post leaves the host's `EditForm` model unbound, so the reader's unsaved input in the
  host's form is lost. The host's submit runs the host's handler alone. A post through the host's form binds every
  unnamed `[SupplyParameterFromForm(Name = "command")]`, so a command's binder names its form. Initialization runs
  first and the handlers last, and the binders' order varies.
- **P6 ✅** In a request rendered in `de-DE`:
  - a `DateRange`, an `IParsable<T>`, binds, and its parser's refusal is reported at the model's path, `Model`,
    rather than the field's, which phase 9 checks;
  - a `DateTimeOffset` binds with its offset, and a `datetime-local` value, which has none, takes the server's, so a
    field in a time zone posts its offset;
  - a `ComposerDocument` binds through its constructors, its attachments untried;
  - an `IBrowserFile`, and a list of them, bind from a multipart post.
- **P7 ✅** Each item a closed menu draws adds about 159 bytes to the page, so 1,000 make a page of 181 KB from one of
  22 KB, gzip adding 22.7 KB to what it sends and Brotli 14.6 KB. The first paint moved 12 to 24 ms at the median, within
  the noise of a machine at 80 to 100% of its processor. That isn't negligible, so D3 stands: a popover draws its
  content while closed only where the render isn't interactive.
- **P8 ✅** A popover open in the prerender isn't kept, since the interactive render replaces its element. On the
  Server the owner takes over after a press. Under WebAssembly the owner's state and `popovertarget` fall out of step,
  so the interactive render drops `popovertarget`, or the owner follows the popover's `toggle` event.
- **P9 ✅** Baseline lists the popover, with `popovertarget`, as Newly Available since January 27, 2025, Widely
  Available about July 27, 2027, which refutes D1's rule for it. Widely Available today: the dialog, `:has()`,
  container queries and the `form` attribute. Newly Available: invoker commands, anchor positioning, `closedby`,
  `content-visibility` and `::details-content`. Not in Baseline: `hidden="until-found"`, the customizable select and
  interest invokers. Every engine Playwright runs offers each probed feature, ahead of the browsers readers have, as
  WebKit 27.2 offers `closedby` before Safari, so the rule's list comes from Baseline's data, never from a run.
- **P10 ✅** Playwright's Firefox runs every check page's static sweep, on this machine and on CI's Linux and Windows
  runners.

### 1. The attacher

- **The supported browsers rule,** written into the verification design's support section, with the list P9 gives.
- **The attacher,** a service in the browser interop assembly: its table, its scan, its lazy loads, its disposal of
  what left, its deference to an owner, its description for checks, and the root's mark once it has attached.
- **`ShareMenu.js`, `Stepper.js` and `Tooltip.js` as entries in its table,** the initializer importing the attacher
  and the tooltip alone.
- **Each product's initializer defines its behaviors' names,** the data view's, the charts' and the map's.
- **The sanitizer removes every `data-forma-` attribute** from a document it cleans, so content a reader wrote can't
  declare a behavior. A test proves it.
- **The static check's new rules:** a `form` attribute naming a form in the document, no nested form dropped, a
  declaration naming a behavior in the table.
- **The scripts-off pass** of every check page, and **the static early run**, holding the attacher's loads.
- Gate: the attacher's script tests; the static sweep in both passes, on Chromium, WebKit and, where P10 allows,
  Firefox; the share menu, the stepper and the tooltip unchanged in every runtime.

### 2. Presentation behaviors

Each converts one component's browser-local state to one script in every mode, declared statically and established
through the engine interactively, its state written as attributes the component no longer renders:

| Component | Behavior | Effort |
| --- | --- | --- |
| `FormaStepper` | The compact fit, the C# measuring retired | S |
| `FormaFreezePane` and every strip | Scroll state, arrows, snapping, fades, the current item in view | M |
| `FormaCheckBox` | Indeterminate | S |
| `FormaTextArea` | The count, through `CharacterCount.js` | S |
| `FormaSlider` | The reading and the value text, from the unit and the format .NET renders | S to M |
| `FormaPasswordBox`, `FormaEyeButton` | Reveal | S |
| `FormaSearchBox` | Clear | S |
| `FormaColorPicker` | The well, the alpha and the swatch kept in step with the hex field | M |
| `FormaBarChart`, `FormaLineChart`, `FormaWorldMap` | The range control's readout and announcement | M |
| `FormaFileViewer` | Zoom | S |
| `FormaImagePicker` | Previews | M |
| `FormaToastContainer` | The top layer, announcement, duration and dismissal | M |
| `FormaVideoPlayer` | The facade's frame swapped in | S |
| `FormaDataGrid` | Column priority fit | M |
| `FormaTabs` | Selection, arrows, panels shown by `aria-selected` | M |

Gate per component: its checks in every runtime and the static row; crossings counted before and after, as the
engine's quality bar requires, each conversion removing the round trips its state made on the Server.

### 3. The address convention

- The data view's address options become the shape every addressing component takes, and an address builder writes
  "this state with one change".
- `FormaPagination` writes its steps as links and its typed page as a GET form, given an address.
- `FormaDataView`, `FormaDataGrid`, `FormaDataViewSwitch`, `FormaDataViewFooter`: paging, sorting and views as links.
- `FormaFileViewer`: its siblings as links, given their addresses.
- `FormaSearchBox`: the GET pattern documented and checked.
- Gate: each component's static row follows its links; the interactive runtimes navigate in place.

### 4. Lists a static render draws

`FormaVirtualize` draws every item it holds statically, a provider its first window; the data view draws its page and
its status. The data view tells its readers about its views in its parameters' pass, since a static render runs no
`OnAfterRenderAsync` and its switch draws no views today. Gate: a static data view of each layout shows every item its
page holds and a switch listing its views; a prerendered one virtualizes once interactive.

### 5. Scopes from markup and the static popover

- A declared behavior registers its scope on the router from its options, its keys held until it registers.
- `FormaPageHead` renders the host's input policy and remapped bindings for the router to read as it installs.
- `FormaPopover` draws its content while closed where its render isn't interactive, its trigger opening it through
  `popovertarget`, its declaration attaching placement, dismissal and focus return.
- Gate: the popover's checks in the static row and the scripts-off pass; the input router's script tests unchanged.

### 6. Menus

`FormaDropDownMenu` with roving focus and type-ahead from markup; `FormaLanguagePicker`, `FormaOverflowMenu`, the
breadcrumb's children and the toolbar's menus on it; `FormaShareMenu` folded onto one tree in every mode, its static
sheet removed; `FormaDataSortMenu`'s sorts as links. Gate: each menu's static row opens, moves by keys, follows a link
and closes on Escape and a press away, in Chromium and WebKit.

### 7. The form-post convention

The command form the design sets out, where D2 places it, and its first consumers: `FormaToolbar` and its strips,
menu items, `FormaLanguagePicker`, `FormaShareMenu`'s actions, `FormaEmojiPicker`'s choice, `FormaBreadcrumb`'s items
with no address, `FormaSelectionToolbar`'s commands. A submit button with a click handler stays enabled statically.
`FormaThemePicker`'s own forms, which post to the theme switch's address, render into the outlet too, their buttons
naming them by their `form` attribute, so a picker placed inside a host's form posts its choice rather than nesting a
form the browser drops. Gate: each consumer's static row posts and renders its callback's result; a theme picker inside
a host's form switches the theme; a component with no `Id` keeps its commands unavailable; a prerender posts nothing.

### 8. Dialogs and the command palette

`FormaDialog` opens through its declared behavior, closes through its form and the browser, and posts its
confirmation; `FormaCommandPalette` opens by its trigger and its declared shortcut, and follows its `Url` commands.
The palette's ranking waits for phase 11.

### 9. Composite fields and pickers

`FormaDateRangePicker` with two native fields joined into the interval; `FormaDateTimePicker`'s fixed offset;
`FormaMultiSelect`'s checkboxes in a popover; `FormaFilePicker` and `FormaImagePicker` posting in a multipart form,
given a `name`; `FormaSortableList`'s order posted; `FormaSplitter` sizing a named target; `FormaDataTree`'s rendered
children folded; `FormaWorldMap`'s country outlined. Each takes the hidden-input rule for the value its script changes.

### 10. Adoption

Built with the engine's steps 6, 7 and 10: an owner establishing a behavior names its key, and the engine takes the
declaration's state once. Its first consumers are the popover's open state, the dialog's, the tab selected, the strip's
scroll offset, a field's prerendered text through the transfer's predecessor, and the tree's open nodes. Gate: the
design's hand-over check on the Server, under WebAssembly and on both of Auto's runtimes.

### 11. Ranking in the browser

As D5 decides, the ranking `FormaCommandPalette`, `FormaComboBox` and `FormaMultiSelect` share becomes one script
in every mode, over the normalized keys .NET renders into each option, with the C# ranking removed.

### 12. The explorer's static browsing

A location segment in the explorer's address, and links throughout its address bar, breadcrumb, sidebar and views; its
search as a GET form; files opened as links to a viewer. Every change to the catalog stays interactive.

### 13. The composer's document on a static post

A read-only composer, and each editor on it, posts its document unchanged in a hidden input, so a form that renders
one and posts keeps it. Static editing stays out of scope, as D11 decides.

## Decisions

The maintainer decided each question on December 27, 2026, as its recommendation stood, as
[the decision](../decisions.md#the-static-rendering-design-and-its-plan-are-approved-each-question-as-its-recommendation-stood)
records. Where a decision names a probe, the probe's answer settles its condition, and a probe that refutes a decision
takes it back to the maintainer before its phase starts.

- **D1. The browsers Forma supports** follow the design's rule: Baseline Widely Available for what a capability rests
  on, a newer feature only adding to a script path, and Firefox added to the static rows. Baseline Newly Available
  was turned down. It would let a dialog open with no script through invoker commands today, at the cost of readers
  on a Safari older than 26.2, which an iPhone's update cycle keeps in use for years. P9 showed Baseline lists the
  popover with `popovertarget` as Newly Available, and the maintainer made it the rule's one named exception until
  Baseline lists it as Widely Available, about July 27, 2027, as
  [the decision](../decisions.md#the-popover-is-the-browser-rules-one-named-exception-until-its-widely-available)
  records: every static menu and popover rests on it, every engine Forma checks ships it, and a browser lacking it
  shows a popover's content in place.
- **D2. A component's command form stands in a form outlet** the host places once at the end of the body, its
  controls naming it by their `form` attribute. A toolbar or a menu inside a host's form is common, and the two
  alternatives, each posting component wrapping itself in its own form and refusing a place inside another, and
  commands posting the host's own form, break there or need the host's code. The outlet costs every static host one
  line in its layout; the static check, and a `Warning` the server logs for a request whose page rendered a command
  form and no outlet, name a page that lacks it. P4 showed one section outlet renders only the last content sent to
  it, so each component's form renders into a section of its own, named by its `Id`, which the outlet draws through
  one section outlet for each name a registry of the request's scope holds, as
  [the decision](../decisions.md#a-command-form-renders-into-a-section-of-its-own-which-the-form-outlet-draws)
  records. P11 proves it before phase 7. A command's post leaves a host's form around it unposted, as P5 showed, which
  is recorded as a known limit of a static page.
- **D3. A popover draws its content while closed only where the render isn't interactive,** keeping the interactive
  draw-while-open the popover design chose for large menus, unless P7 shows the cost negligible at 1,000 items, in
  which case it draws it in every mode, for one markup.
- **D4. Script-owned states move from classes to attributes,** the stepper's, the freeze pane's and the tabs', as one
  break listed in the changelog, since a class Blazor renders and a script writes has two owners.
- **D5. Query ranking moves to one script in every mode,** in phase 11, over keys .NET normalizes in the reader's
  culture, so a static palette and combo box filter and the Server loses a round trip per keystroke.
- **D6. A static list draws** every item of a virtualizer's `Items`, a provider's first window, and a data view's page
  with its status, with no new setting; a host bounds a large set by paging it.
- **D7. Native date, time and number fields stay the static form,** as the foundations' render modes already say,
  with the browser's culture recorded as a known limit of a static page; a script calendar or parser would repeat
  .NET's.
- **D8. What posts** is the design's rule: a semantic callback whose argument round-trips as text, never one carrying
  a browser event's arguments, and a submit button enabled statically whatever its click handler.
- **D9. A toast doesn't survive a post-redirect-get;** a toast a post's render raises shows in that response. A
  carrier across the redirect, such as a short-lived cookie, makes a page unshareable from a cache, as the theme
  design weighs, and waits for a host that needs it.
- **D10. The host's input policy reaches a static page through the page head,** so a host's remapped keys hold on
  every page; its own routes stay interactive.
- **D11. The rich text editor isn't edited statically.** Its editing runs its .NET half and its plugins; phase 13
  keeps its document on a post.
- **D12. The explorer's static browsing is in scope,** last, since it is XL and a public site browsing a catalog
  read-only is a real use.
- **D13. A component needs its host's `Id` to post or be adopted,** since nothing else is stable across two requests
  or two renders; a component without one renders as it does today.
