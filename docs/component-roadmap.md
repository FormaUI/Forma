# Forma Component Roadmap

**22 components not yet implemented, none in progress.** Each moves to [the component catalog](component-catalog.md) when it is approved; the structure lists the 22 not yet started, and a component in progress stands in the catalog's structure until then.

## Components Structure

```text
Forma.Blazor/Components/
├── (9) Buttons/
│   ├── FormaAddButton
│   ├── FormaDeleteButton
│   ├── FormaDuplicateButton
│   ├── FormaEditButton
│   ├── FormaExportButton
│   ├── FormaPublishButton
│   ├── FormaRefreshButton
│   ├── FormaShareButton
│   └── FormaUpdateButton
├── (4) Editors/
│   ├── FormaFilterEditor
│   ├── FormaNotesEditor
│   ├── FormaPermissionMatrix
│   └── FormaProductOptionsEditor
├── (1) Files/
│   └── FormaMediaPicker
├── (3) Media/
│   ├── FormaDesignPicker
│   ├── FormaFontPicker
│   └── FormaImageEditor
├── (1) Menus/
│   └── FormaContextMenu
├── (1) Navigation/
│   └── FormaSideNavigation
└── (1) Windows/
    └── FormaLaunchBar

src/Blazor/
├── (1) Forma.Blazor.Gallery/
│   └── FormaGallery
└── (1) Forma.Blazor.Maps/
    └── FormaWorldMap
```

## Build order

The components still to build, in the order dependency and reuse suggest. What is in progress finishes before the next starts.

| Order | Components | Rationale |
|---|---|---|
| 1 | `FormaSideNavigation` | A section's pages listed under group headings beside the page, which a host lists in a sidebar of its own today |
| 2 | `FormaWorldMap` | Figures by country, in an assembly of its own, since the countries' shapes are an asset a chart has no use for; a host shows a table in its place until it lands |
| 3 | `FormaNotesEditor`, `FormaExportButton`, `FormaDesignPicker`, `FormaFontPicker` | Feature-specific components, built with their feature pages |
| 4 | `FormaPermissionMatrix`, `FormaProductOptionsEditor`, `FormaFilterEditor` | Complex editors, built alongside their pages |
| 5 | `FormaDeleteButton`, `FormaUpdateButton`, `FormaEditButton`, `FormaAddButton`, `FormaDuplicateButton`, `FormaRefreshButton`, `FormaShareButton`, `FormaPublishButton` | The rest of the icon-button vocabulary, so a row's actions stop being markup of each page's own |
| 6 | `FormaContextMenu` | A shortcut to the overflow menu's actions, once there is a menu worth opening that way |
| 7 | `FormaMediaPicker` | The second type-restricted skin over `FormaFilePicker`, beside `FormaImagePicker` |
| 8 | `FormaLaunchBar` | The bar a workspace is launched from, beside the rest area |
| 9 | `FormaGallery` | A media-only surface built on the data view, so it comes after the data view and before the editor its tiles launch — see [the gallery design](gallery-design.md) |
| 10 | `FormaImageEditor` | The heaviest media component and the last, since it needs the surfaces above to launch it |

## Components

### `FormaAddButton`

An icon button for adding. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | The "new" button in each page's toolbar, opening the new-item modal |
| **Used in** | `FormaToolbar` actions, `FormaMultiSelect`'s add-new affordance, and any editor that appends a row |

### `FormaContextMenu`

The drop-down menu's panel opened as a context menu, a shortcut to actions reachable elsewhere.

| | |
|---|---|
| **Old pattern** | None |
| **Used in** | Grid rows and media tiles, as a shortcut to the actions the overflow menu already lists |

### `FormaDeleteButton`

An icon button for deleting. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | The delete icon in each list page's action column, guarded by `AreYouSure(this, 'message')` before the postback |
| **Used in** | Row actions on every list page, and the destructive action in an editor's footer |

### `FormaDesignPicker`

A grid of design cards with a preview image, applied after confirmation.

| | |
|---|---|
| **Old pattern** | Grid of design template thumbnails (desktop + mobile preview overlay on hover). Click → confirmation dialog → apply design |
| **Used in** | designs popup, welcome wizard |

### `FormaDuplicateButton`

An icon button for duplicating. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | None in the legacy action columns |
| **Used in** | Row actions on list pages |

### `FormaEditButton`

An icon button for editing. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | The edit icon in each action column, linking through to the full editor page |
| **Used in** | Row actions on every list page; starts `FormaDataGrid`'s inline edit where the row is edited in place |

### `FormaExportButton`

A button that exports a list to a file.

