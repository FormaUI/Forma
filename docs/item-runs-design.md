# Forma Item Runs Design

`FormaItemRuns` draws a long collection in full, its items in runs of about a hundred, each run a component of its own. A
component that draws hundreds of items at once without virtualizing them draws them through it, and so does a host drawing a long
menu's items.

## Purpose

Blazor's browser renderer keeps a logical tree beside the DOM, and as it inserts a child into a parent it walks every child the
parent already holds, looking for children the DOM has lost (`insertLogicalChild` in `LogicalElements.ts`, since .NET 11).
Drawing a few thousand items into one parent therefore takes a time that grows with the square of their number: in Chromium, a
thousand items cost the renderer about 30 milliseconds and eight thousand about two seconds, on the Server and WebAssembly
alike. [dotnet/aspnetcore#70503](https://github.com/dotnet/aspnetcore/issues/70503) records the cost, and its fix removes it for
a `MarkupString` alone.

The renderer walks the children of the parent an item is inserted into, and a component is the parent of what it draws. Drawn
in runs, each item walks at most its run.

## What a run is

A run is a component, and its items are its parent element's own children: they stand in the DOM where one loop would have drawn
them, the same elements in the same parent, and all that stands between runs is the comment Blazor writes where every component
starts. A style that selects an item as its parent's child, an item's place among its siblings, the accessibility tree and a
script that walks a parent's elements meet the page one loop would have drawn.

Each item's content keys its root by the item's key, as a loop's body would, and a run draws that content in its own frames, so
the keys are compared across the whole run and an item added or removed leaves the others' components as they were.

## Where a run ends

An item starts a run where its key's hash falls on one value in 64, once the run before it holds 16 items, and a run reaches at
most 192 items whatever the keys. Runs hold about eighty items, never more than 192, and keys whose hashes are all alike still
split into runs of 16 or of 192. Runs are cut from the first item on, however few items a collection holds, so items added at its
end, as a list loading its next page adds them, leave every item before them in its run.

A run ends at a key rather than at a count of items because Blazor can't move a component from one parent to another: an item
that moves to another run is drawn anew, its element replaced, its focus lost and its controls readying again. Runs cut at
every hundredth place would move an item across every later cut each time an item is added or removed. Cut at keys, an item
stays in its run as items come and go around it, unless the change brings a run to its minimum or its maximum where the next
one starts. A sort moves most items to other runs, and those are drawn anew.

A key that already started a run doesn't start another, so a collection whose keys repeat still draws, each run under a key of
its own.

## Where Forma draws in runs

| Component | What it draws in runs |
|---|---|
| `FormaDataList` and `FormaDataCards` | The items drawn in full, and each group's |
| `FormaDataGrid` | The rows drawn in full, its body's and each group's |
| `FormaDataTree` | Each level's nodes, drawn in full |
| `FormaSelect` | The options its list offers |
| `FormaMultiSelect` | The options its list offers and the values chosen |
| `FormaSortableList` | Its items |
| `FormaEmojiPicker` | The emojis a category or a search shows |
| `FormaFileUploader` | The files it uploads |
| The rich text editor | The gutter's rows of markers and the source view's lines |
| `FormaLineChart` and `FormaBarChart` | The chart's periods and its table's rows |

A host drawing a long menu draws its items through `FormaItemRuns` inside `FormaDropDownMenu`'s content, since the menu draws
what the host hands it.

## Where a collection stays in one parent

- **A virtualized view or list** draws the items near the viewport and the overscan, a few dozen, through `FormaVirtualize`.
- **A list a static render draws,** such as a select's own options in a form that posts, is written as markup the browser
  parses, so Blazor inserts nothing into it.
- **Controls laid out to be seen at once,** a toolbar's, a tab strip's, a breadcrumb's, a pagination's, a stepper's, a radio
  group's, a month's days and the toasts on screen, stay a handful.

## When it goes

Once a .NET release's renderer inserts a child without walking the children beside it, `FormaItemRuns` draws its items itself
and the runs come out, as [the features status](features-status.md#deferred) records.
