# Forma Component Catalog

The components Forma ships and those in progress, each with one line of what it is. The components still to build, and the order they are built in, are in [the component roadmap](component-roadmap.md).

**90 components implemented, one in progress.** In the structure, ✅ marks an implemented component and ◐ one in progress.

## Components Structure

```text
Forma.Blazor/Components/
├── ✅ FormaField
├── ✅ FormaVisibility
├── (4 / 4) Bars/
│   ├── ✅ FormaSearchToolbar
│   ├── ✅ FormaSelectionToolbar
│   ├── ✅ FormaStatusStrip
│   └── ✅ FormaToolbar
├── (4 / 4) Buttons/
│   ├── ✅ FormaButton
│   ├── ✅ FormaCloseButton
│   ├── ✅ FormaEyeButton
│   └── ✅ FormaToggleButton
├── (2 / 2) Collections/
│   ├── ✅ FormaItemRuns
│   └── ✅ FormaSortableList
├── (1 / 1) Debugging/InputInspector/
│   └── ✅ FormaInputInspector
├── (8 / 8) Feedback/
│   ├── ✅ FormaCapacityIndicator
│   ├── ✅ FormaConfirmDialog
│   ├── ✅ FormaDialog
│   ├── ✅ FormaPopover
│   ├── ✅ FormaSpinner
│   ├── ✅ FormaStatusBadge
│   ├── ✅ FormaToastContainer
│   └── ✅ FormaTooltip
├── (4 / 4) Files/
│   ├── ✅ FormaFilePicker
│   ├── ✅ FormaFileUploader
│   ├── ✅ FormaFileViewer
│   └── ✅ FormaImagePicker
├── (18 / 18) Inputs/
│   ├── ✅ FormaCheckBox
│   ├── ✅ FormaColorPicker
│   ├── ✅ FormaComboBox
│   ├── ✅ FormaCurrencyInput
│   ├── ✅ FormaDatePicker
│   ├── ✅ FormaDateRangePicker
│   ├── ✅ FormaDateTimePicker
│   ├── ✅ FormaMultiSelect
│   ├── ✅ FormaNumberInput
│   ├── ✅ FormaPasswordBox
│   ├── ✅ FormaRadioGroup
│   ├── ✅ FormaSearchBox
│   ├── ✅ FormaSelect
│   ├── ✅ FormaSlider
│   ├── ✅ FormaTextArea
│   ├── ✅ FormaTextBox
│   ├── ✅ FormaTimePicker
│   └── ✅ FormaToggleSwitch
├── (1 / 1) Interaction/
│   └── ✅ FormaInputScope
├── (9 / 9) Layout/
│   ├── ✅ FormaBackdrop
│   ├── ✅ FormaChrome
│   ├── ✅ FormaCommandArea
│   ├── ✅ FormaCommandBar
│   ├── ✅ FormaFrame
│   ├── ✅ FormaFreezePane
│   ├── ✅ FormaSplitter
│   ├── ✅ FormaStackLayout
│   └── ✅ FormaTabs
├── (1 / 1) Media/
│   └── ✅ FormaVideoPlayer
├── (4 / 4) Menus/
│   ├── ✅ FormaDropDownMenu
│   ├── ✅ FormaLanguagePicker
│   ├── ✅ FormaOverflowMenu
│   └── ✅ FormaShareMenu
├── (6 / 6) Navigation/
│   ├── ✅ FormaBreadcrumb
│   ├── ✅ FormaCommandPalette
│   ├── ✅ FormaLinkTabs
│   ├── ✅ FormaPagination
│   ├── ✅ FormaSideNavigation
│   └── ✅ FormaStepper
├── (1 / 1) Page/
│   └── ✅ FormaPageTitle
├── (3 / 3) Symbols/
│   ├── ✅ FormaEmoji
│   ├── ✅ FormaEmojiPicker
│   └── ✅ FormaIcon
├── (2 / 2) Themes/
│   ├── ✅ FormaThemePicker
│   └── ✅ FormaThemeScope
├── (1 / 1) Virtualization/
│   └── ✅ FormaVirtualize
└── (2 / 2) Windows/
    ├── ✅ FormaRestArea
    └── ✅ FormaWindow

src/Blazor/
├── (1 / 1) Forma.Blazor.Authorization/
│   └── ✅ FormaAuthorizeRouteView
├── (2 / 2) Forma.Blazor.Charts/
│   ├── ✅ FormaBarChart
│   └── ✅ FormaLineChart
├── (1 / 1) Forma.Blazor.Composer/
│   └── ✅ FormaComposer
├── (2 / 2) Forma.Blazor.Composer/RichTextEditor/
│   ├── ✅ FormaCompactRichTextEditor
│   └── ✅ FormaStandardRichTextEditor
├── (8 / 8) Forma.Blazor.DataView/
│   ├── ✅ FormaDataCards
│   ├── ✅ FormaDataGrid
│   ├── ✅ FormaDataList
│   ├── ✅ FormaDataSortMenu
│   ├── ✅ FormaDataTree
│   ├── ✅ FormaDataView
│   ├── ✅ FormaDataViewFooter
│   └── ✅ FormaDataViewSwitch
├── (1 / 1) Forma.Blazor.Explorer/
│   └── ✅ FormaExplorer
├── (1 / 1) Forma.Blazor.Maps/
│   └── ✅ FormaWorldMap
└── (1 / 2) Forma.Blazor.Server/Components/Page/
    ├── ✅ FormaPageHead
    └── ◐ FormaReconnectNotice
```

