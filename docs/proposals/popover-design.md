# Forma Popover Design

## Scope

`FormaPopover`, the one owner of the popover contract every dropdown, menu and picker in
the library hangs from, and the anchored placement behavior it composes.

## Purpose

A control that opens a surface beside itself needs the same four things every time: a
place in the top layer that no ancestor can clip, a position that follows its anchor, focus
that comes back to the right control, and dismissal that agrees with every other open
surface. One component owns them so no consumer can leave one out.

## Decision summary

- **A manual popover in the top layer.** The element stays mounted and shows its content
  only while open, so a scrolling or clipping ancestor cannot cut it off: it works inside
  a grid's scroll region, a dialog body or any scrolling box. Light-dismiss is the input
  router's rather than the platform's, since some iOS versions ignore a tap outside a
  popover.
- **Anchored by script.** The top layer keeps no layout tie to the anchor, so the shared
  anchored-popover behavior measures and applies the position: it hangs from the anchor's
  reading-start or reading-end edge, mirrored in RTL, as the consumer chooses, or by
  default from the edge away from the nearer side of the viewport so the popover extends
  toward the room; it flips above when there is no room below, clamps into the viewport,
  and follows scroll, resize, its own content's growth and a change of reading direction, read
  from the anchor's computed direction, so a local `dir` is respected. The trigger that opens it is
  where focus returns, and the consumer hears once the popover is positioned, for content
  that takes focus or attaches a behavior of its own. One positioning path serves every
  browser.
- **An element or a rectangle.** The anchor is an element, or a rectangle measured at each
  placement, given with the element whose direction it is read in, as the position of a trigger
  in a field's text is read in its field's. A rectangle can move with nothing scrolled or
  resized, as a stretch does when its line wraps, so its consumer asks for the popover to be
  placed again.
- **Within the part of the page the reader sees.** The viewport a placement measures is the
  visual viewport, its offsets and its size, which a pinch zoom moves and shrinks and a
  phone's keyboard shrinks while the window keeps its size, so the popover follows the visual
  viewport's scrolling and resizing too.
  - **The side** follows the content's own height, so the room an earlier placement published
    never decides it. The popover takes the side its consumer asks for where it fits there, and
    the other side where it fits only there. Where it fits on neither, it takes the side with
    more room, unless its content stays taller than that room, which keeps the side asked for.
  - **The content's own height** is the height the popover stands at below its room. At its
    room, the content is laid out again with no room published once that height can have
    changed, and where nothing in it stands scrolled, so content that grows past its room still
    finds the side it fits whole on. The height is measured again as the content is drawn again
    or stands at another size than its placement left it at, as the window resizes, as the
    direction changes and as a font loads; a change made outside the popover, such as a class
    on an ancestor, waits for the next of these. Otherwise the height is the larger of the one
    the popover stands at and the one it last had:
    - a scroll of the page changes nothing in the content;
    - laying content out at its whole height while something in it stands scrolled would move
      it, since WebKit and Firefox pull a scrolled list into the shorter range that layout gives
      it and don't scroll it back. Content that grows past its room while something in it stands
      scrolled keeps its side.
  - **Across,** a popover the visible part holds stands inside it. A wider one keeps its place
    against the anchor within the window, so a pan brings the rest of it into view.
- **Capped at its room.** Each placement publishes the room on the side the popover takes,
  clear of the anchor and the visible edge, as `--forma-popover-available-block-size`, and the
  viewport's height stands in for it where none is published. Content that can be taller than
  that room caps its height by it, as it reads `--forma-popover-anchor-inline-size` for its
  least width. A list or a menu scrolls through what the room leaves out, and a calendar's
  surface scrolls within it, so the library's popovers stand whole in their room. Content that
  doesn't cap itself, as a tooltip's, stands at its own height.
- **Marked once placed.** A placement measures the popover's size, which content drawn after
  it opens can change before the browser next lays the page out, so the popover is placed again
  each time it is laid out at a new size. It carries `data-forma-placed` while it stands where
  its last placement put it at the size it was last laid out at, and loses it while a placement
  waits, after a scroll, a resize, or a change of direction or of its own size, so whatever
  reads where it stands, a browser check among them, reads it once the mark is there. A
  tooltip, placed the same way, carries the same mark.
- **Dismissal through the router.** The popover registers an input scope and activates it
  while open, so Escape and a press away are answered by the router wherever focus is, as the
  input router design's [popover integration](input-router-design.md#popover-integration) sets
  out. A consumer can turn press-away dismissal off. The content's
  own keys, a list's arrows, Home, End and Tab, are routes it declares and answers through
  the popover.
- **Open one round trip after its render.** The scope registers active in one call, and the
  placement attaches and opens in another. The scope's call leaves first, and the placement's
  follows without waiting for its answer, so the browser has the scope in place before the
  focus moves into the content. The scripts both calls need load as the popover first renders.
  A click on the Server then opens a popover after two round trips, the click's and the one
  after its render, as [the decision](../decisions.md#a-popover-opens-a-round-trip-after-its-render)
  sets out.
- **Every close takes one path, and focus goes back when it was inside.** However the
  popover closes, a popover that returns focus gives it back to the trigger when focus is
  inside the popover at the close, on Escape, a chosen option or a picked day, and leaves
  focus where it is otherwise, so Tab moving on and a trigger click closing its own
  popover keep focus where the reader put it; a press away leaves focus with what was
  pressed.
- **A popover that keeps focus wraps Tab.** A menu wraps Tab among the popover's controls;
  a list that closes on Tab leaves it unwrapped.
- **Content decides its own look.** The popover draws no box of its own.
- **The content draws again only when it changes.** The popover draws again as it opens or
  closes, as its root changes, or as its owner hands it content made anew, so an owner that
  draws again for its own state, as a menu's trigger turns open, and hands over the content it
  made before draws none of the content again: a menu of thousands of items draws them once as
  it opens.
- **Beside the dialog.** The dialog is a native `<dialog>` that gets its scrim, focus
  trap, Escape and focus restoration from the browser and makes the page inert; the
  popover is a manual popover that gets the top layer alone from the browser and hangs
  from a control while the page stays live.
