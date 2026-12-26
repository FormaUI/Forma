# Forma Static Rendering Implementation Plan

The plan for building what [the static rendering design](static-rendering-design.md) states, and the record of what
has landed. The probes come first, since several of the design's choices rest on their answers. Each phase names the
steps of [the DOM watcher and engine's plan](../accepted/dom-watcher-engine-implementation-plan.md) it depends on, and its effort:
S up to 2 hours, M 2 to 6, L 6 to 16, XL over 16, of implementation and tests.

## Status

Nothing has landed. The probes are next.

## Probes

Each probe is a small page in the components host or a script test, run on the platforms it names, whose answer
settles a choice before the phase that rests on it starts.

| # | Question | Runs in | Settles |
| --- | --- | --- | --- |
| P1 | Does the first interactive render replace the prerendered elements of an interactive root, on the Server, under WebAssembly and on both of Auto's runtimes? Does an attribute a script wrote, a listener it holds and text the reader typed survive it? | Chromium and WebKit | Whether adoption takes a declared handle in place or by key alone; whether a field's prerendered text is lost today |
| P2 | Does `enhancedload` fire after each streamed update, and after an enhanced form post's response? | Chromium and WebKit | Whether the attacher needs a hook on streamed updates |
| P3 | Does an enhanced update's merge keep a field's live `value` the reader edited, remove an attribute a script wrote, and keep a popover the browser opened, or a modal dialog, open on an element it keeps? | Chromium and WebKit | The script-owned attribute rule, and what the attacher writes again after an update |
| P4 | Does a named form rendered through a `SectionContent` into a `SectionOutlet` at the body's end, inside a `FormMappingScope` named by the component's `Id`, receive its post, and does `[SupplyParameterFromForm]` bind inside it? Does a submit button associated by its `form` attribute post it, through enhanced form handling too? | Chromium | Where the command form stands, decision D2 |
| P5 | In a post to a page that holds both a host's `EditForm` and a component's command form, which handler runs, and in what order against the host's bound model? | Chromium | Whether a command inside a host's form can post through the host's form instead |
| P6 | Does the framework's form mapping bind an `IParsable<T>` type, `DateTimeOffset` in a time zone's companion field, `ComposerDocument` and `IBrowserFile`, from a static post? | A host test | The composite fields' posts and the file pickers' |
| P7 | What does a static page weigh, and how long until its first paint, with a menu of 10, 100 and 1,000 items drawn while closed? | Chromium | Decision D3 |
| P8 | Can an interactive owner hide and show a popover the browser opened through `popovertarget`, on the same element, with the router's scope taking over? | Chromium and WebKit | The popover's adoption in place |
| P9 | Which of popover with `popovertarget` on a manual popover, invoker commands, CSS anchor positioning, `closedby`, `hidden="until-found"`, `content-visibility` and `::details-content` does each supported engine ship, by Baseline's status and by a run in Firefox, Chromium and WebKit? | Lookup, then a check page in each engine | The browser rule's first list, decision D1 |
| P10 | Does Playwright's Firefox run the components host's static pages on this machine and on CI's runners? | Firefox | Whether the static rows can take Firefox |

## Phases

| Phase | Work | Depends on | Effort |
| --- | --- | --- | --- |
| 0 | The probes, P1 to P10 | Nothing | M |
| 1 | The supported browsers rule; the attacher; readiness; the static early run and the scripts-off pass | P2, P3, P9, P10 | L |
| 2 | Presentation behaviors, one script in every mode | Phase 1 | XL |
| 3 | The address convention | Nothing | L |
| 4 | Lists a static render draws | Nothing | M |
| 5 | Scopes from markup and the static popover contract | Phase 1; engine step 6 for adoption | L |
| 6 | Menus on the static popover | Phase 5; engine step 7 for adoption | L |
| 7 | The form-post convention | P4, P5, D2 | L |
| 8 | Dialogs and the command palette | Phases 5 and 7; engine step 10 for adoption | M |
| 9 | Composite fields and pickers | Phases 1 and 7, P6 | XL |
| 10 | Adoption at interactive start | P1, P8; engine steps 6, 7 and 10 | L |
| 11 | Ranking in the browser | D5 | L |
| 12 | The explorer's static browsing | Phases 3 and 6 | XL |
| 13 | The composer's document on a static post | P6 | S |

Phases 2, 3 and 4 run beside phase 1's later parts, since they touch different components. Phases 5 to 8 land the
static path first, with each popover and dialog taking the state its parameters give as the page turns interactive,
and phase 10 adds adoption as the engine's steps land. Altogether about 160 to 240 hours, phases 2 and 9 about 40 each.

### 0. The probes

The ten probes above, each as a page or a test the later phases keep as a check where it proves a contract.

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

Where D5 takes it: the ranking `FormaCommandPalette`, `FormaComboBox` and `FormaMultiSelect` share becomes one script
in every mode, over the normalized keys .NET renders into each option, with the C# ranking removed.

### 12. The explorer's static browsing

A location segment in the explorer's address, and links throughout its address bar, breadcrumb, sidebar and views; its
search as a GET form; files opened as links to a viewer. Every change to the catalog stays interactive.

### 13. The composer's document on a static post

A read-only composer, and each editor on it, posts its document unchanged in a hidden input, so a form that renders
one and posts keeps it. Static editing stays out of scope, as D11 recommends.

## Open questions

Each is the maintainer's to decide; each comes with a recommendation.

- **D1. Which browsers does Forma support?** Recommendation: the design's rule, Baseline Widely Available for what a
  capability rests on, a newer feature only adding to a script path, and Firefox added to the static rows. The
  alternative, Baseline Newly Available, lets a dialog open with no script through invoker commands today, at the cost
  of readers on a Safari older than 26.2, which an iPhone's update cycle keeps in use for years.
- **D2. Where does a component's command form stand?** Options: a form outlet the host places once at the end of the
  body, which every component's form renders into, its controls naming it by their `form` attribute; or each posting
  component wrapping itself in its own form, as the theme picker does, and refusing a place inside another form; or
  commands posting the host's own form. Recommendation: the outlet, since a toolbar or a menu inside a host's form is
  common and the other two break or need the host's code there. It costs every static host one line in its layout;
  the static check, and a `Warning` the server logs for a request whose page rendered a command form and no outlet,
  name a page that lacks it. P4 settles whether it works.
- **D3. Does a popover draw its content while closed in every mode, or only where the render isn't interactive?**
  Recommendation: only where the render isn't interactive, keeping the interactive draw-while-open the popover design
  chose for large menus, unless P7 shows the cost negligible at 1,000 items, in which case every mode, for one markup.
- **D4. Do script-owned states move from classes to attributes?** Recommendation: yes, the stepper's, the freeze
  pane's and the tabs', as one break listed in the changelog, since a class Blazor renders and a script writes has two
  owners.
- **D5. Does query ranking move to one script in every mode?** Recommendation: yes, in phase 11, over keys .NET
  normalizes in the reader's culture, so a static palette and combo box filter and the Server loses a round trip per
  keystroke. Without it, a static palette lists its commands unfiltered and the combo box keeps its native select.
- **D6. How much does a static list draw?** Recommendation: every item of a virtualizer's `Items`, a provider's first
  window, and a data view's page with its status, with no new setting; a host bounds a large set by paging it.
- **D7. Do native date, time and number fields stay the static form?** Recommendation: yes, as the foundations' render
  modes already say, with the browser's culture recorded as a known limit of a static page; a script calendar or
  parser would repeat .NET's.
- **D8. Which callbacks post?** Recommendation: the design's rule, a semantic callback whose argument round-trips as
  text, never one carrying a browser event's arguments, and a submit button enabled statically whatever its click
  handler.
- **D9. Does a toast survive a post-redirect-get?** Recommendation: not yet; a toast a post's render raises shows in
  that response. A carrier across the redirect, such as a short-lived cookie, makes a page unshareable from a cache,
  as the theme design weighs, and waits for a host that needs it.
- **D10. Does the host's input policy reach a static page through the page head?** Recommendation: yes, so a host's
  remapped keys hold on every page; its own routes stay interactive.
- **D11. Can the rich text editor be edited statically?** Recommendation: no, for now. Its editing runs its .NET half
  and its plugins; phase 13 keeps its document on a post.
- **D12. Is the explorer's static browsing in scope?** Recommendation: yes, last, since it is XL and a public site
  browsing a catalog read-only is a real use.
- **D13. Does a component need its host's `Id` to post or be adopted?** Recommendation: yes, since nothing else is
  stable across two requests or two renders; a component without one renders as it does today.