## Components

### `FormaAuthorizeRouteView`

The route view a host's router draws in place of Blazor's `AuthorizeRouteView`, keeping the page on screen, and its layout, while the next page is authorized, as [the authorize route view design](proposals/authorize-route-view-design.md) sets out.

### `FormaBackdrop`

A region of the page in one of four looks, flat, raised, inset or canvas, told apart from the backdrop beside it by tone alone.

### `FormaBarChart`

Bars of one to four named series over a shared time axis, with a gap where a period has no data, as [the charts design](proposals/charts-design.md) sets out.

### `FormaBreadcrumb`

A trail of segments to the current page, each a link, a button or plain text, with a menu of alternatives beside a segment that has children.

### `FormaButton`

The library's button: one scale of variants and sizes, a busy state, and the hover, focus and disabled treatment every other control takes from it.

### `FormaCapacityIndicator`

A readout of how much of a limit is used, as the count against the limit and optionally a bar, marking it nearly full, full or over.

### `FormaCheckBox`

A form checkbox with an indeterminate state, usable bare as a control.

### `FormaChrome`

A frame whose drag region is a title bar carrying the icon, the title and the host's commands, with header and footer bands around the body. Its design is [window-design.md](proposals/window-design.md).

### `FormaCloseButton`

The one dismiss control: an icon-only button with the cross glyph. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaColorPicker`

A hex color field with the platform's own color dialog behind the swatch beside it.

### `FormaComboBox`

A form input choosing one value from a list that narrows as the reader types, which can also take the typed text as a value the list doesn't hold.

### `FormaCommandArea` / `FormaCommandBar`

The area is the surface that stacks command bars; each bar is a track of commands that scrolls when they cannot fit.

### `FormaCommandPalette`

A dialog searching the commands a host declares, opened by a shortcut or a button, running the one the reader picks.

### `FormaCompactRichTextEditor`

`FormaComposer` with typography, basic formatting, alignment and direction, and links, for a blurb or a summary. Its design is [composer-design.md](proposals/composer-design.md#45-presets-are-components-not-subclasses).

### `FormaComposer`

An authoring surface for rich text, Markdown, code and page composition, every capability and every editing surface arriving as a plugin. Its design is [composer-design.md](proposals/composer-design.md).

### `FormaConfirmDialog`

A yes-or-no dialog answering the caller with the reader's choice.

### `FormaCurrencyInput`

A form input for an amount of money in a currency the application names, typed as the reader's culture writes a number beside the symbol it writes the currency with. Its design is [currency-input-design.md](proposals/currency-input-design.md).

### `FormaDataCards`

A view over the data view drawing each item as a card: its image, its name and what the caller places beneath. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataGrid`

A view over the data view drawing its items as rows with aligned columns and headers. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataList`

A view over the data view drawing items down the height, a depiction, a name and the caller's secondary text per row. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataSortMenu`

A drop-down that sorts a data view by the sorts it offers, whichever view shows. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataTree`

A view over the data view drawing the hierarchy as nodes under their parents. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataView`

The collection component: an engine that manages a set of items and the state around them, handing what is on screen to the view that presents it. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataViewFooter`

A data view's footer, its page navigation and its status, which a host arranging the data view itself places. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDataViewSwitch`

A row of toggle buttons switching a data view between the views it registered. Its design is [data-view-design.md](proposals/data-view-design.md).

