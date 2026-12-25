# Forma Toolbar Design

## Scope

`FormaToolbar` and the item model in `Forma.Framework.Toolbar` it renders, the toggle
button every action is drawn with, and the three toolbars composed over it:
`FormaSearchToolbar`, `FormaSelectionToolbar` and `FormaStatusStrip`.

## Purpose

A row of controls is described as data and rendered by one component, so every toolbar in
the library has the same targets, the same states and the same keyboard, and a caller adds
a command by adding an item rather than markup.

> What can stand on a toolbar, how is each kind drawn, and what does the toolbar hold no
> opinion on?

## The item model

Every item has an identity, a title, a tooltip and an icon, and can be disabled on its
own; its kind decides how it is drawn. A **group** clusters items under its title, and
one list mixes bare items and groups, which do not nest. An **action** runs a
command, shows its shortcut, and may require a state the host reports before it can run;
it is a **command**, which fires once, or a **toggle**, which is on or off and may show
another title and icon while on. A **menu** offers options, each with an identity, a
title, a command and whether it is active, and optionally an icon, a preview style or a
swatch. A **readout** shows a value and may announce it. A **custom item** hosts a
component of the host's own.

## Decision summary

- **Every action is a `FormaToggleButton`.** A ghost `FormaButton` that adds only what a
  toolbar command needs, a glyph, a label shown or read aloud, and a toggle's pressed
  state, so hover, disabled and focus come from the one button and the toolbar keeps no
  button styling of its own. A toggle's on state is marked `aria-pressed` and drawn with a
  fill as well as color. `ShowLabels` puts an icon and its label in the same button,
  padded for its text; an icon-only button is drawn square, and only then carries an
  `aria-label`. An action with no icon shows its label regardless. A tooltip that would
  only repeat a visible label is dropped.
- **Each kind renders its own way.** A group becomes a `role="group"` cluster named by its
  title and separated from its neighbors by a rule; a bare item joins the row without
  inheriting a separator; a menu becomes a
  `FormaDropDownMenu` showing the active option's title or a color swatch, the first
  option standing in while none is active; a readout
  becomes a span that gains `role="status"` and a polite live region when it announces;
  a custom item renders its component by its type, with its parameters, keyed by its id. The root carries `role="toolbar"` and the
  label whichever way it renders.
- **`Scrollable` decides the root.** Set, the items go on a `FormaCommandBar` rather than
  reinventing its scrolling track and overflow arrows, with `CommandBarOptions` deciding
  how the track scrolls. The arrows stay out of the Tab order, so the roving focus's arrow keys, Home and
  End move between the commands alone, scrolling the command they reach into view; unset, the toolbar renders its own
  row and the items wrap, so a toolbar that cannot overflow carries none of the bar's
  observers or interop. The collapse sits once, on whichever element is the root:
  forwarded to the command bar when scrolling, owned through the toolbar's own
  `FormaVisibility` when not.
- **Shortcuts are routes.** An action's ARIA shortcut, such as "Control+Shift+B", is
  parsed into a route on the input router, registered on `Target`'s scope as
  `toolbar.{command}` once `Target` is set; the toolbar never listens document-wide, so
  shortcuts stay inert until then, and a host remaps them by action like any other.
  Control and Meta both parse as the platform's shortcut key. A matched shortcut raises
  `OnCommand` with the action's command as a click does, and is refused when the toolbar's
  `Disabled` or the action's `IsDisabled` says so, or when the state it requires is absent.
  `Hidden` releases the routes even while `Target` stays set. An action whose shortcut the
  router doesn't carry yet, as the toolbar first registers or once the host adds the action,
  draws its button unavailable, keeping its focus, until the registration carrying the shortcut
  has answered, as [render modes](component-foundations-design.md#render-modes) sets out.
- **The toolbar is one Tab stop.** Whichever element is the root takes the DOM
  engine's focus interaction roving horizontally, as `role="toolbar"` obliges: Left and Right,
  mirrored under a right-to-left direction, move among the enabled controls and wrap at
  either end, Home and End reach the ends, and the control focused last keeps the stop
  while the rest are parked at tabindex -1, so Tab leaves the toolbar on its own and a
  surface arranging its own order around it, such as `FormaComposer`, counts the toolbar
  once. A text field on the toolbar keeps its caret keys, and an open menu keeps its own;
  the composed toolbars inherit all of it.
- **Keys are identities.** Each item and option is keyed by its `Id` and each group by its
  own, so a host adding or removing one never tears down a neighbor's open menu.
- **The toolbar holds no opinion on what its items are.** No plugin registry, no
  multi-row layout engine, no undo or redo special case; those are `FormaComposer`'s. Titles
  are caller-supplied and rendered as given, so the host localizes them and the component
  owns no strings. `IsDisabled` lets one item stand down without disabling the whole
  toolbar, and `ActiveStates`, the states the host reports by id, turns a toggle or an
  option on and holds back an action whose `RequiresState` is not among them.

## The composed toolbars

- **`FormaSearchToolbar`** pairs `FormaSearchBox` with a toolbar of list actions rendered
  with `ShowLabels`, so each action reads as a named button. The search box is handed its
  options whole and owns the debounce. The search field is not optional, since a search
  toolbar with only actions is a toolbar; `OnSearch` is required and so is the
  placeholder, the field's only accessible name.
- **`FormaSelectionToolbar`** pairs with the data view's checked selection, taking only the
  count, or a `Caption` standing in for the count text, so it stays non-generic, renders
  its actions with `ShowLabels`, and keeps `FormaCloseButton` beside them as the clear
  control while `OnClear` is handled. It collapses in place, imposing no positioning on
  the caller, and `inert` sits on the controls alone, leaving the caption's
  live region in the accessibility tree so the first count change is announced.
- **`FormaStatusStrip`** is a toolbar of readouts and commands whose announcer is the
  toolbar's own. `EmptyMode` decides whether an empty `Items` renders nothing, the
  default, or keeps the strip's chrome as an empty bar; either way no nested toolbar is
  rendered while there is nothing to show. `Hidden` collapses the strip even while it
  holds items, keeping it mounted, and the strip's own collapse is the only one, so its
  contents never run a second transition.
