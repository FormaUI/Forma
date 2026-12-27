# Forma Component Roadmap

**20 components not yet implemented, none in progress.** Each moves to [the component catalog](component-catalog.md) when it is approved; the structure lists the 20 not yet started, and a component in progress stands in the catalog's structure until then.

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
└── (1) Windows/
    └── FormaLaunchBar

src/Blazor/
└── (1) Forma.Blazor.Gallery/
    └── FormaGallery
```

## Build order

The components still to build, in the order dependency and reuse suggest. What is in progress finishes before the next starts, and none starts while the maintainer holds new components, as [the decision record](decisions.md#no-new-component-starts-for-now) states.

| Order | Components | Rationale |
|---|---|---|
| 1 | `FormaNotesEditor`, `FormaExportButton`, `FormaDesignPicker`, `FormaFontPicker` | Feature-specific components, built with their feature pages |
| 2 | `FormaPermissionMatrix`, `FormaProductOptionsEditor`, `FormaFilterEditor` | Complex editors, built alongside their pages |
| 3 | `FormaDeleteButton`, `FormaUpdateButton`, `FormaEditButton`, `FormaAddButton`, `FormaDuplicateButton`, `FormaRefreshButton`, `FormaShareButton`, `FormaPublishButton` | The rest of the icon-button vocabulary, so a row's actions stop being markup of each page's own |
| 4 | `FormaContextMenu` | A shortcut to the overflow menu's actions, once there is a menu worth opening that way |
| 5 | `FormaMediaPicker` | The second type-restricted skin over `FormaFilePicker`, beside `FormaImagePicker` |
| 6 | `FormaLaunchBar` | The bar a workspace is launched from, beside the rest area |
| 7 | `FormaGallery` | A media-only surface built on the data view, so it comes after the data view and before the editor its tiles launch — see [the gallery design](proposals/gallery-design.md) |
| 8 | `FormaImageEditor` | The heaviest media component and the last, since it needs the surfaces above to launch it |

## Components

### `FormaAddButton`

An icon button for adding. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaContextMenu`

The drop-down menu's panel opened as a context menu, a shortcut to actions reachable elsewhere.

### `FormaDeleteButton`

An icon button for deleting. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaDesignPicker`

A grid of design cards with a preview image, applied after confirmation.

### `FormaDuplicateButton`

An icon button for duplicating. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaEditButton`

An icon button for editing. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaExportButton`

A button that exports a list to a file.

### `FormaFilterEditor`

A grid of filter-group cards, each holding a sortable list of values.

### `FormaFontPicker`

A searchable grid of fonts in a dialog, each cell set in the font it names.

### `FormaGallery`

A media-only browsing surface: every image and video as a thumbnail, and folders as collections. Its design is [gallery-design.md](proposals/gallery-design.md).

### `FormaImageEditor`

Crops, rotates, flips and resizes an image, describing the edit for the host to perform. Its design is [image-editor-design.md](proposals/image-editor-design.md).

### `FormaLaunchBar`

The bar a workspace's applications are launched from, hosting the rest area beside its launchers. Its design is [window-design.md](proposals/window-design.md).

### `FormaMediaPicker`

A file picker pinned to image, video and audio types. Its design is [resources-design.md](proposals/resources-design.md).

### `FormaNotesEditor`

A dialog holding a text area and a save button.

### `FormaPermissionMatrix`

A form choosing a role type and, per permission section, its level.

### `FormaProductOptionsEditor`

An editor for a product's option types and their values, each row's fields following the type.

### `FormaPublishButton`

A stateful icon button for publishing and unpublishing. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaRefreshButton`

An icon button for refreshing, with a busy state. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaShareButton`

An icon button for sharing. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).

### `FormaUpdateButton`

An icon button committing an inline edit. Its design is [icon-buttons-design.md](proposals/icon-buttons-design.md).
