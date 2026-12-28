# Forma Data View Design

## Scope

`FormaDataView<TItem>`, the engine that browses a set of items, and the views that present
what it browses: `FormaDataGrid`, rows with aligned columns and headers; `FormaDataList`,
items arranged down the height; `FormaDataCards`, items with an image, a title and what
else describes them; and `FormaDataTree`, items as nodes under their parents, opened a
node at a time. The engine owns everything a view does not draw: the source, the
selection, the sort, the page, the address, virtualization, grouping and the states. A view
owns its presentation and the settings only that presentation has, so the grid carries
columns and nothing else does. Beside them, `FormaDataSortMenu` offers the sorts a data view
can take, and `FormaDataViewSwitch` chooses its active view.

## Vocabulary

The data view speaks the repository vocabulary: a data view, its views and the active view,
a grid, a list, cards, a tree and a thumbnail.

## Purpose

Every surface that browses records is the same thing underneath. An admin list page is a
table of records, a page at a time, with a checkbox to act on several rows and a sort by a
column. A file browser shows the same items three ways, as tiles, as names and as a table,
and a media library browses thumbnails grouped by date. Each needs a source that is a set or
a provider, a selection remembered across pages and bounded by a limit, a sort, a page, a
place in the address, virtualization when the set is large, and something to say when it
is empty or still loading. Built three times, those drift three ways; the data view is
that engine built once, with the presentation left to a view that draws items and nothing
else.

It is the library's own engine, so how items are laid out, which are on screen, how a
column gives way when the width runs out, what a select-all names and the presentation of
one set as cards all follow the library's rules for tokens, direction and fit.

## Parity with the legacy application, and what changes

The legacy application is the floor, not the specification. Its list pages say what the grid must be able to
do, because every one of them is a table its administrators used daily; they do not say
how, and they are not a visual target.

### Full parity, nothing dropped

Every cell kind, every row state, the checkbox column with its page-wide master control,
the row click-through, the sort, the page kept in the address, the empty state, the busy
state, the headerless dense picker, the image library's tiles and the toolbar's bulk
actions are in scope. The cell kinds are the caller's templates over the library's
components, the status badge, the icon buttons and the thumbnail; the row tints are the
caller's row class; the bulk actions are the selection toolbar the page composes. Nothing
the legacy application's administrators could do from a list is lost.

Two behaviors are not reproduced as authored. The hover-revealed editor button and the
tooltip-only action labels leave a keyboard or touch reader with no way to reach or name
an action; a row action is a labeled icon button, present whether or not a pointer hovers.
And the toolbar that crossfades between search and bulk actions is not the grid's; the
page composes the selection toolbar over it, which is the same swap done once for every
list.

### Modernizations

- **The direction of a sort is shown**, and the sorted column is marked, through the glyph
  and `aria-sort`.
- **The header stays put** while the rows scroll.
- **Columns give way by priority** before the table scrolls sideways, and a dropped column
  stays reachable, where the legacy application could only scroll.
- **Numbers, dates and amounts align to the end** so digits line up, where the legacy application centered
  them; a caller can center a column.
- **The pager is the library's**, with the page controls a reader expects and the ones a
  caller turns off.
- **Every action has an accessible name**, every control meets the target floor, and the
  keyboard reaches everything a pointer reaches.
- **The view says when it has nothing and when it is waiting**, in its own body, rather
  than leaving a bare header under a spinner elsewhere.
- **One set, three presentations.** A page that shows records as a table can show them as
  cards with a view switch, where the legacy application had one layout per page.
- **Logical properties throughout**, so the same stylesheet serves both directions rather
  than one mirrored by hand.

## Decision summary

- **One engine, several views.** `FormaDataView` browses; a view presents. The engine
  renders no item itself and knows nothing of columns, tiles, rows or nodes; it hands each
  view the items on screen and the state around them, and takes back what the reader did.
- **A hierarchy is the engine's.** A source with parentage, a set with a `ParentKey` or
  a provider asked for a node's children, gives the engine a hierarchy: a **current node**
  whose children the grid, the list and the cards show, and the whole of it for the tree,
  loaded a node at a time as nodes open. A file browser's folder tree and its content area
  are that one source seen two ways.
- **A view reads a view contract and acts through an interaction contract.** The engine
  implements `IDataView<TItem>` and `IDataViewInteraction<TItem>`, the pair the library
  gives every subject and its parts, and cascades them; a view declared inside the engine
  registers on initialization and reads the pair. A host's own view is any component that
  does the same, so a fourth presentation needs nothing from the library.
- **A view's settings sit on the view.** Columns are the grid's, the item template is the
  cards' and the list's, density is each view's own. The engine takes only what every
  presentation shares, so it never grows a parameter for one of them.
- **The active view is state the engine keeps**, bindable by a page and written to the
  address beside the sort and the page, so a reader who switched to cards comes back to
  cards. A data view with one view has nothing to switch; one with several pairs with the
  view switch the page composes.
- **Everything the framework's grid did, the grid does**, under the library's names: the
  activation callback `OnItemClick` and `ItemClass`, which the grid draws on its rows, both
  on the engine, a theme as the design tokens a host redefines, and a column's options opened
  and closed on request, `ShowColumnOptionsAsync` and `HideColumnOptionsAsync`.
- **Two ways in, exactly one supplied.** `Items` hands over a queryable set the engine
  sorts, counts and pages itself, through a query executor the host can replace for its
  store. `ItemsProvider` answers one request at a time and returns the items with the
  total where the store can count; the engine then holds only the slice it shows. Its
  request and page records take the same shape as the catalog's.
- **Sort, page and view live in the address** under a prefix the caller names, so two data
  views on one page keep apart and a link reproduces what a reader saw.
- **Selection is the engine's and keyed.** Checked selection and pointer selection are
  the engine's state, remembered by `ItemKey`, unique within the set since the views key
  what they draw by it, across pages, sorts and views, bounded by a
  minimum and a maximum, and reported as a list of items. A view draws the state and hands
  gestures back; it never keeps a selection of its own.
- **How the master control reaches the whole set is the page's choice**, `SelectAllMode`:
  a menu of scopes, the page with the whole set offered in the footer, the whole set at one
  press, or nothing because the page selects through the engine's methods. The menu is the
  default.
- **Grouping is the engine's.** A group key folds the items under headings a view draws,
  a folded group staying folded across views and opening on a new grouping.
- **The engine draws the states and the footer**; a view draws items. Empty, busy and
  the loading placeholder belong to the engine, as do the paginator and the status region.
- **Virtualization is the library's own, `FormaVirtualize`**, driven by the engine in the
  unit each view names, since a row and a row of cards are different heights, measuring
  that unit as it draws it, and keeping the item that holds the focus rendered wherever it
  lies.
