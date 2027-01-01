# Forma Resources Design

## Scope

How a file gets from a reader's device into the host's store and how a stored resource is
shown: `FormaFilePicker`, `FormaImagePicker` and `FormaMediaPicker`, `FormaFileUploader`
over `IFileStore`, `FormaFileViewer` over the resource providers, and the converting
packages that extend the viewer.

## Purpose

A file moves through three hands: the reader picks it, the uploader moves it, the store
keeps it. Each component owns one of those and nothing of the next, so the chain closes
without any of them knowing where bytes live.

> Who picks, who moves, who keeps, and who shows?

## Decision summary

- **The picker picks and nothing more.** `FormaFilePicker` opens the OS dialog or takes a
  drop and yields the `IBrowserFile`s still on the reader's device. It owns no transfer, so
  it shows no progress; a progress bar measures bytes moving, and moving them is the
  uploader's. It is not a browser of stored files, which is what `FormaExplorer` is.
- **A drop and a click converge.** The `InputFile` sits inside the drop zone's `<label>`,
  so a click anywhere opens the dialog with no script; the DOM exposes file drag and drop
  only through its own `drop` event, so a module assigns the dropped files onto the input
  and dispatches `change`, and nothing downstream knows which happened.
- **The input outlasts a dropped connection.** Blazor's `InputFile` attaches its listener
  once, on its first render. Where the connection comes back before the browser answered
  that set-up, the picker makes the input anew, which sets itself up over the connection
  that came back, and a focus the input held passes to the new one. An input that has
  handed a choice over stays, since its listener is there and the host reads its files
  through it.
- **Rejects are reported, never thrown, and judged one by one.** Size, count and type are
  validated in the component; a five-file drop against a cap of two yields two accepted
  and three rejected rather than losing the batch, and a picker that allows one file caps
  every selection at one. `Accept` is re-checked in C#, because a drop never consults the
  dialog's own filter. The rejects are listed beneath the drop zone in an alert region and
  raised through `OnFilesRejected`; the accepted files reach the host through
  `OnFilesSelected`.
- **The type-restricted pickers are skins.** `FormaImagePicker` pins `Accept` to image
  types and previews each accepted file as a thumbnail drawn from the browser's own copy,
  so no image bytes pass through .NET; `FormaMediaPicker` pins image,
  video and audio and previews through `FormaFileViewer`, so a picked video shows as a
  player. Neither carries dialog, drop, validation or transfer logic of its own; each
  exists so one decision about what counts is made once rather than in every caller's
  `accept` string.
- **The uploader moves; the store keeps.** `FormaFileUploader` takes the files a picker
  produced and moves them one at a time, owning the whole transfer, with a progress bar
  per file and a cancellation of the set that leaves what already landed in place. Where
  the bytes land is the host's, as an `IFileStore` that saves a file's content as the
  resource it became, or refuses it, and deletes one, reporting whether it did. The store
  comes from the `Store` parameter or, when that is unset, from the host's registration,
  so one registration serves every instance.
- **`ResourceInfo` closes the chain.** It is what `FormaExplorer` can list, an item being
  a resource or nothing at all, so an upload feeds the browsing surface with no host-side
  conversion. `IFileStore` and
  `FileContent` live in `Forma.Framework.Resources` beside it, which carries no ASP.NET
  Core reference, so a host implements a store from a plain class library.
- **A refusal is the store's answer; a failure is its error.** A store turns a file away
  for its type, its size or its dimensions by answering with a refusal that carries the
  reason and the limit the file went past, and the uploader words it for the reader in
  their language; an exception is a failure, which the uploader marks as failed and
  words no further. The store keeps its own limits whatever a picker checked first.
- **Failure is per file, and a rollback that fails is a failure.** A file that failed or
  was refused leaves the rest of the set running unless `StopOnFailure` marks the
  remainder skipped; `RollbackOnFailure` removes what already landed, and a store that
  reports it did not remove a file is a failure rather than a silent success. The
  uploader composes beside a picker rather than rendering one. The outcome reaches the
  host per file that did not store, a refusal apart from a failure, and once with the
  resources the stored files became. How the set runs and what
  it reports travel in an options record, with presets for the progress and summary alone
  and for every measurement.
