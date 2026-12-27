# Forma Static Rendering Design

## Scope

How Forma serves a page the server renders statically: no circuit, no WebAssembly runtime, only the HTML, the CSS, the
browser's scripts and the requests the page makes. Authoritative for the capability levels, the state owners, declared
behaviors and the attacher, adoption at interactive start, scopes from markup, the static popover contract,
script-owned attributes, the form-post and address conventions, script delivery, the browsers Forma supports, and how
each is verified. The [implementation plan](static-rendering-implementation-plan.md) holds the phases, the probes and
the decisions its questions took.

## Purpose

A host builds a public site with Forma and serves it statically. Every component on it does what its markup, the
browser and a request can do, and says plainly what it can't. The same mechanisms make the interactive modes faster,
since work the browser can finish never crosses to .NET.

> What can a component do on a page with no .NET runtime, who owns each piece of its state, and what changes when the
> page turns interactive?

## Decision summary

- **Four capability levels.** Each capability a component offers takes the lowest level that serves it in every
  mode: native, script, request, interactive. A component can offer capabilities at several levels.
- **One owner for each piece of state at a time.** The browser's own element, a script's presentation, the address, a
  posted form or the application. Ownership passes at most once, from the page to .NET, as the page turns interactive,
  and never back.
- **Declared behaviors.** A component that needs a script on a page with no runtime declares the behavior in its
  markup. One script for the document, the attacher, finds the declarations, loads each behavior's module on first use
  and disposes what left the page.
- **One implementation for every mode.** A declared behavior is the same module an interactive owner establishes
  through the DOM engine. No behavior exists once in C# and again in JavaScript.
- **Adoption.** An interactive owner takes the declared behavior's state, keyed by the host's `Id` or a field's
  `name`, once, as it establishes its own.
- **Unavailable until ready.** A control a script carries renders unavailable and becomes ready once its behavior has
  attached. With scripts off it stays unavailable, so it never looks ready and does nothing.
- **Static and prerendered renders differ.** A static render takes requests for what the application owns. A
  prerender takes no request of its own, since the page is about to turn interactive.
- **The address holds view state, in every mode.** A page, a sort, a view, a search or a location a host addresses
  lives in the address's query, read as the component's parameters are set and written as links.
- **Semantic callbacks post.** A callback whose argument round-trips as text, such as a toolbar's command, is raised
  in the render of the post that carries it. A callback carrying a browser event's arguments stays interactive.
- **Baseline Widely Available.** A capability rests on a native feature only once Baseline lists it as widely
  available, the popover its one named exception until then. A newer feature may add to a capability its script
  carries, never carry it alone.
- **No new modes or variants.** A component adapts to the render it is in. No consumer-facing setting chooses a static
  form, and no static variant of a component exists.

## The model

### Capability levels

| Level | Provides | Owner of the state it changes |
| --- | --- | --- |
| Native | HTML and CSS alone: links, form controls, `<details>`, `<dialog>` with a form, `popover` with `popovertarget`, container queries, `:has()`, `:checked`, `position: sticky` | The browser |
| Script | A module the page runs, with no .NET: placement, roving focus, measuring, counting, revealing, formatting from data the server rendered | A script, for presentation the browser alone sees |
| Request | A link, a GET form or a POST: the server renders the next page from what the request carries | The address or the posted form, then the application |
| Interactive | .NET running as the reader acts: a callback taking a browser event, a provider called as the reader types, workspace state | The application |

The rule that decides a capability's level:

- **The lowest level that serves it in every mode,** with its accessibility, its keyboard, its direction and its
  theming. A capability native HTML gives needs no script; one a script can finish needs no request; one a request
  can carry needs no runtime.
- **The level is the capability's, not the mode's.** A capability a script carries runs the same script in a static
  page and an interactive one. An interactive page gains the levels above it, never a second implementation of the
  ones below.
- **Interactive only where the application's code must run as the reader acts:** a host's callback taking a browser
  event, a provider answering keystrokes, a service awaiting an answer, a workspace's placement.

### State owners

| Owner | Holds | Examples | Lifetime |
| --- | --- | --- | --- |
| Native | What the element keeps itself | A field's value, a checkbox's checked state, a `<details>` open, a popover opened by its trigger, a dialog's modality | The element's |
| Script | Transient presentation the browser alone sees | A stepper's fit, a freeze pane's scroll state, a password revealed, a chart's read period, a menu's active item | The behavior's |
| Address | View state a host addresses | A page, a sort, a view, a search, an explorer's folder | The address's |
| Form | What a post carries | A field's value as posted, a toolbar's command, a reordered list's order | One request |
| Application | Everything .NET decides | A bound value, a selection, a window's placement, a validation's outcome | The application's |

The invariants:

- **One owner at a time.** Each piece of state has exactly one authoritative owner, and every other party reads it.
- **Ownership passes once.** State the page owned passes to the application once, as the page turns interactive,
  through adoption. Nothing passes from .NET back to a script.