| | |
|---|---|
| **Old pattern** | A confirm dialog, then a per-entity `.aspx` under `admin/services` that built a workbook of every row and redirected to it |
| **Used in** | orders, leads |

### `FormaFilterEditor`

A grid of filter-group cards, each holding a sortable list of values.

| | |
|---|---|
| **Old pattern** | Card-based filter groups, each with a title and sortable option values inside. Add/remove groups and values, search, dropdown filter by group type |
| **Used in** | filters popup |

### `FormaFontPicker`

A searchable grid of fonts in a dialog, each cell set in the font it names.

| | |
|---|---|
| **Old pattern** | Google Fonts grid with Hebrew sample text preview, click-to-select |
| **Used in** | design settings, page editor |

### `FormaGallery`

A media-only browsing surface: every image and video as a thumbnail, and folders as collections. Its design is [gallery-design.md](gallery-design.md).

| | |
|---|---|
| **Old pattern** | The legacy image library's tile grid, which listed every upload as a thumbnail with no grouping and no way to mark or categorize one |
| **Used in** | The media module's own view of its library, beside the explorer that manages it; the picker a cover or a gallery tile is chosen from |

### `FormaImageEditor`

Crops, rotates, flips and resizes an image, describing the edit for the host to perform. Its design is [image-editor-design.md](image-editor-design.md).

| | |
|---|---|
| **Old pattern** | Two surfaces: `jcrop` in `slider.aspx` cropping an image to fit a fixed slot, and the commercial Pixie editor hosted in an `<iframe>` from the image library |
| **Used in** | Making an upload fit a fixed slot: article covers and OG images, video thumbnails, sponsor logos, gallery tiles, launched from `FormaFileViewer`, the explorer and the picker |

### `FormaLaunchBar`

The bar a workspace's applications are launched from, hosting the rest area beside its launchers. Its design is [window-design.md](window-design.md).

| | |
|---|---|
| **Old pattern** | None |
| **Used in** | A host's shell, as the bar its applications are launched from |

### `FormaMediaPicker`

A file picker pinned to image, video and audio types. Its design is [resources-design.md](resources-design.md).

| | |
|---|---|
| **Old pattern** | None — the legacy library was images-only, and video arrived as a pasted YouTube URL |
| **Used in** | Surfaces taking an image or a video off the device: a videos module, article media and `FormaComposer` |

### `FormaNotesEditor`

A dialog holding a text area and a save button.

| | |
|---|---|
| **Old pattern** | Modal with `<textarea>` for admin notes on orders/leads, save button, timestamp display |
| **Used in** | order detail, lead detail |

### `FormaPermissionMatrix`

A form choosing a role type and, per permission section, its level.

| | |
|---|---|
| **Old pattern** | Radio (FullAdmin vs Custom) + 10 per-section dropdowns with 5 access levels each |
| **Used in** | user editor |

### `FormaProductOptionsEditor`

An editor for a product's option types and their values, each row's fields following the type.

| | |
|---|---|
| **Old pattern** | `options.html` — modal with type picker (8 option types: dropdown, checkbox, radio, cubes, images, color swatches, textbox, textarea), then option editor with name/price/image/color/stock rows per value. Sortable rows |
| **Used in** | product editor |

### `FormaPublishButton`

A stateful icon button for publishing and unpublishing. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | The legacy per-item active/publish toggle |
| **Used in** | Editor footers and row actions |

### `FormaRefreshButton`

An icon button for refreshing, with a busy state. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | None — the legacy application reloaded the whole page |
| **Used in** | Any list fed by a provider that can go stale, such as a `FormaDataGrid` |

### `FormaShareButton`

An icon button for sharing. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | None |
| **Used in** | Copying or sending an item's public link, from its editor or its row |

### `FormaSideNavigation`

Links to a section's pages under group headings beside the page, the current page's link marked, folded into a disclosure above the page at a narrow width. Its design is [side-navigation-design.md](side-navigation-design.md).

| | |
|---|---|
| **Old pattern** | None |
| **Used in** | A workspace's settings and its monitoring, each listing its pages, such as twelve settings pages under six groups |

### `FormaUpdateButton`

An icon button committing an inline edit. Its design is [icon-buttons-design.md](icon-buttons-design.md).

| | |
|---|---|
| **Old pattern** | The save button ending an edit postback |
| **Used in** | `FormaDataGrid`'s inline editing beside a cancel control, and editor footers |

### `FormaWorldMap`

The world's countries, each shaded by a value the host gives it, on a scale drawn from the theme with a legend, read as a table, as the charts are.

| | |
|---|---|
| **Old pattern** | None |
| **Used in** | A site's visitors, visits and views by country, beside a table of them |