- **The viewer resolves, then shows.** An ordered chain of `IResourceProvider`s resolves
  the address into a `ResourceInfo`; the first to claim it decides what the resource is,
  and the viewer owns the markup for every kind, so a converting package never ships
  Razor or CSS: an image is an `<img>` in the zoomable frame, a video plays through
  `FormaVideoPlayer` with nothing held back, audio through the browser's `<audio>`, and a
  document as below. Resolution runs once per source and culture rather than once per render,
  keyed by the source, the UI culture and, where the converted output depends on it, the
  formatting culture, each captured as it starts; a resolve that finishes after another
  began is discarded, so a conversion finishing after a switch never replaces the newer one. Providers the host
  registered are tried first; `BrowserResourceProvider` comes last and claims only what a
  browser renders unaided, mapping the media type its extension implies onto the matching
  resource type, so an address no provider claims degrades to a file glyph, the name, the
  size when one is known, and a download link rather than a broken embed, unless
  `UnsupportedTemplate` replaces that fallback. `ShowMetadata` adds the name and size
  beneath any preview.
- **Untrusted markup is contained.** A `MarkupResourceInfo` is rendered as trusted markup,
  so a converting provider must sanitize its output.
- **A document's surface is chosen by what the viewer can trust about it.** A
  `DocumentResourceInfo`'s content type is what its provider declared, which an extension
  or an uploader may have chosen, and an `<object>`'s declared type doesn't bind what the
  server answers. So neither decides a surface's security, and every surface but a trusted
  PDF's is safe whatever the document holds:

  | Document | Surface |
  | --- | --- |
  | Plain text and source code | Escaped text |
  | A trusted PDF | `<object>` |
  | SVG, HTML, XHTML and XML | A sandboxed `<iframe>` |
  | An unknown or untrusted document | A sandboxed `<iframe>`, or a download |
  | An unsupported document | A download |

  Plain text and source code are `text/*` but HTML and XML, and JSON, JavaScript, YAML and
  the like. The viewer reads their text through the host's `IResourceContentReader`, up to
  1,048,576 characters, and shows it escaped; where no reader is registered, it opens
  nothing, or the text runs longer, the document is framed. A sandboxed frame takes
  `sandbox=""`, an opaque origin withholding scripts, forms and navigation, and never
  `allow-scripts` or `allow-same-origin`. A PDF is trusted where its provider sets
  `IsTrusted`, which a host's provider does only where its server answers that address as
  `application/pdf` with `X-Content-Type-Options: nosniff`, or from an origin of its own;
  Forma's own providers never set it. A trusted PDF embeds in an `<object>`, with a
  download link as its fallback content, and `IsTrusted` embeds only a PDF. Since Chrome
  and Edge don't show a PDF in a frame sandboxed so, every other PDF downloads, as every
  other type does, and a document without a content type. The viewer's README says what a
  host answers for: validating uploaded files, and serving untrusted
  content from an origin of its own.
- **Converting packages ship apart.** `Forma.AddOns.Resources.Markdown` claims `.md` and
  `.markdown`, `Forma.AddOns.Resources.Office` claims `.docx`, `.xlsx` and `.pptx`, and
  both return `MarkupResourceInfo`, so neither Markdig nor OfficeIMO lands in the package
  every consumer downloads. Each reads its bytes through an
  `IResourceContentReader` the host implements, so a package never assumes where a file
  lives, and sanitizes its output before returning it. A host registers them like any
  other service, and without them a document still works for whatever the browser handles
  natively.
- **Viewing only.** Crop, rotate and resize are editing and belong to `FormaImageEditor`.
  A viewer that quietly mutates the file is a different component with a different
  contract, and folding it in is how a viewer stops being safe to open on anything.

## The viewer's frame

The frame is a plain scrollable region. Touch and pen pan it natively, and pinch-to-zoom
is the platform's. The one gap native scrolling leaves is a mouse click-drag, which the
shared pan gesture adds for a mouse alone while the image is zoomed, so it never fights
the browser's own touch scrolling. Zoom moves in five fixed steps, 100 to 400 percent,
through on-screen buttons and Ctrl with a wheel rolled over the image, which a host can
turn off; the plain wheel keeps scrolling a zoomed image, and each step re-centers the
frame. With `Siblings` supplied the viewer shows previous and next buttons and takes the
horizontal arrow keys, reversed under a right-to-left culture, raising `OnNavigate` with
the address stepped to for the host to switch `Source`; the host dialog keeps `Escape`.