- **Presentation stays the script's.** State the reader alone sees, which no callback reads, belongs to a script in
  every mode. .NET hears of it only where a host asked to, as a report.
- **The address and the form are the application's inputs.** A request carries them; the application reads them as
  the next render's parameters, and validates every one.
- **Authority stays in .NET.** Validation, business rules and callbacks run in .NET. A script's check, a limit's
  advisory rejection or a native constraint is guidance the server confirms.

### Renders

A component reads the render it is in from the framework: `RendererInfo.IsInteractive` and `AssignedRenderMode`.

| Render | `IsInteractive` | `AssignedRenderMode` | What a component offers |
| --- | --- | --- | --- |
| Static | false | null | Native, script and request |
| Prerender | false | set | Native and script; a request only where it is a link |
| Interactive | true | set | Every level |

- **A static render posts.** Its forms post to the page, which renders statically again.
- **A prerender doesn't post.** Static form handling reaches statically rendered components alone, and the page is
  about to turn interactive, so a prerendered control whose action needs the application renders unavailable, as an
  interactive control does until its attach answers.
- **Both declare behaviors.** A prerendered menu opens, a prerendered stepper fits and a prerendered tooltip shows
  before the runtime starts, and the interactive owner adopts them.
- **An interactive render establishes behaviors through the engine,** never by a declaration, so the attacher never
  watches an interactive render's mutations.

## Declared behaviors

### The markup contract

A component declares a behavior on the element it attaches to, while its render isn't interactive:

```html
<div class="forma-drop-down-menu" data-forma-behavior="menu" data-forma-key="account-menu"
     data-forma-menu-side="end">
```

- **`data-forma-behavior`** names one behavior or several, separated by spaces, each a name in the attacher's table.
- **Options** are data attributes named `data-forma-{behavior}-{option}`, written by the component in the invariant
  form the behavior reads, as the C# wrapper's options record would carry them.
- **`data-forma-key`** is the adoption key, written only where the component has a stable identity: the host's `Id`,
  or a field's `name`. A behavior with no key is never adopted.
- **Strings come from .NET.** Every text a behavior shows or announces, a reorder's announcement or a reading's unit,
  is rendered by the component, localized, in an attribute or an element the behavior reads. A script localizes
  nothing.

### The attacher

The attacher is a service, one for each document, in the browser interop assembly. The browser initializer installs it
as the page starts, statically rendered or not.

- **It finds declarations** under the document as it installs, after each enhanced navigation or form post, and after
  each streamed update.
- **It loads a behavior's module on first use,** through a table of names to modules that the libraries' own
  initializers define. Markup names a behavior, never a module's address, so content a host renders can't load a
  script.
- **It attaches each declaration once,** through the module's `attach(target, options)`, and holds the handle. The
  behavior contract stays as it is: the attacher is the caller holding the handles.
- **It disposes what left.** Each scan, and each adoption, disposes the handles whose elements are no longer in the
  document. Nothing observes the document's child list.
- **It defers to an owner.** A declaration on an element an interactive owner's behavior holds is skipped, so an
  enhanced update on a page with interactive parts never attaches a second copy.
- **It says what it holds,** as the engine and the watcher describe what they have established, so a check waits on
  it rather than on time, and marks the document's root once its first scan has attached.

`ShareMenu.js`, `Stepper.js` and `Tooltip.js` are three hand-written instances of the attacher today. They become
entries in its table, and the initializer imports the attacher alone. The tooltip stays installed as Blazor starts,
since a first tap must find it.

### Readiness

A control whose press, key or edit a behavior carries renders unavailable and becomes ready once the behavior has
attached:

- **A static render draws it disabled,** as a button with a click handler is drawn today. The behavior enables it as it
  attaches. With scripts off it stays disabled, and the page reads correctly around it.
- **An enhanced update draws it disabled again,** as the server's markup says, and the next scan's attach enables it
  again.
- **A behavior enables only what the browser can run,** as the share menu enables Copy Link only in a secure context.
- **A prerendered control** is ready once its declared behavior attaches. Once the interactive render replaces it, it
  is unavailable until its owner's attach answers, as the foundations' render modes set out.

### Script-owned attributes

A behavior writes the state it owns as attributes Blazor never renders on that element, which the stylesheet reads:

- **State a script owns is a `data-forma-` attribute,** such as a stepper's `data-forma-compact` or a freeze pane's
  `data-forma-can-scroll-back`, never a class Blazor renders. The component renders no value for it in any mode.
- **A property is the browser's,** as a checkbox's `indeterminate`, a field's `value` and a popover's open state are,
  and a behavior sets it without an attribute.
- **What the server rendered, a static behavior may rewrite,** as a slider's reading or a text area's count, since in
  a static page nothing renders it again but the next response, whose state is the application's and wins. The next
  scan writes the behavior's state over it again.
- **What an interactive render writes, the behavior never writes.** An interactive owner that hands a value to a
  behavior stops rendering it.

## Adoption

### The hand-over

A prerendered component's interactive successor takes over what its declared behavior holds:

