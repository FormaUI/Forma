# Forma Side Navigation Design

## Scope

`FormaSideNavigation`, which lists a section's pages under group headings beside the page and folds them into a
disclosure above the page at a narrow width; and `SideNavigationGroup` and `SideNavigationLink`, the records a host
gives it its links in.

## Purpose

A section with more pages than a tab strip carries, such as a workspace's settings, lists its pages beside the page,
grouped, with the current one marked. The list has to work on a phone, in a narrow pane and on a page rendered
statically. One component draws it, so a host keeps no sidebar of its own.

## The section

- **It lays out the section.** The component takes the page as its child content. It draws the links in a column at
  the reading-start side and the page beside them, mirrored right to left.
- **It folds by its own width.** A container query on its root folds the column into a disclosure above the page once
  the component is narrow, whatever the viewport's width. A section in a narrow pane folds as one on a phone does, and
  no script decides it.
- **The page stays the host's.** The component draws no landmark around the page, so the host's `main` and its outline
  are unchanged.

## The links

- **A navigation landmark the host names.** The links stand in a `<nav>` whose accessible name the host gives.
- **Grouped.** A host gives its links in groups, each with an optional title. A list without headings is one group
  without a title. A group's title labels its list through `aria-labelledby`, so a screen reader names the list by its
  group, and the component chooses no heading level inside the host's outline.
- **Plain anchors.** Each link is an `<a href>`, which works the same in static and interactive rendering and in an
  enhanced navigation. Its address passes the context's address check, as every link the library draws does.
- **The current page is marked** with `aria-current="page"` and a look that rests on more than color. A link is current
  as `FormaLinkTabs` decides a tab is, through one rule both components share:
  - addresses are compared without their query and fragment, ignoring case;
  - a link matching by prefix is current on the pages beneath its address too;
  - of several matching links, the one with the longest address is current;
  - on a page the server rendered at another address, such as a status page, the address the reader asked for
    decides.
- **A count beside a link.** A link can carry a count, as a link tab can, such as the failures waiting for review. It
  is drawn in the culture's digits beside the title, and a screen reader reads the link's count label in its place.
- **An icon before the title,** where the host gives one.
- **The host's text alone.** The component draws only the titles, labels and counts its host gives it, so every
  string it shows is the host's.

## The fold

- **A native disclosure.** The links stand in a `<details>` whose `<summary>` names the current page, or the
  navigation's name where no link is current. At a narrow width the browser opens and closes it without script, in
  static and interactive pages alike. It pushes the page down rather than covering it, so it needs no placement.
- **The same links at every width.** At a wide width the summary is hidden, and the closed disclosure's content is drawn
  in place through `::details-content`, which Chromium and WebKit draw and reach with the keyboard. Each link stands in
  the page once.
- **Closed on arrival.** A statically rendered page arrives with the disclosure closed. An interactive page closes it
  as the location changes, by drawing it anew, so a reader who chose a link meets the page rather than the open list.
  Focus then goes where the host's `FocusOnNavigate` places it, as Blazor's template does, and in a host without
  one to the document, as after a page load.

## The look

- **Drawn from the tokens.** The column is a backdrop region beside the page's. A link's target is the menu item's,
  `--target-size-md`, and `--target-size-touch` under a coarse pointer. Group titles and counts take the small type and
  the supporting text color.
- **The current link** carries a bar at its reading-start edge and the selected text weight beside its tint, so it reads
  without color, and a border of its own in forced colors.
- **Focus** shows the library's focus ring on the link and on the summary.
