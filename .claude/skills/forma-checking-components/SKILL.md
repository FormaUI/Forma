---
name: forma-checking-components
description: The four gates a Forma component must pass before review — accessibility (color-independent state, contrast, ARIA, focus and keyboard), touch and pointer (24x24 and 44x44 targets, hover media queries, Pointer Events gestures), RTL/LTR parity (logical properties, mirroring, arrow-key direction), and every render mode (static server rendering, Interactive Server, WebAssembly and Auto, and Blazor Hybrid's web view). Includes how to verify each in a real browser rather than in bUnit. Use when finishing, reviewing, or auditing a component, when writing CSS that positions, mirrors, or communicates state, or when a component's behavior depends on how it is rendered.
---

# The four gates

A component is not finished until it works without color, without a mouse, and without sight, until it mirrors cleanly, and until it works in every render mode. For each gate below, assume no legitimate exception exists; if you believe you have found one, raise it rather than shipping without.

# Accessibility

## State and contrast

- Do pair color with a second channel for every state: a glyph, text, weight, underline, position, shape, or another persistent visual difference.
- Do treat existing text that states the condition as a valid second channel.
- Do meet 4.5:1 text contrast, 3:1 for large text, and 3:1 for meaningful non-text indicators.
- Do expose both sides of a state indicator as tokens so a host can retune contrast without forking CSS.
- Do take a text tone from its role and nowhere else: content and every enabled target's label or glyph from `--text-primary-color` or `--quiet-text-color`, supporting text — a caption, a count, a placeholder, an empty state, a hint — from `--text-secondary-color`, and a disabled target alone from `--disabled-text-color`.
- Don't paint an enabled target in a gray near the disabled tone, and don't invent a fourth gray; an enabled target that reads as disabled is a defect, whatever each tone measures on its own.
- Don't rely on color or opacity alone to communicate on/off, selected, current, validity, severity, disabled, sorted, or dragging states.
- Do give anything drawn by its fill or its shadow alone — a track, a knob, a bar, a card, a button — an edge or a system color under `@media (forced-colors: active)`, since forced colors paint every fill in the page's color and drop every shadow; check it in Chromium with forced colors emulated, where WebKit only matches the media query.

Opacity changes lightness while preserving shape, so it is too weak for anything more important than a disabled affordance. White on a mid-gray track measures roughly 2:1 and fails; darken the glyph instead of lightening the track.

## ARIA

- Do give every interactive element a useful accessible name.
- Do localize labels for icon-only and glyph-only controls; a day button should announce the full date, not only `15`.
- Do prefer native semantic elements and add the roles and states required by the pattern, including `aria-selected`, `aria-expanded`, `aria-controls`, `aria-current`, `aria-pressed`, and `aria-disabled`.
- Do place live regions in the DOM before inserting unsolicited updates such as toasts, validation summaries, and reorder announcements.
- Do use `role="status"` or `aria-live="polite"` for ordinary updates and reserve assertive announcements for genuine interruptions.
- Do hide decorative glyphs, swatches, and redundant state marks with `aria-hidden="true"`.
- Don't nest an alert inside a polite live region and cause duplicate announcements.
- Don't set `aria-label` when a real associated `<label>` already names the element; it overrides that label.

## Focus and keyboard

- Do give every focusable element a visible `:focus-visible` indicator: the focus ring, `var(--focus-ring)` outward or `var(--focus-ring-inset)` inward, beside `outline: var(--focus-ring-width) solid transparent`, offset to where the ring stands, `var(--focus-ring-gap)` outward or `calc(-1 * var(--focus-ring-width))` inward, since forced colors drops the shadow and draws the transparent outline in a system color.
- Do make every operation keyboard reachable in a sensible order.
- Don't set `outline: none` in a focus rule, which leaves forced colors nothing to draw; the stylesheet tests fail on one.

## Verification

- Do assert roles, `aria-*`, rendered state marks, and decorative hiding in bUnit alongside behavioral tests.
- Do verify stylesheet-dependent states in a browser because bUnit cannot see CSS.
- Do run that browser **visible** rather than headless, so the maintainer can watch what is being exercised.
- Do inspect computed styles and screenshots in `he` and `en` or `es-419`.
- Do desaturate or squint at the component; if two states become identical, add a second channel.
- Don't consider accessibility complete based only on markup tests.

# Touch and pointer

Every component must remain fully usable with a finger.

## Target size and tapping

- Do make every target at least 24×24 CSS px.
- Do use 44×44 targets under `@media (pointer: coarse)` without inflating desktop density:

  ```css
  @media (pointer: coarse) {
      .forma-x { min-block-size: 2.75rem; }
  }
  ```

- Do enlarge the hit area with padding or a wrapper rather than always enlarging the artwork.
- Do measure rendered boxes with `getBoundingClientRect` and use `flex-shrink: 0` where layout could squeeze them.
- Do set `touch-action: manipulation` in the base rule of tappable controls.
- Don't treat WCAG spacing or inline-link exceptions as the default.
- Don't use `touch-action: none` except on a surface that owns a drag gesture.

## Hover

- Do place every `:hover` rule inside `@media (hover: hover)`.
- Do keep pointer-only previews optional while ensuring the task can still be completed by tapping.
- Don't reveal required controls or information only through hover.
- Don't let hover control `display`, `visibility`, opacity, or pointer events for something a touch user must reach.

## Gestures

- Do use Pointer Events rather than mouse events for continuous gestures.
- Do provide a touch-reachable equivalent for modifier-key interactions such as shift-click range selection.
- Do require press-and-hold before touch dragging so ordinary swipes can still scroll; let mouse dragging begin immediately.
- Do keep a drag alive across scroll arbitration with a guarded non-passive `touchmove`, because pointer capture does not stop the compositor claiming the touch and canceling the pointer:

  ```js
  element.addEventListener('touchmove', event => {
      if (isDragging) { event.preventDefault(); }
  }, { signal, passive: false });
  ```

- Don't leave that listener unguarded; an unconditional `preventDefault()` stops ordinary swipes from scrolling.
- Don't assume pointer capture alone prevents `pointercancel` during touch scrolling.

## Small viewports and verification

- Do clamp popovers to the viewport and let wide layouts wrap or stack, for example with `max-inline-size: calc(100vw - 1rem)` and `flex-wrap: wrap`.
- Do verify touch in a real browser with a coarse pointer because bUnit cannot produce meaningful pointer behavior.
- Do measure every `button`, `input`, `select`, and `textarea` and fail targets below 24×24.
- Do drive gestures through CDP `Input.dispatchTouchEvent`, scroll targets into view before computing coordinates, and assert that a drag survives movement.
- Do verify that a quick swipe leaves order unchanged.
- Don't accept an HTML5 drag helper as proof of Pointer Events behavior; it emits no pointer events at all.
- Don't infer a broken gesture from an empty event log before checking whether the coordinates actually hit the target.

# RTL / LTR parity

Every component must behave and look the same in both directions — mirrored, not different.

- Do use logical CSS properties for offsets, spacing, borders, alignment, and positioning.
- Do reach for a logical property that mirrors on its own when a transform would otherwise need a second keyframe; offsetting a relatively positioned element through `inset-inline-start` serves both directions with one animation.
- Do check which edge a logical property resolves to before using it; a divider between a sidebar and its content is `inline-end` in both directions, not `inline-start`.
- Do use `dir` only on content with fixed directionality, such as a Latin or numeric field inside an RTL page.
- Do let Unicode bidi-mirrored characters such as `❮`, `❯`, `‹`, `›`, `<`, and `>` mirror naturally.
- Do leave a glyph's mirroring to `FormaIcon`: a glyph declared `GlyphDirectionSensitive("rtl")` turns over under `:dir(rtl)` on its own, so a component never rotates a glyph to follow the reading direction; a glyph that seems to need it is missing its declaration.
- Do ask for the glyph that points the way rather than turning another one: `ChevronLeft` for back, `ChevronDown` for an open or expanded state; a rotation laid on a glyph that mirrors turns the wrong way under the other direction.
- Do interpret horizontal arrow keys as previous/next in reading order and resolve them through `Context.CultureState.IsRightToLeft`, the UI culture's direction.
- Do anchor popovers and menus to inline-start or inline-end.
- Do format numbers, dates, and currency through `Context.CultureState.Culture` and verify native bidi behavior before adding `<bdi>` or isolates.
- Do visually inspect every showcase page in `he` and `en` or `es-419`, and add bUnit tests wherever direction affects logic.
- Don't write physical CSS or `[dir="rtl"]` override blocks.
- Don't flip bidi-mirrored characters in code; that double-flips them.
- Don't rotate a glyph in a component's stylesheet to change what it points at; the set has a glyph for each way, and one turned by CSS is wrong in one direction or the other.
- Don't swap unaffected keys such as `ArrowUp`, `ArrowDown`, `Home`, `End`, `Enter`, or `Escape`.
- Don't rely on `textContent` or coordinates to verify glyph mirroring; screenshot the actual element.

# Render modes

Every component must work in every render mode the library supports: static server rendering, Interactive Server, Interactive WebAssembly, Interactive Auto on both of its runtimes, and Blazor Hybrid's web view. A component that works in one and fails in another is a defect in that component, whatever passes elsewhere.

## The rule

- Do write a component once for every render mode; what differs between modes belongs in a render mode's half and its registrar, never in a branch inside the component.
- Do read the render a component is in from the framework's `RendererInfo`, never from the type of a service, the operating system, or a setting.
- Do render a component's state under a static render as markup a reader can read, with its accessible names, roles and states, and render a control whose action needs interactivity disabled, as the button does with a click handler, `aria-disabled` where it is an element of a widget's role; a link, a native form control that posts what it holds, a form's submit and a popover's opener keep what the browser gives them, and a native form control with no name, which posts nothing, renders disabled too.
- Do keep the look that carries a disabled control's state, a pressed toggle, a selected tab, the current page, a day outside the range, so the state still shows where a static render disables the control; a control with no disabled look of its own loses only its pointer and its hover, and a look that marks a day or an item unavailable stays with the state it marks rather than spreading to every control a static render disables.
- Do draw a control whose press, key or edit a script carries unavailable until the attach carrying it has first answered, then ready, so a reader never meets a control that looks ready and ignores them: in an interactive render it keeps its focus, as a button disabled with a reason does, carrying `aria-disabled`, drawn disabled and ignoring its presses and keys, so a focus a host gives it in its first render lands on it, while a static render draws it disabled; a control the framework alone carries, a button's click, is ready as the render is interactive, and a text field takes what the reader types from the start and hands it on once its edits attach.
- Don't start anything during a static render that waits on the browser, and don't throw from one because a script, an interop call or a subscription is unavailable.
- Don't register a service that stands in for one another registrar supplies, the platform's or a package's; resolve it where it is registered and fall back in the consumer, so every host's registration order works.

## Verification

- Do give every component a check page in the browser check, and drive its interactions, every call it makes to a script and every call back, in every interactive runtime: the Server, WebAssembly, Auto on a first visit and once WebAssembly has downloaded, the Server in WebKit, the engine of Safari and of Apple's web views, and the web view.
- Do render every check page statically too, and require it to show its state, raise no error, show nothing waiting on a script that never runs, a spinner or a symbol reference nothing resolves, and offer no enabled control whose action needs interactivity.
- Do run a component's early runs, `scripts/build/browser.ps1 -Early`, which hold back the Forma scripts it imports as it attaches, and have the check act as a reader does, on what the reader sees: a control enabled, a data view no longer busy. Fix a check that fails there alone in the component, so it shows a control as ready only once its script can answer it and a text typed before its edits listen reaches it once they do; a wait for the script in the check is never the fix, and a check of a gesture skips its early runs.
- Do assert, in every case, the runtime it ran in, so a check that silently ran elsewhere fails.
- Do run the web view's cases where its web view runs and report them skipped elsewhere, never passed.
- Don't read a pass in one runtime as evidence for another; trimming, WebAssembly's timing, a circuit's reconnection and a web view's own browser each fail where nothing else does.