1. **The owner establishes its behavior through the engine,** naming the adoption key its declaration carried.
2. **The engine asks the attacher** for the declaration with that key, and takes its state: whether the menu is open,
   which tab is selected, where the strip is scrolled, the text the reader typed.
3. **The attacher disposes its handle** and forgets the key. A key is taken once; a second request for it finds
   nothing.
4. **The owner renders the state it took,** as its own from then on, and reports nothing back to the page.

Where the interactive render keeps the prerendered element, the engine takes the declared handle in place as its first
generation, as an engine interaction's next generation replaces the one before it. Where the render replaces the
element, the state travels by key and the old handle is disposed. The hand-over serves both, so it doesn't depend on
how the framework applies the first interactive render.

The key is stable across renders: the host's `Id` on a component, the bound `name` on a field. A generated element id
derives from the runtime identity, which every render mints again, so it never keys an adoption. A component with no
stable key isn't adopted: its interactive successor starts from the state its parameters give.

### What is adopted

| State | Adopted by | Example |
| --- | --- | --- |
| Presentation a script owns in every mode | Nobody: the same behavior goes on under its interactive owner | A stepper's fit, a freeze pane's scroll state, a password revealed |
| Presentation .NET owns interactively | The owner, as its parameter's new value, reported to the host | A popover open, a tab selected, a tree node open |
| A field's text | The field's edits, as [the transfer design](browser-transfer-design.md#edits)'s predecessor | Text typed into a prerendered field |
| Order or a choice pending a post | The owner, as a change it reports | A reordered list, a picked date range |

### Designed with the engine's later steps

Adoption is the engine's, so it is built with the steps of the DOM watcher and engine that move each behavior onto the
engine: input routes, anchored presentation, and the dialog, frame and window. Each such step establishes its behavior
either by an owner's request or, where a declaration stands for it, by adopting the declaration. A declared behavior is
the same module the engine establishes, so a step builds one implementation and gains both paths.

## Scopes from markup

A declared behavior that answers keys registers its scope on the input router itself, as `Tooltip.js` does today:

- **The profile is the behavior's,** from its options: what Escape does, what a press away does, the elements counted
  within, the routes and the keys they take.
- **The routes run in the browser.** A menu's arrows, a tab list's arrows and Home and End, a dialog's Escape and a
  palette's shortcut are the behavior's own actions. A route whose action is the application's has no declared form.
- **The keys are held until the scope registers,** as `data-forma-route-keys` holds them for an interactive scope, so
  a key pressed while the module loads reaches its route.
- **The host's policy reaches a static page through the page head.** `FormaPageHead` renders the host's input policy
  and remapped bindings for the router to read as it installs. The host's own routes, whose handlers are .NET's,
  answer on interactive pages alone.

## The static popover contract

A popover that opens with no runtime:

- **Its content is drawn while closed,** in a static render and a prerender, inside the `popover` element, so the
  browser can show it at once. An interactive render draws the content only while open, as the popover design states.
- **Its trigger opens it natively,** through `popovertarget` on a manual popover. With scripts off, the trigger opens
  and closes it, and the content's links and posts work.
- **A script places it and dismisses it.** The declared popover attaches the anchored placement and registers its
  scope, so it hangs from its trigger, flips, clamps and follows, and Escape and a press away close it through the
  router. The trigger stays within, so a press on it toggles.
- **Its keys are the content's.** A menu's roving focus, type-ahead and Home and End are its declared behavior's
  routes.
- **Focus returns as the design sets out,** to the trigger where it was inside at the close.
- **Adopted as the page turns interactive.** An open popover's owner takes it open, and renders its content.

A dialog follows the same pattern through its native element. A static dialog opens from its trigger through its
declared behavior, which calls `showModal()`, since the native invoker commands aren't yet widely available. It closes
through a `<form method="dialog">`, Escape and a close request, which the browser handles. A dialog a post's render
opens, as one whose validation failed, carries an open declaration its behavior shows as it attaches.

## The address convention

View state a host addresses lives in the address, in every mode:

- **A component holding view state takes an address's options,** a prefix and its parameters' names, as the data view
  does today, so two components on a page keep apart.
- **The parameters are `{prefix}-{name}` in the query,** read as the component's parameters are set, from the
  requested address statically and from the navigation manager interactively.
- **Each state change is a link,** an address with that one parameter changed and the others kept, so a static page
  follows it, an interactive page navigates to it in place, and a reader can open it in a new tab.
- **A typed value is a GET form,** a page number or a search, whose fields carry the names the address reads.
- **A component given no address keeps its state in .NET,** and offers the change only interactively.
- **The address's values are untrusted.** A value the component can't read is ignored, as a sort naming no column is
  today.

The data view's address options become the shape every addressing component takes. Pagination takes it to write its
steps as links. The explorer takes a location segment for its folder.

## Lists a static render draws

A render that isn't interactive has no viewport to measure, so it doesn't virtualize:

- **`FormaVirtualize` draws every item of its `Items`,** which the host already holds, and lets
  `content-visibility: auto` with each item's intrinsic size spare the browser's layout.
- **A provider draws its first window,** and, where the component has an address, a link to the next.
- **A data view draws the page its address names,** or its first page, with the status that says how many items it
  holds, so no item is out of reach without the page saying so.
- **A data view's switch lists its views,** since the data view learns its views as their parameters are set, the one
  pass a static render runs, rather than after a render.
- **An interactive render virtualizes as the virtualization design states,** and a prerendered list's interactive
  successor draws its own window.

## The form-post convention

A component's semantic callback reaches .NET through a post where the render is static:

- **What posts.** A callback whose argument round-trips as text through the field's invariant form: a toolbar's
  command, a menu item's press, a language chosen by its culture, a dialog's confirmation, an emoji's sequence. A
  callback carrying a browser event's arguments, as a button's `OnClick` does, stays interactive.
- **How it posts.** The control is a submit button whose `name` and `value` carry the command, in a form the component
  renders under its own form name, so Blazor's form handling sends the post to it and its antiforgery token travels
  with it.
- **Where the form stands.** Outside every other form, since HTML forbids one inside another: in a form outlet the
  host places once at the end of the body. Each component's form renders into a section of its own, named by the
  component's `Id`, and the outlet draws one section outlet for each name a registry of the request's scope holds, since
  one section outlet draws only the last content sent to it. The component's controls name their form through their
  `form` attribute, so a toolbar or a menu inside a host's form posts its own form. The static check names a page that
  renders a command form and no outlet, and the server logs a `Warning` for its request.
- **A command posts its own form alone.** A host's form around it doesn't post with it, so what the reader typed into
  the host's form and hadn't saved is lost. That is a known limit of a static page, as the browser's culture in a
  native field is.
- **The form's name is the host's `Id`.** A component with no `Id` has no name stable across the two requests, so its
  posting controls render unavailable, as today.
- **When the callback runs.** In the render of the post that carries it, as a named form's `OnSubmit` runs, and the
  page renders again with whatever the host changed.
- **What posts with it.** A value a script changes before the post, a reorder, a date range, a color with its alpha,
  is written into a hidden input under the bound name, in the invariant form, and holds the committed value where no
  script runs.
- **A submit button stays a submit.** A button whose type is submit posts its form statically whether or not it has a
  click handler. Its click handler runs where the render is interactive.

The theme picker's post to the theme system's endpoint stays the model for state the library owns. The convention
here is for the host's callbacks. The theme picker's forms stand where a component's command form stands, outside
every other form, so a picker placed inside a host's form posts its choice.

## Script delivery

- **The initializer loads the attacher and the tooltip.** Every other behavior loads as its first declaration is
  found. A page with no declaration loads no behavior.
- **A behavior loads what it imports, statically.** Its imports stay shallow, as the engine's modules' do.
- **The attacher's scan is one query of the document** for its attribute, as the page starts and after each update.
  Behaviors share the document's observers, the one resize observer among them.
- **A script carries no data it could read from the markup,** and the markup carries no data a script can derive.
- **The page's weight is measured.** A popover's content drawn while closed and a long list drawn whole cost the
  page's HTML; the plan measures them before the decision that depends on them.

## Reusable functionality

What several components share, each built once:

| Piece | Kind | Serves |
| --- | --- | --- |
| The attacher | Service | Every declared behavior |
| Declared popover: placement, dismissal, focus return | Behavior over the anchored popover | Drop-down, language, overflow and share menus, the breadcrumb's children, the toolbar's menus, the sort menu, pickers' lists |
| Roving focus from markup | Behavior over the focus area | Menus, tabs, the toolbar, the emoji picker's tabs, the tree |
| Declared dialog | Behavior over the dialog's script | `FormaDialog`, the command palette |
| Scroll state and steps from markup | Behavior over the scrolling area | `FormaFreezePane` and every strip on it: link tabs, tabs, command bars, toolbars |
| Measured fit | Behavior over the geometry area | `FormaStepper`, the data grid's column priority |
| Reading from data | Behavior | The slider's reading and value text, the text area's count, the charts' and the map's range control |
| Field companion | Behavior | The password's reveal, the search box's clear, the color picker's syncing, the date range's and the date and time's hidden values |
| Command form | Component, internal | The toolbar, the menus' items, the language picker, toggle buttons, the dialog's actions, the share menu's actions, the emoji picker |
| Address builder | Type | Pagination, the data view, its grid, sort menu, switch and footer, the explorer, the file viewer's siblings |
| Static list drawing | Rule of the virtualizer | `FormaVirtualize` and every data view |

## Changes to accepted designs and standards

### The component foundations design, Render modes

Replaces: "A static render runs no event and no script, so under it a component renders its state as markup a reader
can read, its accessible names, roles and states included, and offers no control whose action needs interactivity:
such a control renders disabled, as the button does with a click handler, keeping the look that carries its state,
while a link, a native form control that posts what it holds and a form's submit keep what the browser gives them. A
native form control with no name posts nothing, so it renders disabled too."

With: "A static render runs no .NET event. Under it a component renders its state as markup a reader can read, its
accessible names, roles and states included, and offers each capability at the lowest level that serves it, as
[the static rendering design](static-rendering-design.md#capability-levels) sets out: what the browser does natively,
what a declared behavior does, and what a link or a post carries. A control whose action needs the interactive runtime
renders disabled, as the button does with a click handler, keeping the look that carries its state. A control a
declared behavior carries renders disabled until the behavior attaches. A link, a native form control that posts what
it holds, a form's submit and a popover's opener keep what the browser gives them. A native form control with no name
posts nothing, so it renders disabled, unless a declared behavior carries what it changes into a control that posts."

Adds after it: "A component tells a static render from a prerender by `AssignedRenderMode`, which a prerender sets. A
prerender declares its behaviors and takes no post."

### The component foundations design, Decision summary

Replaces "under a static render it shows its state and offers no control whose action needs interactivity" with "under
a static render it shows its state and offers what the browser, a declared behavior and a request can do".

### The popover design

Replaces "The element stays mounted and shows its content only while open" with "The element stays mounted. An
interactive render draws its content only while open; a static render and a prerender draw it while closed, so the
browser opens it from its trigger, as [the static popover contract](static-rendering-design.md#the-static-popover-contract)
sets out."

Adds to "Dismissal through the router": "A popover a static render draws registers its scope from its declaration."

### The input router design

Adds a section, "Scopes from markup": "A behavior the page attaches from a declaration registers its scope as any
script does, from its options, and its routes are its own actions. Its keys are held until it registers, as a field's
are."

Adds to "The host's policy and routes": "A page with no runtime takes the host's policy and its remapped bindings from
the page head, which renders them for the router to read as it installs. The host's own routes answer on interactive
pages alone, since their handlers are .NET's."

### The DOM watcher and engine design

Adds to "Identity, ownership and lifetime" a section, "Declared behaviors and adoption": "A behavior a page attaches
from a declaration is the same module the engine establishes. An owner establishing a behavior names the adoption key
its declaration carried; the engine takes the declaration's state once, as its first generation where the element is
the same, and by key where the render replaced it, and the attacher disposes its handle."

Adds to "Rendering and DOM ownership": "State a behavior owns is written as an attribute the component never renders,
or as a property, so neither a render nor an enhanced update overwrites it."

### The browser transfer design, Edits

Replaces "Rendered statically, a field renders its value and edits nothing" with "Rendered statically, a field renders
its value and edits nothing. A prerendered field's interactive successor takes the text the reader typed into it,
matched by its `name`, as an element drawn in place of another does."

### The virtualization design

Adds: "A render that isn't interactive doesn't virtualize. It draws every item it holds, and a provider's first window,
as [the static rendering design](static-rendering-design.md#lists-a-static-render-draws) sets out."

### The data view design

Adds: "A data view rendered statically doesn't virtualize: it draws the page its address names, or its first page with
its status, and its paging, sorting and views are links where it has an address." Its address options become the
address convention's shape.

### The verification design

Adds to "Support": the supported browsers rule below. Adds to "Gates" and "Early runs" the static rows that
[testing and verification](#testing-and-verification) sets out.

### The scripting standard

Adds: "Do let a behavior a page needs with no runtime be declared in the component's markup and attached by the
attacher, the same module the engine establishes interactively; give it a name in the attacher's table and its options
as data attributes."

Adds: "Do write state a behavior owns as a `data-forma-` attribute the component never renders, or as a property."

### The component checking standard, Render modes

Replaces "Do render a component's state under a static render as markup a reader can read, with its accessible names,
roles and states, and render a control whose action needs interactivity disabled" with "Do render a component's state
under a static render as markup a reader can read, with its accessible names, roles and states; offer each capability
at the lowest level that serves it; and render a control whose action needs the runtime disabled, and one a declared
behavior carries disabled until it attaches." Its rule for a native form control with no name keeps its place: such a
control renders disabled, unless a declared behavior carries what it changes into a control that posts, as the color
picker's well will write the hex field.

Adds to its verification: the scripts-off pass and the static early run.

## Accessibility and browser compatibility

### Accessibility

- **Native semantics first.** A link, a submit button, `<details>`, `<dialog>` and `popover` keep the roles, the focus
  and the keyboard the browser gives them, with scripts off too.
- **A declared behavior keeps the pattern's keyboard.** Roving focus, Home and End, type-ahead and Escape are its
  routes, the same as interactively, since they are the same module.
- **Announcements are present before they're needed.** A live region a behavior writes into is in the markup from the
  first render. A toast a post's render shows is announced by its behavior, since a region's content present at load
  isn't announced.
- **Unavailable controls say why** where a reason exists, through the tooltip, which runs on every page.
- **Localization stays .NET's.** A behavior reads every string from the markup. Native fields a static render draws,
  a date, a time, a number, show the browser's culture; that gap is recorded as a known limit of a static page.
- **Direction is read from the element.** A placement reads the anchor's computed direction, and arrows resolve
  through it, so a local `dir` holds.
- **Theming is unchanged.** Script-owned attributes are styled with the same tokens, and forced colors draws them as
  the stylesheet's other states.

### Supported browsers

No document states today which browsers Forma supports. The rule:

- **Forma supports the browsers Baseline tracks:** Chrome, Edge, Firefox and Safari, on desktop and on mobile, and
  the web views built on them: WebView2, Android's web view and `WKWebView`.
- **A capability rests on a native feature only once it is Baseline Widely Available.** `<dialog>`, container
  queries, `:has()` and the `form` attribute are.
- **The popover with its `popovertarget` is the rule's one named exception** until Baseline lists it as Widely
  Available, about July 27, 2027. Every static menu and popover rests on it, and every engine Forma checks ships it.
  A browser lacking it shows a popover's content in place, since only the browser's own popover rules hide a closed
  popover.
- **A newer feature may only add to a capability a script already carries in every browser.** CSS anchor positioning,
  invoker commands, `closedby`, `hidden="until-found"`, `interestfor` and the customizable select wait until they are
  widely available, and each then replaces its script path in one change, never beside it.
- **No polyfill,** as the scripting standard states. A browser lacking a widely available feature lacks the capability
  resting on it.
- **The checks cover each engine:** Chromium, WebKit and Firefox, Firefox in the static rows at least.

## Testing and verification

- **The static runtime row.** A component's checks run statically where its verdict is full or partial, as a `static`
  row beside the interactive ones, driving the static capability: a menu opened and a link followed, a command posted
  and its callback's result rendered, a page followed through its address. The row asserts the runtime it ran in, as
  every row does.
- **The scripts-off pass.** Every check page is opened with scripts disabled. It shows its state, raises no error,
  offers no enabled control whose action needs a script or the runtime, and its forms post. The sweep that checks a
  static page today runs in both passes.
- **The static early run.** The attacher's behaviors are held back as the early runs hold a component's scripts. A
  check acts as a reader does, on a control once it shows ready, and expects what its plain static run expects: a
  control drawn unavailable until its behavior attached, and a key pressed meanwhile reaching its route.
- **The hand-over check.** On a prerendered page, the check opens a menu, selects a tab, scrolls a strip and types into
  a field before the runtime starts. Once it's interactive, the state stands, the engine describes one owner, and the
  attacher holds nothing for those keys.
- **The sweep's new rules:** a control's `form` attribute names a form in the document; a page's forms in the server's
  markup are all in the document, so none was dropped as nested; and a declaration names a behavior in the table.
- **Script tests** cover the attacher: a scan, a lazy load, a rescan after an update, the disposal of what left, a key
  taken once, and a declaration skipped under an owner.
- **bUnit tests** render each component under a static and a prerendered `RendererInfo`, and assert its
  declarations, its form names, its links and its unavailable controls.

## Breaking changes and their migration

| Change | Affects | Migration |
| --- | --- | --- |
| A popover's content is in the markup while closed, in a static render and a prerender | Tests and selectors that find a closed menu's items absent | Look for the content under `:popover-open`, or query by role and visibility |
| Script-owned state moves from classes to attributes: the stepper's `is-compact`, the freeze pane's `is-measured`, `is-scrolled`, `can-scroll-forward` and `has-frozen`, the tab's `active` | Host styles on those classes | `[data-forma-compact]`, `[data-forma-can-scroll-forward]` and the like; a tab by `[aria-selected="true"]` |
| The share menu's static sheet becomes its anchored menu | Host styles on `forma-share-menu-sheet*` | Style the menu's items |
| Pagination's steps, a grid's sortable headers and a data view switch's views become links where an address is given | Host styles and tests on their buttons | Select the links by role |
| A static multi-select draws a list of checkboxes in a popover | Host styles and tests on its `<select multiple>` | Select the checkboxes by role |
| A static virtualizer draws every item it holds | Hosts rendering a large `Items` statically | Page the data, or give an address |
| A submit button with a click handler stays enabled under a static render | Hosts relying on it disabled | Give it no submit type where the click alone should act |
| The eye button's `Revealed` and a toast's removal become reports | Hosts binding `Revealed` to drive it | Read the report; set the initial state through the parameter |
| A posting component needs its host's `Id` to post | Hosts with no `Id` on a toolbar, a menu or a dialog in a static page | Give the component an `Id` |
| A posting component's form renders into the form outlet | Static hosts with a posting component | Place the form outlet once at the end of the layout's body |
| A static window draws nothing | Hosts styling a hidden window statically | None needed |

Each break is listed in the changelog entry of the release that carries it, with its example, as the decision on
contract changes before `1.0.0` requires.

## Capability inventory

Each component's verdict on a static page once this design is built: full, partial with what stays interactive, or
interactive-only. The levels: N native, J script, H request, I interactive.

### Bars

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaToolbar` | Partial | Actions, toggles, readouts drawn | Roving arrows, scrolling, disabled reasons | `OnCommand` posts | Shortcuts on a `Target` |
| `FormaSearchToolbar` | Full | The search field | Clear | Search as a GET form; items as the toolbar | Live search |
| `FormaSelectionToolbar` | Partial | The count | — | Commands post with the data view's posted selection | Selection held in .NET |
| `FormaStatusStrip` | Partial | As the toolbar | As the toolbar | As the toolbar | As the toolbar |

### Buttons

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaButton` | Partial | Link, submit, reset, popover opener | Disabled reasons | A form's submit | `OnClick` |
| `FormaCloseButton` | Partial | Closes a dialog through its form | A toast's dismissal | — | `OnClick` elsewhere |
| `FormaEyeButton` | Full | — | Reveal and hide | — | — |
| `FormaToggleButton` | Partial | Pressed state drawn | — | A submit with its name and value posts its form | `OnClick` |

### Collections

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaItemRuns` | Full | Every run drawn | — | — | — |
| `FormaSortableList` | Partial | Items in order | Reorder by drag and keys, announced | The order posts | `ItemsChanged` as it moves |

### Debugging and interaction

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaInputInspector` | Interactive-only | Its empty state | — | — | A developer's view of the router |
| `FormaInputScope` | Interactive-only | Its content | — | — | Every route ends in the host's handler |

### Feedback

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaCapacityIndicator` | Full | Meter and readout | — | — | — |
| `FormaConfirmDialog` | Interactive-only | — | — | — | The service awaits the reader's answer |
| `FormaDialog` | Partial | Modality, focus, Escape, a form's close | Opening, scrim close, focus heirs | Confirm and cancel post | `Busy`, callbacks outside a form |
| `FormaPopover` | Full | Opened by `popovertarget`, content drawn | Placement, dismissal, content's keys, focus | — | `OnOpenChanged`, `OnOpened` |
| `FormaSpinner` | Full | Status and animation | — | — | — |
| `FormaStatusBadge` | Full | Marker and color | — | — | — |
| `FormaToastContainer` | Partial | Toasts a render holds, as a region | Top layer, announcement, duration, dismissal | Action links | `Run` actions; toasts across a redirect |
| `FormaTooltip` | Full | — | Show, hide, refuse a disabled control | — | — |

### Files

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaFilePicker` | Partial | Accept, multiple | Drop into the input | Files post in a multipart form, given a `name` | `OnFilesSelected` |
| `FormaFileUploader` | Interactive-only | A notice | — | — | Streaming into the store with progress |
| `FormaFileViewer` | Partial | Every kind of file, download | Zoom, sibling keys | Siblings as links, given addresses | `OnNavigate` without addresses |
| `FormaImagePicker` | Partial | As the file picker | Previews | As the file picker | As the file picker |

### Inputs

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaCheckBox` | Full | Check and post | Indeterminate | Posts | `OnClick` |
| `FormaColorPicker` | Full | Hex field | Well, alpha and swatch kept in step | Posts the hex | — |
| `FormaComboBox` | Partial | Native select | Typing to filter, the active option | Posts | `OptionSearch`, `OptionFactory` |
| `FormaCurrencyInput` | Partial | As the number input | — | Posts | Page-culture text |
| `FormaDatePicker` | Partial | Native date field | — | Posts | Forma's calendar, non-Gregorian months |
| `FormaDateRangePicker` | Partial | Two native date fields, the committed range | Joining them, presets, clear | Posts the interval | The two-month calendar |
| `FormaDateTimePicker` | Partial | Native date and time | The fixed offset appended | Posts | A value in a `TimeZone` |
| `FormaMultiSelect` | Partial | Checkboxes in a popover, tags | Filtering | Posts each checked value | `OptionSearch`, Add New |
| `FormaNumberInput` | Partial | Native number field | — | Posts | Page-culture text |
| `FormaPasswordBox` | Partial | Typing | Reveal | Posts; rules after the post | Live strength |
| `FormaRadioGroup` | Full | Native radios and arrows | Disabled reasons | Posts postable values | — |
| `FormaSearchBox` | Partial | Typing | Clear | Search as a GET form | Live search |
| `FormaSelect` | Partial | Native select | — | Posts postable values | Rich options; values that can't post |
| `FormaSlider` | Full | Native range | Reading and value text | Posts | — |
| `FormaTextArea` | Partial | Typing, length | Count | Posts | Suggestions |
| `FormaTextBox` | Partial | Typing, `required`, autofill | Disabled reasons | Posts | Suggestions |
| `FormaTimePicker` | Partial | Native time field | — | Posts | The interval list beyond Chromium |
| `FormaToggleSwitch` | Full | Toggle and both marks | — | Posts | — |

### Layout

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaBackdrop` | Full | Surface | — | — | — |
| `FormaChrome` | Partial | Title, body, header, footer | As the toolbar | Commands post | Moving, resizing |
| `FormaCommandArea` | Full | Region | — | — | — |
| `FormaCommandBar` | Full | As the freeze pane | As the freeze pane | — | — |
| `FormaFrame` | Interactive-only | Its content | — | — | Placement is workspace state |
| `FormaFreezePane` | Partial | Scrolling, sticky edges | Arrows, snapping, wheel, fades, current in view | — | The frozen edge's resize, as the splitter |
| `FormaSplitter` | Partial | The bar and its value | Drag and keys, sizing a named target | — | `ValueChanged` without a target |
| `FormaStackLayout` | Full | Stack | — | — | — |
| `FormaTabs` | Full | Every panel drawn, the active one shown | Selecting, arrows, strip scrolling | — | `ActiveTabIdChanged` as it changes |

### Media

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaVideoPlayer` | Full | A file's playback, captions | The facade's frame swapped in | — | — |

### Menus

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaDropDownMenu` | Partial | Opened by its trigger, items drawn | Placement, dismissal, keys, focus return | `Href` items; `OnClick` items post | Items whose host needs no post |
| `FormaLanguagePicker` | Full | As the menu | As the menu | The culture posts | — |
| `FormaOverflowMenu` | Partial | As the menu | As the menu | As the menu | As the menu |
| `FormaShareMenu` | Partial | Opened by its trigger, network links | Copy Link, Print, the device's share | Actions post | Account and called targets |

### Navigation

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaBreadcrumb` | Partial | The trail, current item | Children's menu | Links; items with no address post | Drop onto an item |
| `FormaCommandPalette` | Partial | The dialog, its field | Opening, shortcut, ranking, arrows | `Url` commands | `Run` commands |
| `FormaLinkTabs` | Full | Links, current tab | Strip arrows, current in view | Links | — |
| `FormaPagination` | Full | Current page | Wheel | Steps as links; the typed page as a GET form | `OnPageChanged` without an address |
| `FormaSideNavigation` | Full | Links, disclosure, layout | — | Links | — |
| `FormaStepper` | Full | Steps, current, completed | Compact fit | Step links | — |

### Page, symbols, themes and virtualization

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaPageTitle` | Full | Heading | As the breadcrumb | As the breadcrumb | — |
| `FormaEmoji` | Full | The glyph or the font | — | — | — |
| `FormaEmojiPicker` | Partial | Every matching emoji | Category tabs, filtering, loading more | The choice posts | Recents, a composer's insertion |
| `FormaIcon` | Full | Inline paths | — | — | — |
| `FormaThemePicker` | Full | — | Limiting to selectable themes | Posts to the theme system | — |
| `FormaThemeScope` | Full | Data attributes | — | — | — |
| `FormaVirtualize` | Partial | Every item it holds | — | A provider's next window as a link | `ScrollToIndexAsync`, pinning, anchoring |

### Windows

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaRestArea` | Interactive-only | — | — | — | Workspace state |
| `FormaWindow` | Interactive-only | Draws nothing | — | — | Workspace state |

### Field, visibility and the products

| Component | Verdict | N | J | H | Stays interactive |
| --- | --- | --- | --- | --- | --- |
| `FormaField` | Full | Label, description, required mark | — | Messages after the post | — |
| `FormaVisibility` | Full | Shown and hidden by CSS | — | — | — |
| `FormaAuthorizeRouteView` | Full | The committed page, streamed | — | — | — |
| `FormaPageHead` | Full | Markers, stylesheets, import map, the router's policy | — | — | — |
| `FormaBarChart`, `FormaLineChart` | Full | Figure, hover readout, table | Range control's readout | — | — |
| `FormaWorldMap` | Partial | Figure, readout, clusters, table | Range control, outline, announcement | A choice posts in a host's form | `OnChoose` outside a form |
| `FormaComposer` | Interactive-only for editing | The document, read-only | — | The document posts unchanged | Editing, plugins |
| `FormaStandardRichTextEditor`, `FormaCompactRichTextEditor` | Interactive-only for editing | As the composer | — | As the composer | As the composer |
| `FormaDataView` | Partial | Items at render, status | Group folding | Page, sort and view as links; checked keys in a host's form | Selection, item events |
| `FormaDataGrid` | Partial | Columns, rows, narrow rows by container query | Column priority fit | Sort links | Inline editing, the master box |
| `FormaDataList` | Partial | Items, narrow layout | — | As the data view | Selection, activation |
| `FormaDataCards` | Partial | Cards by the grid | — | As the data view | Selection, activation |
| `FormaDataTree` | Partial | Roots and rendered children | Folding rendered children, keys | Nodes as links, given a node address | Lazy children, selection |
| `FormaDataSortMenu` | Full | As the menu | As the menu | Sorts as links | — |
| `FormaDataViewFooter` | Partial | Status | — | Paging links | Select all |
| `FormaDataViewSwitch` | Full | The views | — | Views as links | — |
| `FormaExplorer` | Partial | A folder's items | Sidebar resize | Folders, sort, view and search as links and a GET form; files open as links | Every change to the catalog, picker mode |

Across the 90 components: 37 full, 43 partial and 10 interactive-only, the composer and its two editors among them,
which a static page shows read-only.