### `FormaDatePicker`

A form input for one date: a trigger opening an anchored calendar of one month, with month and year selectors.

### `FormaDateRangePicker`

A form input for a span of days: a trigger opening a calendar of two months side by side, with month and year selectors and presets.

### `FormaDateTimePicker`

A form input for a date with its time of day, the date picked from a calendar and the time typed or chosen from a list of suggested times, under one label. Its design is [time-inputs-design.md](proposals/time-inputs-design.md).

### `FormaDialog`

A modal dialog with built-in localized actions or the caller's own footer.

### `FormaDropDownMenu`

A button that opens an anchored menu of items, groups and dividers.

### `FormaEmoji`

Draws an emoji as artwork from the provider the host registered.

### `FormaEmojiPicker`

A categorized emoji palette with search, recently used entries and a tab per category.

### `FormaExplorer`

A file manager for what is already on the server: a folder tree, an address bar, thumbnail, details and list views over any kind of resource, and upload. Its design is [explorer-design.md](proposals/explorer-design.md).

### `FormaEyeButton`

An icon-only button showing an eye, struck through while what it guards is hidden. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaField`

The chrome every labeled input shares: the floating label, the box, the focus ring and the validation messages, styling the input its consumer renders.

### `FormaFilePicker`

A drop zone and file dialog yielding the files the reader picked from their device. Its design is [resources-design.md](proposals/resources-design.md).

### `FormaFileUploader`

Moves the files a picker produced into the host's store, with progress and cancellation. Its design is [resources-design.md](proposals/resources-design.md).

### `FormaFileViewer`

Shows a stored resource for what it is, image, video, audio, document or markup, stepping through its siblings. Its design is [resources-design.md](proposals/resources-design.md).

### `FormaFrame`

A raised backdrop with a box of its own, which the reader can move, resize and maximize, or which drives its parent's box. Its design is [window-design.md](proposals/window-design.md).

### `FormaFreezePane`

A scroll box along one axis whose frozen parts stay at the start, moved by the scrollbar or by an arrow at each end.

### `FormaIcon`

Draws an icon: a glyph, a brand mark or a character.

### `FormaImagePicker`

A file picker of images, of every image type unless its host names some, previewing each accepted file as a thumbnail. Its design is [resources-design.md](proposals/resources-design.md).

### `FormaInputInspector`

A panel showing the input router's latest decisions and the active ordering, live. Its design is [input-router-design.md](proposals/input-router-design.md).

### `FormaInputScope`

An element registered with the input router as a scope, declared from markup. Its design is [input-router-design.md](proposals/input-router-design.md).

### `FormaItemRuns<TItem>`

A long collection drawn in full, its items in runs of about a hundred, each run a component of its own, since Blazor's renderer walks every item a parent already holds as it inserts each one. Its design is [item-runs-design.md](proposals/item-runs-design.md).

### `FormaLanguagePicker`

A drop-down menu choosing the one language an editor shows, each language marked by how much of the editor's text is written in it.

### `FormaLineChart`

Lines of one to four named series over a shared time axis, broken where a period has no data, with a threshold line and a band between two series, as [the charts design](proposals/charts-design.md) sets out.

### `FormaLinkTabs`

A strip of tabs that are links to pages, in a navigation landmark, the current page's tab marked, drawn as `FormaTabs` is. The current page is the one the browser shows: on a status page a server re-executed a request at, the address the reader asked for.

### `FormaMultiSelect`

A form input for several values: a dropdown of checkboxes with search, the chosen items shown as removable tags.

### `FormaNumberInput`

A form input for a number, typed as the formatting culture writes it and stepped with the vertical arrows.

### `FormaOverflowMenu`

A drop-down menu behind an ellipsis trigger. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaPageHead`

The document head a host renders once, with Forma's stylesheets in their cascade order.

### `FormaPageTitle`

A page's heading with its breadcrumb trail and an actions slot.

### `FormaPagination`

A paginator usable on its own or composed into a grid.

### `FormaPasswordBox`

A password field with a reveal toggle, a strength meter, advice on what a value lacks, and rejection of terms drawn from other fields.

### `FormaPopover`

A panel in the top layer anchored to its trigger, for every dropdown, menu and picker. Its design is [popover-design.md](proposals/popover-design.md).

### `FormaRadioGroup`

A form input choosing one of a few mutually exclusive options, each named and all shown at once, in a row that wraps or a column.

### `FormaRestArea`