- **The grid fits its width before it scrolls**, by column priority, with what left
  reachable through a columns menu, and frozen columns held through the freeze pane. The
  cards view packs before it stacks, keeping several cards across a narrow column.
- **Item actions are the caller's.** An action column, a card's action bar and a list
  row's actions are templates over the library's icon buttons.
- **The data view is not a page.** A search box, filters, a bulk-action bar, a view switch
  and a "new" button stand above it and belong to the page, composed from the toolbar, the
  selection toolbar, and the data view's sort menu and view switch.

## The engine

### The source

`Items` is an `IQueryable<TItem>`. The engine applies the sort, counts, takes the page and
enumerates through `IDataViewQueryExecutor`, a service that says whether it handles a
queryable and counts and reads it asynchronously; the library registers an in-memory one
that handles every queryable, and a host registers its store's ahead of it so a query
backed by a database runs there without blocking the user scope's renderer.

A new `Items` queryable, or a different provider, is a new source, which the engine asks again,
keeping what the reader did: the selection, the page, the current node, and the nodes
opened in a tree, whose children go on showing until the new source answers for them. A
page therefore keeps one queryable across its renders until its set changes; one built in
markup is asked again on every render of the page. The engine tells two queryables apart by
reference alone, since a comparison of two queries that missed a changed captured value
would show stale items; a page that builds its query from its own inputs builds it again
when they change. It tells two providers apart as delegates compare, by their method and
target, so a provider given as a method, a new delegate at each render, stays one source
across the page's renders. A lambda stays one source where each render's lambda has the same
target, as one that reads only the page's members has when nothing else in its scope captures
a local, or where the compiler caches it, as it does one that captures nothing; otherwise each
render's lambda is a new source. A page whose
provider reads its own inputs, a method or a lambda alike, asks it again through
`RefreshDataAsync` when they change.

`ItemsProvider` is a delegate the engine calls with a **request**, the start index, the
count, the sort and a cancellation token, which can apply its sort to a queryable the
provider holds or hand over the sorted properties for a query the provider writes itself,
and that returns a **page**: the items and the total, or no total where the store cannot
count cheaply, in which case the engine drops its pager and pages by the items it
received. A request names the source's positions it starts at and reads, and a page says
how many positions it read where its slice leaves some out, whether more follow where it
cannot count, and how many positions the source holds where that differs from how many
items it shows; the pages are cut in positions, so a short or empty page is a page, and only
a total of what shows is shown as one. A request superseded by a newer one is canceled rather than ignored, and the
newest answer is the one shown. A new source is asked in the render that gives it.
`RefreshDataAsync` asks the source again for the items
being shown, a tree's open nodes among them, which is how a host reports that the records
changed; a page that no longer exists, because the last items on it were deleted, gives way
to the last page that does. An appending data view's refresh starts its run again from the
first page, since a host also refreshes for a new search or order, which starts at the top,
and asking again for every page appended would be a request as large as all the reader has
scrolled through.

While a provider is answering the engine is busy: the items it had stay in place under a
busy state, and a data view that has never had items shows its loading content instead. An
interactive data view is busy too until the script acting on its items' presses and keys has
first attached, and a tree in it is `aria-disabled` until then and until its own keys and
presses are routed, which a tree whose nodes the data view loaded, as a sidebar's, draws
before them. A
source that answers with no items shows the empty content, the caller's fragment or the
library's default sentence.

### Selection

Checked selection, `EnableCheckedSelection`, gives every item a box the view draws, and a
master control the view places, the grid in its header cell. A press on an item activates
it, or checks its box where the checked selection options say `ChecksOnPress`, as a
selection mode does, Enter still activating it; a press on an item that cannot be selected
activates it there too, so a reader opens a folder a picker will not let them choose, unless
the host selected it, which the press unchecks as its box does. The master
control is a tri-state box: unchecked with nothing selected on the page, indeterminate with
some, checked with all. What pressing it reaches is `SelectAllMode` in the checked
selection options:

- **`FromMenu`**, the default: the box selects or clears the page, and a menu button beside
  it opens the scopes, the page with its count, the whole set with its count where the
  engine holds the set, and clearing the selection.
- **`FromPager`**: the box selects or clears the page, and once the page is fully selected
  and the set holds more, the footer's status region offers selecting the whole set, named
  by its count.
- **`Direct`**: the box selects or clears the whole set at one press where the engine holds
  the set, and the page where it does not.
- **`None`**: the master control is not drawn, and the page selects through the engine's
  selection methods and its own controls.

A master box that reaches the whole set is checked only once the selection holds every member
of it. A virtualizing view holds no items on screen to check, so where the engine holds the set
it reads the set for the members of a selection the host hands over as it adopts it, and checks
the box only once that count reaches the set's.

A provider data view cannot name its whole set, so every mode reaches the page alone
there, and the menu and the footer offer no more than that.

Pointer selection, `EnableItemSelection`, is a file browser's selection over the items
themselves: a plain click replaces the selection with the item, Ctrl or Cmd toggles it,
Shift selects the range from the anchor, Alt does nothing, and a double press, or Enter on
the item's marker, activates it; the arrow keys, Home and End
move focus among the items, Shift extending the range and Ctrl or Cmd moving focus alone.
The arrows move by where the items stand, to the item above, below or beside the focused
one, so a table's rows, a list's columns and packed cards follow the same keys.
The keys are routes the selection behavior declares, so the host's input policy reaches
the router before them. Both kinds combine.

The selection is a list of items reported through `SelectedItems` and
`SelectedItemsChanged`, remembered by key, and an item not on the page stays selected until
it is cleared. `CheckedSelectionOptions.Maximum` blocks further selection once reached,
muting the remaining items and reporting the blocked attempt through
`OnSelectionRejected`, while a full clear is always allowed; `Minimum` blocks unchecking an
item below the floor, but not a plain-click or range replacement or the master clear, which
reset the selection rather than remove from it. A maximum of one makes the selection a
choice that a new one replaces: checking a second item chooses it in place of the first in
one change, a range chooses the item it reached, an item that cannot be chosen leaving the
choice as it is, the master control is not drawn, and a request of several items through
the selection methods is refused whole. The options' caption swaps the master box
for a static label or an interactive toggle. The selection pairs with the selection
toolbar above the data view, which the page composes.

Each item answers four rules the host gives, `IsItemDisabled`, `CanSelectItem`,
`CanActivateItem` and `CanFocusItem`, so a picker can let a reader open a folder it will not
let them choose. A disabled item is drawn muted and is neither selected nor activated, and
an item that takes the focus with no selection on is announced disabled. A disabled item
gives the reason `ItemDisabledReason` returns for it as a control disabled with a reason does,
[the tooltip design](tooltip-design.md#disabled-with-a-reason) sets out: its element and its
selection box are described by the tooltip it holds, shown on hover, focus and tap. An
item that cannot be selected keeps every other state: it activates, takes the focus and is
drawn as it is, its box unable to act and nothing said of whether it is selected, so it is
never announced as an unchosen choice. Every path applies the rules: a press, a key, a range,
select-all and the selection methods select only the items that can be, a press on one that
cannot leaving the selection as it is; activation refuses an item that cannot be activated;
and the current node changes at one point, which refuses such a node before anything
changes, the selection included.

An item a press acts on takes the pointer: one a press selects or checks, a folder it opens,
one whose press reaches the host's `OnItemClick`, and in a tree that drives the other views,
every node a press makes current. A disabled item takes the not-allowed pointer, and an item
a press does nothing to, or one drawn statically, keeps the arrow.

### Sorting, paging and the address

The engine holds one sort, `DataViewSort`, a first key and any number of further keys, each
ascending or descending, applied to a set or handed to a provider. A view offers it as the
presentation allows: the grid through its column headers, the list and the cards through
the sort menu the page composes over `SortByAsync`. A data view opens sorted by its default
sort, `DefaultSort`, which applies before any view draws, so a data view showing cards opens
in the order its grid would and the grid's header marks the sort once it draws; a sort the
address names wins over it, and the address leaves the default out. A data view that
`RequiresSort` keeps a sort applied: the grid's header and the sort menu turn its direction
rather than clearing it, and clearing it returns to the default. The sort menu offers the
sorts it is given and never the source's own order, and it reaches the data view through
`IDataViewSorter`, as the view switch reaches it through `IDataViewSwitcher`, a contract each
of its own beside the pair a view reads.

A sort goes by a **sort name**, apart from any label a reader sees, so a link means the same
sort in every culture: the address carries it, and a sort menu's option names a column's
sort by it. A property column's sort name is its property's path unless the caller gives
one, a property computed rather than read sorting only once its caller names the sort, and
any other column that sorts is given one. One grid never offers two sortable
columns of one sort name, nor one menu two options of one; a column and a menu option of
one sort name are the same sort.

With paging on, the engine shows `PageSize` items and the footer's paginator, which stays
hidden while everything fits on one page; the page is bindable through `Page` and
`PageChanged`, and the total the source reported is read through `TotalItemCount` and
announced through `TotalItemCountChanged`, so a page can show a capacity beside the view.
A page change scrolls the items back to their top. Turning paging off shows every item in
one scroll region and returns to the first page, so a page number left behind means
nothing later.

`AppendMode` appends the pages instead: each one joins the items after the last, from a
Load More action each flat view draws after its items, since a part of the engine's region
would stand beside a companion tree, and, `Automatic`, as the reader reaches the end of
them. An appended page is no change of page, so `Page` stands still while the run grows,
and a page that arrives keeps the scroll where it is.

A press of the action hands the focus on to the first item the page brought, where the
reader goes on reading, or to the last item where the page that ended the run brought none,
since the action hides with that page. An item whose view gives its items no focus takes it
for the move alone, out of the Tab sequence. The focus moves only while it stays on the
action, so a reader who took it elsewhere while the page loaded keeps it there, and a page
the reader reaching the end asked for leaves the focus where it is.

The action and the reader reaching the end share one request for the page
on its way. A page that fails leaves the items shown and offers itself again, and a new
source, sort, grouping or current node starts the run again, canceling a page still on its
way so its late answer adds nothing. A page that read positions it left out whole reads on,
so the run never stops at an empty page while the source holds more, and a page that read
nothing ends it. The footer says how many items show, and of how many only where the
source counts what shows.

Where the caller gives `AddressOptions` a prefix, the sort, the page and the active view
are written to the address as `{prefix}-sort`, `{prefix}-order`, `{prefix}-page` and
`{prefix}-view`, read back on navigation, and dropped from the address when they return to
their defaults; the names are the options' to change. A page the server renders for the address
the reader asked for at another, as a status page a request re-executed, reads them from the
address the reader asked for, which the browser shows. A data view with no prefix keeps its
state in memory alone. Two data views on one page take two prefixes.

A sort the address names by a column's sort name is applied by the grid as that column
registers, and one it names by a sort menu's option by the menu, each in its parameters' pass,
so a statically rendered page, which runs no step after it renders, opens sorted.

### Hierarchy

A source has parentage when a set names a `ParentKey` beside its `ItemKey`, or when a
provider takes the node whose children it is asked for in the request. A provider's request
says which question it answers: the content the flat views show at the current node, or the
children the tree shows of a node, so a source that lists more beside a tree than under it,
every file at the roots beside a tree of folders, tells them apart even at the roots; a set
answers both with the items its parent key names. `HasChildren` says whether an item can
open; absent, a node opens until its children come back empty. The engine then
holds a current node, `CurrentItem` with `CurrentItemChanged`, null for the roots, which
have members of their own on the contracts rather than standing for a null node, and the
flat views show its children, sorted, paged and grouped as any set is; activating a node
that has children in a flat view makes it current, which is how a file browser opens a
folder. Every move into a node, a view's activation, a sidebar's choice or the host's own
call of `MakeCurrentAsync`, passes one point before anything changes:
`OnCurrentItemChanging` hands the host the node and the one before it, and a host that
refuses leaves the current node, the page and the items as they were; a move made, or a
node the host sets as `CurrentItem`, while the host is still answering supersedes the one
it answers, so a slow answer never lands after the reader has gone elsewhere. The tree
shows the hierarchy from the roots, asking the source for a node's children the first
time it opens and keeping them, with a busy state on the node while they load. The sort
applies within a level. A source without parentage is one level, and the tree has nothing
to show for it.

The open nodes are the engine's, so they hold through a refresh, a new source and a change
of view, and a tree placed anew finds them as they were. `InitialOpenKeys` names the nodes
that start open, by their keys: each opens once, as the level holding it first loads, so the
source is asked for the branches on the way to the named nodes alone, never the whole
hierarchy, and a named node the reader closes stays closed. A node that becomes current,
from the host or from the reader, is revealed: once the engine knows the ancestors that
reach it from a root, from the levels already loaded, it opens them from the top down. The
reveal waits for a path still loading and gives way to a node the reader closes before it
lands; it follows a change of the current node alone, so a node the reader closes over the
current one afterwards stays closed. A host that opens on a node deep in the hierarchy names
the ancestors on the way to it, since the engine learns a node's parent only from a level
that holds it. The content at the roots can list more than the roots, so only the content of
a node tells the engine whose children its items are.

### Grouping

`GroupBy` names a key the items fold under: a group is a heading the view draws over its
members, folded or open, and a folded group stays folded when the reader switches views
and opens again on a new grouping. The engine groups a set itself and asks a provider for
the sorted slice a grouping needs. A group heading carries the group's name and count and
is a target, so a reader folds it from the keyboard.

A virtualizing data view draws its groups before it has read their items, so with the
set's count it learns the size of every group: a held queryable counts them through the
store, grouped and ordered as its items are, and a provider answers the request that asks
for them, `IncludesGroupSizes`, with `GroupSizes`, which `CountGroups` computes for a
provider holding a queryable of its own. A heading then counts its whole group rather than
the part of it on screen. A group's size counts what the source lists, as its total does,
so an item left out of the listing is left out of its group's count.

### Virtualization and the scroll region

The items live in a scroll region the engine owns, with what a view pins, the grid's
header, stuck to its top and the footer outside it. The data view caps itself at the height
it is given: against an auto-height ancestor the cap resolves to none and the view takes
the height of its items, and inside a bounded shell the items scroll while the pinned
parts and the footer stay put. A turn of the wheel or a swipe the region can't take, over
items growing with the page or past the end of items that scroll, goes on to the page. A paged data view holds its region at the height of a full
page while another page is known to exist, so a short last page does not shrink it: its
count runs past one page, its source says it holds more, or a page comes before the one
shown. A set known to fit one page
takes its natural height, and a height held is let go once a filter or a deletion leaves
one page. A source that counts nothing and says nothing leaves the view at its natural
height too, since a full first page does not show that another follows.

Every view virtualizes, with grouping under it, since the list, the cards and the tree
cross the web's 200-millisecond threshold for an interaction between two and five thousand
items drawn in full, and the grid between five and ten thousand. `Virtualize` is for the
bounded case with paging off or appended, appended over the items
loaded so far, reading on by the source's positions: the engine renders only the items
near the viewport through `FormaVirtualize`, in units the view names,
a row for the grid and the list, a row of cards for the cards, with `ItemHeight` the
estimate of that unit's height until the virtualizer has measured the units it drew, and
`OverscanCount` the units drawn beyond each edge. A row of cards
holds as many as the pack lays out at the width, a count the browser resolves from the
card size and tells the cards, so a narrower width packs fewer across and more rows down.
Grouped, a heading is a row of its own before its group's rows, a group starts a row of
its own, and a folded group keeps its heading while its rows are neither drawn nor read.
The items a view draws say where they stand in the whole set, since the page holds only
some of them. An item whose slice has not loaded draws the view's placeholder, a muted
shape where it will stand: a bar for each of a row's values, the grid's box where its
checkbox goes, and as many cards as a row of cards holds, pulsing unless the reader asks
for less motion, a column's placeholder template taking the bar's place in its cells. The
range a scroll reaches draws its placeholders while its slice is on its way, and the items
a scroll uncovers before the view has drawn them stand the same way in the room its
spacers keep, which the browser shows at once, before a round trip. `AnchorMode` says where the viewport
holds when items arrive at an edge, the items' keys telling a prepend from an append so the
items on screen stay put, `InitialItemIndex` opens the data view on an item, and
`ScrollToItemAsync` scrolls to one later, and moves a paged data view to the item's page. The region announces its real item count, so
assistive technology knows how many items exist rather than how many are drawn.

`FocusItemAsync` gives the focus to the item a key names, as a host bringing a reader back to
the item they opened does. It waits for the items on their way, a page loading or one
appending, and for the behavior that lands the focus to attach. It then looks for the item
on the page shown, among the pages appended, scrolling a virtualizing view to it, or among
the items a virtualizing view draws, which `ScrollToItemAsync` reaches first where the host
knows the index. The item takes the focus and the collection's tab stop where its view gives
the items the focus, and is scrolled into view alone where it doesn't. The call answers
whether the item took the focus, and a newer call replaces one still waiting.

A view whose markers carry the focus pins the focused item with the items either side of
it, so the item an arrow reaches is drawn beside the focused one however far the view has
scrolled; the cards keep those neighbors as rows, so a focus moving along a row of cards or
onto the row beside it stays drawn, and the tree keeps the nodes either side of a focused
checkbox. Two guarantees hold beside the virtualizer: the rows found under a scroll that has
not landed are held back, since a source that cannot count still grows the set the
virtualizer holds and a scroll in flight must not see it change under it; and the focus is
taken back onto an item a render drew afresh, unless the reader moved it, since a view
that does not virtualize still draws an item afresh when the group it stands in changes.
A press or a Tab marks the move from its input on and is settled once the input has
ended, so a focus that leaves while a host handles the input is never taken back.

### The footer and the states

The footer holds the paginator at the inline start and the status region at the inline
end, wrapping when narrow, and draws again whenever the data view does, so a status the
host changes shows at once wherever the footer stands. It is skipped when there is nothing to put in it, and the
paginator alone hides while everything fits on one page. The status region is a live
region, so a count written into it is announced. The empty state and the loading state
fill the region the items would, the empty one showing the caller's `EmptyContent` or the
library's sentence, the loading one the library's busy indicator, and the region is
`aria-busy` while a provider answers and while the view's script attaches.

A load whose source throws, as a database or a service down does, is logged at `Error`, and
the region the items would fill says, in the library's localized sentence, that they couldn't
be loaded, in place of the empty state; the live region announces it. A refresh asks the
source again, and the items it brings take the message's place.

The engine speaks for itself through a live region of its own beside the footer, present
from the first render. A source still answering after a moment is announced as loading,
and the load that settles after it announces the count, or that the items loaded when the
source gives no count; a load that changes the count announces the new one. The first load
announces nothing when it answers at once, since the reader arriving at the page hears the
items themselves.

## The views

A view is declared inside the data view's content and registers with the engine on
initialization, handing over the viewport it keeps, which the engine scrolls to an item on
request and asks to fetch its slices again when the source, the sort or the set changed;
the engine cascades its item type, so a view names no type argument of its own. A data
view with one view shows it; one with several shows the active view,
`View` with `ViewChanged`, naming the view by the key each declares, `grid`, `list`,
`cards`, `tree`, or the host's own. A view reads `IDataView<TItem>`: the items on screen with
their keys, the selection with what each item may do, the sort, the groups, the busy and
empty states, and the options the engine holds. It acts through
`IDataViewInteraction<TItem>`: select, toggle, range, clear, sort, fold a group and activate
an item. A view draws the item's selected,
disabled and focused states with a channel beside color each, and gives every target the
floor. A selection box stands at the center of a target the size of the floor, so a press
near the box still reaches it; the grid keeps its box on the column's leading edge.

A view registers under its key and lets go of the registration it made, so a view drawn
afresh under the same key, which registers before the one it replaces goes, keeps its
place. A tree that chooses the current node registers as a **companion**: it is drawn
beside the active view, is never the active view itself, and stands out of the view switch.

`Layout` says who arranges the views and the footer. The data view's own arrangement,
`BuiltIn`, lays a companion view, a sidebar tree, beside the active view at a width of its
own, stacks it above the view where the data view is narrow, and draws the footer beneath
both. Under `Host` the host arranges them inside the data view's content, as a file browser
places its folder tree in a sidebar it sizes with a splitter and its footer beneath its
content: the region gives the host's arrangement its own height, so each of the host's
places scrolls within itself; a companion fills the place it is given; and the footer
stands where the host places `FormaDataViewFooter`, the data view drawing none of its own.
The parts stay connected wherever the host puts them, since they are declared inside the
data view rather than placed outside it, which would leave them out of a static render and
the first one, and what the reader did, the current node, the open nodes, the selection and
the active view, is the engine's, so the host resizing or stacking its arrangement, or
drawing its parts afresh in another one, keeps it all.

### The grid

`FormaDataGrid` draws the items as rows with aligned columns and headers. Its settings are
its own: the columns, `ShowHeader`, `Dense`, and inline editing.

**Columns.** A column is declared inside the grid's `Columns` fragment and registers with
the grid on initialization, in the order written, which is the order rendered; the grid
draws its table, rows and header after the columns, once they have registered. Every
column has a **title**, shown in the header and used as the row's accessible column name;
an **alignment**, start, center or end, logical in both directions, with numbers aligned
to the end by default in a property column whose type is numeric; a **priority**, an
integer where a lower number leaves first when the width runs out and the highest priority
never leaves; a **frozen** flag; and a **sort**, either none or a `DataViewSort` the
engine applies. A column declares its **initial sort direction**. A column may carry a **header
template** in place of its title, a **column options** fragment the grid opens from a
button in the header cell as the library's popover, a **placeholder template** drawn in a
virtualized cell whose row has not loaded yet, a **class** for its cells, a **width** on
the scale, a `CssLength`, where the content does not size it well, and a caller hides one
outright with `Visible="false"`, a decision of the page rather than of the width that takes
the column out of the columns menu too.

`FormaPropertyColumn<TItem, TValue>` binds a member. Its title comes from the member's
display attributes or its name, its sort from the member, its text from the value through
a format string against the current culture, and while its row is edited it swaps to an
editor chosen from the value's type, or the caller's edit template. `Editable="false"`
opts it out, and a member with no setter is never editable. `FormaTemplateColumn<TItem>`
renders the caller's fragment for the row and, where given, its own header content, with
no sort unless the caller supplies one, since the grid cannot see through a template. Both
derive from `FormaColumnBase<TItem>`, public so a caller derives a column of their own by
overriding its cell and header content.

The grid adds one column of its own, at the start, whenever a kind of selection is on: the
checkbox column with the master control in its header, or an invisible marker column
that carries the row's focus and selection semantics for pointer selection without
checkboxes.

**Sorting by header.** A sortable column's header is a button. Pressing it cycles
ascending, descending, then off, or back to ascending where the data view requires a sort,
announced through `aria-sort` and drawn with a glyph beside the title; one column sorts at
a time, and `SortByColumnAsync` sorts by a column on request, as a header press does.

**Fitting a width.** The grid measures its own inline size and the widths its columns
want, and decides which columns fit in priority order. A column that does not fit is
dropped from the row, its header and cells left unrendered, and listed in the **columns
menu**, a menu in the header that shows every droppable column with a mark against those
shown; choosing a dropped column shows it and lets the pane scroll sideways for it, and
choosing a shown one drops it. A choice a reader makes wins over the priority until the
grid is given a different width, and a column of the highest priority is never dropped and
never listed. Frozen columns are written first and stay at the start of the pane as it
scrolls, through the freeze pane the grid composes; the pane's arrows and its draggable
frozen edge come with it. The rows scroll in that one box both ways, since a header stuck
inside a box that scrolled sideways alone would stick to nothing. The grid never sizes against the viewport; its fit is measured by
script, since a stylesheet cannot tell what a column wants, and the only media queries are
for the reader. A grid holding the parts a narrow row is drawn from gives way by priority too,
and turns narrow as [a narrow width](#at-a-narrow-width) sets out.

**Header and rows.** The header row sticks to the top of the scroll region and paints over
the rows in the header tone, its cells on the same gutters as the cells beneath them; the
columns menu, shown only when a column can be dropped, stands at the header's inline end.
`ShowHeader="false"` hides the header for a consumer that names its columns elsewhere,
its row kept at no height of its own, since the widths are measured from its cells. A
row stands on the medium target step, so its actions and inputs sit level with the
buttons beside the grid; `Dense` puts it on the small step for a list whose rows are plain
text. Rows are told apart by a hairline in the border token, and under a hovering pointer a
row takes the hover tone inside the hover media query alone. A selected row takes the
selected tint and its box or marker carries `aria-selected`; a disabled row takes the
disabled text tone and its box is `aria-disabled`; a row that carries focus draws the
focus ring on itself. The caller's `ItemClass` is layered under the grid's own classes.
The table is a `<table>` with header cells scoped to their columns, so a screen reader
reads a cell with its column name.

**Inline editing.** `EnableInlineEditing` with `CloneForEdit` lets one row at a time be
edited. The grid copies the row, cascades the edit session its columns read, validates
the copy over an edit context of its own with the data annotations validator, and raises
`OnRowSave` only once the copy is valid; `CancelEditAsync` discards it and raises
`OnRowCancel` with the untouched row, `SaveEditAsync` commits and reports whether it was
accepted, and `BeginEdit`, `IsEditing` and `EditingItem` complete the surface, driven from
a template column through a reference to the grid. The item is a reference type, since
the editors write through to the copy. The row being edited leaves every selection gesture
for the duration. The editors are the library's inputs, chosen by the value's type: the
text box for text, the checkbox for a Boolean, the date picker for a date, the time picker
for a time of day, the date and time picker for a date with a time, the number input for a
number; anything else needs an edit template.

### The list

`FormaDataList` draws the items down the height, each row the item's thumbnail where the
caller templates one, its name, the secondary text the caller's `ItemTemplate` adds, and the
actions its `ActionsTemplate` gives,
flowing on into
further columns when the height runs out and the width allows. It has no header; its sort comes from the sort menu the page composes. Its rows
stand on the small target step, with `Dense` tightening them further for names alone. A
selected row takes the selected tint and its check mark; the arrow keys move up and down
the flow, and Home and End reach its ends. Virtualizing, the list draws one item to a row
down the height, the unit the virtualizer scrolls, in place of the flow.

### The cards

`FormaDataCards` draws each item as a card: its thumbnail, its name and the information the
caller's `ItemTemplate` places beneath, with the item's actions in a bar the caller
templates and a check mark while selecting. Cards pack into as many across as the width
allows at the card size the view is given, `CardSize`, packing before they stack, so a
narrow column still holds several. At the compact density, `Dense`, a card is the
thumbnail and its name alone, which is what a consumer shows as thumbnails, and the
thumbnail is the target. Group headings span the row of cards. The arrow keys move in all
four directions across the packed cards,
Home and End reach a row's ends, and a selected card takes the selected tint with its
check mark.

### The tree

`FormaDataTree` draws the hierarchy as nodes under their parents, each row the node's
thumbnail where the caller templates one and its name, indented by its depth, with a disclosure that
opens and closes it and the caller's `ItemTemplate` for what else a node shows. Opening a
node asks the engine for its children, and a node that is loading shows the busy state
in place of its disclosure. The keyboard follows the tree pattern: the up and down arrows
move among the visible nodes, the inline-end arrow opens a closed node or moves to its
first child, the inline-start arrow closes an open node or moves to its parent, Home and
End reach the first and last visible node, and typing a letter jumps to the next node
starting with it. A selected node takes the selected tint and `aria-selected`; the
selection is the engine's, so a node selected in the tree is the same item selected in
the grid. Choosing a node can instead make it the current node, `SelectsCurrent`, which
is what a sidebar does, leaving the selection of the view beside it as it is, and `NodeFilter` narrows the tree to the items it admits, the
folders alone for a sidebar over a source that holds files too. A sidebar takes the reader
back to the roots through an item of the host's standing for them, `RootsItem`, first
among the top-level nodes: it never opens, it is current while the roots are, and choosing
it makes them current, as a file browser's entry for its top level does. The tree draws the nodes
the engine holds open, so a node that becomes current shows in it as the engine reveals it. The tree announces itself
as a tree with each node's level, its
open state and whether it has children, and virtualizes over the visible nodes with a
row as its unit: the nodes then stand in one run, each saying its level, how many
siblings it has and its place among them in place of the group that would hold it, and a
key that moves to a node scrolled out of the rendered range scrolls it back and focuses it.
A press acts on the node it landed on, which it names, since it can reach the tree ahead of
the report of the focus it moved, while the keys act on the node the focus is on.

Tab back into a plain tree returns to the node last focused in it, so a reader who leaves
the collection comes back to where they were; on first entry, or once that node is gone,
it lands on the current node, then the first node. A tree standing as a sidebar returns to
the current node instead, the page the reader is on. When the node holding the focus goes
away, the focus moves to the nearest node that remains. An ancestor that collapses over it
takes the focus, while a node that collapses itself keeps it. A removed node hands it to
its next sibling, then its previous sibling, then its parent, so the reader stays at the
same level; a removed branch resolves the same way from the branch's place among the nodes
that remain, and a tree left with no nodes holds the focus itself. Where the focus has
already left the tree, a collapse or a removal moves only the node Tab returns to, and the
page's focus stays where it is. None of these moves changes the selection.

### A host's own view

A component that registers with the engine and reads the pair is a view, so a host
presents a set any way it needs, a calendar, a map, a kanban board, without the library
shipping a mode for it. It names itself with a key the view switch and the address use,
draws the items the engine hands it, and reports its selection gestures through the
interaction. Everything the
engine does, the source, the selection, the address, the states and the footer, comes with
it, and it takes part in `TabOrder` by marking its items as the built-in views mark theirs.

### At a narrow width

A view is handed a phone's column as readily as a desktop's pane, and space there is too
scarce for columns, crushed cells or a standing column of boxes and menus. At a narrow width an
item is stacked into a few readable lines, and what stood beside it comes when a gesture, a
command or the focus asks for it.

**Two lines a row, three where its detail needs them.** In the grid and the list, a narrow row
holds the item's thumbnail at its start, where it has one, spanning the row's lines; its name,
`ItemName`, on the first line; and its detail, the view's `ItemTemplate`, beneath. The name
keeps to one line and the detail to two at most, each cut short with an ellipsis, so a row is
two lines where its detail fits one, as a file's name above its date is, and three where it
needs another; a detail drawn as two blocks, a date and a size, stands as two lines. A view with
no thumbnail starts with the name. The cards stay cards, a thumbnail and its name, and the tree
keeps its nodes.

**The same parts in every view.** The list and the cards take these parts already, and the list
gains `ActionsTemplate` beside the cards' own. The grid takes them too, `ThumbnailTemplate`,
`ItemTemplate` and `ActionsTemplate`, and draws its narrow rows from them and from `ItemName`;
its columns are drawn as columns while it is wide. A grid given no parts keeps its columns at
every width, giving way by priority as it does today.

**When a view turns narrow.** Every view turns narrow below `36rem` of its own width: a
thumbnail of `3rem`, a name of twenty characters, about `12rem`, a detail of twelve, about
`8rem`, and the selection and actions targets of `2.75rem` each, with their gutters, come to
`33rem`, and the rest keeps a name from meeting its detail. The list and the cards decide it by
their own container query; the grid measures its width as it fits its columns, so a grid in a
sidebar turns narrow as one on a phone does. Past `36rem` a grid holding its parts gives way by
priority as a grid with none does, and turns narrow only where the columns it never drops, those
of its highest priority with its selection and menu columns, no longer fit side by side, each at
the width its content takes on one line. It draws its columns again once its width reaches
`36rem` and holds those columns, at the widths it measured while it drew them. A narrow row
stands at least a touch target tall under a coarse pointer, as a finger presses it.

**One menu in place of the actions column.** A narrow view draws no actions column. Its head
holds one button of three horizontal dots, which opens the view's menu: Select, which starts
selecting as a long press does, or, while the reader selects, Stop Selecting and Select All, in
place of the master box a narrow view draws no header for; and the commands the host gives in
`SelectionCommands`, Edit and Delete among them, each acting on the selected items and enabled
only where it can act on them:

- nothing selected leaves every command disabled;
- a command that takes one item, as Edit does, is enabled with one item selected, and one that
  takes several, as Delete does, with any number, `TakesMany` saying which;
- a selected item the command doesn't apply to, by its `AppliesTo`, an item that can't be
  edited for Edit, leaves it disabled however many of the others it applies to;
- and the host disables a command where its context doesn't allow it, by its `IsDisabled`.

A disabled command says why through its tooltip, as [the tooltip design](tooltip-design.md)
sets out: the library's own reason for the first three, and the host's `DisabledReason` for the
last. A command the reader runs calls `OnSelectionCommand` with the command and the selected
items. A command record, `DataViewCommand<TItem>`, carries its `Id`, its `Title`, its `Icon`,
`AppliesTo`, `TakesMany`, `IsDisabled` and `DisabledReason`, as a toolbar's items do. Without a
touch screen, the menu is how a reader selects and acts on items.

**A row's own actions by a swipe.** A narrow row's own actions, the view's `ActionsTemplate`,
stand at its end only while it shows them; a card keeps its actions bar. A swipe toward the
row's inline start, leftward in a left-to-right page, slides the row aside to show them, and a
swipe back, a tap on the row, a press elsewhere or Escape slides it home, as one row at a time
shows its actions. A tap on the row slides it home alone, so the next press opens the item. A
menu the actions opened takes Escape and a press away for itself while it stands open, so its
closing slides the row home too. A pointer that hovers, as a mouse does, shows a row's actions
while it rests on the row or the focus is inside it, a menu they opened holding it.
The keyboard reaches them as it does today, Shift+F10 and the Menu key opening the item's
actions, and a row holding the keyboard's focus shows its actions' button at its end, which Tab
reaches, so a keyboard and a screen reader meet the same command a swipe shows.

**Selection on demand.** A narrow view draws no standing boxes. A long press on an item starts
selecting with that item checked, and while the view is selecting each item draws its box: a
row's at its start, pushing the row's content toward its end, and a card's on its thumbnail, as
a gallery marks a picture. Until then a box stands out of sight, where Tab still reaches it and
draws it, so Space checks it from the keyboard. Selecting a check started ends once nothing is
checked; selecting a command started, the view's menu or the host's, lasts until a command stops
it, as a file manager's selection mode lasts until Done.
`Selecting`, with `SelectingChanged`, is that state, which the view's menu's Select starts, and
so does a host's own command, as the explorer's selection mode does; an item checked starts it
too, from a long press, from Space on its box or from the host. A long press waits for the platform's hold, and a press that
travels first is the page's scroll, never a selection.

**Wide again.** Given its width back, a view draws its columns, its standing boxes while checked
selection is on, and its actions where its columns place them, and the selection is kept.

Every gesture has a command beside it, so nothing is reached by a gesture alone: the swipe by
the actions' button and Shift+F10, the long press by the menu's Select, Space and the host's
command. The gestures
are routes on the input router, as every press is, and a swipe that turns vertical first is
the page's scroll.

## Extending the data view

The data view is extended in four ways. A view of the host's own registers with the
engine and reads the contract pair, and a column of the host's own derives from
`FormaColumnBase`. A template replaces one part of what a view draws: an item's template,
a column's header, cell, placeholder and edit template, a column's options surface, a
card's action bar, the empty and loading content, and the status region. The host attaches
attributes and handlers to the element every view draws for an item, its row, card, list
item or node, through `ItemAttributes`, so the whole item can be a drag source or a drop
target; the view's own attributes win, so the item keeps its identity, focus, selection,
keys and accessibility, and the host decides what is dragged and where it may land. And
the options records grow without a new parameter each time a concern gains a setting.

## Efficiency

A browsing surface is the component a reader waits on most, so what it costs is part of
its design.

- **Only what is on screen is rendered.** A page renders its page, a virtualized view its
  rendered range, and a tree its open nodes; nothing renders an item the reader cannot see.
- **The source does the work.** Sorting, counting and slicing a queryable run in the
  store through the executor, never after materializing the set, and a provider is asked
  for one slice, once, with a superseded request canceled rather than awaited.
- **A render costs what changed.** Every item is keyed, so a re-render diffs rows rather
  than rebuilding them; a selection change touches the rows whose state changed and the
  parts that show the selection, never the view around them; the
  selection is looked up by key in a set, never by scanning a list; and a column's fit is
  computed when the width changes, not on every render.
- **An item draws again when what draws it changed, and only that item is asked.** Each view
  draws an item through a component of its own, which a change reaches only where it changes
  what that item is drawn by, as [drawing items again](#drawing-items-again) sets out.
- **Many items draw again in rounds.** A change reaching thousands of items draws two hundred
  and fifty of them in a render and the rest in the renders after it, so the page answers the
  reader between them.
- **Items drawn in full go into the page a run at a time.** A list, a card pack, a grid's body
  and a tree's level drawn in full, and each group's, draw their items through
  `FormaItemRuns`, in runs of about a hundred, since Blazor's renderer walks every item a
  parent already holds as it inserts each one; the items stand in the page as one loop would
  draw them, and an item added or removed leaves the others in the runs that drew them, as
  [the item runs design](item-runs-design.md) sets out.
- **The marks every item shows are made once for the view.** The check a selected item shows
  in the list and the cards, and the disclosure a tree node opens and closes by, are drawn as
  the icon component draws them, from the artwork the host's icon provider answers, the
  subtree's first and the registered one after it. The view makes each mark once, as it is
  given its parameters, and writes it into every item that shows it as markup, since an icon
  component in each of thousands of items costs more to make than the item around it.
- **Measurement is observed, not polled.** Each measurement, the width the grid's fit
  reads and the heights virtualization needs, is a behavior with an observer of its own,
  attached once and released on disposal, never a call per row.
- **The focus costs a render only where it must.** A view that does not virtualize attaches
  no handler for a marker taking the focus, and one that does draws again only when the
  items it pins change.
- **Script is for what markup cannot do.** Sticky headers, packing, hover and direction
  are stylesheet work; script is for measurement, the selection gestures the keyboard and
  pointer need, and nothing else.
- **Nothing allocates per keystroke or per pointer move.** A gesture resolves to an item
  through the item token table and reports once when it settles. The table keeps an item's
  token while any view draws it, so one view's renders never leave the items another drew
  unnamed; a token lasts a pass for the item asking for it, so a view asks for every drawn
  item's token on every pass, an item that skips its own render among them.


### Drawing items again

An item is drawn by the item itself, its place, its own state and what every item of its view
is drawn by. Its own state is what the data view keeps of it, whether it is selected and
whether its control can act, and in a tree what the tree keeps of a node, whether it is open,
loading, current or the tab stop. What every item is drawn by is the data view's revision,
which counts a load, a node's children read again, a change of what the host gave the data view
and a change of view, together with what the view itself was given and, in a grid, what its
columns were given. A change of selection, of a node's opening or of a group's folding is not
counted, nor are the views registering as the data view first renders, which the items drawn
then have read.

A view hands each item's component what the view decides as plain values: the item's token,
its place, the revision, and in a tree the node's level and what the tree keeps of it. A view
drawing again therefore passes nothing to an item whose values are the same, and asks it
nothing, however many items the view holds. The component reads its item by its token as the
values reach it; a new instance of an item only ever comes with a load or a node's children read
again, which change the revision, so every component reads the instance its view now draws.

When what the data view keeps of its items changes, it tells the items whose state changed
alone. A selection that changes one item draws that item, and one reaching or leaving its
maximum or its minimum tells every item drawn, since each one's control changes with it.

A change of the selection alone draws nothing around the items. A view draws nothing of the
selection itself, so as the data view announces a change it draws again only where the
data view's **layout revision** moved, which counts every change the data view announces but
a change of the selection alone, and every change of what the host gave it that the
revision counts. The parts that show the selection beside the items, the grid's master box,
the view's menu and the footer, draw again for every change announced, and the data view
draws its own root again only where whether the reader is selecting changed. A host binding
the selection hands back the list the data view reported, which the data view knows as its
selection already and reads nothing of again; a host drawing again hands its content its
parameters again, which a view given parameters by the host draws again for as any component
does.

What the host gives is judged by value where it has one and by reference where it has not, and
a property column's member by its path, so a lambda written anew each render is no change. An
item reads the host's rules and templates as it draws, so a rule or a template that stays the
same delegate while the state it reads changes is not noticed, and an item changed in place is
drawn again once the data view is refreshed or given its items again.

A change that draws more items again than a **round** holds, a range selected across
thousands, a select-all or a new revision, draws two hundred and fifty of them in one render and
the rest in the renders after it. Each round costs the browser a frame over the whole view, since
the list's flow of columns is laid out and painted whole whenever anything in it changes, so the
size weighs how long the whole change takes against how long each round holds the page: in a
list of four thousand items drawn in full, rounds of two hundred and fifty draw a range across
all of them in about 35% less time than rounds of a hundred, each holding the page about 17%
longer. A view of thousands that has to answer at once virtualizes, as
[every view does](#virtualization-and-the-scroll-region). Each round comes a moment after the
last on the data view's clock, so the page goes on answering the reader between rounds however
many items changed. The rounds
start at the item the gesture reached and spread outward from it, nearest first, so the items
in front of the reader change first; a change no gesture reached, a select-all or a selection
the host hands over, draws in the order the items stand. A change made while rounds are still
landing draws ahead of the items waiting, so what the reader did last shows first.

While the rounds land, the selection is already the new one everywhere but in the items still
waiting: the host is told it, the count, the footer and the master box show it, and every
gesture acts on it, while an item not yet drawn shows the state it was last drawn in. An item
whose state changes again before its round draws once, in the state it holds when its round
comes, so the last change to it is the one that lands, and an item already drawn as it stands
is passed over.

## Accessibility, keyboard and direction

Every view announces what it is: the grid a table with scoped header cells, its sort
through `aria-sort` and its busy state; the list and the cards a list of items; the tree
a tree with each node's level and open state. Every
item's selection state is announced, every group heading is a button that says whether it
is folded, and every control meets the target floor, 24 pixels square and 44 under a
coarse pointer: the sort buttons, the boxes, the pane's arrows, a card's image at the
compact density, and whatever a template places in an item.

Sorting, selecting, paging, folding, revealing a column, switching views and opening the
columns menu are all reachable from the keyboard: Tab reaches the header buttons, the item
markers and the items' own controls, all of them or the active item's alone, the arrows move focus among the items while either kind
of selection draws their markers, or among the items themselves where they take the focus
with no selection on, `EnableItemFocus`, in the directions the view gives them, and the
paginator's own keys page. Items that take the focus themselves are activated by Enter and
a press, and a selection turned on or off hands the focus to the element of the same item
that carries it now, so the reader keeps their place. The markers stand as one tab stop, the one last focused or the first drawn
until one is, and a box in the list, the cards and the tree is named for its item, as a list
item or a card that takes the focus itself is, and so is a grid row's where the host names its
items, the row's box saying only that it selects a row where the host doesn't. Home and
End reach the ends of the collection in a view of one column, and a row's ends in the cards,
where Ctrl+Home and Ctrl+End reach the collection's. Under checked selection alone the
markers are the boxes, every move takes the focus alone, and Space checks the box; under
pointer selection every move keeps the selection's rules: plain selects the item reached,
the primary modifier moves the focus alone, and Shift extends the range from the anchor,
with the primary modifier too where the move reaches the collection's ends. The ends are
the first and the last item the reader can reach, across the open groups, within the page
where the data view pages, and among the visible nodes in the tree. A virtualizing view
reaches them however far they lie: the move names the end it wants, the view scrolls the
item into range, and the focus lands on it once it is drawn, so the outcome is the one a
view drawing every item gives; a move the reader leaves, or one whose order or view changes
before it lands, lets the focus go. Over a source that cannot count, End reaches the last
item the source has answered, and the view reads one slice further as it scrolls there. An
item that cannot take the focus draws no marker, so the keys pass over it and the tab stop
never rests on it; a focused item that loses its marker hands the focus to the nearest item
that carries one, the next before the previous, and the tree's keys, type-ahead and tab stop
pass over such a node as they do over one the tree no longer shows. An item taken away while
it, or a control inside it, holds the focus, as a command run from a row's menu deleting the
row takes it, hands the focus to the item that stood after it, else the one before it, else
the first control the empty state draws, wherever the focus has fallen to nothing rather than
gone where the reader sent it. A dialog or a popover opened from a control inside the item
hands the focus back to the same heir as it closes, where a command confirmed in it took the
item away while the focus stood outside the view, as a row's menu asking before it deletes the
row does.

`TabOrder` says which items' own controls Tab reaches. Every item's do by default,
`EveryItem`, which a grid whose rows hold editors, links or controls its callers reach
directly keeps. Under `ActiveItem` only the active items' controls stand in the Tab
sequence: the item holding the focus, and the item holding each collection's tab stop,
one per collection, so a sidebar's node and a grid's row beside it each keep theirs; every other
item's controls stand out of it, so a collection of hundreds of items is entered at one
Tab stop and left after one item's controls, and a press on another item's control makes
that item the active one. A view that draws no tab stop leaves every control in the
sequence, since Tab would have no item to enter by, and a row being edited stays out of
the gathering, its editors in the sequence. Whatever the order, Shift+F10 and the Menu key
on an item, its marker or itself, press the control inside it that carries
`data-item-actions`, the opener of the item's actions, which a pointer and a touch reach
where it stands; the browser's own menu the key raises gives way to it, and the focus
comes back to the item as the actions hand it back to their opener. A key pressed in a
control inside the item stays the control's, a field's own menu among them.

Every offset, alignment and border is logical, so the same stylesheet serves both
directions; a numeric cell reads as a number in either, cards pack from the inline start,
and a glyph that points mirrors through the icon component. The showcase page shows every
view in every culture the library ships.

## Non-goals

- Cell-level navigation and editing, a spreadsheet's two-dimensional grid. The grid is a
  table of records, and a row is the unit.
- Column reordering and per-column resizing by the reader. The frozen edge is draggable
  because the pane provides it; the rest of the widths are the grid's to decide.
- Sorting by several columns at once. A view sorts by one sort, whose keys may be several.
- Row detail expansion, a master-detail row. A record's detail is a page or a dialog the
  caller opens from an item action.
- Reordering items by dragging. That is the sortable list's job.
- A toolbar, a search box, filters, a view switch or a sort menu. They are the page's,
  composed from the library's components above the data view.
- What is about media rather than browsing: a lightbox, a slideshow, playback. Those stay
  with the components that show media.