One persistent handle per window in the workspace, grouped by origin or instance, as the way back to any window whatever its state. Its design is [window-design.md](proposals/window-design.md).

### `FormaSearchBox`

A search field with a clear control.

### `FormaSearchToolbar`

A search box beside a toolbar of labeled list actions, at the top of a list page. Its design is [toolbar-design.md](proposals/toolbar-design.md).

### `FormaSelect`

A form input choosing one value from a keyboard-navigable list in an anchored popover.

### `FormaSelectionToolbar`

A bar that appears while rows are checked, showing the count, the bulk actions and a clear control. Its design is [toolbar-design.md](proposals/toolbar-design.md).

### `FormaShareMenu`

A menu of everything the app can do with an item: the share networks and destinations registered with it, the native share sheet, and the built-in commands. Its design is [share-design.md](proposals/share-design.md).

### `FormaSideNavigation`

Links to a section's pages under group headings beside the page, the current page's link marked, folded into a disclosure above the page at a narrow width. Its design is [side-navigation-design.md](proposals/side-navigation-design.md).

### `FormaSlider`

A form input choosing a number from a range, showing its value beside the label.

### `FormaSortableList<TItem>`

A list the reader reorders by drag and drop or from the keyboard, reporting the new order.

### `FormaSpinner`

An indeterminate rotating ring announcing that something is loading.

### `FormaSplitter`

A divider standing in the seam between two backdrops, dragged or driven by arrow keys to resize what it separates, invisible at rest.

### `FormaStackLayout`

Backdrops along one axis, a seam apart, vertical or horizontal.

### `FormaStandardRichTextEditor`

`FormaComposer` with paragraph formats, typography, basic formatting, lists, alignment and direction, links, images, tables and horizontal rules. Its design is [composer-design.md](proposals/composer-design.md#45-presets-are-components-not-subclasses).

### `FormaStatusBadge`

A tinted label for a status the host's catalog defines.

### `FormaStatusStrip`

A toolbar of readouts and commands along the bottom of a surface. Its design is [toolbar-design.md](proposals/toolbar-design.md).

### `FormaStepper`

A numbered strip of the steps in an ordered flow, marking the one the reader is on.

### `FormaTabs`

A tab list over tab panels.

### `FormaTextArea`

A multi-line text input in a field, resizable downward.

### `FormaTextBox`

A single-line text input, bare or in a field with a floating label.

### `FormaThemePicker`

The reader's choice of theme and color scheme, in lists or as buttons, switching the page in place or posted from a static page, as [the theme design](proposals/theme-design.md#the-picker) sets out.

### `FormaThemeScope`

A part of the page drawn in a theme, a color scheme or both of its own, whatever its surroundings', as [the theme design](proposals/theme-design.md#a-part-in-a-theme-of-its-own) sets out.

### `FormaTimePicker`

A form input for a time of day, typed as the formatting culture writes it or chosen from a list of suggested times. Its design is [time-inputs-design.md](proposals/time-inputs-design.md).

### `FormaToastContainer`

The live region at layout level that shows toasts.

### `FormaToggleButton`

A ghost button for a toolbar or a bar of tools: a glyph, a label or both, and for a toggle whether it is on. Its design is [toolbar-design.md](proposals/toolbar-design.md).

### `FormaToggleSwitch`

A form input for a Boolean, drawn as a sliding switch.

### `FormaToolbar`

A row of commands, toggles, menus, readouts and custom items. Its design is [toolbar-design.md](proposals/toolbar-design.md).

### `FormaTooltip`

A short text describing a control, shown beside it on hover, focus and tap, through which a disabled control says why it is disabled. Its design is [tooltip-design.md](proposals/tooltip-design.md).

### `FormaVideoPlayer`

Plays a video by its address, from the services its providers know. Its design is [media-design.md](proposals/media-design.md).

### `FormaVirtualize`

Forma's virtualization: the part of a long collection around the viewport, and the items its owner pins. Its design is [virtualization-design.md](proposals/virtualization-design.md).

### `FormaVisibility`

Collapses its content to nothing.

### `FormaWindow`

A chrome floated into the top layer as a member of the workspace: activated, stacked, minimized, locked, modal and closed under the manager. Its design is [window-design.md](proposals/window-design.md).

### `FormaWorldMap`

The world's countries, each shaded by a value the host gives it, on a scale drawn from the theme with a legend, read as a table, as the charts are. Its design is [world-map-design.md](proposals/world-map-design.md).
