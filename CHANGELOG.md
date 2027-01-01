# Changelog

[Roadmap](docs/roadmap.md) · [Decisions](docs/decisions.md) · [Feature history](FEATURE-HISTORY.md)

## `1.0.0-rc.10`

*Unreleased*

### Added features

- **A language notice an application may show** where it states its terms, such as its terms of use or its About
  page: `FormaLanguageNotice.Text` says that some texts use gender-specific forms, as each language's grammar asks, and
  that such wording is meant for everyone. It reads in English, and in Hebrew and Spanish with their packs, and an
  application gives it its own text in any culture, as it rewords any of Forma's strings. The README's
  [language notice](README.md#the-language-notice) shows it.
- **A component built on Forma's bases moves the focus through its context:** `Context.TryFocusAsync(element,
  preventScroll)` answers whether the browser confirmed the focus, and answers false at once where a dropped
  connection cut the request short, rather than waiting for the runtime's 60-second timeout.

### Changed behavior

- **`FormaReconnectNotice` reloads the page only as Reload is pressed.** The server may fail to bring the circuit
  back, as Blazor rejects it or a Retry, a Resume or the retry as the page is shown again finds nothing to resume. The
  notice then says so and offers Reload, with Resume beside it taking the focus, where it reloaded the page at once.
  Blazor answers a Resume pressed while its pause is still under way as one that finds nothing, so Resume pressed again
  once the pause ends brings the circuit back. A script a host loads to hold the notice's reload back is no longer
  needed. This answers
  [a host's request 104](docs/requests.md#104-a-reconnect-notice-reloads-the-page-only-when-reload-is-pressed).

### Fixed issues

- **A component recovers from a dropped connection** on the Server. An import, an attach or a registration on its way to
  the browser as the connection dropped waited for an answer that never came, until the runtime's 60-second timeout, so
  its component stayed disabled, or never heard what the reader typed. This covers a script a component attaches, a
  scope it registers with the input router, a text field's edits and a watch on an element's focus. As the connection
  comes back, however long it was down, each such import, attach and registration is made again, and one the browser had
  made is replaced rather than doubled. A scope's activation or release is made again, so a menu closed meanwhile lets
  go of its keys. A text the field hadn't taken is written again, one it had taken is never written over what the reader
  typed since, and a release the browser may not have had is sent again. A read the drop cut short is made again, so the
  theme picker still learns which themes it can list, and any other call it cut short ends at once and is never
  repeated. A theme or culture switch it cut short fails at once with `InvalidOperationException`, as a switch does
  while the connection is down, and the state takes what the page accepted as it registers again. A focus the drop cut
  short, one a component moves or one an input's `FocusAsync` asks for, ends as the connection comes back and is never
  asked again, so a component's set-up goes on after it, and `FocusAsync` answers false.
- **A click on `FormaWorldMap`, or on what a host draws in `FormaInputScope`,** made before the component's registration
  with the input router answered, reaches its route once it has, where it was lost. The component names the buttons of
  the clicks its routes take in in its `data-forma-route-clicks` attribute, and the router holds them with the keys a
  component names, as [the input router design](docs/proposals/input-router-design.md#input-before-a-scope-registers)
  sets out. `InputRegistration.GetRouteClicks` gives them for a profile.
- **`FormaFilePicker` and `FormaImagePicker` take a file once a dropped connection is back.** A connection that
  dropped as the picker's file input set itself up left an input that took a file browsed or dropped and never handed
  it over. As the connection comes back, the picker makes the input anew, and a focus the input held moves to the new
  one.
- **`FormaDataTree` hands the focus on from a row that goes while it holds the focus** where the row held it as the
  tree's focus hand-off attached, as the hand-off does again once a dropped connection is back. The focus fell to the
  page's body.
- **`FormaFilePicker` and `FormaImagePicker` are announced busy** while the host reads the files they handed over. Their
  `aria-busy` was written empty, which assistive technology reads as false.
- **The language picker's empty mark on its trigger** reads apart from the letter O. Its inside stands apart from the
  trigger by 3:1, at rest, under the pointer and open, as it does from the menu. The part of the circle a fill leaves
  is tinted with 70% of the mark's color, up from 60%.

## `1.0.0-rc.9`

*December 30, 2026*

### Breaking changes

- **`InputRouter.RegisterAsync`** takes `isActive` as an optional last parameter, which registers a scope active in the
  same call, so a popover opens one round trip after its render. An assembly built against `1.0.0-rc.8` that calls it
  finds no method of the signature it was built with. This breaks what `1.0.0-rc.8` allowed.
  - **Migration** — Rebuild the assembly against `1.0.0-rc.9`. A call compiles as it was.

### Added features

- **A language picker as wide as its field.** `FormaLanguagePicker` takes a `Width`, as `FormaTextBox` does, and stands
  that wide, the chosen language at its start and the arrow at its end, so it lines up with the fields around it.
  `FormaDropDownMenu` takes the `Width` the picker hands it. Without one, each fits its content, as before. This answers
  [a host's request 100](docs/requests.md#100-a-language-picker-takes-its-fields-width-and-its-empty-mark-reads-apart-from-the-letter-o).

- **Content inside a text box or a text area**, such as a small button, through the new `EndContent` of `FormaTextBox`
  and `FormaTextArea`. A text box holds it at its end, centered on the box where a password box's reveal stands, in a
  column as wide as the content, so the text, the placeholder and the label stop short of it whatever it holds. A text
  area holds it at the end of the strip along its bottom, after the count, every line keeping the area's full width
  clear of the strip. The content follows the box in the tab order in either direction, and a bare box's
  `Width` sizes the box and its content together. This answers
  [a host's request 99](docs/requests.md#99-a-text-box-and-a-text-area-take-content-inside-the-box).

- **`FormaReconnectNotice`**, in `Forma.Blazor.Server`, is the notice a page shows while its circuit is down, in place
  of .NET's own: in Forma's look, in the page's language through Forma's localization, and announced to a screen
  reader. A host renders it once in `App.razor`, after its routes, hands it the cultures it serves, so a page switched
  to another in place shows it in that one, and sets the retries through Blazor's own reconnection options, as [its
  README](src/Blazor/Forma.Blazor.Server/README.md#the-reconnect-notice) shows. It opens as a modal dialog as the
  circuit drops, counts down to Blazor's next attempt, offers Retry once Blazor gives up and Resume while the server
  pauses the circuit, and reloads a page whose circuit the server rejected, as [the reconnect notice
  design](docs/proposals/reconnect-notice-design.md) sets out. This answers [a host's request
  96](docs/requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects).

### Changed behavior

- **The language picker's marks** tint the part of the circle a fill leaves with the mark's color, so the mark of a
  language with nothing written reads as a shape beside the language's name, apart from the letter O. The three marks
  stay one circle, empty, half-filled and full.

- **A field's controls center on its box.** In a field whose label floats or is pinned, `FormaPasswordBox`'s reveal,
  `FormaSearchBox`'s glyph and clear, the select's, multi-select's and combo box's arrows, and the date, date range and
  time pickers' arrows, clears and toggles stand in the middle of the field's box, where they stood on the value's row
  beneath the label. An icon at the box's start, as the search box's glyph is, sets the label after it, where the value
  starts, and the label keeps clear of a button at the box's end under every pointer. A multi-select's arrow centers
  on the box above its tags.

- **A stepper draws every name whole.** `FormaStepper` sets a step that doesn't fit its row on the next, each name on
  one line where one holds it, where every name gave way to an ellipsis. A stepper rendered statically, whose names
  nothing may measure, reads at any width. In the compact form, the current step's name takes the room beside the
  other steps' numbers, on the lines it needs, and the steps go on to a second row only where its longest word doesn't
  fit beside them. This answers
  [a host's request 102](docs/requests.md#102-a-statically-rendered-stepper-reads-at-any-width-its-names-never-cut-to-a-letter-or-two).

- **A popover opens one round trip after the render its click makes.** `FormaPopover` registers its input scope
  active in one call and attaches and opens its placement in another, sending both together, and loads the scripts
  they need as it first renders. A select, a menu or a picker on the Server opens two round trips after the click,
  where it took six on its first open and five after. `InputRouter.RegisterAsync` takes an optional `isActive` that
  registers a scope active in the same call, and `InputRouter.TryLoadAsync` and `AnchoredPopover.TryLoadAsync` import
  their scripts ahead of their first calls.

- **A new authentication state carrying the same person** keeps the page `FormaAuthorizeRouteView` shows, and its
  layout, with their state, while the page is checked again, where every new state built them anew. A circuit that
  reconnects after a short drop sets its user again this way, so what the reader typed stays where the host's
  authentication gives the reconnection the same claims. Another person, a sign-out, a change of claims and a state
  still pending withdraw the page at once, as
  [the authorize route view design](docs/proposals/authorize-route-view-design.md#authentication-changes) sets out.
  A host that reported the same person again to have the page built anew keys what has to be built anew by what
  changed instead, such as its tenant. This answers
  [a host's request 97](docs/requests.md#97-an-authorize-route-view-keeps-its-page-when-the-authentication-state-carries-the-same-person-again).

- **A text area's scrolled lines** pass out of sight a step beneath its floated label, where they ran right up to it.

### Fixed issues

- **A `FormaDialog` with no `Title`** keeps the `aria-labelledby` its host gives it, so a heading in its body names it.
  The dialog wrote its own label after the host's attributes, which took the host's away where it shows no title.

- **A modal dialog holding no input scope,** such as a host's own or the reconnect notice, takes its own presses and
  Escape. The input router took a press in it, or an Escape, as a press away from the registration beneath it, or an
  Escape for it, so a popover left open under the dialog swallowed the press its button needed.

- **A `FormaDialog` under forced colors** draws an edge of its own, where it stood edgeless on the page, since forced
  colors draw no shadow.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 78 | An authorize route view keeping its page and layout for the same person in a new completed authentication state, as a reconnecting circuit sets, for [a host's request 97](docs/requests.md#97-an-authorize-route-view-keeps-its-page-when-the-authentication-state-carries-the-same-person-again), as [the decision](docs/decisions.md#an-authorize-route-view-keeps-its-page-for-the-same-person) holds | | — |
| 79 | A notice in Forma's style while the circuit reconnects, for [a host's request 96](docs/requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects), as [its design](docs/proposals/reconnect-notice-design.md) sets out and [its plan](docs/proposals/reconnect-notice-implementation-plan.md) carries out | [Reconnect notice](docs/proposals/reconnect-notice-design.md), [its plan](docs/proposals/reconnect-notice-implementation-plan.md) | — |
| 80 | Content inside a text box at its line's end and inside a text area in its bottom strip, for [a host's request 99](docs/requests.md#99-a-text-box-and-a-text-area-take-content-inside-the-box), as [the decision](docs/decisions.md#a-hosts-content-stands-at-a-text-boxs-line-end-and-in-a-text-areas-bottom-strip) holds | | — |
| 81 | A language picker as wide as its field, its marks one circle at three fills and an empty one's inside apart from its menu by 3:1, for [a host's request 100](docs/requests.md#100-a-language-picker-takes-its-fields-width-and-its-empty-mark-reads-apart-from-the-letter-o), as [the decision](docs/decisions.md#a-hosts-request-100-is-built-now-the-language-pickers-marks-one-circle-at-three-fills) and [the tint's](docs/decisions.md#a-language-pickers-empty-mark-is-tinted-inside-by-31-in-100-rc9) hold | | — |
| 82 | A build and a test run that take the build on disk where its record holds, and the affected set naming the test projects a change reaches, for [Dev-Workflows' request 101](docs/requests.md#101-formas-verification-runs-take-less-of-the-machines-time-each-change-measured)'s items 1 and 2, as [the decision](docs/decisions.md#the-affected-set-names-the-test-projects-a-change-reaches-by-their-references-and-the-paths-their-tests-read) holds | | — |
| 83 | A popover opening two round trips after the click, its calls crossing together, as [the decision](docs/decisions.md#a-popover-opens-a-round-trip-after-its-render) holds | | — |
| 84 | A field's controls and icons centered on its box, the label set past an icon at its start, as [the decision](docs/decisions.md#a-fields-controls-center-on-its-box) holds | | — |
| 85 | A stepper drawing every name whole at any width, rendered statically or measured, for [a host's request 102](docs/requests.md#102-a-statically-rendered-stepper-reads-at-any-width-its-names-never-cut-to-a-letter-or-two), as [the decision](docs/decisions.md#a-stepper-draws-every-name-whole) holds | | — |
| 89 | Forma on Dev-Workflows `1.0.0-rc.11`: every change landing through `Complete-Landing` over [the check map](docs/decisions.md#the-check-map-keeps-formas-own-selection-and-leaves-to-ci-what-the-machine-cant-run), and [every CI run that checks a commit running every job](docs/decisions.md#every-ci-run-that-checks-a-commit-runs-every-job) | | — |
| | **Total** | | **—** |

## `1.0.0-rc.8`

*December 28, 2026*

### Fixed issues

- **An Enter pressed in a text field before Forma's scripts load** commits the field's text once they load, as one
  pressed after does, so `FormaComboBox` chooses the option its text names exactly. The field's edits heard its
  `change` only once they attached, so the Enter went unheard, and the combo box opened its list on the option with
  nothing chosen. Forma's initializer now hears the change from Blazor's start, and the edits commit it as they
  attach, as [the browser transfer design](docs/proposals/browser-transfer-design.md#edits) sets out.
- **An undo in `FormaComposer` reaching the document it started with** leaves the focus where it was, unless the
  change undone began at a selection of its own. The composer recorded that first state with an empty selection no
  editor had reported, so an undo of an edit that began at no selection, as one made before the editor's edits listened
  does, gave the editor the focus at its start. The first state now records no selection, as
  [the suggestions design's history](docs/proposals/suggestions-design.md#history) sets out.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 69 | A text field committing an Enter pressed before Forma's scripts load once they load, so a combo box chooses the option its text names, as [the decision](docs/decisions.md#a-text-fields-edits-commit-a-change-the-field-made-before-they-listened) holds | [Browser transfer](docs/proposals/browser-transfer-design.md#edits) | 1.2 h |
| 71 | An undo in the composer reaching the document it started with leaving the focus where it was, that first state recording no selection | [Suggestions](docs/proposals/suggestions-design.md#history) | 0.2 h |
| | **Total** | | **1.4 h** |

## `1.0.0-rc.7`

*December 28, 2026*

### Breaking changes

- **`FormaDataView`** tells two providers apart as delegates compare, by their method and their target, as
  [the data view design](docs/proposals/data-view-design.md#the-source) sets out. A provider given as a method,
  `ItemsProvider="ProvideAsync"`, is a new delegate at each draw, which the data view took for a new source, so every
  draw of the host's page asked the provider again and an appending view started over at its first page. It now keeps
  the items it shows and the pages it appended until the host hands it a different provider or refreshes it. A lambda,
  `ItemsProvider="@(request => ProvideAsync(request, _search))"`, can compare the same way, where the compiler makes
  the page its target, and then stays the provider it was when `_search` changes. This answers
  [a host's request 88](docs/requests.md#88-a-data-view-keeps-its-items-when-its-provider-is-the-same-method-again),
  and breaks what `1.0.0-rc.6` allowed.
  - **Migration** — A provider that reads the page's own inputs, such as a search's text, a method or a lambda alike,
    is asked again through `RefreshDataAsync` when they change, where the page drawing again asked it:

    ```csharp
    private async Task SearchAsync(string text)
    {
        _search = text;
        await _orders.RefreshDataAsync();
    }
    ```

### Fixed issues

- **A required `FormaSelect`, `FormaMultiSelect`, `FormaDatePicker` and `FormaDateTimePicker`** tell a screen reader
  they're required through their trigger's description, which reads "Required" in the page's language. Each trigger is
  a button, which ARIA doesn't allow `aria-required` on, so axe reported `aria-allowed-attr` on every required one. The
  native controls, the select a static form posts, a read-only date picker's field and the date-time picker's time
  field, stay marked required as they were. This answers
  [a host's request 86](docs/requests.md#86-a-required-select-tells-its-required-through-an-element-that-may-carry-it).
- **An Enter pressed in `FormaComboBox` before its list's keys reach the page**, as a busy page or connection brings
  them late, chooses the option the typed text names exactly, as leaving the field does. The Enter went to the field,
  which committed its text, and the list then opened with that option active and nothing chosen. Text naming no option
  exactly stays in the field, its list open on it. This answers
  [a host's request 87](docs/requests.md#87-a-combo-box-takes-an-enter-that-comes-before-its-list-opens).
- **A selection made in `FormaDataView` while the host leaves `SelectedItems` unbound** stays when the host draws the
  data view again with its `ItemKey` given as a method. Each draw took the method's new delegate for a new key, and the
  selection went back to `SelectedItems`. It's part of
  [a host's request 88](docs/requests.md#88-a-data-view-keeps-its-items-when-its-provider-is-the-same-method-again).
- **`AddFormaLocalization()` in a .NET MAUI application that references no `BlazorWebView` package** reads the
  application's locale files. The build marks a project that sets `UseMaui` and builds an executable or an Android
  application as the application, and records its locale file formats in it, as it does for a Blazor Hybrid
  application, as [the localization design](docs/proposals/localization-design.md#the-applications-files) sets out.
  Such an application had recorded no format, and on Android, whose host names no entry assembly, every string stayed
  in English. This answers
  [a host's request 90](docs/requests.md#90-a-net-maui-application-without-a-web-view-reads-its-strings).
- **`FormaToastContainer`** stands at the viewport's block-end where a host sets
  `--forma-toast-container-inset-block-start` to `auto`, as far from that edge as
  `--forma-toast-container-inset-block-end` sets, the newest toast nearest it, as
  [the README](README.md#styling-and-theming) shows. The container stood at
  the block-start alone, so a header growing taller than its offset, as one wrapping onto more rows on a narrow screen
  does, had its lower rows covered by a toast, a control focused there among them. This answers
  [a host's request 89](docs/requests.md#89-a-toast-container-can-stand-at-the-viewports-block-end).
- **A narrow `FormaDataGrid` row and `FormaDataList` item** put a swipe away on a tap on them and as the menu their
  actions opened closes, by Escape or otherwise, so the next press opens the item, and show their actions while a
  mouse rests on them, as [the data view design](docs/proposals/data-view-design.md#at-a-narrow-width) sets out. Every
  press on a swiped item went to the swipe, which neither opened the item nor put the swipe away, and an open menu took
  Escape for itself, so the swipe stayed once Escape closed it. A mouse had no way to show the actions, which stood out
  of sight until a swipe or the keyboard's focus showed them. This answers
  [a host's request 91](docs/requests.md#91-a-narrow-rows-actions-are-put-away-by-escape-and-reached-by-a-mouse).
- **A click from the keyboard or a script after a finger swiped or held a `FormaDataGrid` row or a `FormaDataList`
  item** reaches what it activates. The click a gesture's release raises is the gesture's, and where the release raised
  none, as a swipe's doesn't, the next click went in its place until the next press, however it was raised.
- **`FormaToastContainer`** breaks a word longer than a toast's line, such as a file's name or an address, and wraps
  the toast's action and dismiss control beneath its message where they don't fit beside it, so both stay inside the
  toast. On a phone with its text enlarged, such a word ran past the toast's edge and pushed its dismiss control out of
  view. This answers
  [a host's request 92](docs/requests.md#92-a-toasts-message-breaks-a-word-longer-than-its-line).
- **`FormaFilePicker`** announces the files it refuses from an alert standing around their list, which a screen reader
  reads as a list. The list carried the `alert` role itself, which ARIA doesn't allow on a list, so axe reported
  `aria-allowed-role` on every file picker. This answers
  [a host's request 93](docs/requests.md#93-a-file-pickers-refusals-are-announced-from-an-element-that-may-take-the-alert-role).

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 48 | [Forma's records in Dev-Workflows `1.0.0-rc.7`'s form](docs/decisions.md#dev-workflows-100-rc7s-record-form-lands-with-formas-take-of-that-release), with the decision record and the requests under `docs/` and every proposal in `docs/proposals/` | [Readable records](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.7/docs/proposals/readable-records-design.md) | 2.6 h |
| 63 | Four general practices Dev-Workflows `1.0.0-rc.7` carries, as [requests 72 to 75](docs/requests.md#75-a-follow-up-goes-to-the-agent-that-did-the-work) asked | | — |
| 64 | A watchdog finding work that stopped, `Watch-Work`, as [request 80](docs/requests.md#80-a-watchdog-finds-work-that-stopped-progressing) asked | | — |
| 66 | A required select, multi-select or date picker telling it's required through its trigger's description, as [a host's request 86](docs/requests.md#86-a-required-select-tells-its-required-through-an-element-that-may-carry-it) asked | | 0.8 h |
| 67 | An Enter pressed in a combo box before its list's keys reach the page choosing the option its text names, as [a host's request 87](docs/requests.md#87-a-combo-box-takes-an-enter-that-comes-before-its-list-opens) asked | | 0.3 h |
| 68 | The composer's plain text drag and drop checks skipping their early runs | [Verification](docs/proposals/verification-design.md#early-runs) | 0.3 h |
| 70 | A data view keeping its items, its appended pages and its selection when the host draws its provider or its key again as the same method, as [a host's request 88](docs/requests.md#88-a-data-view-keeps-its-items-when-its-provider-is-the-same-method-again) asked | [Data view](docs/proposals/data-view-design.md) | 0.9 h |
| 72 | A .NET MAUI application that references no web view reading its strings through `AddFormaLocalization()`, as [a host's request 90](docs/requests.md#90-a-net-maui-application-without-a-web-view-reads-its-strings) asked | [Localization](docs/proposals/localization-design.md) | 0.3 h |
| 73 | A toast container standing at the viewport's block-end where a host sets its block-start inset to `auto`, as [a host's request 89](docs/requests.md#89-a-toast-container-can-stand-at-the-viewports-block-end) asked | | 0.6 h |
| 74 | A narrow row's or list item's swipe put away by a tap on it and as the menu its actions opened closes, and its actions shown while a mouse rests on it, as [a host's request 91](docs/requests.md#91-a-narrow-rows-actions-are-put-away-by-escape-and-reached-by-a-mouse) asked | [Data view](docs/proposals/data-view-design.md) | 1.5 h |
| 75 | A toast breaking a word longer than its line, as [a host's request 92](docs/requests.md#92-a-toasts-message-breaks-a-word-longer-than-its-line) asked | | — |
| 76 | A file picker announcing its refusals from an alert standing around their list, as [a host's request 93](docs/requests.md#93-a-file-pickers-refusals-are-announced-from-an-element-that-may-take-the-alert-role) asked | | — |
| 77 | A click from the keyboard or a script after a finger swiped or held a data view's item reaching what it activates | [Data view](docs/proposals/data-view-design.md) | 0.3 h |
| | **Total** | | **7.6 h** |

## `1.0.0-rc.6`

*December 26, 2026*

### Breaking changes

- **`FormaComposer`** takes a host's answer to a change, an undo or a redo once the host's `ValueChanged` handler completes,
  as [the suggestions design](docs/proposals/suggestions-design.md#history) and
  [the composer design](docs/proposals/composer-design.md#37-what-the-host-binds) set out. While the handler runs, the
  composer shows and records its own document, so under a host whose handler awaits before it takes the document, the
  typing and the caret stay where they are, and an undo stands with its redo offered, where the host's first render
  showed the document from before them. The document the host has bound once its handlers complete answers every change
  raised meanwhile: the document from before the first refuses them all, and the next document the host binds is a
  state of its own with no selection, where it took the refused change's place with that change's selections. An undo
  or a redo the host answers with another document leaves the host's document a state of its own, under a host that
  answers as it takes the document too. `FormaStandardRichTextEditor` and `FormaCompactRichTextEditor` hand the host's
  `Value`, `ValueChanged` and `ValueExpression` to their composer, so their hosts' answers are taken the same way. Two
  changes break what `1.0.0-rc.5` allowed:
  - **An exception the host's `ValueChanged` handler throws goes to the renderer,** as an event handler's does, where
    the composer dropped it, so a failing handler is seen. It reaches the host's error boundary, and under Interactive
    Server with no boundary it ends the circuit.
    - **Migration** — A host whose handler can fail and goes on catches what it throws:

      ```csharp
      private async Task SaveAsync(ComposerDocument body)
      {
          _body = body;

          try
          {
              await _store.SaveAsync(body);
          }
          catch (StoreUnavailableException)
          {
              _isSaveFailed = true;
          }
      }
      ```

  - **A document the host binds while a handler the composer started runs waits for every such handler to complete,**
    where it took the canvas's place at once. A host that loads another record during a slow handler shows it only once
    the handler completes, and a handler that never completes holds the composer's document.
    - **Migration** — A host finishes or cancels its handler before it binds another document.

- **`MapFormaThemes()`** maps its endpoint at `/_forma/themes`, `ThemeApplicationBuilderExtensions.SwitchPath`, where a
  statically rendered `FormaThemePicker` posts, as [the theme design](docs/proposals/theme-design.md#the-picker) sets
  out. It took another address, which left every static picker posting where nothing answered. This breaks what
  `1.0.0-rc.5` allowed.
  - **Migration** — `MapFormaThemes()` takes no address now, so a host that passed one calls it with none, an assembly
    built against `1.0.0-rc.5` no longer finds the method it called and is built again, and a form of the host's own
    that posts a switch posts to `SwitchPath` under the application's root:

    ```csharp
    app.MapFormaThemes();
    ```

### Security

- **`FormaPasswordBox`** writes no value into a static response, nor its strength or the advice on it, so a password a
  reader posted never comes back in the page's HTML, as it did when a form failed its validation. The reader types it
  again there. A static form whose box the host fills with a password it keeps posts the box empty unless the reader
  types it, so such a host reads an empty password from that form as unchanged. Rendered interactively, the box shows
  its value as before.

### Added features

- **The new package `formaui-net.Framework.Browser.Testing`** holds `TextFieldDriver`, the stand-in for Forma's text
  fields a host's bUnit tests type through, as [its README](src/Framework/Forma.Framework.Browser.Testing/README.md)
  and [the browser transfer design](docs/proposals/browser-transfer-design.md#the-stand-in-a-hosts-tests-type-through)
  set out. It sends the edits a reader's typing makes to a `FormaTextBox`, a `FormaNumberInput` or any other text
  field, as the browser does, and holds a long text on its way until the test releases it, so a test presses a form's
  Save while an edit is still arriving and checks that the save waits for it. It also holds a field's script loading,
  breaks a long text's transfer and refuses the application's writes. The package depends on
  `formaui-net.Framework.Browser.Interop` at exactly its own version, a stable release's included. It answers
  [a host's request 62](docs/requests.md#62-a-text-field-driven-by-a-hosts-component-tests).

### Fixed issues

- **The markup a paste, a drop from outside the canvas or Paste from Word brings into `FormaRichTextEditor`** passes the
  composer's registered sanitizer before the canvas shows it, so the canvas shows what the document holds, as
  [the composer's design](docs/proposals/composer-design.md#6-security) sets out. The canvas showed declarations the
  browser's sanitizer kept, such as `letter-spacing`, which the saved document lacked, and a page's styles that change
  nothing, such as `font-weight: 400`, reached the document. The canvas now drops those from what it puts in. Under
  Interactive Server, pasted markup lands one round trip later, and the canvas's commit, and with it a form's action,
  waits for it. A caret the reader moved meanwhile stays where they put it. The canvas reaches the sanitizer through
  `SanitizeMarkupAsync`, a new script callback on the editor. Pasted text goes in at once, as before. The composer's
  `MaxLength` is measured on what its sanitizer keeps of the markup, and where it refuses the markup, the paste's plain
  text goes in instead.

- **The blocks a paste, a drop or an insertion brings into `FormaRichTextEditor`**, such as a heading or a paragraph, stand
  outside every inline element around the caret, each with only its own formatting. The canvas split a paragraph or a
  heading around them, but put them inside the inline element the caret stood in anywhere else. That happened in the
  line Enter opens after a bold run, which carries the bold, in text standing outside any paragraph, and in a list item
  or a quotation. The blocks then read bold, and the saved document nested them in inline markup, as `<b><h2>` does.
  The canvas now splits those inline elements around the blocks.

- **`FormaBreadcrumb`** opens a child item's `Url` from the menu under its chevron, as it opens a top-level item's. The menu
  drew every child as a command raising `OnItemClick`, so a child given a `Url` led nowhere, and one under a host
  handling the click raised it. A child with no `Url` still raises `OnItemClick`.

- **`FormaToggleSwitch` on a static page** marks the state a reader toggles it to, its check while on and its cross while
  off. It drew the mark of the state it was rendered in, so a switch turned on still showed its cross. It draws both
  marks now, `.forma-toggle-switch-on-mark` and `.forma-toggle-switch-off-mark` inside `.forma-toggle-switch-mark`, and
  its stylesheet shows the one its input's state holds, in every render mode.

- **`FormaColorPicker`** draws its color well and its alpha slider disabled until its page runs interactively, as on a
  static page, where nothing takes what they choose, and beside a hex field the host disables. They looked usable on a
  static page, and a color chosen with them was lost when the form posted. Its hex field still takes a color typed into
  it.

- **`FormaFilePicker` and `FormaImagePicker`** draw their file input disabled until their page runs interactively, as on
  a static page, where nothing takes the files chosen, and their drop zone unavailable, as while they read the files
  they were given. They looked usable on a static page, and the files chosen went nowhere. The drop zone's
  `forma-file-picker-busy` class is gone; a host's stylesheet marks an unavailable drop zone by its disabled input,
  `.forma-file-picker-drop-zone:has(:disabled)`.

- **On a static page, `FormaSearchBox` with no `name` among its attributes, `FormaTimeBox` with none among its
  `InputAttributes`, `FormaCalendar`'s month and year, and `FormaPlainTextEditor`'s text** draw disabled, since nothing
  takes what a reader enters there. They looked usable, and what the reader entered went nowhere. A search box given a
  `name` inside a form still posts its search.

- **`FormaFreezePane` in its arrows form** scrolls by its scrollbar on a static page, where its arrows can't step, and so
  do `FormaTabs`, `FormaLinkTabs`, `FormaCommandBar`, `FormaToolbar`'s command bar and `FormaDataGrid`, which draw
  their content in one. The pane hid its scrollbar there and drew no arrows, so a mouse couldn't reach the content past
  its end.

- **`FormaTabs` and `FormaLinkTabs`, and a `FormaFreezePane` given a `CurrentSelector`,** stay where a reader scrolls them
  away from the current item. Under a mouse, the reader's scroll drew the back arrow beside the viewport, which narrowed
  it, and the pane brought the current item back into view, so its arrows couldn't move the strip past that item. The
  pane brings the current item back as it resizes only until the reader scrolls, and again once another item becomes
  current.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 39 | [A text field driver for a host's component tests](docs/requests.md#62-a-text-field-driven-by-a-hosts-component-tests) | [Browser transfer](docs/proposals/browser-transfer-design.md) | 0.5 h · agents 1.3 h |
| 40 | [Three composer fixes](docs/decisions.md#three-composer-fixes-wait-for-100-rc5) | [Composer](docs/proposals/composer-design.md) and [suggestions and labeled text](docs/proposals/suggestions-design.md) | 4.7 h · agents 12.4 h |
| 46 | A block brought into the composer splits the inline runs around it | | 0.3 h |
| 47 | [Eight static rendering fixes](docs/decisions.md#100-rc6-takes-the-static-rendering-defects-found-before-it) | [Theme](docs/proposals/theme-design.md) | 1.3 h |
| 49 | A strip of tabs stays where its reader scrolls it | | 0.3 h |
| | **Total** | | **7.1 h · agents 13.7 h** |

## `1.0.0-rc.5`

*December 25, 2026*

### Added features

- **The new package `formaui-net.Framework.Suggestions`** holds the contract of a host's source of suggestions, offered as a
  trigger is typed: `ISuggestionProvider`, its `SuggestionSearch`, the `Suggestion` it finds and the
  `SuggestionMatches` it answers, as [the suggestions design](docs/proposals/suggestions-design.md#the-hosts-contract) sets out.
  A trigger is one character of Unicode's punctuation or symbol categories, a surrogate pair counting as one. A
  `Suggestion` refuses an empty text or label, and `SuggestionMatches` a `TotalCount` below its count of suggestions.
  `CompositeSuggestionProvider` asks every provider naming the trigger typed and merges their answers in the order the
  providers are given, the first of the suggestions with the same text kept, as
  [Several providers](docs/proposals/suggestions-design.md#several-providers) sets out. A provider's `Group` names the
  group the merge lists its suggestions in, unless a `Suggestion` names its own, and neither is ever empty or white
  space. It's the first part of [a second host's request 59](docs/requests.md#59-suggestions-opened-by-a-typed-character).
- **`FormaTextBox` and `FormaTextArea`** take `Suggestions`, an `ISuggestionProvider`, and offer its suggestions at the
  caret as the reader types one of its triggers, as [the README](README.md#suggestions-at-the-caret) and
  [the suggestions design](docs/proposals/suggestions-design.md#the-text-fields) set out. The list opens once the reader pauses
  after a trigger that starts a word, and narrows as they type on. ArrowDown and ArrowUp choose an option, and Enter or
  a click writes its text in place of what was typed, which the value, its validation and the character count hear
  once, as they hear typing. The list shows each group under its heading, every label and description aligned in two
  columns, and a suggestion longer than the field has room for unavailable. A disabled or read-only field opens no
  list, a field rendered statically offers none, and a text box of `TextInputType.Email` refuses a provider with
  `InvalidOperationException`. The Spanish and Hebrew locale packs carry the list's strings, and `formaui-net.Blazor`
  depends on `formaui-net.Framework.Suggestions`. It's the second part of
  [a second host's request 59](docs/requests.md#59-suggestions-opened-by-a-typed-character).
- **A `FormaComposer` feature plugin that is also an `ISuggestionProvider`** offers its suggestions in the rich text editor
  and the plain text editor it's in play on, as [the composer's README](src/Blazor/Forma.Blazor.Composer/README.md#suggestions-at-the-caret)
  and [the suggestions design](docs/proposals/suggestions-design.md#the-composer) set out. The plugins in play on the active
  editor are merged in the order they're registered. An accepted suggestion is an undo step of its own, after the
  typing before it, and the rich text editor reads what follows a trigger across its formatting. The suggestions
  behavior's `TextSuggestionOptions` takes `CommitsAcceptance`, which commits the typing before an accepted
  suggestion and then the suggestion, and `formaui-net.Blazor.Composer` depends on
  `formaui-net.Framework.Suggestions`. It's the third part of
  [a second host's request 59](docs/requests.md#59-suggestions-opened-by-a-typed-character).
- **A `FormaComposer` feature plugin that is also an `IComposerTextLabelPlugin`** shows each stretch of the rich text
  editor's text that its `TextLabelPattern` matches by the `ComposerTextLabel` it gives, the document keeping the
  text, as [the composer's README](src/Blazor/Forma.Blazor.Composer/README.md#labeled-text) and
  [the suggestions design](docs/proposals/suggestions-design.md#labeled-text) set out. The pattern is an ECMAScript regular
  expression the browser matches with the flags `g` and `u`, and one it won't compile fails the component with
  `ArgumentException`. A label behaves as one character, copy, cut and drag carry the text it stands for, and the
  Preview shows it. Raising `TextLabelsChanged` asks the plugin again, keeping the text and the caret and recording no
  undo step. A `ComposerTextLabel` refuses an empty text or label. `FormaSuggestionList` takes
  `PrepareSuggestionsAsync`, which it awaits with the suggestions a search found before it shows them. It's the fourth
  part of [a second host's request 59](docs/requests.md#59-suggestions-opened-by-a-typed-character).
- **A plugin's `ComposerInsertionRequest`** can leave its dialog's Insert out with `ShowConfirmAction`, which
  `FormaComposerDialog` takes too, so the dialog of a body whose pick is its confirmation offers Cancel alone, as
  [the composer's extensibility README](src/Framework/Forma.Framework.Composer.Extensibility/README.md#dialogs-and-insertion)
  sets out. A host's stylesheet that hid the Insert can go. This answers
  [a second host's request 67](docs/requests.md#67-a-plugins-dialog-without-the-shells-insert).

### Changed behavior

- **Every anchored popover, a `FormaPopover` or a tooltip**, is placed against the part of the page the reader sees, the
  visual viewport, which a pinch zoom moves and shrinks and a phone's keyboard shrinks, as
  [the popover design](docs/proposals/popover-design.md) sets out. It takes the side its consumer asks for where it fits there,
  the other side where it fits only there, and otherwise the side with more room where its content caps itself
  there. One wider than the visible part keeps its place in the window, so a pan brings the rest into view. It
  publishes its room as `--forma-popover-available-block-size`, which the library's lists, menus, calendars, emoji
  picker and a data grid's column options cap their height by, scrolling through what the room leaves out, and a
  host's own content in a `FormaPopover` can cap itself by it. It's part of
  [a second host's request 59](docs/requests.md#59-suggestions-opened-by-a-typed-character).

### Fixed issues

- **A string locale** writes one period where the text a hole writes ends in a period and the text right after the hole
  starts with one, where it wrote both, as
  [the localization README](src/Framework/Forma.Framework.Localization/README.md#holes) sets out. A time on a 12-hour
  clock ends in its designator's period in Spanish, so `"Confirmed until {Time}."` reads
  "Confirmado hasta las 5:19 a. m." there. Every other character after a hole is written as it stands. This answers
  [a second host's request 61](docs/requests.md#61-one-period-where-a-holes-value-ends-in-one-and-the-text-goes-on-with-one).
- **Every dialog [`FormaComposer`](docs/proposals/composer-design.md#34a-dialogs-and-insertion) opens** fills a phone's screen, its
  own link, image, table, video and embed dialogs and a plugin's alike, as a `FormaDialog` given `FullScreenOnPhone`
  does. A host's stylesheet that gave a composer dialog the full screen can go. This answers
  [a second host's request 66](docs/requests.md#66-a-composer-dialog-that-fills-a-phones-screen).

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 37 | The changes `1.0.0-rc.5` released | [Suggestions and labeled text](docs/proposals/suggestions-design.md), [popover](docs/proposals/popover-design.md) and [composer](docs/proposals/composer-design.md) | 15.4 h |
| 38 | [Labeled text and the suggestions' checks](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) | [Suggestions and labeled text](docs/proposals/suggestions-design.md) | 2.7 h |
| | **Total** | | **15.4 h** |

## `1.0.0-rc.4`

*December 24, 2026*

### Breaking changes

- **A composer dialog's body** can answer a `TextInsertion`, text the rich text editor and the plain text editor write
  as text at the selection they held as the dialog opened, and can close its dialog through
  `IComposerDialogInteraction.CancelAsync`, as [the suggestions design](docs/proposals/suggestions-design.md#the-composer) sets
  out. The composer freezes the editor's selection while a plugin's dialog is open, and refuses an insertion once that
  selection no longer holds, as where the host bound another document meanwhile. A cancel before the body's answer is
  handed to the editor leaves the document unchanged, and a body's cancel after it lets the insertion land once. The
  editor that takes the insertion takes the focus with the caret after it, so the writer types on there, while a
  cancel hands the focus back to what opened the dialog. An insertion is one operation on the history, so undo puts
  back the text and the selection before it, and redo both after it. Undo and Redo pressed on the toolbar give the
  editor that shows the state, where it is the active one, the focus with the selection the state holds, as the
  toolbar's other commands give it the focus; a state that holds no selection leaves the focus where it was. This
  answers [a second host's request 60](docs/requests.md#60-a-composer-dialog-that-writes-text-and-closes-itself). Three changes break what
  `1.0.0-rc.3` allowed:
  - **`IComposerDialogInteraction` declares `CancelAsync`, with no default implementation.** A default would say
    nothing of what cancelling does.
    - **Migration** — An implementation of the interface, a test double among them, implements it:

      ```csharp
      public Task CancelAsync()
      {
          _isOpen = false;

          return Task.CompletedTask;
      }
      ```
  - **`RichTextEditorPlugin.JoinInsertions` takes `Func<ComposerInsertion, Task<bool>>`** in place of
    `Func<ResourceInsertion, Task<bool>>`, so the canvas answers for each kind of insertion and a new kind needs no new
    delegate.
    - **Migration** — A canvas of a host's own joins with one delegate and refuses the kinds it doesn't take:

      ```csharp
      _registration = editorPlugin.JoinInsertions(insertion => insertion switch
      {
          ResourceInsertion resource => InsertResourceAsync(resource),
          _ => Task.FromResult(false),
      });
      ```
  - **`IComposerHistory.Undo` and `Redo` answer a `ComposerHistoryState`** in place of a `ComposerDocument`: the
    document, with the selection recorded with it, so an undo restores both.
    - **Migration** — A caller reads the document from the state, and a history of a host's own answers the state it
      recorded:

      ```csharp
      if (history.Undo() is { } state)
      {
          Show(state.Document, state.Selection);
      }
      ```
- **Each edit a text field's edits send** carries the selection the field holds after it, and the one it held as the
  edit's first input began, which `TextChange` hands on as its new `Selection` and `PreviousSelection`, each a
  `TextRange` in the offsets of the text the field counts, as
  [the DOM watcher and engine design](docs/proposals/dom-watcher-engine-design.md#formas-needs-as-queries) sets out. A script
  that provides an element's text through `TextSources.provide` provides its `selection` too, where the element has
  one. The rich text editor records with each state the canvas commits the selection the canvas holds as it commits
  it, a state of Bold, a list, an alignment, a paste or a drop among them. The rich text and plain text editors
  record each state their typing commits with the caret the typing began at too, and the composer records a text
  insertion with the selection it went over. So Undo puts the caret where the undone change began, Redo puts back the
  caret as it stood when the redone state was committed, and either gives the editor the focus, for the writer to type
  on there. For that, `ComposerHistoryState` gains `PreviousSelection`, the selection the state below held as the
  change to the state began, and `IComposerHistory` gains
  `Record(document, selection, previousSelection)`, whose default records the state with its selection alone, so a
  history of a host's own still builds and runs. `ComposerHistory` keeps both selections and answers an undo with the
  undone state's previous selection, as [the suggestions design](docs/proposals/suggestions-design.md#history) sets out.
  `DomReceiver.EditAsync`, which the edits' script calls, takes the two selections as its last parameters, so they
  arrive with the edit they belong to, which breaks what `1.0.0-rc.3` allowed.
  - **Migration** — A caller of its own, as a test double sending a field's edits, passes the selection the field holds
    after the edit and the one it held as the edit's first input began, each null where it held none:

    ```csharp
    await receiver.EditAsync(token, revision, startIndex, removedLength, insertedText, isCommit,
        new TextRange { Start = 5, End = 5 }, new TextRange { Start = 3, End = 3 });
    ```

### Security

- **`FormaRichTextEditor`'s canvas and the composer's preview** draw their document inside their own box, as
  `FormaFileViewer` draws a converted page, so an element the document positions covers nothing of the page around
  them. A paste or a drop from another page could put an element fixed to the window, above everything, into the
  canvas, where it covered the page as long as the canvas held it. [The composer's
  README](src/Blazor/Forma.Blazor.Composer/README.md#rendering-the-document-to-readers) has a host's reader view hold
  the document the same way.

### Added features

- **`FormaDialog.CloseAsync(ElementReference focusTarget)`** closes the dialog and hands the focus to the element its owner
  names in the same step, so no element outside the dialog takes the focus first, as
  [native dialogs](docs/proposals/dom-watcher-engine-design.md#native-dialogs) set out. It refuses a reference that names no
  element with an `ArgumentException`, and an element that can't take the focus, as a disabled one, has the focus
  handed back to what opened the dialog. A dialog its owner closes without naming an element hands the focus back to
  what opened it, as before. The composer closes a plugin's dialog this way once the editor takes the insertion, and
  the rich text editor closes its own link, table, image, video and embed dialogs this way once the canvas takes
  theirs, so in Interactive Server the editor takes the focus as the dialog closes, where the toolbar button that
  opened the dialog held it for a round trip first and a Space typed meanwhile opened the dialog again.
- **`FormaDialog.Busy` keeps a dialog open while its owner does work for it:** Escape, a close request the browser lets the
  page cancel, its close button, its cancel action and a click on its scrim leave it open, its close button and cancel
  action are unavailable, keeping a focus they hold and saying why, and the dialog carries `aria-busy="true"`. Its owner
  still closes it. `FormaComposerDialog.Busy` and `ComposerDialogBase.Busy`, which every composer dialog takes, pass it
  on to the dialog they show. The composer and the rich text editor set it while the editor puts a dialog's insertion
  in, where a cancel pressed meanwhile closed the dialog onto the button that opened it, and the editor took the focus
  back a round trip later, though the insertion landed.
- **A `FormaDropDownMenu`'s height limit** is `--forma-dropdown-menu-max-block-size`, 20rem unless set, beside
  `--forma-dropdown-menu-max-inline-size`. `FormaShareMenu` sets it to 22rem, so it opens on its header, its networks
  and its commands without scrolling, and only the actions behind More scroll it.

### Changed behavior

- **A `FormaCheckBox`'s label** stands a touch target tall under a coarse pointer, its box in the middle, as a
  `FormaRadioGroup`'s option does, where it stood as tall as its box, 24 pixels. This answers
  [a second host's request 64](docs/requests.md#64-a-check-boxs-label-a-touch-target-tall).
- **A `FormaBreadcrumb`'s link** stands a touch target tall under a coarse pointer, its line in the middle, and as wide
  where its name is shorter, as its buttons do, where it stood 32 pixels tall and as wide as its name. This answers
  [a second host's request 65](docs/requests.md#65-a-breadcrumbs-links-a-touch-target-each-way).
- **A `FormaCheckBox` no label encloses** takes a press anywhere in a square a touch target wide around its box under a
  coarse pointer, where a finger had the box's 24 pixels alone. A control standing within 10 pixels of such a box gives
  it the presses that land in the overlap, as
  [the decision record](docs/decisions.md#a-check-box-no-label-encloses-takes-a-fingers-press-around-it) sets out.
- **A `FormaRadioGroup`'s option** stands a touch target wide under a coarse pointer as well as tall, where an option
  named by a single letter stood 40 pixels wide.
- **The download a `FormaFileViewer` offers for a file it can't show** stands a touch target tall under a coarse pointer,
  its line in the middle, where it stood as tall as its line, 24 pixels.

### Fixed issues

- **The rich text canvas that takes the focus any way but a press on it**, on a Tab into it, through a script's focus or
  as a dialog hands it on, puts back the caret it remembers, the one a dialog froze as it opened among them, so a
  dialog cancelled hands the author back to where they were typing, in Chromium and Firefox as in WebKit. A press on
  the canvas keeps the caret where it was pressed. The editor's own call for the focus, which arrives a round trip
  after a dialog's insertion, leaves the caret of a canvas that already holds the focus where the author moved it.
- **Cancelling the rich text editor's link dialog, or the image, video or embed dialog a double-click on one opened**,
  releases the selection the canvas froze as it opened. The canvas kept it, so the next command landed on it: a link
  dialog opened over "foo" and cancelled left Bold to make "foo" bold wherever the author had moved the selection
  since.
- **Confirming the rich text editor's link, table, image, video or embed dialog** gives the canvas the focus with the caret
  after what the dialog put in, where it gave the focus back to the toolbar button that opened the dialog, so the
  author's next keystroke reached the button.
- **A drag within `FormaRichTextEditor`'s canvas** moves the text in WebKit, the engine of Safari, where it moved nothing,
  and the text it moves keeps its markup, where Chrome and Edge gave it a `background-color: transparent` the document
  kept, in a span around it or on a mark it moved whole.
- **The composer's Undo** goes back to a document the host bound, where an undo of the typing, the editor switch or the
  insertion made after it went back past it to the document before, and an Undo right after the bind went back past
  the host's document, which a Redo then lost. A document the host binds since the history's last state becomes a
  state of its own before the history records another state or moves, and the toolbar offers Undo once one stands, as
  [the suggestions design](docs/proposals/suggestions-design.md#history) sets out. A document the host binds before anything is
  recorded takes the place of the one the composer started from, so a host loading its document after the first render
  adds no undo step. A host binding back a copy of the document the composer raised, its attachments in a list of its
  own, adds no state, whatever records it, and a dialog open over the document still puts its text in. A host binding
  back what it makes of the document the composer raised, as a host normalizing what it takes does, puts its document
  in the place of the state the change recorded, so the change takes one Undo. A host binding back the document before
  the change, as one refusing it does, undoes the change, and the answer of a host whose handler completes after it
  renders still takes the change's place. An insertion that changes nothing records nothing, so a Redo back to the
  state before it puts back the caret that state was committed with.
- **A finger's pan along a `FormaFreezePane`'s axis** scrolls it, so the strips of `FormaTabs`, `FormaLinkTabs` and
  `FormaCommandBar` scroll sideways under a touch screen, and a block pane up and down. The pane let a finger pan only
  across its axis, which left its content where it stood. A pan across a pane still scrolls the page, and a pinch over
  one, a `FormaDataGrid`'s among them, now zooms the page. This answers
  [a second host's request 63](docs/requests.md#63-a-freeze-pane-a-finger-pans-along-its-axis).
- **Content a `FormaVisibility` holds** stays where it shows while it opens, when the focus or a scroll into view reaches
  it. It scrolled within its clipped box and moved back as the opening went on, so in WebKit a press on an action
  behind the share menu's More could land on the action and be released beside it, running nothing.
- **A `FormaDropDownMenu` taller than its limit scrolls with its header whole.** The header shrank instead, clipping the
  name of what the menu acts on, as in a share menu with More open.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 36 | The changes `1.0.0-rc.4` released | [Suggestions and labeled text](docs/proposals/suggestions-design.md) and [DOM watcher and engine](docs/proposals/dom-watcher-engine-design.md) | 16.8 h |
| | **Total** | | **16.8 h** |

## `1.0.0-rc.3`

*December 22, 2026*

### Added features

- **`FormaAuthorizeRouteView`, in the new package `formaui-net.Blazor.Authorization`**, the route view a router draws in
  place of Blazor's `AuthorizeRouteView`, with its parameters and a `FocusSelector` for the `FocusOnNavigate` beside
  it. It admits each page as `AuthorizeRouteView` does, and keeps the displayed page and its layout's instance on
  screen while the next page is authorized, drawing a refusal in the layout the refused page names. A change of the
  authentication state withdraws the page at once and builds the layout and the page anew for the next person, as
  [the authorize route view design](docs/proposals/authorize-route-view-design.md) sets out. This answers
  [a second host's request 56](docs/requests.md#56-a-route-view-that-keeps-the-pages-layout-while-the-next-page-is-authorized).

### Changed behavior

- **An item of `FormaDataList`, `FormaDataCards`, `FormaDataGrid` or `FormaDataTree`** takes the pointer where a press
  on it does something: it selects or checks the item, opens a folder, or reaches the host's `OnItemClick`. Every item
  kept the arrow. A view of a host's own reads the same answer from `IDataView<TItem>.RespondsToPress`, as
  [the data view design](docs/proposals/data-view-design.md#selection) sets out. This answers
  [a second host's request 57](docs/requests.md#57-a-data-views-item-that-a-press-opens-shown-as-one).
- **`FormaWorldMap`'s cluster** writes how many countries it holds after a plus sign, as "+21", so on a map of counts it
  never reads as a value, as [the world map design](docs/proposals/world-map-design.md) sets out.

### Fixed issues

- **`FormaToastContainer`** stands in the browser's top layer, shown there again as each toast arrives, so a toast raised
  while a modal dialog is open shows above the dialog rather than under it. The dialog keeps the page outside it inert,
  so that toast can't be reached until the dialog closes, and one with a duration can leave before then, as
  [the feedback README](src/Framework/Forma.Framework.Feedback/README.md#toasts) says. The DOM engine's element gains
  `TopLayer`, which shows a manual popover in the top layer and shows it there again at each new
  `TopLayerOptions.Revision`. This answers
  [a second host's request 58](docs/requests.md#58-a-toast-seen-above-an-open-modal-dialog).

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 35 | The changes `1.0.0-rc.3` released | [Authorize route view](docs/proposals/authorize-route-view-design.md), [data view](docs/proposals/data-view-design.md) and [world map](docs/proposals/world-map-design.md) | 7.3 h |
| | **Total** | | **7.3 h** |

## `1.0.0-rc.2`

*December 22, 2026*

### Fixed issues

- **A control whose press or keys a script carries** takes a focus given it before that script has answered, as a host's
  focus in its first render is, where the focus landed nowhere. `FormaDropDownMenu`'s trigger, and with it
  `FormaLanguagePicker`'s and every menu's built on it, `FormaSelect`'s trigger, `FormaTabs`' tabs, `FormaToolbar`'s
  controls, `FormaSortableList`'s handles, `FormaSplitter`'s bar and a navigable `FormaFileViewer` carry
  `aria-disabled` until then, drawn disabled and ignoring their presses and keys, where they were disabled or out of
  the tab order, so `FormaSelect`'s `FocusAsync` focuses its trigger there too. A static render still draws them
  disabled, or out of the tab order.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 34 | The changes `1.0.0-rc.2` released | *Unknown* | 2.5 h |
| | **Total** | | **2.5 h** |

## `1.0.0-rc.1`

*December 22, 2026*

### Breaking changes

- **A key whose own plural expression counts an argument the lookup doesn't give** throws `FormatException` from the
  lookup, as a key whose own text can't be filled does, where it rendered with the count read as zero.
  - **Migration** — Give the count, as `L[key, count]`.
- **`FormaBreadcrumb`** tells `OnItemDrop` whether a drop carries a drag the page started, and `FormaExplorer` moves
  nothing on a drop onto a crumb that carries none, as on its folder tree. `OnItemDrop` takes a
  `BreadcrumbItemDrop<TItem>`, whose `Value` is the segment's value it took before and whose `IsPageDrag` says whether
  the drop carries the page's own drag. The trail takes its drops through the
  `DropZone` behavior, so a drop is a route on the input router, `breadcrumb.drop`.
  - **Migration** — A host's `OnItemDrop="(TItem? value) => …"` becomes
    `OnItemDrop="(BreadcrumbItemDrop<TItem> drop) => …"`, reading `drop.Value`.

### Security

- **`AllowlistHtmlSanitizer`** writes an HTML `<image>` start tag as the `img` the browser's parser builds from it, under
  the policy's rules for an `img`. It judged the tag as an element of its own, which the default policy dropped and a
  policy permitting it wrote as an `image` the browser then built as an `img` no rule had judged.
- **`FormaVirtualize`** takes no measured item smaller than a quarter of its `ItemSize`, so the browser can't have it draw
  many times the items its caller expects a viewport to hold.
- **The sprites Forma loads** stay in the host it made for them, where an element of sanitized content carrying the host's
  id took them in.
- **`FormaRichTextEditor`** puts what a paste or a drop from outside its canvas carries into the canvas through the
  sanitizer, as its paste commands do, markup as markup and text alone as text. The browser wrote such content into
  the canvas as it came, which showed there unsanitized until the canvas committed.
- **`DiscordShare`** posts a message that notifies nobody, so a file named `@everyone` is posted as text, and keeps the
  message within the 2,000 characters Discord takes, shortening a name that would carry it past them; an item whose
  address alone is longer can't be shared to Discord. A name holding a mention notified the channel, and a longer
  message failed with a 400.

### Added features

- **`ComposerOptions.MaxLength`** bounds the characters a reader can bring the document to in an editor's canvas, its
  markup counted. A host sets a lower bound; `DefaultMaxLength` is the 16,777,216 characters a transfer carries, which
  the canvas took before. `FormaRichTextEditor` takes the cascaded `ComposerOptions` to read it.

### Changed behavior

- **Forma's first release candidate.** Its existing public contract is protected from this release on: until `2.0.0`, a
  release keeps Forma's public APIs, documented behavior and guarantees, and adds only compatibly, as
  [the decision record](docs/decisions.md#formas-release-candidates-add-compatibly) sets out.
- **A locale source that finds a culture's satellite assembly but can't load it** logs the failure once at `Warning`
  through the locale factory's logger, and reads past it as before. `EmbeddedLocaleSource` takes the logger it reports
  to as an optional third argument.
- **Each package** is at the version of the release that last changed it. A release publishes the packages that changed,
  at its own version, and carries every other one forward at the version of the release that published it, so one
  release holds packages at several versions. Its GitHub release attaches its release manifest, which lists every
  package's version, and Dev-Workflows' `Update-ProductRelease` moves a host's references to Forma's packages to the
  versions a release lists, as [Upgrade](README.md#upgrade) sets out. This release publishes every package, as the
  first under these versions.

### Fixed issues

- **`FormaDatePicker`, `FormaDateRangePicker`, `FormaDateTimePicker` and `FormaCalendar`** take a date past the culture's
  calendar, which threw as they rendered. A calendar such as the Persian one of `fa-IR` starts in 622, and the Um
  al-Qura one of `ar-SA` ends in 2077, so `default(DateOnly)` or a date after 2077 threw there. The pickers write such a
  date on the Gregorian calendar in the culture's own format, and the calendar shows only the whole months its
  culture's calendar holds, the nearest of them for a date past it. The calendar also reckons a month from its dates, so
  a month of an earlier Japanese era, as February 2008 is, is the one shown, with its own days. Two months stand side by
  side where the range starts or ends in the month shown, as at the first or last month a `DateOnly` holds, where both
  showed the same month or the calendar threw.
- **`FormaSlider`** takes a value that falls between its steps at the nearest step from `Min`, and no step past `Max`,
  where it took the value as sent. A value off a decimal step by rounding alone, as 0.35 is on steps of 0.05, stays as
  it is.
- **`FormaComboBox`** lists the options its host changes in place, as when the host adds one to the list it passed and
  renders again. It kept the entries it drew for as long as the host passed the same list.
- **`FormaComboBox` keeps text a reader types while its `OptionFactory` creates an option.** The field commits the
  created option's value as before, and the text typed since stays in the field with the list open, resolved as any
  edit is when the reader leaves it, where the field wrote the option's label over it.
- **`FormaTimePicker` and `FormaDateTimePicker`** name the earlier step time alone for a time off the step whose later
  step lies past the latest time, "must be 9:00 AM or earlier", where they also named a later time the field refuses.
- **`FormaCheckBox`** stays indeterminate after a reader toggles it where its host keeps `Indeterminate` set. The browser
  clears the state on the click that toggles the checkbox, and the checkbox didn't set it again.
- **`FormaNumberInput` and `FormaCurrencyInput`** read a full stop as the decimal separator in a culture whose own
  separator a Latin keyboard doesn't type, as the Arabic decimal separator of `fa-IR`, `ps-AF` and `ur-IN` is, so
  1.5 typed there is one and a half where the field said it must be a number.
- **A component that watches the size or the visibility of an element another component already watches** hears the
  element's size or visibility as it starts watching, as the first did. The browser's observer reports an element only
  as it starts observing it and as it changes, so the second waited for the element's next change.
- **`FormaWorldMap` classes a value as its `ValueFormat` writes it under any format.** A standard format, such as `N0`,
  rounds half to even, so 2.5, written as 2, falls in the class of 2, where the map rounded it to 3; and a format of
  significant figures, such as `G1`, classes the values it writes alike together, where 12 and 14, both written
  `1E+01`, could fall either side of a breakpoint.
- **`FormaLineChart` and `FormaBarChart`** step their value axis by what a format of significant figures writes at the
  scale's magnitude, so no two gridlines read alike. Under `G2`, a scale from 1,000 to 1,100 reads `1E+03` and
  `1.1E+03`, where its five gridlines read `1E+03` three times and `1.1E+03` twice.
- **`FormaLineChart` and `FormaBarChart`** refuse a value or a threshold beyond 10^300 either side of zero, and a start, an
  end or a point's time outside the years 3 to 9997, with an `ArgumentException`, where the chart threw as it rendered,
  as at `double.MaxValue` or an end of `DateTimeOffset.MaxValue`, since its scale or its periods couldn't be reckoned.
- **`FormaTimeBox`** lists the suggestions its host changes in place, as when the host adds a time to the list it passed
  and renders again. It kept the options it drew for as long as the host passed the same list.
- **A localized text whose plural expression counts an argument its key doesn't name** shows the key's own text, and the
  mistake is logged once at `Warning`, as any localized text that can't be evaluated is, where the count read zero.
  `LocaleExpressionEvaluator.Evaluate` throws `FormatException` for such an expression.
- **`FormaTabs`** places a tab its host adds after the first render where the host's markup puts it, where the tab
  landed last in the strip.
- **A scrollable `FormaToolbar`** keeps its overflow arrows out of the Tab order, so its arrow keys, Home and End move
  between its commands alone, as the toolbar already scrolls the command they reach into view, where they also stopped
  on the arrows.
- **`FormaExplorer`** moves nothing on a drop onto its folder tree that carries no drag the page started, such as a file
  dragged in from outside the page after the reader gave up dragging an item. The tree's `DropZone` tells its owner
  whether the drop carries the page's own drag, which `HandleDropAsync` takes as its second argument. Such a drop
  moved the item the reader had given up dragging.
- **The composer's stored files dialog** lists no folders and logs the failure at `Warning` where the host's
  `ICatalogProvider` fails reading them, where the failure ended the reader's circuit.
- **A data view whose source fails to load** logs the failure at `Error` and says, in place of its items, that they
  couldn't be loaded, as [the data view design](docs/proposals/data-view-design.md#the-footer-and-the-states) sets out; a refresh
  asks the source again. The failure ended the reader's circuit, and a host's `FocusItemAsync` waiting for the items
  waited on.
- **A data view disposed while its tree reads a node's children, or while it reads the whole set to select it**, cancels
  the read, where the source went on with it.
- **A data view's tree** asks for its roots again after its source failed them, where it never asked again.
- **A data view whose host binds `Page`** asks its source once for the page it moves to, where it asked twice.
- **`FormaDataGrid`** takes a frozen edge dragged past any screen at the widest a screen shows, 30,720 pixels, and refuses
  one that isn't a width.
- **The master box of a virtualizing data view over a set it holds** is checked only where the selection the host hands
  over holds every member of the set, where a selection holding as many items as the set, some of them outside it,
  checked it.
- **A statically rendered data view** opens sorted as its address says, where it drew its rows unsorted. `FormaDataGrid`
  and `FormaDataSortMenu` apply the sort as they set their parameters, rather than once they have rendered.
- **`FormaExplorer`'s file chooser** offers the kinds of file `AcceptedUploadKinds`, or failing it the kinds the explorer
  lists, name: a glob of an extension as that extension, a kind of type as every type of it, and a media type as
  itself, and every file where they name none. It offered images, videos and audio alone, so a document an explorer
  took couldn't be chosen.
- **`FormaExplorer`** leaves a folder deleted, or one deleted above it, for the folder that held it, where it stayed inside
  the folder that had gone.
- **`TwemojiEmojiCatalog.TryGetByEmoji` answers false for the default `Emoji`, where it threw `ArgumentNullException`.**
- **`FormaExplorer`** confirms a rename or a new folder only with a name of at most 255 characters, as
  `ExplorerPendingNamedAction.MaxNameLength` holds; its name box takes no more, and its dialog says so where a name is
  longer. A name of any length reached the host.
- **`FormaExplorer`** writes the dates of its details in the time zone of the `TimeProvider` it injects, as its date groups
  are, where it wrote them in the server's own zone.
- **`OfficeResourceProvider` and `MarkdownResourceProvider`** convert a document of at most their `MaxContentBytes`, 16 MiB
  and 1 MiB unless the host sets it, as their `DefaultMaxContentBytes` hold, and return null for a longer one, reading
  it no further than one buffer past the bound. They read a document of any length whole.
- **`ComposerHistory`** holds at most 8 Mi characters across its states, as `DefaultMaxCharacters` holds, unless its new
  `maxCharacters` argument says otherwise, dropping the oldest states first and keeping the one the document holds. It
  held its hundred states whatever their length.
- **`FormaVideoPlayer`** draws a service's markup afresh for each post it is given, so a service's script that replaced the
  markup it rendered leaves nothing of the post before; the replaced post stayed beside the next one.
- **`FormaFileViewer`** offers as its download the resource its provider resolved, as its preview shows it, where it offered
  the address it was given.
- **The `Playback` and `Share` operations** report in the browser's console a play or a share that fails, other than a play
  the browser refuses and a share the reader dismisses, where they dropped every failure.
- **`FormaExplorer`'s preview** steps to each sibling it opened among, however the items on screen change while it is
  open: `ExplorerPreview.Open` takes the siblings' resources, and `NavigateTo` a sibling's source. Its previous and
  next did nothing for a sibling a refresh had taken off the screen.
- **`FormaExplorer`** refuses a null `Constraints`, `Options`, `ItemOptions` or `SelectedItems` with an
  `ArgumentNullException`, and a `SelectedItems` holding an item twice with an `ArgumentException`, where they failed
  as it drew.
- **`FormaFileUploader`** ticks a set's measurements on the set's own timer, which ends with it, where each set it
  stored before ticked them again.
- **`FormaFileUploader`** takes a new set after one whose callback failed, which the start of that set reports, where it
  threw the failure again and stored nothing more.
- **`FormaComposer`** refuses a null `Options` with an `ArgumentNullException`, where it failed with a
  `NullReferenceException` as it started.
- **In a MAUI web view, what a component's script reports**, such as an item a data view activates, takes effect before
  an event the browser sent after it. It took effect after, so Insert pressed after Enter in the composer's file dialog
  inserted the file chosen before. `1.0.0-preview.32` brought the order in.

### Performance improvements

- **`TwemojiEmojiCatalog.Find`** counts a term repeated in its text once, in any case, so a long text of one term costs
  what the term costs alone.
- **`FormaFileUploader`** keeps each file drawn where it stood as a long set is stored, where a file's every step could
  draw the files after it anew.
- **`FormaLineChart` and `FormaBarChart`** lay out a span in a time that grows with its moments, where a span of days, and
  a line whose series ends before the span does, took a time that grew with their square. A line chart of ten years of
  days renders in under half the time it took.
- **A data view over a set it holds**, with a master box that reaches the set, reads the set in its own order for the
  members of a selection its host hands over, where it read the set sorted. A sorted grid of 100,000 items adopts a
  selection of one item in a fifteenth of the time it took.
- **A data view** takes a selection that changes thousands of items, its host's or its reader's, in a time that grows
  with the items, where it sorted every changed item's key. A virtualizing grid of 100,000 items takes a selection of
  all of them in a third of the time it took.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 33 | The changes `1.0.0-rc.1` released | [Data view](docs/proposals/data-view-design.md) | 8.3 h |
| | **Total** | | **8.3 h** |

## `1.0.0-preview.32`

*December 18, 2026*

### Breaking changes

- **Localization** is three kinds of package, as
  [the localization design](docs/proposals/localization-design.md#a-format-is-a-package-of-its-own) sets out:
  `formaui-net.Framework.Localization`, the contract; the new `formaui-net.Framework.Localization.Runtime`, which an
  application registers with `AddFormaLocalization()`; and a package for each format, JSON's in
  `formaui-net.Framework.Localization.Json`. The runtime reads every format the build records in the application or
  any other executable, each file through the format its extension names, and no format takes precedence over another,
  so a format a third party writes needs no change to Forma, and an application whose files are written in another
  format carries no JSON. A format whose assembly the application doesn't compile against fails its build, naming the
  project or the package to reference.
  This answers [Locali's request 52](docs/requests.md#52-a-lookup-answered-from-another-formats-locale-files).
  - **Migration** — Take these steps:
    - Register `AddFormaLocalization()`, from `Forma.Framework.Localization.Runtime` in
      `formaui-net.Framework.Localization.Runtime`, in place of `AddJsonLocalization()`. `JsonStringLocaleFactory` is
      `StringLocaleFactory` and `JsonStringLocale<T>` is `StringLocale<T>`, in the same namespace.
    - Reference `formaui-net.Framework.Localization.Json` from a project with JSON locale files of its own, a library's
      or an application's. A project that references no format embeds no locale file, and one that references Forma's
      locale packs takes JSON through them.
    - Name the formats a factory created directly reads in `LocalizationOptions.LocaleFileFormats`,
      `[new JsonLocaleFileFormat()]` for JSON. A factory naming none reads no locale file.
    - Read `LocaleFileFormatAttribute.ImplementationType` in place of `FormatType`, and declare a format with its
      `LocaleFileFormat` item in place of a hand-written `[assembly: LocaleFileFormat(...)]`, which the build writes.
    - Read a `LocaleSource`'s formats from `Formats`, which replaces `Format`: pick a name's format with `GetFormat`, or
      read `Formats[0]` in a source created with one format.
- **`MauiOperations`** answers that it took nothing where the platform can't write a file to its cache or open its share
  sheet, and logs the failure at `Warning`, as the
  [`Forma.Framework.Browser.Maui` README](src/Framework/Forma.Framework.Browser.Maui/README.md#what-the-reader-gets)
  says. It threw from the component the reader saved, printed or shared from. Its constructor takes an
  `ILogger<MauiOperations>`.
  - **Migration** — A host that builds it itself passes one, and `AddFormaBrowserMauiIntegration` passes the host's.
- **An application** records the locale packs its own project references, and a pack a referenced library's project
  references stays that library's, as [the localization design](docs/proposals/localization-design.md#an-application-names-its-packs-not-a-library)
  sets out and a pack's package already did. The application recorded such a pack too.
  - **Migration** — An application that read a pack that way references the pack itself.

### Security

- **`FormaComposer`** shows a document only in an editor of the document's format or in a plain text editor, as
  [the composer design](docs/proposals/composer-design.md#37-what-the-host-binds) sets out. A rich text editor that was the only one registered, as in
  `FormaStandardRichTextEditor` and `FormaCompactRichTextEditor`, or the one `ActiveEditorId` or
  `ComposerOptions.DefaultEditorId` named, drew a plain text or a Markdown document as markup, unsanitized, a script
  element in it among the rest. The document now opens in a plain text editor, the fallback one where the host registered
  none, and the composer picks the editor again when a document of another format is bound or restored by undo.
  `ComposerPluginCatalog.ResolveEditor` passes over an editor that can't show the document, which `CanShow` answers,
  and answers `FallbackEditor` where none can.
- **A Markdown document `MarkdownResourceProvider` converts** gives its elements no attribute of its own, and
  `FormaFileViewer` draws a converted page inside the page's own box, as
  [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out. A document could give an
  element a style in braces, `{style="position:fixed"}`, and with it lay an unseen link over the whole of the host's
  page. An attribute list in braces now renders as text, and the one style a converted page keeps is a table column's
  alignment.
- **`AllowlistHtmlSanitizer`** holds its floor in every attribute and at any length of content, as
  [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out. Under a host's own policy
  that permits one, it now drops an address that can run script from every attribute holding an address, `action`,
  `formaction`, `data` and `xlink:href` among them, where it judged `href`, `src` and `poster` alone, and it drops a
  frame's `srcdoc` under any policy. Content opening many tags it never closes, `<a<a<a` repeated, took time growing
  with the square of its length, and now takes one pass. A style rule holding a backslash
  or an `image-set(` is dropped, in the sanitizer and in the script that cleans pasted content, since either can spell
  a fetch the `url(` test misses.
- **What the browser sends** makes a server hold no more than was sent, as
  [the security design](docs/proposals/security-design.md#limits) sets out. A value arriving in pieces took memory for the length
  it declared before a piece arrived, so a client declaring large values and sending nothing held that memory. A text
  field with no `MaxLength` grew with every edit, where it now holds no more than `JSTransferOptions.MaximumLength`.
  The prefix type-ahead gathers grew with every key, and a key event naming an empty key threw in the input router's
  receiver, where it is now refused.
- **A culture switch** takes only a culture the platform defines by name, as
  [the culture design](docs/proposals/culture-design.md) sets out. A name the browser sent under an extension of its own, such
  as `en-u-xx-abcdefgh`, passed for a defined culture, and the runtime kept a culture for every such name a client
  sent, for the life of the process.
- **`AllowlistHtmlSanitizer`** keeps its output inside the element it's rendered in, under any markup policy, as
  [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out. It drops a closing tag that
  closes nothing it opened, closes what the HTML parser closes implicitly, closes what is still open at the end, opens an
  element other than a void one that was written self-closing, and never writes `html`, `head`, `body`, `frameset`,
  `frame`, `form` or `plaintext`. A stray `</div>` closed the host's element in a static render, and an unclosed `<a>`
  or `<details>` took in the host's content after it.
- **`FormaFileViewer`** previews a document only on a surface that is safe whatever the document holds, as
  [the resources design](docs/proposals/resources-design.md#decision-summary) sets out: plain text and source code as escaped text,
  read through the host's `IResourceContentReader`; SVG, HTML, XHTML and XML in a frame with neither scripts nor an
  origin of its own; a PDF in an `<object>` only where its provider vouches for it through `DocumentResourceInfo`'s new
  `IsTrusted`; and any other PDF or type as a download. It embedded every type it didn't frame in an `<object>`, so an
  SVG or XHTML document ran its scripts in the origin serving it.
- **`FormaVideoPlayer`** sandboxes the frame of a YouTube, Vimeo or Twitch player, or a host's own provider's, to the
  player's scripts in its own origin, as [the media design](docs/proposals/media-design.md#decision-summary) sets out, so the
  player can't navigate the page, submit a form or open a window. The frame had no sandbox.
- **A field that reads its text as it's typed** takes no more of it than it can use, as
  [the security design](docs/proposals/security-design.md#limits) sets out. `FormaPasswordBox` and `FormaComboBox` take a
  `MaxLength`, and `FormaSearchBox` one in `SearchBoxOptions.MaxLength`, each 256 unless a host sets another.
  `FormaNumberInput` and the time of `FormaTimePicker` and `FormaDateTimePicker` take 64 characters, and the searches
  of `FormaMultiSelect` and `FormaCommandPalette` 256. Each writes its limit as the field's `maxlength`. A text sent
  past a browser's own field reached each of them at any length up to `JSTransferOptions.MaximumLength`, and a
  password's rating, or a list's ranking, took time growing faster than the text. A list ranks by the first sixteen
  words typed, in `FormaComboBox`, `FormaMultiSelect` and `FormaCommandPalette`.
- **A component that is disabled or read-only** refuses an event sent to it, as
  [the security design](docs/proposals/security-design.md#two-kinds-of-input) sets out, and logs the refusal at `Debug`. The
  browser alone kept a reader out of one, so an event sent over a circuit changed the value of a disabled or read-only
  `FormaTextBox`, `FormaTextArea`, `FormaNumberInput`, `FormaTimePicker`, `FormaSearchBox`, `FormaCheckBox`,
  `FormaToggleSwitch` or `FormaSlider`, ran the click of a disabled `FormaButton`, a command of a disabled
  `FormaToolbar` among them, and chose from a list that a `FormaSelect`, a `FormaComboBox`, a `FormaMultiSelect` or a
  time field held open as it was disabled.
- **`FormaCommandPalette`** goes to a command's `Url` only where a link may follow it, as
  [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out. It went to any address a
  command carried, a `javascript:` one among them; such a command now goes nowhere, and the refusal is logged at
  `Debug`.
- **`FormaButton` drawn as a link with a `Target` and no `Rel`** writes `rel="noopener"`, so the page it opens can't
  reach the one it was opened from. A host's own `Rel` stands as it is.
- **The culture coordinator** refuses a destination whose address isn't one a page holds past the application's root, one
  with a scheme, a leading slash, a fragment or a character outside printable ASCII, and logs it at `Debug` before
  the host's `ICultureDestinationResolver` is asked. It handed the resolver whatever the browser sent, and logged the
  resolver's failure on it at `Error`.
- **`AllowlistHtmlSanitizer`** drops a list item outside a list its output opened, and a definition outside a definition
  list it opened, and its output is contained where no link, button or `nobr` of the host's encloses it, as
  [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out. A sanitized `<li>` closed the
  host's own list item in a static render, and took the host's content after it out of the item.
- **`AllowlistHtmlSanitizer`** keeps its output contained under a policy that keeps an element the HTML parser reads
  another way than body content, as [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets
  out. It writes the content of a `textarea`, `title`, `style`, `script`, `xmp`, `iframe`, `noembed` or `noframes` as
  text, each `<` escaped; removes a `noscript` with its content; keeps only options, their groups, rules and text in a
  `select`; and builds a drawing's or a formula's elements in their own namespace, closing them before a tag that breaks
  out of them and closing one written self-closing. It tracked those contents as markup, so a closing tag the parser
  read in another place closed the host's container, a `<main>` or a `<section>` of the host's among them.

### Added features

- **`FormaSideNavigation`**, in [the side navigation design](docs/proposals/side-navigation-design.md), lists a section's pages under
  group headings beside the page, in a navigation landmark the host names. The link of the page the reader is on is
  marked current by a bar and a weight as well as its color, as a tab of `FormaLinkTabs` is current. While the
  component is narrow, by its own width, its links fold into a disclosure above the page that names the current page
  and opens with no script. A host gives its links in `SideNavigationGroup` records of `SideNavigationLink` values,
  each link carrying an optional icon and count. This answers
  [a host's request 48](docs/requests.md#48-a-grouped-side-navigation).
- **The build** embeds every locale file format's files alike, in an assembly and in a locale pack, as
  [the localization design](docs/proposals/localization-design.md#a-format-declares-itself-once) sets out. A format declares
  itself once, with a `LocaleFileFormat` item in its own project file giving its extension, the `Marker` its locale
  files match where they write the `$localization` entry, and the `ImplementationType` that reads them. The build
  derives the rest: `LocaleFileFormatAttribute` in the format's assembly, the item in the build file the format's
  package carries under `buildTransitive`, and the answer to a project referencing the format's project. Two
  declarations whose extensions end alike fail the build. This answers [Locali's request 50](docs/requests.md#50-another-formats-locale-files-embedded-by-the-build).
- **An application reads a locale pack it references as a project**, the same as one it references as a package, as
  [the localization design](docs/proposals/localization-design.md#finding-a-pack) sets out. A host can keep a language in its
  own solution this way. This answers [Locali's request 53](docs/requests.md#53-a-locale-pack-referenced-as-a-project).
- **`FormaWorldMap`**, in the new package `formaui-net.Blazor.Maps` and [the world map design](docs/proposals/world-map-design.md),
  shades the world's countries by the values a host gives under their ISO 3166-1 alpha-2 codes. It draws up to five
  classes of one hue, from equal shares of the values or the host's `Breakpoints`, with a legend, and assistive technology
  reads the values as a table. A country too small to see is a dot, and dots that would overlap are a cluster.
  Hovering a country shows its name and value in a line beneath the map, and a cluster names its countries, statically
  too; an interactive map's range control steps through the countries from the highest value, outlining each, and a
  statically rendered map puts its table behind its toggle, where a keyboard reaches the values. A click,
  a tap or Enter on the range control selects a country, which the map announces and `SelectedCountry` binds, and a card
  beneath the map gives its name and value. Where a host sets `OnChoose`, the card and the table choose the country. A
  cluster opens the browser's own popover listing its countries, from which a reader selects one. Print and forced
  colors fill each class with a pattern of its own in the text color, from sparse dots to solid, which the legend
  repeats, border the two densest classes' countries in the surface, so neighbors stay apart, and leave a country
  without a value plain.
  `WorldMapCountries.Codes` lists the codes the map knows, and Forma's language packs carry the countries' names.
  This answers [a host's request 49](docs/requests.md#49-a-world-map).
- **`ThemeContrast`, in `formaui-net.Framework.Themes.Testing`, holds a theme's map scale to its target:** each of
  `--map-land-color` and `--map-scale-1-color` to `--map-scale-5-color` stands further from the flat backdrop in OKLab
  lightness than the one before it, by `ThemeContrastTargets.MapScaleStep`, 6 by default. The report lists each step
  as a `MapScaleStep`, in `MapScaleSteps` and `MissedMapScaleSteps`. Forma's tokens derive the map's colors from the
  first chart series, the paper and the ink, so a theme that sets those is measured on the map scale they draw; a
  theme whose scale misses the target sets the map's tokens itself.

### Changed behavior

- **`FormaLineChart` and `FormaBarChart`** step their value axis by no less than `ValueFormat` writes, as
  [the charts design](docs/proposals/charts-design.md#decision-summary) sets out, so a format of whole numbers, such as `#,0`,
  steps by whole numbers. Counts that stay at 0 read 0 and 1 rather than `0, 0, 1, 1, 1`, and counts below four read
  0, 1, 2 and 3. This answers [a host's request 51](docs/requests.md#51-a-count-charts-whole-number-steps).

### Fixed issues

- **A `FormaFrame`, and the `FormaChrome` or `FormaWindow` it moves**, comes to rest where the reader lets go of a drag and
  tells its host once the drag ends, as [the window design](docs/proposals/window-design.md#formaframe) sets out. A measure
  landing part-way through a drag, as the frame's first can just after its script attaches, told the host where the
  box stood then, and the host's render of that placement pulled the box back by the moves made since.
- **Focus** stays visible in forced colors, which drops the shadow Forma draws its focus ring with. Every focus rule keeps a
  transparent outline beside its ring, and forced colors draws that outline in a system color, on tabs, menus, selects,
  rows and the composer's editors among the rest. A host's own focus rule keeps focus visible the same way, with
  `outline: var(--focus-ring-width) solid transparent` beside its ring.
- **A page served over plain HTTP from an address other than `localhost`**, as a site is on a local network, starts its
  runtimes with Forma's themes or cultures on it. The page's shared state took its key from `crypto.randomUUID`, which
  a browser offers a secure context alone, so the start of Blazor failed there and the page stayed without
  interactivity.
- **The rich text editor of `FormaComposer` changes only what an edit touches.** Formatting a selection removed every
  empty element of the document, a paragraph holding only a video and a named anchor among them. A document lost its
  zero-width spaces and its empty inline elements as the editor read it. Turning a list item back into a paragraph
  flattened the lists nested inside the item's own list. And a link made after a command replaced the document took the
  text selected in the document that was replaced.
- **A form submits again once its connection has come back.** An edit a text field sent while the connection was down
  never settled, so the form the field is in held every later submission until the page reloaded. And a field given
  text whose line breaks are written `\r\n` reports no change as it attaches, where a text area's form read as modified
  before the reader typed.
- **The input router** keeps `Forma.InputRouter` on a page that names an element `Forma`, where removing the element took
  the entry with it, and leaves a key event that names no key, as a browser raises filling a field, to the browser,
  where the router threw on it.
- **A drag** ends where the browser takes its pointer away unheard, in `FormaSortableList`, `FormaSplitter`, `FormaFrame`
  and every other component that drags: a capture the browser took back, a touch that ended while it rested, and a
  pointer pressing again each end the gesture, where the component answered no later press until the page reloaded.
  A touch on a handle of a `FormaSortableList` whose items drag too drags at once, as in a list dragged by its handles
  alone.
- **A `FormaDialog` that closes on a click beside its content** stays open on a press that began on the content and ended
  beside it, as selecting text past the dialog's edge does.
- **A `FormaDialog` that closes on a click beside its content** keeps doing so where it is opened again while open, as a
  render landing during its opening does, where the second opening dropped the click's listener.
- **A `FormaSortableList` disabled with a reason** drags nothing, by pointer or by key, where its handles, which stay
  focusable to give the reason, went on showing a drag whose reorder the list then refused.
- **A component that follows whether the reader is within it**, as `FormaComboBox`, `FormaTimeBox`, `FormaDataTree` and
  `FormaWindow` do, learns that the reader left once a press or the focus lands outside after the element holding the
  focus was removed, where it went on as if the reader were still within.
- **A tooltip the pointer shows** hides as the pointer leaves a control a click left focused, where it stayed until the
  control lost the focus. A tooltip the keyboard's focus shows stays as before.
- **The arrow keys** move through a toolbar or any other surface with one Tab stop the way the surface reads as the key is
  pressed, where a page that switched between a left-to-right and a right-to-left language kept the direction the
  surface had as it attached.
- **A shortcut of a letter or a digit** works under a keyboard layout that writes another script, as
  [the input router design](docs/proposals/input-router-design.md#matching) sets out. Under a Hebrew, an Arabic or a Russian
  layout `Control+B` matched no binding, so the composer's and a host's own shortcuts did nothing, since the key names
  its own letter there. A binding now also matches the key in its letter's place while Control, Meta or Alt is held.
- **`WindowManager`** goes on in the context it was called in after each wait on a window, as its remarks say, so a
  workspace's windows change on their renderer alone. An operation that waited, as a close waits on a host's answer,
  went on changing the workspace on another thread, where a component rendering at that moment could fail.
- **A JSON locale file holding text that can't be decoded**, bytes that aren't UTF-8 or half a surrogate pair, is refused
  as a file that can't be read, and an inspection reports it where that text starts. Reading one failed outside what
  the runtime handles, so every lookup of its assembly's strings in that culture threw as it rendered.
- **A plural field** leaves a hole as written, so a `#` in a hole's specifier, as in `{Size:#,##0}`, stays the
  specifier's. The count replaced it, which wrote the count into the middle of the hole's number.
- **`UploadBatch`** totals sizes past what a `long` holds as the largest it holds, and estimates no time for a remainder
  longer than a `TimeSpan` holds. Two files the browser described with the largest size there is, or a file under an
  unlimited `MaxFileSize` moving slower than its size allows an estimate for, threw as `FormaFileUploader` drew its
  totals.
- **`FormaLineChart` and `FormaBarChart`** keep a step between their scale's ends for values a rounding error apart, such
  as `0.3` and `0.1 + 0.2`. Their scale's ends met, which left the chart's marks without a position.
- **A theme's revision** runs up to `ThemePreference.MaximumRevision`, the highest whole number a browser's script holds
  exactly, as [the theme design](docs/proposals/theme-design.md#the-hosts-store) sets out. A theme record naming a revision past it
  is read as no record, a switch at it keeps that revision, and the coordinator's request to keep one past it is
  refused. A record at the highest revision a `long` holds made the theme switch endpoint answer with a server error,
  and one just below left the store a revision no browser holds exactly.
- **The theme switch endpoint** sends a reader whose return address holds a character outside ASCII to the application's
  root, as [the theme design](docs/proposals/theme-design.md#a-statically-rendered-pickers-posts) sets out. It answered such a
  post with a server error.
- **`FormaLinkTabs`** draws a tab whose address can't be read, such as `http://`, as the tab of a page other than the
  current one. Such an address threw as the tabs drew.
- **`FormaFileViewer`** shows a file whose provider fails to resolve it as a file with no preview, and logs the failure at
  `Warning` under the viewer. The failure threw as the viewer drew.
- **`FormaFileUploader` reads a whole file under a `MaxFileSize` of `long.MaxValue`.** It read none of the file, so the
  file was stored empty.
- **`FormaVideoPlayer`** shows the video set last when its provider answers for an earlier one after it. It showed the
  video its provider answered for last.
- **`FormaThemePicker`** shows the theme the page holds when a switch fails with its store's own exception, such as a
  script error where the browser blocks storage, and logs the failure at `Debug`. Such a failure threw from the
  picker's choice.
- **`IConfirmDialogService.ConfirmAsync`** ends with its caller's cancellation and takes its request down, telling its
  subscribers, and holds no request where telling them failed. `FormaConfirmDialog` taken away answers the request it
  shows as a closed dialog does. A canceled caller waited until the reader answered, and a request whose dialog was
  taken away was never answered.
- **`FormaToastContainer` removes on time a toast shown before the container was there.** Such a toast stayed until
  another toast changed the container.
- **`ToastService`** replaces its list of toasts at each change, so a toast shown off the renderer leaves the list a
  container draws from as it was, and refuses a duration longer than a timer waits, about 49 days. A toast shown
  while a container drew could throw from the container, and a longer duration made the container throw at every
  change.
- **`FormaDialog` whose parent stops asking for it while it opens** closes once open, and opens again when asked again.
  It stayed open, and a later request to open it did nothing.
- **`Debouncer` runs a request made while an earlier one hears its cancellation.** The cancel disposed the newer request,
  which then never ran, and a cancel racing a request that finished could throw an `ObjectDisposedException`.
- **`PluginRegistry.Activate`** names a plugin's owner where another plugin took the plugin before its owner was built,
  and disposes what it built where a later plugin can't be built. A `PluginScope` disposes every plugin it built where
  one fails to dispose, then throws an `AggregateException` holding every failure. Such a plugin had no owner, and a
  failure left the plugins after it undisposed.
- **`FormaInputInspector`** refuses and logs a decision the browser sent with no rule that decided it. It threw as it
  drew.
- **`FormaFreezePane`** draws no frozen edge for a viewport the browser measured as less than nothing. Its edge threw as
  it drew.
- **`FormaBreadcrumb` leaves a drag passing over its items to the browser.** Each pass went to .NET, where one sent
  without its data threw.
- **A plural field** writes its count in the formatting culture, as the holes beside it are written, and chooses its
  form by the language of its string, as the
  [`Forma.Framework.Localization` README](src/Framework/Forma.Framework.Localization/README.md#cultures) sets out. The
  count was written in the UI culture, so English strings under German formatting read "1,234 of 5.678 files".
- **A plural field** takes a count held as a `BigInteger`, an `Int128` or a `UInt128`. Such a count was read as zero.
- **`FormaFileUploader`**, given a newer set of files while one uploads, starts only the newest set, and starts nothing
  once it's taken away. `FormaExplorer` keeps its upload panel open for files picked while earlier ones upload. An
  earlier set that had stored a file closed the panel over the newer pick as it ended, and the uploader could start a
  set after it was taken away.
- **`FormaExplorer`** takes a drop of a folder whose folders name each other their parent. Measuring such a folder's depth
  overflowed the stack, which ended the process.
- **`FormaFrame`, `FormaWindow`, `FormaSplitter`, `FormaSortableList`, `FormaPagination`, `FormaVirtualize` and
  `FormaExplorer`'s folder list** hand the renderer a host's failure in a callback their browser interaction runs, as an
  event's failure is handed to it. The browser dropped such a failure, so the interaction stopped with nothing
  reported.
- **`FormaWindow` takes no input once closed while its host still draws it:** a press, the focus, its title bar's
  commands, the router's dismissal and new parameters each leave it as it is. Each threw an `ArgumentException`.
- **`JSModule`** imports nothing once it's disposed, so a wrapper called after its component is taken away leaves no module
  in the browser. It imported the module again, and nothing released that import.
- **`JSInterop` and `InputScope` release a script's object whose `dispose` throws.** Such a throw left the object held in the
  browser.
- **`Forma.Framework.Input.Interop`** reports in the browser's console an input router it couldn't install, and Blazor starts
  without it. Such a failure was dropped with nothing reported.
- **A tooltip a render takes away while the pointer rests on its control** stays hidden. Showing it threw in the browser
  once the hover delay passed.
- **`FormaFrame` and `FormaWindow`** read a smallest or largest size their styles set as a percentage as that share of the
  box's containing block. It was read as that many pixels, so `max-width: 60%` held the box to 60 pixels.
- **`FormaWindow` already in front**, once the window shown after it is minimized, stays as it is when it's raised. It left
  the top layer and entered it again.
- **Printing markup**, as `FormaComposer`'s preview prints its document, keeps one hidden frame in the page where the
  browser never says a print ended. Each such print left one more frame in the page.
- **A theme or culture switch asked of a page whose coordinator its registration couldn't reach** is refused as unavailable,
  with an `InvalidOperationException` naming why. Where the registration failed before it waited on the page, the switch
  threw the connection's own exception.
- **`FormaDropDownMenuItem` disabled with an `Href`** writes no address, so neither a middle click nor a statically rendered
  page follows it. It kept the address, which only an interactive click was kept from.
- **`TwemojiEmojiCatalog.Find`** parts a search's words at any space, a tab or a no-break space among them. It parted them
  at a plain space alone, so a search parted by any other found nothing.
- **`Emoji`** refuses a character longer than 64 UTF-16 code units, past the longest sequence Unicode names. A single letter
  carrying thousands of accents was taken as an emoji.
- **A culture route's `HrefLang`, an `InputRoute`'s action and `CssColorValue.FromProperty`** refuse a value ending in a
  line break. Each took a value with one line break at its end, which the page's markup or its routes then carried.
- **A web view whose platform refused the script naming the theme choice** adds the script of the next choice the
  application accepts, and logs the refusal at `Warning`. Every later choice failed with it, so the web view's documents
  kept the host page's default.
- **`FormaLineChart` and `FormaBarChart` over a span given an end alone** end it there however late their points. Where
  every point fell after the end, the span ran to the first of them and drew it.
- **`FormaSplitter`** refuses a `Min`, `Max` or `Value` that isn't a finite number, and says a value past its bounds as the
  bound it passed. A `NaN` bound passed its check, and a value past a bound was said as it was.
- **`FormaEmojiPicker` refuses `Groups` holding no group, naming the parameter.** It threw an index error as it drew.
- **A virtualizing data view** draws the rows its set still holds once the set shrinks under a scroll, and ends them at
  the count its source then answers. A slice that came back with fewer items than the rows were laid out for threw as
  the view rendered.
- **`FormaDataGrid`** keeps a width only for a column it holds, so a column fit naming other columns grows nothing the
  grid keeps. The width of a column it doesn't hold is left out and logged.
- **`FormaDataCards`** refuses a column count past 1,280, the most a screen holds, where it laid its cards out in as many
  as 65,536 columns and read a row of that many items.
- **A data view opened on a page past any index a set holds**, as an address can name one, gives way to its last page.
  The page's start overflowed, so the source was asked for a slice from below its first index.
- **A move to the first or the last item, `ScrollToItemAsync` and `FocusItemAsync`** end without an error when a newer
  scroll replaces theirs, where an `OperationCanceledException` left them; `FocusItemAsync` then answers that the item
  took no focus.
- **A range selected by position in a virtualizing view** is refused unread where the selection's maximum cannot hold it,
  and the read of a range or a move ends when a newer one replaces it or the data view goes. Each range read every item
  it spanned, with nothing to end the read.
- **A virtualizing data view** draws a group whose key equals the key of one of its items, where the two rows shared a
  key and the view threw as it rendered.
- **`FormaDataTree`** leaves a node out beneath itself where a source answers the node among its own children or theirs,
  and logs a warning. Such a source never let the tree finish drawing, which ended the process.
- **A link to a page of a set sorted by a grid's column or a sort menu's option** opens on that page, where it opened on
  the first.
- **`FormaDataTree`** asks its nodes again after a refresh a newer load replaced, as a page change does, where the tree
  went on showing what the source held before the refresh.
- **`FormaDataGrid`** takes a column or a table wider than any screen at the widest a screen shows, 30,720 pixels, where
  frozen columns whose widths added up past any number threw as the grid rendered.
- **The master box of a data view whose select-all reaches the whole set** is checked only where the items on screen are
  selected too, where a selection holding as many items as the set, none of them the set's, checked it.
- **A paged data view** stays on a page whose source counts items past it and answers none of them, where it asked the
  source for the same page again without end.
- **A data view asked for its next page, or to load, after it was disposed** does nothing, where it threw
  `ObjectDisposedException`.
- **The address** leaves the view out while the first view a reader can choose shows, where a data view with a sidebar
  tree declared before that view wrote it.
- **A data view** hands the renderer a host's failure in a callback a reader's press, a range or a move to the first or the
  last item runs, as `SelectedItemsChanged` or `OnItemClick`, as an event's failure is handed to it. The browser dropped
  such a failure, so the press stopped with nothing reported.
- **`FormaTimePicker` and `FormaDateTimePicker`** read a time as its culture writes it, trying the culture's own short
  and long patterns before the general reading. They took Canadian French's `21 h 30` for 21:00, and committed it.
- **`FormaCommandPalette`** runs a command once where its result is pressed twice, as a double click does, where the
  second press ran it again before the palette closed.
- **A different value bound to a field** replaces a commit the field rejected, with its message. `FormaNumberInput`,
  `FormaTimePicker` and `FormaColorPicker` went on showing the rejected text, and they, `FormaDatePicker` and
  `FormaDateTimePicker` its message, until the reader committed text the field accepted.
- **`FormaTimePicker` and `FormaDateTimePicker` suggest a time each second at most.** A `Step` shorter than a second,
  with no `ListInterval`, suggests the fewest whole steps that reach one, where it suggested each step: 86.4 million
  times in a day of milliseconds, and a count past what an `int` holds for a step of one tick.
- **`Debouncer` completes a request for the cancellation of its own token alone.** It completed one for any
  `OperationCanceledException` its action threw, so a host's search that timed out, as a request over HTTP does, left
  `FormaComboBox` and `FormaMultiSelect` showing "Searching…" with nothing reported; the timeout now reaches the
  renderer as any other failure of the search does.
- **`FormaNumberInput` takes a `float` at its `Min` or `Max`.** It compared a `float` with its limits as a `double`, which
  holds 99.9 as a `float` a little above 99.9, so 99.9 was refused at a `Max` of 99.9.
- **`FormaNumberInput`** writes a `double` or a `float` far from one in full, 0.00005 for one it wrote as `5E-05`, text its
  own reading refuses, so a reader who edited such a number was told it must be a number.
- **`FormaCalendar`** offers the years its dates lie in where it has one bound or none. The years it offered ran ten
  either side of today whatever the other bound and the highlighted dates were, so a `MaxDate` more than ten years
  past offered no year and showed a month after it, and a highlighted date outside those years couldn't be shown.
  The pickers that open a calendar, `FormaDatePicker`, `FormaDateRangePicker` and `FormaDateTimePicker`, do the same.
- **`FormaNumberInput`** refuses a `MaxDecimalPlaces` above 28, the places a `decimal` holds, as it does a
  `MinDecimalPlaces`. It wrote the step of a statically rendered field with a zero for every place asked for.
- **`FormaColorPicker`** reads its swatch and its opacity from the color it holds while its field shows text it
  rejected. It read them from that text, so a color picked from the swatch kept two characters of the text as its
  opacity and was rejected in turn, and an opacity set then turned the color black.
- **`FormaRadioGroup` and `FormaSelect`** keep each option's element where the number of their `Options` changes. They
  dropped every element, so a radio group whose options grew moved the focus to none of them when asked, and an open
  list that grew failed as a key moved its focus.
- **`FormaNumberInput` bound to a type it refuses disposes cleanly.** Its disposal threw a `NullReferenceException` after
  the refusal, as the renderer removed it.
- **`FormaShareMenu`** reports a share that fails inside the menu, saying it couldn't share to the target, and logs the
  failure once: a network failure, a timeout or the service's refusal at `Warning`, and any other exception a target
  throws at `Error`. A share the reader leaves by closing the page ends silently. A target's exception escaped the
  menu, which ended the reader's circuit on the Server.
- **`MastodonShare`** counts a server that isn't an absolute `http` or `https` address as none named. A server named
  without its scheme, which a host's `IShareServerSource` answered as a relative address, threw as the menu rendered
  and ended the reader's circuit on the Server.
- **`GoogleDriveShare` and `OneDriveShare`** read a resource up to what their service takes in one upload, 5 MB and
  250 MB, and fail the share past it, as its length is declared or as it is read. They read the whole resource into
  memory, however long it was.
- **`FormaVideoPlayer`** shows the video unavailable where a player provider the host registered throws, as one whose
  lookup can't reach its service does, and logs the failure at `Warning`. The provider's exception ended the reader's
  circuit on the Server.
- **A locale file of a format whose extension the SDK compiles**, as `.resx` is, is embedded as written wherever it sits.
  One outside a folder whose name starts with a dot was compiled by the SDK's own item and never read.
- **A locale pack that embeds no locale file** fails its build, naming what a pack needs. A pack referencing no format,
  as one rebuilt without `Forma.Framework.Localization.Json` since JSON became a format package of its own, built
  empty and shipped no string. A pack that fails references the package of the format its files are written in.
- **A server** records no client it references with `ReferenceOutputAssembly="false"` as an application whose locale
  files it reads. It recorded one whose assembly it doesn't carry, and warned at every start that it couldn't load it.
- **Two declarations of one locale file format's type for two extensions** fail the build, naming both files. The build
  took them, and the application threw as it started, since a format's type reads the one extension its `Extension`
  gives. A format declared that way keeps the declaration whose extension its type reads.
- **The build** reads a locale file format's `Marker`, and names a locale file, as written where either holds a percent
  sign and two hexadecimal digits. It read `%41` in either as an escaped `A`, so the marker missed its files and the
  file was embedded under another name.
- **`AddFormaLocalization()`** throws `InvalidOperationException` naming the application where a locale file format its
  build recorded can't be loaded, as where the format's assembly wasn't deployed with it, as its documentation says.
  It threw the runtime's `FileNotFoundException` or `TypeLoadException`.
- **A culture's satellite assembly the runtime finds but can't load**, as one that isn't a valid assembly, leaves the
  culture to the files the assembly itself embeds, as a missing satellite does. Every lookup in the culture threw.
- **`StringLocaleFactory`, and so `AddFormaLocalization()`**, logs a warning once created where no locale file format is
  recorded in the application or named in its options. It read no locale file and said nothing, as where a test
  runner's entry assembly records no format. A host that meets the warning references the format's package from the
  application or the executable the runtime starts, or names the format in `LocalizationOptions.LocaleFileFormats`.
- **A localized text a translator broke** shows its key's own text, in the source language, and the mistake is logged once
  at `Warning`, naming the key and the culture, as [the decision record](docs/decisions.md#a-localized-text-a-translator-broke-shows-its-keys-text)
  sets out: an expression naming no argument where the key names one, a format specifier its value refuses, a hole
  padded past the million characters composite formatting allows, and through `IStringLocalizer`, a text using the
  syntax its key doesn't. Each threw as the page rendered, which ended the reader's circuit on the Server. A key whose
  own text breaks its syntax still throws.
- **`CatalogCollectionView`**, and the explorer that shapes its items with it, orders names as the reader's language orders
  them, `ñandú` between `nube` and `oso` in Spanish, and searches for the query without the spaces around it. Names
  were ordered by their characters' codes, placing `Ñ` after `z`, and a space typed after the query found nothing.
- **`CatalogCollectionView.PageSize` and `PageNumber` throw `ArgumentOutOfRangeException` for zero or less.** A page
  size of zero showed no item, and a page number of zero or less was taken for the first.
- **`CatalogListProvider`** answers queries asked at once each for itself, as a provider a host shares between readers is
  asked. Two queries shaped one view, so one could answer with the other's items.
- **`CurrencyCatalog.FormatAmount`** places the symbol of a negative amount its places round to zero as it places zero's,
  since the culture writes it as zero. It placed it as a negative amount's, so in Chilean Spanish `CHF 0,00` lost its
  space.
- **`TwemojiEmojiCatalog`** finds an emoji written without its presentation selectors, as `❤` for `❤️`, as the emoji
  it is, which `TwemojiEmojiProvider` already drew. The emoji drew, and had no name.
- **`FormaBreadcrumb`, `FormaSideNavigation`, `FormaStepper`, `FormaSortableList`, `FormaLineChart` and
  `FormaBarChart`** draw the items their host last gave them until it gives them again. They read the host's list as
  they drew, so a list the host changed in place without rendering failed as they drew again, on a change of culture,
  of the page or of the reading, and ended the reader's circuit on the Server.
- **`FormaVirtualize` opening on an item near the end of its list** draws the items of the last viewport, which the
  browser scrolls it to. It took the item's own offset again once the first measurement arrived, past what the list
  can scroll to, and left the rows above it blank.
- **`FormaVirtualize` refuses an `ItemSize` that isn't a finite number.** An infinite size placed every item past any
  offset, so a list opening on an item failed to scroll to it.
- **`FormaVirtualize` over a provider** changes nothing for a read it moved on from, where the provider answers it
  rather than giving up. It took that answer's count and moved its viewport by it, over the read that followed.
- **`FormaTabs`** derives each tab's id and each panel's from its own, as `{id}-tab-{tab}` and `{id}-panel-{tab}`, where
  they were `tab-{tab}` and `panel-{tab}`. Two tab panels whose tabs share identifiers gave their tabs and panels the
  same ids, so each tab named another's panel.
- **`FormaToolbar`** reads the keys its shortcuts answer to again when its `Target` arrives or changes, or it is shown,
  and keeps an action with a shortcut unavailable until the shortcut has registered there. It read them once for its
  shortcuts, so a target that arrived after them left each tooltip naming the keys the action declares.
- **`FormaCommandPalette`** refuses a command whose `Name` is blank, as it refuses one without exactly one of an address
  and an action. Such a command stood in the results with nothing to name it.
- **A theme switch** fails with the store's failure only where it was requested before the store failed. A store
  failing on a write the page asked for another runtime's switch was kept, and handed to this runtime's next switch
  to fail for any reason in place of its own failure.
- **The input router** holds at most 64 keys for fields and scopes yet to register, and drops those held for an element
  taken from the page as it holds the next; a key past them is the target's own. It held every such key for as long
  as the page stood, each with the element it was pressed on.
- **`FormaChartFrame`** checks its parameters as `FormaLineChart` and `FormaBarChart` do, which now leave the checks to
  it. A host rendering the frame itself drew a chart from a blank title, more than four series, a threshold that
  isn't a finite number, a start outside a span or a band past its series.
- **`GoogleDriveShare` and `OneDriveShare`** fail a share whose resource takes longer to read than their connection's
  `Timeout`, 100 seconds unless the host's `HttpClient` sets another, with a `TimeoutException` the share menu reports.
  The timeout covered only the wait for the resource's headers, so a source that stalled after them held the share
  until the reader closed the page.
- **`FormaShareMenu`** reports a connection that the host's `IShareConnections` fails to start inside the menu, saying
  it couldn't connect the target, and logs it once as it does a share that fails, and it passes `ConnectAsync` the
  token it cancels as it is disposed. The exception escaped the menu, which ended the reader's circuit on the Server.
- **`FormaShareMenu`** writes no notice for a share that ends once the menu holds another item. It wrote the share's
  notice under the item that took its place.
- **`FormaVideoPlayer`** asks its providers once for an address and autoplay whose lookup is under way. A parent that
  rendered again before the providers answered, as one passing a new `Captions` list does, asked every provider again
  and logged a failing provider's warning twice.
- **`AllowlistHtmlSanitizer`** returns an empty string where what it keeps is blank, as it does for blank input, so a
  second pass changes nothing. It kept the whitespace, which a second pass then removed.
- **`FormaEmojiPicker`** announces how many emoji a search found in Hebrew and Spanish, where it announced the text's
  expression as written and no count. This answers [Locali's request 54](docs/requests.md#54-the-emoji-pickers-count-in-hebrew-and-spanish).
- **A host builds its project graph in isolation**, as `-graph -isolate` does, with Forma's localization, whose build now
  declares each question it asks a referenced project, as
  [the localization design](docs/proposals/localization-design.md#a-format-declares-itself-once) sets out. Such a build failed
  with MSB4252.
- **A format's locale files** are embedded as written, even where the SDK compiles their extension, as it compiles a
  `.resx` file into a binary stream, so a format reading RESX's XML reads it, as
  [the localization design](docs/proposals/localization-design.md#the-build-embeds-every-formats-files) sets out. This answers
  [Locali's request 55](docs/requests.md#55-a-resx-locale-file-embedded-as-written).
- **Controls drawn by their fill** stay visible in forced colors, which paints every fill in the page's color and drops
  every shadow. `FormaToggleSwitch` draws its track's edge and a knob in the system's colors, its on track highlighted;
  `FormaCapacityIndicator` draws its track's edge and its fill in the text color; a raised `FormaBackdrop`, and the
  frames and windows standing on one, draws its edge; and a mini `FormaButton` draws the edge every other size has.
- **The table of `FormaLineChart` and `FormaBarChart` that assistive technology reads** stands outside any toggle unless
  `ShowTable` asks for one, as [the charts design](docs/proposals/charts-design.md#decision-summary) sets out. It stood in an open
  toggle without a summary, which the browser gives a summary of its own, so the keyboard stopped on a control no one
  sees, and Enter closed the table and took it from assistive technology.

### Performance improvements

- **`FormaDataList`, `FormaDataCards` and `FormaDataTree`** let go of what they kept of an item once they no longer draw
  it, as `FormaDataGrid` does, where a data view kept every item a reader had paged or scrolled past for as long as it
  lasted.
- **`GoogleDriveShare` and `OneDriveShare`** stream a resource that declares its length into its upload as they read it,
  a chunk at a time, and read one that doesn't into memory once. They read every resource into a buffer that grew
  as it was read and then copied it, holding a 250 MB file in memory up to three times over. `FormaShareMenu` ignores
  a press on a target whose share is under way, where each press started another.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 32 | The changes `1.0.0-preview.32` released | [Localization](docs/proposals/localization-design.md), [composer](docs/proposals/composer-design.md), [security](docs/proposals/security-design.md), [culture](docs/proposals/culture-design.md), [resources](docs/proposals/resources-design.md), [media](docs/proposals/media-design.md), [side navigation](docs/proposals/side-navigation-design.md), [world map](docs/proposals/world-map-design.md), [charts](docs/proposals/charts-design.md), [window](docs/proposals/window-design.md), [input router](docs/proposals/input-router-design.md) and [theme](docs/proposals/theme-design.md) | 28.3 h |
| | **Total** | | **28.3 h** |

## `1.0.0-preview.31`

*December 15, 2026*

### Breaking changes

- **`RichTextEditorPlugin.TryInsertAsync`** answers once the rich text canvas has run the insertion, and false where no
  canvas is joined or the canvas didn't run it, so a composer dialog stays open and says the insertion wasn't taken,
  where it closed and the document was left unchanged.
  - **Migration** — A canvas joins through `RichTextEditorPlugin.JoinInsertions`, and `CommandRequested` carries a
    command's text or number alone, where it carried the resource being inserted too.

### Security

- **Forma's packages** depend on .NET 11.0.1's ASP.NET Core and `Microsoft.Extensions` packages, `11.0.1` in place of
  `11.0.0`, the December 8 security release, so a host takes those versions or later ones.
- **`formaui-net.AddOns.Resources.Markdown` and `formaui-net.AddOns.Resources.Office`** depend on `HtmlSanitizer`
  11.0.88 in place of 9.1.982, whose releases since check a URL in CSS as they check one in an attribute, keep no
  style declaration they can't read back, and remove `name` from an `embed`, `form` and similar elements. A host
  referencing `HtmlSanitizer` or `AngleSharp` itself takes `HtmlSanitizer` 11.0.88 and `AngleSharp` 1.11.1 or later.

### Added features

- **`FormaLanguagePicker`**, in [the component catalog](docs/component-catalog.md), is a drop-down menu choosing the one
  language an editor shows. Each language is marked by how much of the editor's text is written in it, all, part or
  none, by a shape and a word as well as a color, can be marked read-only, and has its name drawn in its own language
  and direction. A host gives its languages as `LanguageOption<TValue>` values, each carrying the host's own value for
  the language, and the picker raises `ValueChanged` with the value of the language chosen. This answers
  [a host's request 43](docs/requests.md#43-a-language-picker-for-editors).
- **A tool inspects a locale file through the parser the runtime reads it with**, as
  [the localization design](docs/proposals/localization-design.md#inspecting-a-file) sets out, so a linter and the runtime agree
  on every file. `JsonLocaleFileFormat` implements `ILocaleFileInspector`, whose inspection gives the file's members as
  written and where each is written, every finding with an identifier, a kind and whether the runtime refuses the file
  for it, and whether the runtime accepts the file. `LocaleFileFormatAttribute` names a format and its extension to a
  tool reading an assembly's metadata, and `Forma.Framework.Localization.Json` carries one for `.json`. This answers
  [Locali's request 44](docs/requests.md#44-a-locale-file-inspected-through-the-runtimes-parser).

### Changed behavior

- **`FormaDropDownMenu`** keeps the room of the chosen item's mark in every item of a set, so what an item draws at its
  end, as a `FormaLanguagePicker` language's state, lines up whichever item is chosen, and a menu holding a set keeps
  its width as the choice changes.
- **`formaui-net.Framework.Themes.Testing`** depends on `Microsoft.Playwright` 1.65.2, so a host's test project takes that
  version or a later one. Its Chromium on Windows 11 and Windows Server 2025 connects from the port the system assigns,
  where one that picked a random port failed a request with `net::ERR_NO_BUFFER_SPACE` now and then.
- **`FormaComposer` logs at `Debug` each reader's action it drops:** a command, a view or an editor switch while the
  editor hasn't settled the reader's edits, a command nothing in play claims, a switch whose document can't be
  converted, and, under `FormaRichTextEditor`, a command run before its canvas attached.
- **`formaui-net.Framework.Browser.Maui`** depends on `Microsoft.Maui.Essentials` 11.0.20, MAUI's service release, in
  place of 11.0.0, so a MAUI host takes that version or a later one.
- **`formaui-net.AddOns.Resources.Markdown`** depends on `Markdig` 1.6.0 in place of 1.3.2, so a host referencing
  `Markdig` itself takes that version or a later one.
- **`formaui-net.AddOns.Resources.Office`** depends on the `OfficeIMO` packages at 3.6.2 in place of 3.2.0, so a host
  referencing one of them itself takes that version or a later one. OfficeIMO's HTML conversion ships in assemblies of
  its own, so a WebAssembly client using the add-on downloads about 4.7 MB of OfficeIMO, compressed, where it
  downloaded under 4.1 MB.
- **`formaui-net.Framework.Themes.WebView2`** depends on `Microsoft.Web.WebView2` 1.0.4370.26 in place of 1.0.4258.31,
  so a host referencing it itself takes that version or a later one.

### Fixed issues

- **`JsonLocaleFileFormat`** refuses a `$shared` section that nests an empty `$shared`, as it refuses one nesting any other
  section, and says a `$localization` entry whose value isn't text is such an entry, where it said the file carried
  none.
- **A page whose address names a culture** is found wherever the application routes. Where routing runs before
  `UseFormaCultureRouting`, through a `UseRouting` call earlier in the pipeline or the routing a `WebApplication` runs
  at its pipeline's start when the host calls none, the middleware routes the request again once it removes the
  culture segment, as `UsePathBase` does. Such an application answered `404 Not Found` on `/he/about` where `/about`
  had a page. A host that calls `UseRouting` after `UseFormaCultureRouting`, as
  [the README](src/Framework/Forma.Framework.Culture.Router.AspNetCore/README.md) shows, routes once, as before.
- **A failure in a composer plugin's request to the rich text editor, or to its preview and source views**, reaches the
  renderer as the component's own, as an error boundary takes one from an event, where it went unobserved.
- **A failure in `FormaToastContainer`'s removal of a toast whose time passed, or in the host's answer to
  `FormaExplorer`'s refusal of a move or a delete**, reaches the renderer as the component's own, where it went
  unobserved.
- **An appending `FormaDataView`** keeps its items where the reader scrolled them as its last page arrives. Its Load More
  action stays after the items, hidden, where it left the document with that page, which in WebKit pulled a page or a
  box scrolled to its end back by the action's height, and could leave `FormaExplorer`'s header on a phone standing
  that far down the viewport for a moment.
- **A `FormaFreezePane`, and every strip of tabs or commands and every `FormaDataGrid` built on one**, keeps the element
  focused inside it in view by moving its own content alone, clear of its frozen parts, so the page stays where the
  reader holds it as the pane grows. A grid's Load More action, pressed from the keyboard, pulled the page down by the
  height of each page of rows it brought.
- **`FormaButton` with a `BusyText`** is named by the label it shows alone, its label while idle and its busy label while
  busy, where both named it, so an idle `FormaDataView` Load More was read as "Load More Loading More". This answers
  [a host's request 45](docs/requests.md#45-a-busy-button-named-by-its-label-alone).
- **A press of an appending `FormaDataView`'s Load More action** hands the focus on to the first item the page brought,
  where the reader goes on reading, or to the last item where the page ending the run brought none, as
  [the data view design](docs/proposals/data-view-design.md#sorting-paging-and-the-address) sets out. The focus stayed on the
  action, and fell to the page's body once the last page hid it. An item whose view gives its items no focus takes it
  for the move alone, and a reader who took the focus elsewhere while the page loaded keeps it there. With the
  freeze pane's fix above, this answers [a host's request 46](docs/requests.md#46-load-mores-scroll-and-focus).
- **Tab from a narrow `FormaDataGrid` row or a narrow `FormaDataList` item** reaches the item's own actions and draws them,
  where the focus fell to the page's body. This answers
  [a host's request 47](docs/requests.md#47-a-narrow-items-actions-reached-by-tab).
- **`OfficeResourceProvider`** gives an empty sheet of a workbook its heading alone, where it drew a table of one empty
  cell beneath it.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 31 | The changes `1.0.0-preview.31` released | [Localization](docs/proposals/localization-design.md) and [data view](docs/proposals/data-view-design.md) | 15 h |
| | **Total** | | **15 h** |

## `1.0.0-preview.30`

*December 6, 2026*

### Breaking changes

- **`ICultureAddressing.GetRoot`** reads the application's root under a base that ends in a culture segment, `/app/` under
  `/app/he/`. `FormaPageHead`, `FormaThemePicker`, `CultureSwitcher` and a WebAssembly runtime's published policy read
  their root through it, so a page rendered at its culture address writes the document's base `/he/`, publishes the
  cookie of the application's path base, and sends a theme switch back to `/he/contact`. A host's own implementation
  of `ICultureAddressing` no longer compiles.
  - **Migration** — Implement `GetRoot`, forwarding to `CultureRouter.GetRoot` where the implementation wraps the
    router.

### Added features

- **A page the server renders at an address that names a culture** stands at that address: `AddFormaCultureAddresses()`,
  called on `MapRazorComponents<App>()`, gives the application's pages their culture addresses, so on `/he/contact`
  the page's `NavigationManager` reads `/he/contact` under the base `/he/`, a form without an `action`, a named
  `EditForm`'s among them, posts to `/he/contact`, and a `NavLink` to `/he/contact` is current, where they read
  `/contact` under `/` and the form posted to the default culture's page. Culture routing still removes the segment
  before routing, so routing, authentication and antiforgery keep the application's path base: the sign-in cookie,
  the callback addresses and the antiforgery cookie stay the application's, never one culture's, as
  [the culture design](docs/proposals/culture-design.md#culture-addresses) sets out. To take it, a host that runs culture
  routing adds the call where it maps its components. This answers
  [a host's request 42](docs/requests.md#42-a-culture-routed-static-pages-own-address).

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 30 | The changes `1.0.0-preview.30` released | [Culture](docs/proposals/culture-design.md) | 2.1 h |
| | **Total** | | **2.1 h** |

## `1.0.0-preview.29`

*December 5, 2026*

### Added features

- **`FormaItemRuns`** draws a long collection in full, its items in runs of about a hundred, each run a component of its own,
  since Blazor's renderer walks every item a parent already holds as it inserts each one
  ([dotnet/aspnetcore#70503](https://github.com/dotnet/aspnetcore/issues/70503)); a host drawing hundreds of items, a long
  `FormaDropDownMenu`'s among them, draws them through it. The data view's list, cards, grid and tree drawn in full,
  `FormaSelect`'s and `FormaMultiSelect`'s lists, `FormaSortableList`, `FormaEmojiPicker`, `FormaFileUploader`, the rich
  text editor's gutter and source view, and the charts' periods draw theirs through it. Their items stand in the page as
  before, the same elements in the same parents, so a host's styles and scripts read the page as they did. An item the
  data view's list or cards draw keeps its component as items are added or removed before it, where each item after the
  change was drawn anew.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 29 | The changes `1.0.0-preview.29` released | *Unknown* | 8.7 h |
| | **Total** | | **8.7 h** |

## `1.0.0-preview.28`

*December 5, 2026*

### Breaking changes

- **A host's own route** answers a key the reader presses as soon as a Forma component shows, where one pressed before the
  host's routes reached the page was lost: `InputRouter` sends the host's policy and routes through the entry the input
  router publishes to the page, `Forma.InputRouter`, as the first Forma component is given its parameters in an
  interactive render, so they reach the router ahead of that render, as [the input router design](docs/proposals/input-router-design.md#the-hosts-policy-and-routes)
  sets out. A Forma component reads its renderer's `RendererInfo` as it is first given its parameters, which bUnit's
  renderer refuses until a test has set it.
  - **Migration** — A bUnit test that renders a Forma component sets the render mode the component runs in, as
    `SetRendererInfo(new RendererInfo("Server", isInteractive: true))` does for a circuit.
- **`FormaDropDownMenu`** reads where its items stand, and their labels as the reader types, from its menu in one query,
  where it handed the browser a reference to each item, which in a menu of four thousand items held the page for
  most of a second at each arrow key.
  - **Migration** — `DocumentOrder.ReadAsync` and `ElementLabels.ReadAsync` take the element the elements stand in, the
    selector they match and the attribute each carries its key in, and answer the keys, and each label as an
    `ElementLabel` beside its key, in the order the document holds them, in place of `DocumentOrder.SortAsync` and
    `ElementLabels.ReadAsync` taking the elements.
- **`FormaFileUploader`** measures its runs and paces its byte count on the `TimeProvider` the host registers, where it
  read the machine's stopwatch. `UploadBatch` takes the `TimeProvider` it measures its run and its files on, and
  `UploadFile` carries it in `Clock`, a required member.
  - **Migration** — A batch made outside the uploader passes a clock, `new UploadBatch(TimeProvider.System)` for the
    machine's, and an `UploadFile` made by hand sets `Clock`.
- **A page a server draws for a request it re-executed**, a status code's page from `UseStatusCodePagesWithReExecute` or a
  failure's from `UseExceptionHandler`, is at the address the reader asked for: `CultureSwitcher`'s `GetUri` and its
  destinations build that address in each route, its query included, where they built the status page's own, so a
  language menu on a page that wasn't found led to `/he/status/404`, as
  [the culture design](docs/proposals/culture-design.md#culture-addresses) sets out. `AddFormaCultureServerIntegration()`,
  which `AddFormaServerIntegration()` calls, registers the `IRequestedAddressSource` that gives the switcher that
  address. `CultureSwitcher`'s constructor takes it as an optional last parameter, so a call compiles unchanged, but an
  assembly built against an earlier release that calls the constructor no longer finds it.
  - **Migration** — Build such an assembly again, or take the switcher from the services.
- **`FormaSelect`, `FormaDropDownMenu` and `FormaDataTree`** search their labels through the `TypeAhead` the host's services
  hold, one for each list, so a host gives its readers a longer pause by registering its own,
  `services.AddTransient(_ => new TypeAhead(TimeSpan.FromSeconds(1)))`, where the pause was fixed at half a second.
  `TypeAhead.Pause` is now the pause of the instance, the default being `TypeAhead.DefaultPause`, and `TypeAhead.Binding`
  is the typing binding carrying it, whose `Pause` can be set.
  - **Migration** — Code reading the static `TypeAhead.Pause` reads `TypeAhead.DefaultPause`.

### Security

- **The endpoint a statically rendered theme picker posts, `MapFormaThemes()`**, sends the reader back only to a path of
  the application's own holding no control character, and to the application's root from any other, where a return
  address of a slash, a tab and another host's name led a browser, which strips the tab, to that host, as
  [the theme design](docs/proposals/theme-design.md#a-statically-rendered-pickers-posts) sets out.

### Added features

- **`FormaRadioGroup`** chooses one of a few options shown at once, in a column or in a row that wraps, under a label that
  names the group, with its description and its form's messages as the other inputs carry them. Each option is the
  browser's own radio button, so the group is one stop in the tab order, the arrow keys move through it choosing as they
  go, and a statically rendered form posts the option chosen; an option disabled with a reason stays reachable and
  refuses the press or the key that would choose it. `FormaField` takes a `GroupRole`, `FieldGroupRole.RadioGroup`
  naming its group a radio group, which carries the field's required state.
- **A host remaps the press that drags `FormaFrame` and the arrow keys of its drag region**, a `FormaWindow`'s title bar
  among them, by action, as it does any component's: they are the input router's routes `frame.drag`, `frame.move-left`
  to `frame.move-down` and, with Shift, `frame.resize-left` to `frame.resize-down`, as
  [the window design](docs/proposals/window-design.md#formaframe) sets out, where the frame's script listened for them itself and a
  host's bindings never reached them. A frame inside another takes the presses and keys on its own drag region, where
  both frames moved.
- **A host remaps the press and the arrow keys that move the composer's selection bar by its handle** by action: they are
  the input router's routes `selection-bar.drag` and `selection-bar.move-up` to `selection-bar.move-right`, as
  [the composer design](docs/proposals/composer-design.md) sets out, where the bar's script listened for them itself.
- **The presses and keys a control disabled with a reason refuses** are input router routes on the control while the pointer
  or the focus is on it: its activation is `tooltip.refuse-activation`, and the keys and the press that would change the
  value of a range so disabled, `FormaSlider`'s among them, are `tooltip.keep-value`, as
  [the tooltip design](docs/proposals/tooltip-design.md) sets out, so a host's bindings reach them, where the tooltip's script
  prevented them itself ahead of every scope.
- **`FormaIcon.RenderIcon`** draws an icon as markup, its artwork read once from the providers an icon reads, for a part that
  shows one in each of many items without an icon component in each.
- **`FormaPopover` and `FormaTooltip`** carry `data-forma-placed` while they stand where their placement put them at the size
  they were last laid out at, so a test reading where one stands can read it once it is placed, as [the popover
  design](docs/proposals/popover-design.md#decision-summary) sets out.
- **The page's `<html>`** names the runtimes whose culture states are registered with its culture coordinator in
  `data-forma-culture-registered`, as `server webassembly`, from the moment each has adopted the page's pair until it is
  released, as a circuit is once the client closes it, so a browser check waits for a runtime that has just started,
  resumed or let its circuit go. The page state synchronizer's `adopt` has a registering state adopt the accepted value and
  counts its runtime registered, which the synchronizer names through the `markRegistered` a coordinator gives it.
- **A statically rendered page's `<html>`** carries `data-forma-installed` once Forma's initializer has installed the scripts
  it runs there, a share menu's, a stepper's and a control's tooltip's, and a web view's once the tooltip's is, set again
  after every enhanced update, so a browser check waits for them before it acts on what they run.

### Changed behavior

- **`FormaCalendar` and `FormaDateRangePicker`** read today from the `TimeProvider` the host registers, the system clock
  unless the host registered its own, where they read the machine's date: the months a calendar first shows, the day it
  marks as today, the years its selectors reach and the picker's presets follow that clock's day in its time zone.

### Fixed issues

- **A control whose keys the input router carries** no longer looks ready before they reach it: `FormaSelect`'s and
  `FormaDropDownMenu`'s triggers and `FormaTabs`'s tabs stay disabled, and `FormaSplitter`'s bar and a navigable
  `FormaFileViewer` stay out of the tab order, until the registration carrying their keys has answered, where one
  reached as the page became interactive ignored its first keys; `FormaSplitter`'s bar stays out of the tab order under
  a static render too. `FormaComboBox` shows its list only once its field takes the list's keys, where Enter on the
  option a list showed as it opened could go unanswered.
- **`FormaToolbar`'s controls** stay disabled until the arrows between them have attached, where the arrows pressed on a
  control reached as the page became interactive went unanswered; the search and selection toolbars, the status strip,
  a window's chrome and the composer's command bar, each drawn with one, follow.
- **`FormaFrame`'s drag region**, a `FormaWindow`'s title bar among them, joins the tab order and names its arrow keys once
  the frame's script has attached, where the arrows pressed on a drag region reached as the page became interactive went
  unanswered; under a static render it stays out of the tab order.
- **`FormaFrame`'s drag region, `FormaToolbar`'s actions and the composer's command bars** name in `aria-keyshortcuts` the keys
  the input router binds their actions to, a host's remapping included, where they named the defaults whatever the host
  bound, and a shortcut on the platform's shortcut key names Meta on Apple platforms. `InputRouter.GetKeyShortcutsAsync`
  reads them, as [the input router design](docs/proposals/input-router-design.md#queryability) sets out.
- **A binding a host removes from an action** takes out each default it describes, the type, key and modifiers it states
  agreeing with the default's and those it leaves unstated with any, whatever predicate the component gave the default,
  so `new KeyBinding("ArrowLeft")` removes `frame.move-left`'s arrow, as
  [the input router design](docs/proposals/input-router-design.md#actions-and-bindings) sets out, where a default a component's
  script declares, `FormaFrame`'s arrows among them, was never removed.
- **`FormaToolbar`'s and the composer's command bars' tooltips, the composer's keyboard shortcuts dialog and the name
  `FormaFrame`'s drag region announces** show the keys the input router binds, a host's remapping included, written as a
  tooltip writes a shortcut, such as Ctrl+Shift+Z, and none for an action a remap leaves without keys, where they showed
  the defaults. `AriaKeyShortcuts` writes the router's keys so. A shortcut one of the host's preemptive routes takes
  first, which `InputRouterOptions.IsShortcutPreempted` answers, is no longer shown in a tooltip or the name a frame's
  drag region announces or named in `aria-keyshortcuts`, as the shortcuts dialog already left it out.
- **A key a text field's routes take in**, pressed before the field's registration answers, reaches the route once it has,
  where it was lost: `FormaNumberInput`'s and `FormaTimeBox`'s arrows, `FormaSearchBox`'s Enter, `FormaComboBox`'s,
  `FormaCommandPalette`'s and `FormaPagination`'s page entry's keys. The field names them in its `data-forma-route-keys`
  attribute, which the input router reads to hold them, as [the input router design](docs/proposals/input-router-design.md#a-key-before-a-scope-registers)
  sets out, and `InputRegistration.GetRouteKeys` gives them for a profile.
- **Removing one of `FormaMultiSelect`'s tags** hands the focus to the tag that takes its place, else the one before it, else
  the trigger, where it fell to the page's body. This answers
  [a host's request 40](docs/requests.md#40-a-multi-selects-chosen-values-in-view).
- **A key a `FormaInputScope`'s routes take in**, pressed on its content before its registration answers, reaches the route
  once it has, where it was lost: the scope names its keys in `data-forma-route-keys` as a text field does, and a key a
  native control or a registered scope inside it takes stays theirs.
- **`FormaInputInspector`** reports the first wheel turn it hears however early in the page's life it comes, where it dropped
  one made within the page's first tenth of a second.
- **On such a page drawn statically**, `FormaThemePicker` sends the reader back to the address they asked for, in their
  culture, `FormaLinkTabs` marks that address's tab current, and `FormaDataView` reads its sort, page and view from that
  address's query, where each read the status page's own. This and the two changes before it answer
  [a host's request 41](docs/requests.md#41-addresses-on-a-re-executed-page-and-a-theme-switch-kept-on-the-site).

### Performance improvements

- **A text a web view or WebAssembly sends .NET past the transfer's budget**, a field's, an edit's or a composer document's,
  is read in pieces of 64 KB, where .NET pulled it a kilobyte at a time, so a web view saving a document of two megabytes
  made some two thousand round trips through its runtime, one after another, where it now makes 32.
- **Under WebAssembly the page goes on answering while a text or a value of megabytes reaches .NET**: .NET yields between the
  pieces of 64 KB it reads, and parses a value's JSON once all of it has arrived, where the whole of it was read in one
  turn of the page's main thread, holding it for seconds on a slow machine.
- **A text field** commits an edit that changes nothing, as it does whenever the reader leaves it, without copying its text,
  and compares the text .NET holds with the one its component shows character by character once rather than on every
  render, which under WebAssembly cost each render of a field holding two megabytes a tenth of a second.
- **`FormaComposer`** sanitizes a document its rich text canvas commits once, where it sanitized it again as it became the
  composer's document, again as the host's bound value came back, and anew with each commit that changed nothing.
- **`FormaDataView`** draws each item once as it first renders, where its views registering drew every item again, which
  under WebAssembly cost a data view of four thousand items drawn in full more than a second.
- **`FormaDataView` draws again only the items a change reaches.** A selection tells only the items whose state it
  changed, where every item was handed its parameters and asked whether it had changed; and a change reaching more
  items than a round holds, a range across thousands of items or a select-all, draws two hundred and fifty of them in a render,
  nearest the item the gesture reached first, and the rest in the renders after it, so the page answers between them,
  where under WebAssembly the whole change held the page's main thread for seconds. The selection itself, what the host
  is told and what the count and the master box show, is the new one at once. An item reads the host's rules as it
  draws, so a rule that comes to answer otherwise for an item shows once the data view is refreshed. A host's own view
  takes part through `IDataViewItem`, `IDataViewInteraction.RegisterItem`, `UnregisterItem` and `TryJoinRound`, and
  reads an item by its token through `IDataView.TryGetItem`.
- **The check a selected item shows in `FormaDataList` and `FormaDataCards`, and the disclosures of `FormaDataTree`'s
  nodes**, are drawn from the icon provider as markup made once for the view and written into each item, where each item
  made an icon component of its own.
- **`GlyphIconProvider`** reads a glyph from its set the first time the glyph is drawn, where the first icon a page drew
  read the whole set, under WebAssembly holding the page's main thread for most of a second.
- **`FormaDropDownMenu`** draws its items once as it opens, where drawing its trigger open drew every item a second time.
  `FormaPopover` draws its content again only as it opens or closes, as its root changes or as its owner hands it
  content made anew.
- **A change of `FormaDataView`'s selection alone** draws the items it changed and the parts that show the selection, the
  grid's master box, the view's menu and the footer, where the view around them drew all its items again: a view
  draws again only where `IDataView.LayoutRevision` moved, which counts every change the data view announces but one
  of the selection alone, and the data view draws its own root again only where whether the reader is selecting
  changed. The data view takes back the list it reported, which a host binding the selection hands it, as its
  selection already, where it read every item of it again. The grid's master box is `FormaDataGridMaster`.
- **A popover, a dialog and a window** find the first or the last control they focus without asking the browser whether
  the controls past it are shown, where opening a menu of four thousand items asked it of every item.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 28 | The changes `1.0.0-preview.28` released | [Input router](docs/proposals/input-router-design.md), [culture](docs/proposals/culture-design.md), [theme](docs/proposals/theme-design.md), [window](docs/proposals/window-design.md), [composer](docs/proposals/composer-design.md), [tooltip](docs/proposals/tooltip-design.md) and [popover](docs/proposals/popover-design.md) | 20.8 h |
| | **Total** | | **20.8 h** |

## `1.0.0-preview.27`

*December 3, 2026*

### Breaking changes

- **`FormaDateTimePicker`** takes a `TimeZone`, in place of `Offset`, so a `DateTimeOffset` entered takes the offset the
  zone has on the day and at the hour entered, and a bound value is entered as the zone's clock reads it. An hour the
  zone skips moves past the skip, and an hour it tells twice keeps the offset of a value entered in that hour, the
  earlier otherwise.
  - **Migration** — Pass a `TimeZone` in place of `Offset`.

### Added features

- **`CatalogResourceFilter`** gives the globs and the content types it was parsed from in `Globs` and `ContentTypes`, and
  `AcceptsAll` answers whether it takes every item of a `CatalogItemKind`, so a provider answering a slice from a
  database turns the filter into its query, as [the catalog's README](src/Framework/Forma.Framework.Catalog/README.md)
  sets out.
- **A store refuses a file for a reason of its own** with `FileRefusalReason.Other`, and a `FileRefusal` carries the
  store's own words for it in `Message`, a `LocalizableText` that `FormaFileUploader` shows beneath the file in place
  of its own sentence, as [the resources' README](src/Framework/Forma.Framework.Resources/README.md) sets out.
  `Forma.Framework.Resources` references `Forma.Framework.Localization` for it.
- **`FormaComboBox` and `FormaMultiSelect`** take an `OptionSearch`, which finds the options matching the text the reader
  typed once typing pauses, so a choice among thousands no longer hands the field every option. While the answer is on
  its way the list says it's searching, where more options match than it answers the list says how many, an option
  chosen from it stays shown for the value it carries, and the list offers to add the text only where none of the
  options it answers is named by it. `SelectOptionMatches` carries the options found and how many match in all.
- **`FormaSelect` and `FormaMultiSelect`** take a `ValueLabel`, as `FormaComboBox` does, naming a value no option holds,
  where `FormaSelect` showed its placeholder for one and posted no value from a static page, and `FormaMultiSelect`
  tagged one with its own text.
- **A `LinkTab`** takes a `Count`, which [`FormaLinkTabs`](docs/component-catalog.md#formalinktabs) draws after the tab's
  title, and a `CountLabel`, which a screen reader reads as the link's description, naming what the count counts.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 27 | The changes `1.0.0-preview.27` released | *Unknown* | 2.9 h |
| | **Total** | | **2.9 h** |

## `1.0.0-preview.26`

*December 3, 2026*

### Added features

- **`FormaDataView`** takes `FocusItemAsync`, which brings the item a key names back on screen with the focus once the
  items on their way have arrived, so a reader coming back to a list lands on the item they opened, as
  [the data view design](docs/proposals/data-view-design.md#virtualization-and-the-scroll-region) sets out.

### Fixed issues

- **A [labeled field](docs/component-catalog.md#formafield)'s resting label** stands centered on its box again, and over
  a `FormaTextArea` level with where a one-line field's rests, where it sat on the value's line at the box's lower edge
  and over the text area's first line.
- **A `FormaSortableList` nested in another's item** takes a press and a drag of its own handles, by mouse, pen or touch,
  as it takes their keys, where the press lifted the item of the list around it and the nested list kept its order.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 26 | The changes `1.0.0-preview.26` released | [Data view](docs/proposals/data-view-design.md) | 2.6 h |
| | **Total** | | **2.6 h** |

## `1.0.0-preview.25`

*December 2, 2026*

### Fixed issues

- **A wheel turned or a swipe made over a `FormaDataView` that grows with its page** scrolls the page, and so does one
  over a `FormaExplorer` flowing in a phone's page, where in Chromium the page stayed put. Over a view or an explorer
  that scrolls within a height of its own, a turn or a swipe past the end of its items goes on to the page.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 25 | The changes `1.0.0-preview.25` released | *Unknown* | 3.1 h |
| | **Total** | | **3.1 h** |

## `1.0.0-preview.24`

*December 1, 2026*

### Fixed issues

- **A control whose press, key or edit a script carries** is drawn as a static render draws it until that script has
  attached, as [render modes](docs/proposals/component-foundations-design.md#render-modes) sets out, so a reader never meets a
  control that looks ready and ignores them, on a page just turned interactive or once the control is added.
  `FormaDataView` stays busy, its region `aria-busy`, until the script acting on its items' presses and keys has
  attached, and a `FormaDataTree` is `aria-disabled` until then and until its own keys and presses are routed, where
  an item or a node pressed before then went unanswered.
- **`FormaSortableList`'s handles** stay disabled until its reordering has attached, where a handle took the focus and
  ignored its arrow keys.
- **`FormaComposer`'s rich text canvas** takes no edit until its edits have attached, where text typed into it before
  then was overwritten as they did.
- **`FormaToolbar`** draws an action whose shortcut the input router doesn't carry yet disabled until the registration
  carrying the shortcut has answered, as the toolbar first registers and once the host adds the action, where the
  shortcut pressed meanwhile went unanswered.
- **`FormaDateTimePicker`** reports a half left missing as the reader leaves the field after changing it before the
  field's scripts attached, where the report waited for the next leave or the form's submission.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 24 | The changes `1.0.0-preview.24` released | [Component foundations](docs/proposals/component-foundations-design.md) | 2.3 h |
| | **Total** | | **2.3 h** |

## `1.0.0-preview.23`

*November 30, 2026*

### Fixed issues

- **A Forma text field** registers its keys alongside its edits, so a key pressed while the edits attach, as on a page
  that has just become interactive, is answered, where it reached the browser unanswered: `FormaCommandPalette`'s
  arrows and Enter, `FormaNumberInput`'s steps, `FormaSearchBox`'s Enter, `FormaComboBox`'s and `FormaTimeBox`'s keys,
  and a `FormaComposer`'s shortcuts in plain text. The palette, the number input and the search box act on the text
  the field holds once its edits land, so a palette opened as its page became interactive no longer shows a query's
  results with its arrows unanswered.
- **`FormaComboBox`'s and `FormaTimeBox`'s keys** act on the text the reader typed before them, as the palette's do. An
  arrow pressed while an edit was on its way, or before the field's edits listened, moved through the list of the
  text before it, and the time box opened its list near the time held before.
- **A component registering with the input router as its page first becomes interactive** answers its keys as soon as
  the page holds its registration, where the registration waited for the router to answer the host's policy and
  routes, and a key pressed meanwhile went unanswered.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 23 | The changes `1.0.0-preview.23` released | *Unknown* | 1.3 h |
| | **Total** | | **1.3 h** |

## `1.0.0-preview.22`

*November 30, 2026*

### Added features

- **`FormaThemePicker` takes a `Layout`.** Its `ThemePickerLayout.Buttons` offers each theme and each scheme as a button,
  each group under its label, the choice in force pressed and checked, so the picker fits a menu, such as a header's.
  A button applies its choice as it's pressed: interactive, it switches the page in place, and rendered statically, it
  posts its choice to `MapFormaThemes()` beside the other in force, as [the theme design](docs/proposals/theme-design.md#the-picker)
  sets out. `ThemePickerLayout.Lists`, the lists with their Apply button, stays the default.
- **`FormaToggleButton`** takes a `Type`, so a toggle can submit the form it stands in.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 22 | The changes `1.0.0-preview.22` released | [Theme](docs/proposals/theme-design.md) | 0.5 h |
| | **Total** | | **0.5 h** |

## `1.0.0-preview.21`

*November 30, 2026*

### Breaking changes

- **A Forma field whose text can't follow the reader's edits says why.** A text longer than the field accepts says so,
  and keeps saying so while the reader's next edit is checked, until a text the field accepts arrives. A text lost on
  its way says it couldn't be confirmed, and the next action reading the field asks for it once more as it stands, so
  pressing the action again retries it unchanged, where only the reader's next edit asked for it. `TextChange.IsRefused`
  tells the two apart.
  - **Migration** — An editor calling `IComposerInteraction.ReportTextFault` passes the change's `IsRefused` beside
    `IsFaulted`, a handler of `FormaTimeBox.OnTextFaultChanged` takes the `TextChange`, and a language pack of a host's
    own translates "Your text is longer than this field accepts. Shorten it to try again." and "Your text couldn't be
    confirmed. Try again to send it as it is." in place of "Your text didn't arrive in full. Edit it to try again."
- **A toast can offer an action:** `IToastService.ShowAsync` takes a `ToastAction`, a label with the `Url` it goes to or
  the `Run` callback it runs, which `FormaToastContainer` draws as a button beside the message, within the toast's live
  region, as [the feedback services' README](src/Framework/Forma.Framework.Feedback/README.md#a-toasts-action) sets
  out. A toast with an action stays until it's dismissed or its action is used, and a toast the reader dismisses or acts
  on hands the focus to the toast beside it. `ToastMessage` carries the `Action`, and its `Duration` is `null` for such a
  toast.
  - **Migration** — A host's own `IToastService` takes the `action` parameter before the cancellation token, a call
    passing the token by position names it, and code reading `ToastMessage.Duration` reads a `TimeSpan?`.
- **`ICultureAddressing.GetAddress`** gives a page's address in a culture pair under the application's root, which
  `CultureRouter` answers in the route carrying the pair, so a component writes the page's own address in the reader's
  culture where switching in place leaves the document's base at the root.
  - **Migration** — An `ICultureAddressing` of a host's own implements it; one wrapping `CultureRouter` forwards it.

### Security

- **`AllowlistHtmlSanitizer`** writes a `<` that opens no complete tag as `&lt;`, so a tag left open at the end of the
  content, or one whose quoted value never closes, stays text, where it reached the page as typed and took the page's
  own markup after it as its end, keeping every attribute the policy refuses. A lone `<`, as in `2 < 3`, comes out as
  `2 &lt; 3`, which a browser shows as the same text.

### Added features

- **A theme** is a rule, `[data-forma-theme="its-name"]`, setting [the base tokens](docs/proposals/theme-design.md#the-base-tokens)
  and any token beside them, a color that differs by scheme written as `light-dark(light, dark)`. An element naming a
  theme in `data-forma-theme`, and a scheme in `data-forma-scheme`, `light`, `dark` or `system`, draws them in everything
  inside it, as [the theme design](docs/proposals/theme-design.md#how-the-tokens-are-scoped) sets out, and a page naming neither
  draws Forma's theme in its light scheme.
- **Forma's theme** draws a dark scheme, wherever an element names `data-forma-scheme="dark"`, or `system` on a device
  preferring dark, [held to the same targets](docs/proposals/theme-design.md#contrast): its gray scale runs from the paper,
  `#16191e`, to the ink, `#e6eaef`, over a canvas of `#0f1115`; `--primary-color` is `#1f6fd1`; the secondary solid is a
  mid gray under white; each role's ink is its solid 60% toward white; and the chart series take the dark values
  [the charts' README](src/Blazor/Forma.Blazor.Charts/README.md#colors-and-themes) lists.
- **A Blazor Hybrid application** holds one theme choice across its web views, as
  [the theme design](docs/proposals/theme-design.md#blazor-hybrid) sets out. `AddFormaWebViewIntegration()` registers the
  application's theme state and switch through `formaui-net.Framework.Themes.WebView`, which works with any web view
  that implements `IWebViewDocuments`, reads a host's `IThemePreferenceStore` as the first web view attaches and keeps
  each switch there, and a `FormaThemePicker`'s registration in each web view's scope through
  `AddFormaThemeCoordination()`, which a host registering `AddFormaThemeWebViewIntegration()` alone calls after it. A
  WPF or Windows Forms web view attached through `formaui-net.Framework.Themes.WebView2`, with
  `WebViewThemes.Attach(e.WebView.CoreWebView2)` in its `BlazorWebViewInitialized` handler, draws every document it
  creates in the choice in force from its first paint, and the document it shows follows each switch, as a MAUI web
  view on Android or Windows does once the application registers `formaui-net.Framework.Themes.Blazor.WebView.Maui`
  through `AddFormaThemeMauiIntegration()`. The host page links each theme's stylesheet, naming its theme, as a
  standalone app's does.
- **A standalone WebAssembly app's page** draws the reader's theme choice from its first paint: `ThemeBootstrap.js`, at
  `_content/forma/themes/scripts/ThemeBootstrap.js`, a classic script the host page loads after its themes' stylesheets,
  draws the choice its record in local storage names, or the default it names, as
  [the theme design](docs/proposals/theme-design.md#a-standalone-webassembly-app) sets out, and a runtime whose host page declares
  other themes or another default than its registration fails to start, naming each difference.
- **A page whose path differs by culture** is declared once, in `CultureRouterOptions.Pages`, a `CulturePage` naming its
  path in each culture and the address a culture without it leads to, as
  [the culture design](docs/proposals/culture-design.md#pages-with-a-path-in-each-culture) sets out. `CultureRouter.GetPath`,
  `GetUrl` and `Match` read and build its address in each culture, `GetDestination` names where it leads and whether
  that's a fallback, and `GetAlternates` lists it in each culture that has it. A destination a host's resolver leaves
  unnamed is the declared page's, and the routing middleware redirects a request at another culture's path to the
  page's own, `CultureMatch.IsFallback` telling a fallback, which leaves the query behind. The mapping a page publishes
  carries the declared pages, `CultureRouteMap.Pages`, from which its coordinator builds a switch's destination and a
  web view's, and a culture route page an interactive router lands at another culture's path replaces the address with
  its own, as it replaces an alias, as `CultureRouteScope` does where the router moves a page it keeps there.
- **[`FormaThemePicker`](docs/proposals/theme-design.md#the-picker)** offers the reader the registered themes and the System, Light
  and Dark preferences, each named in the reader's culture. Interactive, it switches the page at each change, listing
  only the themes whose stylesheets loaded; rendered statically, it is a form with an Apply button, posting the choice
  to `MapFormaThemes()`. It leaves the theme list out where one theme is registered. `formaui-net.Blazor` now references
  `formaui-net.Framework.Themes.Browser.Interop`.
- **A switch** changes the page's theme in place, in every runtime on it: `IThemeSwitch.SwitchAsync`, which
  `AddFormaServerIntegration()` and `AddFormaWebAssemblyIntegration()` register, requests it through the page's theme
  coordinator, `formaui-net.Framework.Themes.Browser.Interop`, which keeps the choice in the browser's record and a
  host's store in order and delivers it to each runtime's `IThemeState`, as [the theme design](docs/proposals/theme-design.md#switching-in-place)
  sets out. `formaui-net.Framework.Themes.Blazor.WebAssembly` registers a WebAssembly runtime with it.
- **`formaui-net.Framework.Themes.Blazor.Server`**, which `AddFormaServerIntegration()` registers, draws a server-rendered
  page in the reader's theme choice from its first paint, as [the theme design](docs/proposals/theme-design.md#the-choice-a-request-starts-in)
  sets out: `UseFormaThemes()` resolves each request's choice from a host's `IThemePreferenceStore`, the browser's
  record and the default, `FormaPageHead` links every registered theme's stylesheet and publishes the theme marker, a
  host's `App` writes the choice on `<html>` through `ThemeAttributes`, `MapFormaThemes()` takes a switch a statically
  rendered page posts, `ServerIntegrationOptions.GivenThemeChoice` gives a request a choice its page keeps nothing of,
  and `VaryByFormaTheme()` varies a host's output cache.
- **`AddFormaThemes`**, in `formaui-net.Framework.Themes`, registers the themes a host offers its readers, each a
  `ThemeDefinition`, and the `ThemeChoice` a reader starts in, as [the theme design](docs/proposals/theme-design.md#the-registration)
  sets out; `AddFormaUIServices` registers Forma's own two, `FormaThemes.Forma` and `FormaThemes.HighContrast`, and
  starts a reader in Forma's theme in the System preference. The package holds the rest of the theme system's
  contracts beside them: `ThemePreference`, `IThemeState`, `IThemeSwitch` and `IThemePreferenceStore`.
- **[`FormaThemeScope`](docs/proposals/theme-design.md#a-part-in-a-theme-of-its-own)** draws its content in a `Theme`, a `Scheme` or
  both of its own, whatever its surroundings', through an element laid out as though it weren't there. `Scheme` is a
  `ColorSchemePreference`, `System`, `Light` or `Dark`, new in `formaui-net.Framework.Themes`, which
  `formaui-net.Blazor` now references.
- **`formaui-net.Framework.Themes.Testing`** holds a theme to [the theme design's contrast targets](docs/proposals/theme-design.md#contrast)
  in a host's tests: `ThemeContrast.MeasureAsync` measures every pair of tokens they name in each color scheme, on a
  Playwright page, as the browser draws them, on each backdrop and the popover's surface, a pressed toggle's label among
  them, and reports each with its ratio and its target. `ColorSchemes`, the schemes it takes, is in the new
  `formaui-net.Framework.Themes`.
- **[The culture coordinator](docs/proposals/culture-design.md#the-coordinator)** runs on the page state synchronizer,
  `formaui-net.Framework.State.Browser.Interop`, which synchronizes a shared state value across the runtimes on one Blazor
  page and comes with `formaui-net.Framework.Culture.Browser.Interop`. Its script, served at
  `_content/forma/state-sync/scripts/PageStateSynchronizer.js`, exports `PageStateSynchronizer` and
  `PageStateRegistration`. `CultureCoordinatorRegistration` derives from its `PageStateRegistration`, and a culture's
  switches keep every rule they follow.
- **A Blazor Hybrid application's culture coordinator** accepts its switches through the `ApplicationStateSynchronizer<TValue>`
  of `formaui-net.Framework.State.WebView`, which synchronizes a shared state value across an application's web views,
  each following it through a `WebViewStateFollower<TValue>`, and comes with `formaui-net.Framework.Culture.Blazor.WebView`.
  `ApplicationCultureCoordinator.Synchronizer` is the culture's synchronizer, and a culture's switches keep every rule
  they follow.

### Changed behavior

- **An action reading a form, its submit or a `FormaButton` that reads it**, acts on the text as the reader left it when
  they pressed it, as [the edit boundary](docs/proposals/browser-transfer-design.md#the-edit-boundary) sets out. An edit the
  reader makes in the form while the action waits for its fields ends the action, as one made while the browser holds
  the form's submission does, where the action ran with the newer text; pressing it again acts on that text.
- **Every token but the base tokens** is declared under `:where(:root, [data-forma-theme])`, so a host's own value for a
  token wins whichever stylesheet loads first.
- **The shadows, `--shadow-color` and `--shadow-small` to `--shadow-large`**, are cut from black in a dark scheme.
- **Forma's light scheme** meets [the theme design's contrast targets](docs/proposals/theme-design.md#contrast), which changes how every
  page draws:
  - `--gray-500` is `#677077` and `--gray-600` is `#495361`, so secondary and quiet text read on the canvas;
  - `--success-color` is `#208738` and `--info-color` is `#2d76cd`, so white reads on them;
  - `--warning-ink-color` is the warning solid 53% toward black, where it was the warning emphasis;
  - `--border-emphasis-color`, a field's border, is `--gray-500`, where it was a translucent tint of `--gray-600`;
  - `--focus-color` is the opaque `--primary-color`, where it was the primary at 35%.

  A host that set any of these keeps its own value.
- **`--warning-fg-color`, the text on the warning solid**, is `--black-color` in both schemes, where it was `--gray-800`.
- **Forma High Contrast, `forma-high-contrast.css` beside the tokens**, is a theme of its own, `forma-high-contrast`, in a
  light and a dark scheme: every text, each role's ink and each role's fg past 7:1, every border and the focus ring
  past 3:1, and every state shown by a solid fill.
- **A popover draws `--popover-bg-color`, outlined all round by `--popover-border-color`:** the raised backdrop and
  `--border-color` in a light scheme, and a step toward the ink in a dark one. Every popover a component opens takes
  them: the drop-down and share menus, the lists of `FormaSelect`, `FormaMultiSelect`, `FormaComboBox` and
  `FormaTimeBox`, the calendars of `FormaDateBox` and `FormaDateRangePicker`, the data grid's column options, the
  explorer's selection review, the composer's emoji picker and selection bar, and a chart's readout. The lists and
  calendars gain the edge, and the column options and the selection review, which drew no surface, gain both.
- **[The charts design](docs/proposals/charts-design.md#decision-summary) states the distance its series are validated apart by:** 8 in
  protanopia and deuteranopia, and 15 in full color vision.

### Fixed issues

- **`FormaCommandPalette`'s arrows and Enter** act on the results of every letter typed ahead of them, where a slow
  connection could leave them acting on an earlier query's, Enter running a command other than the one shown, and an
  Enter arriving once a command has closed the palette runs nothing.
- **[`FormaTooltip`](docs/proposals/tooltip-design.md)'s script** has loaded by the time Blazor starts, since Blazor's start waits for
  it to load or fail, so a tap as soon as a page turns interactive shows a control's tooltip. A control the pointer
  already rests on when the script arrives shows its tooltip after the same short delay, where it showed nothing until
  the pointer left the control and came back.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 21 | The changes `1.0.0-preview.21` released | [Theme](docs/proposals/theme-design.md), [culture](docs/proposals/culture-design.md), [browser transfer](docs/proposals/browser-transfer-design.md), [charts](docs/proposals/charts-design.md) and [tooltip](docs/proposals/tooltip-design.md) | 14.6 h |
| | **Total** | | **14.6 h** |

## `1.0.0-preview.20`

*November 26, 2026*

### Fixed issues

- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)'s items** pass beneath its header on a phone, where a card's
  actions stood over the header as the card scrolled under it.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 20 | The changes `1.0.0-preview.20` released | [Explorer](docs/proposals/explorer-design.md) | 1.2 h |
| | **Total** | | **1.2 h** |

## `1.0.0-preview.19`

*November 26, 2026*

### Added features

- **`FormaPopover`** opens with the focus on the first or the last of its controls, `OpenAsync(trigger, PopoverFocus)` and
  `ToggleAsync(trigger, PopoverFocus)`, `FocusSelector` naming which, landed by the browser as the popover shows, so no
  key the reader presses next comes before it. `PopoverFocus` is in `Forma.Framework.Browser`.

### Changed behavior

- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)** has no height of its own on a phone, a viewport under 40rem wide,
  or under 40rem tall beneath a coarse pointer, so its items are the page's own list, its header staying at the top of
  what scrolls them, `--forma-explorer-header-inset-block-start` below a host's own bar. A height the host gives it,
  `--forma-explorer-block-size`, keeps it a box.
- **[`FormaDataGrid`](docs/proposals/data-view-design.md#at-a-narrow-width) holding a narrow row's parts** gives way by priority, as
  one holding none does, and turns narrow below `36rem` of its own width, as the list and the cards do, or where the
  columns it never drops no longer fit, where it turned narrow wherever a column would drop, a desktop's pane among
  them, and kept its columns and its actions column on a phone where they fit. A narrow row of the grid or the list
  stands a touch target tall under a coarse pointer, and the grid's narrow head holds its menu at its end.

### Fixed issues

- **`FormaDropDownMenu` and `FormaExplorer`'s review of the selection** open that way, where the focus came a round trip after
  the menu showed and could move away from an item a press had just focused; the menu's keys move on from the item a
  press focused, where they moved on from the one the menu last focused.
- **[`FormaLineChart` and `FormaBarChart`](docs/proposals/charts-design.md)** label their values in a gutter at the plot's inline
  start, as wide as the longest label, their marks and time axis standing past it, where the labels stood over the
  marks and covered a line's start on a phone.
- **[`FormaVirtualize`](docs/proposals/virtualization-design.md#sizes-and-measurement)** follows the nearest ancestor that scrolls its
  list now, or the page where none does, chosen again as it measures, where it took the nearest ancestor that could
  scroll and, in a container that grew with its content, drew every item.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 19 | The changes `1.0.0-preview.19` released | [Explorer](docs/proposals/explorer-design.md), [data view](docs/proposals/data-view-design.md), [charts](docs/proposals/charts-design.md) and [virtualization](docs/proposals/virtualization-design.md) | 1.5 h |
| | **Total** | | **1.5 h** |

## `1.0.0-preview.18`

*November 26, 2026*

### Added features

- **[`FormaDataGrid`](docs/proposals/data-view-design.md#at-a-narrow-width)** takes `ThumbnailTemplate`, `ItemTemplate` and
  `ActionsTemplate`, and given them, a grid too narrow for its columns draws each item as its thumbnail, its name and
  its detail, on two lines or three, each cut short rather than wrapped, drawing its columns again once its width
  holds them. `FormaExplorer`'s details do. At a narrow width `FormaDataList` stacks an item's name above its detail,
  in one column, and it takes `ActionsTemplate`.
- **At a narrow width a data view** draws no standing boxes and no actions column. It draws its boxes while the reader is
  selecting, `Selecting` with `SelectingChanged`, which a long press on an item starts, checking it, as does an item a
  box checks; a menu of three dots at the view's head offers Select, Stop Selecting and Select All, and the host's
  `SelectionCommands`, `DataViewCommand<TItem>` records each enabled where it can act on every selected item and
  saying why where it can't, which `OnSelectionCommand` runs on the selected items. A swipe toward a row's inline
  start shows the row's own actions, which the keyboard's focus on the row shows too. `FormaExplorer`'s selection
  mode starts selecting.
- **`FormaFilePicker` and `FormaImagePicker`** take `TouchPrompt`, the prompt a coarse pointer reads, which speaks of
  choosing alone, "Tap to choose files" or "Tap to choose images" unless a host gives another.

### Changed behavior

- **Under a coarse pointer a strip that scrolls behind arrows**, `FormaTabs`' and `FormaLinkTabs`' among them, scrolls by a
  swipe, its arrows left to a fine pointer, and fades the end its content continues past rather than cutting a title
  under an arrow.
- **`FormaSelect`, `FormaMultiSelect`, `FormaDateBox` and `FormaDateRangePicker`** mark their trigger with the chevron icon
  `FormaComboBox` draws, where they drew a "▾" character.
- **`FormaTextArea`** draws no resize grip under a coarse pointer, which a finger can't drag.
- **Under a coarse pointer `FormaToggleSwitch`** stands at its row's end, its label at the start, so a column of switches
  lines up.
- **`FormaDataView`'s Load More** is a secondary button, drawn as one, where a ghost button read as text.
- **Under a coarse pointer `FormaComposer`'s bars** stand in one row a finger swipes, where each stood a row of its own.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 18 | The changes `1.0.0-preview.18` released | [Data view](docs/proposals/data-view-design.md) | 2.6 h |
| | **Total** | | **2.6 h** |

## `1.0.0-preview.17`

*November 26, 2026*

### Breaking changes

- **`FormaImagePicker`** takes the image types its options' `Accept` names, such as `image/jpeg` or `.jpg`, declining any
  other image as a disallowed type, and every image type where it names none; it set `Accept` to `image/*` whatever
  the host gave. An `Accept` naming a type that isn't an image throws an `ArgumentException`, where the picker took
  every image in its place.
  - **Migration** — Leave `Accept` unset on an image picker that took a type other than images.
- **Every style Forma writes from data** takes it as a typed CSS value, as
  [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out. `CssStyleBuilder.Add` takes a
  declaration's value as a `CssLength` or a `CssColorValue`, conditionally for a length, and `AddDeclarations` adds
  CSS text, which `Add` took as a string. `ToolbarOption.Swatch` is a `CssColorValue`, where `FormaToolbar` wrote the
  string it was given into its style.
  - **Migration** — Pass a length or a color to `Add`, call `AddDeclarations` for CSS text, and give a swatch as a
    `CssColor` or a theme's property.
- **An action or a dismissal an `InputRegistration` refuses** is logged under the component that owns the registration,
  its category and its identity, as [the security design](docs/proposals/security-design.md#two-kinds-of-input) sets out, where
  it was logged under `InputRouter`. `InputRegistration` takes the owner's `IJSEnvironment` after the router.
  - **Migration** — Pass a component's `Context.JS`, or the environment a service builds for itself.
- **`JSModule`'s `TryInvokeAsync<TValue>` and `TryInvokeJsonAsync<TValue>`, and `JSInterop`'s `InvokeAsync<TValue>` and
  `InvokeJsonAsync<TValue>`**, read what a script answers through the `JsonTypeInfo<TValue>` the caller passes, refusing
  an answer that isn't one, and `JSModule.TryInvokeReferenceAsync` answers a JS object's reference.
  - **Migration** — Pass the contract of the type a call reads, from a `JsonSerializerContext` of your own, and call
    `TryInvokeReferenceAsync` where a call read an `IJSObjectReference`; `TryInvokeJsonAsync` and `InvokeJsonAsync`,
    which answered a `JsonElement`, take the contract of the type they read in its place.
- **`FormaFileUploader`** reads a file up to `FileUploaderOptions.MaxFileSize`, 10 MiB unless a host sets another, as
  [the security design](docs/proposals/security-design.md#limits) sets out. A file the browser says is larger is refused as too
  large before any of it is read, and one that runs past the cap fails, where the uploader read every file to the size
  the browser gave. `FormaExplorer`'s uploads are capped at `Constraints.MaxFileBytes`, or at the uploader's cap where it
  is zero, and `FormaComposer`'s attachments at the picker's `MaxFileSize`, or at the uploader's cap where it sets none;
  each refuses a larger file as it is picked.
  - **Migration** — A host storing larger files raises the cap:
    `new FileUploaderOptions { MaxFileSize = 100 * 1024 * 1024 }`, `CatalogConstraints.MaxFileBytes` for an explorer, or
    `FileUploadPluginOptions.Picker`'s `MaxFileSize` for the composer.
- **A field's label** wraps onto as many lines as it needs, where one longer than its field was cut off with an ellipsis,
  as a long label at a phone's width was. [`FormaField`](docs/component-catalog.md#formafield) keeps room above the
  value for every line of a floating or a pinned label, so the field grows to hold it and keeps its height as the label
  floats. Its box draws what the input drew: the border, the fill, the focus ring, hover, the valid, invalid, disabled
  and read-only states, and a value the browser filled in, tinted by `--forma-input-autofill-bg-color`.
  - **Migration** — CSS that styled `.forma-field-input`'s border, fill or focus ring inside a field whose label floats
    targets the field's box, `.forma-field-box-floating-label`, which reads the same `--forma-input-*` properties; an
    input standing outside such a field draws its own as before.

### Security

- **`AddressPolicy`** decides which addresses may be written where, by what each is to its element, a link or a source of
  one kind, as [the security design](docs/proposals/security-design.md#what-forma-writes-into-a-page) sets out.
  `RichContentMarkupPolicy` judges an address by the element it belongs to, so a document's link keeps no `data:` or
  `blob:` address, its image no `mailto:` or `tel:` one, and its video or audio only a `data:` address of its own kind.
  `FormaComposer`'s link and image dialogs refuse an address their element doesn't allow, and `FilePlayerProvider` plays
  a `data:` address only of a video.
- **A component writes an address its kind doesn't allow**, `javascript:` and `vbscript:` among them, inert: the element
  keeps its text and takes no address, and the component's log records the refusal at `Debug` by the address's scheme.
  Links hold to it in `FormaButton`, `FormaDropDownMenuItem`, `FormaShareMenu`, `FormaBreadcrumb`, `FormaLinkTabs`,
  `FormaStepper`, `FormaFileViewer`'s Open and Download, `FormaVideoPlayer`'s link to a service's page and
  `FormaComposer`'s attachments, where a link that downloads may also take a `blob:` or `data:` address. A component of
  a host's own holds an address to the same rule through `Context.GetAllowedAddress`.
- **A source a component fetches** takes a relative, `http`, `https` or `blob:` address, or a `data:` address of its
  element's own kind, and a frame's or an object's no `data:` address at all: `FormaFileViewer`'s picture, audio, page
  and document, `FormaVideoPlayer`'s placeholder, captions and the frames a provider gives it, `FormaEmoji`'s image and
  sheet, and `FormaExplorer`'s thumbnails. A source its kind doesn't allow is written inert, and where the component has
  a state for having none it shows it: `FormaVideoPlayer` says the video is unavailable, `FormaEmoji` draws the emoji in
  the reader's font, and a thumbnail draws its kind's glyph.
- **`AllowlistHtmlSanitizer`** drops an address that can run script, `javascript:`, `vbscript:` and a `data:` address of
  anything but a raster image, a video, audio or captions, under any markup policy, as it drops an event handler, so a
  host's `IMarkupPolicy` narrows what's kept and never lets one through. `AddressPolicy.CanRunScript` tells such an
  address.
- **`FormaComposer`** sanitizes, through the registered `IHtmlSanitizer`, a document a converter produced and one the
  host's `History` holds, and the markup a template or a plugin writes into its canvas. A stored file a plugin puts
  into it at an address its element doesn't allow goes in as its name alone.
- **Markup pasted into `FormaComposer`'s canvas** keeps a link or a source only at an address its element's kind allows,
  read as the browser reads it, so a `javascript:` address behind a control character or split by a tab no longer
  stands in the canvas until the document is sanitized.
- **What the browser sends that can't be used** is refused and logged at `Debug` under the component that received it, as
  [the security design](docs/proposals/security-design.md#two-kinds-of-input) sets out, where it threw back at the browser or,
  rendered, ended the circuit on the Server and the application in Blazor Hybrid. Among what ended it were a size past
  any number in a `FormaFrame` placement, a `FormaSplitter` drag, a `FormaVirtualize` viewport, a `FormaFreezePane`
  state or a `FormaDataGrid` column's width, and a year past any date in `FormaCalendar`'s dropdowns.
- **`InputRegistration`** performs only an action a route of its profile names, carrying an input of a known family with
  finite coordinates, and a dismissal only with a behavior and a reason the router has; the host's routes reach
  `IInputActionHandler` the same way.
- **The typography plugin** previews a font family on its own label only where the family is a list of family names, so
  a family from a host's options that isn't one, such as one carrying a declaration of its own, is offered unpreviewed.
- **A culture name the page's culture coordinator delivers that the platform defines no culture by**, such as `qq-ZZ`,
  is refused and logged at `Debug` before the application's `ICultureProvider` is asked for it, as
  [the culture design](docs/proposals/culture-design.md#the-applications-cultures) sets out, where the provider was asked and
  its failure logged at `Error`, and where, with no provider, the platform made a culture up for the name. No message
  the culture coordination or culture routing logs above `Debug` names a culture, a route's token or an address the
  browser sent.
- **`JSTransfer.ReadJsonAsync<TValue>`** reads what the browser sent through the transfer as a type of the receiver's own,
  and `JSTransfer.Deserialize` reads JSON the browser sent otherwise. Each refuses a value that isn't the type, a
  number past what a double holds among them, with a `JSTransferException` whose `IsRefused` is true, as a transfer
  carrying no value and a text escaping half a surrogate pair are refused now too.
- **What a script answers a call Forma makes** is refused and logged at `Debug` where it isn't the value the call reads,
  as [the security design](docs/proposals/security-design.md#two-kinds-of-input) sets out. A `FormaFreezePane` whose first state
  carried a frozen extent past any number ended the circuit on the Server, and a malformed answer to the DOM watcher's
  or engine's calls was logged as a `Warning`. `JSTransfer.Deserialize` and `ReadJsonAsync<TValue>` read every number
  strictly, whatever the contract allows, so a text such as `"Infinity"`, which the web's defaults read as a number, is
  refused too.
- **`FormaSlider`** keeps its value where the browser sends one outside its bounds, which it took, or one it can't read,
  for which it fell to `Min`. `FormaColorPicker`'s swatch shows the color the picker holds, never the text typed.
- **A text field's maximum length** holds in .NET as it does in the browser: `FormaTextBox`, `FormaTextArea` and
  `FormaColorPicker` take no edit that lengthens their text past it, nor a whole text longer than both it and the text
  they hold, which only a browser ignoring the attribute sends, and the field says its text didn't arrive, as it does
  for any text it can't follow. An edit standing more than 256 revisions ahead of the field's text is refused the same way.
- **`FormaVirtualize` draws no more than a screen shows, whatever the browser reports:** a viewport taller than 30,720
  pixels, an 8K screen turned upright at the browser's smallest zoom, is taken at that height, and an item measured at
  less than a pixel leaves the size measured before.
- **`FormaDataView`** reads a selection gesture's list of tokens up to the length naming each item it holds a token for
  takes, where it read up to `JSTransferOptions.MaximumLength`, and a range past the items a source that can't count
  has answered asks it for no more of them.

### Added features

- **Forma runs under a strict Content Security Policy**, as [the README](README.md#a-content-security-policy) sets out:
  `FormaPageHead` takes the request's nonce as `Nonce`, which the import map Blazor renders inline carries, so a
  policy allowing no other inline script and no `eval` serves every page.
- **[`FormaTooltip`](docs/proposals/tooltip-design.md)** is a short text describing a control, shown beside it on hover, focus and
  tap, which the control names in its `aria-describedby`. The browser interop's initializer shows it on every page, a
  statically rendered one and a web view's among them; Escape and a press elsewhere hide it.
- **A control disabled with a reason** stays reachable and says why, as [the tooltip design](docs/proposals/tooltip-design.md) sets
  out: `FormaButton`, `FormaToggleButton`, `FormaCloseButton`, `FormaEyeButton`, every input that takes `Disabled`, the
  drop-down and overflow menus and their items, `FormaToolbar` and `FormaStatusStrip`, `FormaSortableList` and
  `FormaComposer` with its bars and presets take a `DisabledReason`, and `ToolbarItem`, `SelectOption` and `ShareAction`
  carry one beside `IsDisabled`. Such a control writes `aria-disabled` in place of `disabled`, does nothing when
  pressed or typed into, shows its reason as its tooltip and is described by it; an input keeps its value, posted as a
  read-only one's is. A button showing its reason drops a host's `title`, so the reason is the one tooltip it shows.
  `FormaDataView` takes `ItemDisabledReason`, a disabled item in any of its views showing its reason as such a
  control does, and `ICatalogItem` and `CatalogItem` carry a `DisabledReason` the explorer shows.
- **`FormaDropDownMenu`** takes `Disabled`, where only a `disabled` attribute passed to its trigger disabled it; the
  attribute still does.

### Changed behavior

- **Every field** shows itself invalid at once, as `FormaTextBox` and `FormaNumberInput` did, where the others showed it
  only once modified.
- **`FormaPasswordBox`'s toggle** is a compact button, as every other button at a field's end is.
- **`FormaColorPicker`'s swatch** stands in a target of 24 pixels, or 44 under a coarse pointer, and its alpha row stands
  inside the field's box, as `FormaMultiSelect`'s tags do.
- **`FormaMultiSelect`'s search** finds an option by every word typed, in any order and whatever its case, accents or
  width, and lists the options in the order `FormaComboBox` ranks its own, where it found only an option holding the
  text as typed, ignoring case alone. It offers to add the text only where no option holds that name, accents aside.

### Fixed issues

- **In Blazor Hybrid, a web view's document** takes the language and direction of the application's latest switch, as
  [the culture design](docs/proposals/culture-design.md#one-culture-for-the-application) sets out. Two switches made while the
  web view was starting could reach it in the other order and leave it in the earlier one's, laying a Hebrew page out
  left to right. A culture route page's interactive landings, reported while its runtime registers, keep their order
  the same way, where the earlier of two could decide the page's culture.
- **Of two switches a circuit, a WebAssembly runtime or a web view with a culture of its own requests while it
  registers**, the later decides the culture, as [the culture design](docs/proposals/culture-design.md#the-coordinator) sets out,
  where the earlier could reach the page's culture coordinator last and be accepted after it. The earlier switch's
  task then completes as canceled, changing nothing.
- **Components** refuse a parameter they can't honor as soon as it's set, as [the security design](docs/proposals/security-design.md#two-kinds-of-input)
  sets out: `FormaExplorer`'s negative `TotalCount` or `TotalBytes` and a `PageSize` below one, `FormaSplitter`'s
  `PixelsPerUnit` and `FormaDataCards`' `CardSize` of zero or less, and `FormaDateTimePicker`'s `Offset` of a part of a
  minute or more than fourteen hours, which a `DateTimeOffset` can't hold. An earliest date or value after the latest,
  on `FormaCalendar`, `FormaDatePicker`, `FormaDateRangePicker`, `FormaDateTimePicker` and `FormaNumberInput`, throws
  an `ArgumentOutOfRangeException` naming the earliest, where it threw an `ArgumentException` naming neither.
- **`FormaFilePicker`** leaves out a file the browser describes with no name, no type or a size no file has, and
  `FormaFileUploader` fails one of such a size before reading it, where either threw.
- **A composer plugin's module declared at a relative address** loads from the page's base, as its stylesheet does, where
  it was read against the address of Forma's own script and wasn't found.
- **`FormaPasswordBox`** stands outside a form, as the other inputs do, where it threw an `ArgumentNullException` for
  `editContext` as it was drawn.
- **A data view** hands the focus to the item after one a command took away, else the one before, else the empty state's
  first control, where the command was confirmed in a dialog first, as [the data view design](docs/proposals/data-view-design.md)
  sets out: the dialog handed the focus back to the control that opened it, which had gone with its item, and left it
  on the page's body. A popover whose trigger went the same way hands the focus on as well.
- **Every script Forma ships** is a `.js` file, where 42 of its modules were `.mjs` files, which a MAUI application's file
  server on Windows serves as a download a browser won't run as a module, so a popover, a select, a menu and every
  component built on the DOM watcher and engine work in a MAUI application on Windows.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 17 | The changes `1.0.0-preview.17` released | [Security](docs/proposals/security-design.md), [culture](docs/proposals/culture-design.md), [tooltip](docs/proposals/tooltip-design.md) and [data view](docs/proposals/data-view-design.md) | 13.1 h |
| | **Total** | | **13.1 h** |

## `1.0.0-preview.16`

*November 24, 2026*

### Breaking changes

- **A `LinkTab`** stands at the strip's far end by `IsTrailing`, named as a data record's flags are.
  - **Migration** — Set `IsTrailing` where a tab set `Trailing`.

### Added features

- **`FormaStepper`'s current marker** takes its fill and border from `--forma-stepper-current-marker-bg-color`, the active
  color where it's unset, so a theme can fill it in a shade its number reads on apart from the completed steps' marks.

### Changed behavior

- **Every component** draws a role's color as text or a mark on the paper in the role's `-ink-color`, so a dark theme that
  sets the ink reads them: the current tab of `FormaTabs`, `FormaLinkTabs` and `FormaEmojiPicker`, `FormaBreadcrumb`'s
  links, `FormaStepper`'s completed steps, a field's error, required mark and valid or invalid border, a selected
  option's or menu item's check, a selected item of the data view, a destructive menu item and the explorer's folders
  among them. In the light theme they take the emphasis, a little darker than the solid several drew in.

### Fixed issues

- **A read-only `FormaComboBox` holding no value** offers no option to choose on a statically rendered page, where it offered
  every option the browser's own list could post.
- **A `FormaComboBox` taken away while its first render still registers its keys** goes without an error, where the error
  ended the circuit on the Server and the application in Blazor Hybrid.
- **Under a coarse pointer, the text of `FormaComboBox`, `FormaTimeBox`, `FormaDateBox` and `FormaDateRangePicker`** keeps
  clear of the button at the field's end, which grows to a touch target there.
- **`FormaLineChart` and `FormaBarChart`** refuse a point's value or a threshold that isn't a finite number with an
  `ArgumentException` naming the series and the point's time, where drawing such a value failed.
- **In forced colors a chart** draws every series, mark and legend key in the text color, where a bar's and a mark's key
  could vanish, and a printed chart keeps its bars, markers and keys, each bar but the first in a texture of its own, as
  [the charts design](docs/proposals/charts-design.md) sets out.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 16 | The changes `1.0.0-preview.16` released | [Charts](docs/proposals/charts-design.md) | 3.5 h |
| | **Total** | | **3.5 h** |

## `1.0.0-preview.15`

*November 23, 2026*

### Breaking changes

- **Every role takes a fifth member, `-ink-color`:** its color as text and marks on the paper or on its subtle tint, such as
  a link, the combo box's offer to add text, or a badge's label. It is the role's `-emphasis-color` in the light theme,
  and a dark theme sets the two apart, the ink a shade light enough to read on dark paper and the emphasis a fill dark
  enough under white text, as the README's theme contract sets out. `--link-color` is the primary ink, and
  `--link-hover-color` mixes it toward the text ink.
  - **Migration** — A theme that set a role's `-emphasis-color` for its text on dark paper sets its `-ink-color`
    instead.

### Added features

- **`FormaShareMenu`'s Copy Link, Print and the device's own share** work on a statically rendered page: the page's script
  enables each the browser can run, shows the device's share where the browser offers one, and runs the one pressed.
- **`ChartRange.SevenDays`** charts a week of one-day periods, and a chart fills the inline size it's given, holding
  `--chart-min-inline-size` where a host sizes it by its content, as a start-justified grid does.
- **`FormaLineChart` draws a span:** with `Range` set to `ChartRange.Span` it runs from `Start` to `End`, or from its first
  point's time to its last's where either is null, each point at its own time, and labels round steps of the calendar
  from minutes to years, as [the charts design](docs/proposals/charts-design.md) sets out. A `ChartPoint` carries a `Mark`, a
  `ChartMark` the line chart draws in a shape of its own and keys in the legend, and a `Note`, each given beside the
  point's value in the readout and the table. A `ChartSeries` that `IsFilled` washes the area beneath its line,
  `IncludeZero` fits a line chart's scale to its values where it is false, and either chart's `ShowTable` puts its
  table behind a toggle every reader opens.

### Changed behavior

- **A statically rendered `FormaStepper`** shows its steps not current by their numbers alone where its names don't fit,
  as an interactive one does, the page's script measuring it.
- **`FormaComboBox`'s, `FormaSelect`'s and `FormaMultiSelect`'s lists** open at least as wide as their fields, so a list
  reads as its field's own. An anchored popover publishes its anchor's width as `--forma-popover-anchor-inline-size`.

### Fixed issues

- **A chart's table**, hidden from view for assistive technology, no longer widens a page narrower than its columns.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 15 | The changes `1.0.0-preview.15` released | [Charts](docs/proposals/charts-design.md) | 0.9 h |
| | **Total** | | **0.9 h** |

## `1.0.0-preview.14`

*November 23, 2026*

### Breaking changes

- **`FormaTextArea`** takes `ReadOnly`, as the text box and the number, currency, date and time fields do, and every
  labeled field draws a read-only element with the read-only fill. The fill's hook is `--forma-input-readonly-bg-color`,
  beside `--forma-input-disabled-bg-color`.
  - **Migration** — Rename `--forma-text-box-readonly-bg-color` where a theme sets it.
- **`CssColorValue` is a color as a style takes it:** a `CssColor`, which converts to one implicitly, or the custom
  property a theme defines one in, `CssColorValue.FromProperty("--success-subtle-color")`, rendered as `var(--name)`.
  A `StatusBadgeStyle`'s colors and `FormaStatusBadge`'s `Background` and `Foreground` are `CssColorValue`s, so a
  status follows the theme. Code passing a `CssColor` compiles unchanged.
  - **Migration** — To migrate code reading a style's `Background` or `Foreground` as a `CssColor`, read it as a
    `CssColorValue`.
- **An element's size** is a [DOM watcher](src/Framework/Forma.Framework.Browser.Interop/README.md#the-dom-watcher-and-engine)
  observation, `Geometry.WatchSizeAsync`, which reports the element's border box along its writing mode's axes as a
  `SizeState`, its `InlineSize` and `BlockSize` in CSS pixels, as the layout changes it.
  - **Migration** — An implementation of `IDomElementObservation`, which now declares `Geometry`, implements it.
- **`FormaExplorerThumbnail` takes the `Item` it depicts in place of its `Resource`.**
  - **Migration** — Pass the catalog item the resource came from.

### Added features

- **`FormaComboBox`** chooses one value from `Options`, a list of `SelectOption`s that narrows as the reader types: every
  word must start or appear in an option's label, ignoring case and accents, and a label starting with the text comes
  first. Typing changes only the text and the arrows only the active option; a value is committed when an option is
  chosen, or when the field is left on text naming exactly one option that can be chosen, and leaving on no text clears
  a value that can be empty. An `OptionFactory` adds text no option names: the list offers it, the factory creates the
  option or refuses it, and the field commits and shows the option it answers for as long as it holds that value. A
  value no option holds, such as a free name a saved record binds, shows the text `ValueLabel` gives it, else its own
  text in the culture. A polite status says how many options match, and a statically rendered page chooses in the
  browser's own list, which offers a value no option holds as it stands, so the form posts it back.
- **`FormaLinkTabs`** draws `Items`, a list of `LinkTab`s, as a strip of tabs that link to pages, in a navigation landmark
  named by `Label` and drawn as `FormaTabs` draws its strip. The tab of the page the reader is on is marked
  `aria-current="page"`, and it follows the page as the reader moves on. A tab is current where the page's address,
  without its query and fragment, is the tab's or, for a tab whose `Match` is `NavLinkMatch.Prefix`, lies beneath it; of
  several, the tab with the longest address is current. A tab carries an optional `Icon`, and a `Trailing` tab stands
  at the strip's far end. Every tab is a link, so a statically rendered page goes between pages through them.
- **`FormaLineChart` and `FormaBarChart`**, in the new package `formaui-net.Blazor.Charts`, draw one to four `ChartSeries` over
  a `ChartRange`, an hour of minutes, a day of hours, thirty days or thirteen months, ending with the period that holds
  `End` or now, as [the charts design](docs/proposals/charts-design.md) sets out. Each `ChartPoint` stands in the period holding its
  time on the clock of the host's `TimeProvider`, and a period without a value is a gap, never a zero. Either chart marks
  a `ChartThreshold`, the line chart fills a `ChartBand` between two series, and `ValueFormat` writes the values. A
  series keeps the color, the dash and the marker of its place, the colors the tokens `--chart-series-1-color` to
  `--chart-series-4-color`; a reader reads a period by hovering it or moving through the periods from the keyboard, and
  assistive technology reads every value as a table.
- **A `SelectOption`'s `IsDisabled` shows it without letting it be chosen:** `FormaSelect` and `FormaMultiSelect` draw it
  in the disabled tone and mark it `aria-disabled` or disable its box, the arrows and the type-ahead pass over it, a press
  chooses nothing, and the browser's own list a static page draws disables it unless it's the option chosen.
- **A `SelectOption`** carries an optional `Icon`, drawn ahead of its label in `FormaSelect`'s list and trigger and in
  `FormaMultiSelect`'s list and tags, and an `IconLabel`, which describes the option, or the trigger showing it, to
  assistive technology and follows the label in the browser's own list a static page draws.
- **`FormaTabs` and `FormaLinkTabs` keep their current tab in view:** a strip whose active or current tab lies past its
  width scrolls it into view as the strip is drawn, as an arrow appearing narrows it, and as another tab becomes
  current, while a strip the reader scrolled stays put. A freeze pane keeps any element of its content in view this way
  through `FreezePaneOptions.CurrentSelector`, and a DOM engine's scroll interaction through
  `ScrollInteractionOptions.CurrentSelector`.
- **[`FormaShareMenu`](docs/component-catalog.md#formasharemenu) shares from a statically rendered page:** its trigger
  opens the browser's own popover, where the networks, the email and the download are links, and the commands a script
  runs are drawn disabled. Its trigger was disabled.
- **`FormaCommandPalette`** searches the commands a host hands it as `PaletteCommand`s, each a name, the `Place` it lives,
  an optional `Icon` and the `Url` it goes to or the action it `Run`s, in a dialog the host opens through `Open`, from a
  button or from a shortcut it routes. Every word typed narrows the commands to those whose name or place holds it,
  ignoring case and accents, a name starting with the query first; the arrows move through them, Enter or a press runs
  one, closing the palette first, and Escape closes it, the focus going back to where it was opened from. A polite
  status says how many match, and on a phone the palette fills the screen.
- **A [`FormaDialog`](docs/component-catalog.md#formadialog) given `FullScreenOnPhone`** fills the viewport, without
  corners, where the viewport is a phone's.
- **`FormaStepper`** draws the steps of an ordered flow as a numbered strip, marking the one the reader is on with
  `aria-current="step"`, its number filled and its name strong. A `StepperStep` carries a step's label, a `Url` it
  links back to on every step but the current one, and `IsCompleted`, which draws a check in place of its number and
  says it is completed. Where its names wouldn't fit the width it is given, the steps not current show their numbers
  alone, their names still read by assistive technology, so the row never wraps.
- **A virtualizing [`FormaDataView`](docs/proposals/data-view-design.md#virtualization-and-the-scroll-region)** shows the items it
  hasn't drawn as loading, a muted shape pulsing where each will stand: a bar for each of a grid row's values and its
  box, a bar for a list's row, and as many cards as a row of cards holds. The items a scroll uncovers stand that way
  at once, before a circuit's round trip has drawn them, and the range it reaches while its slice is on its way. A
  column's `PlaceholderTemplate` still takes the bar's place in its cells. They stood empty, the scrolled-to range
  showing nothing until the slice answered.
- **[`FormaVirtualize`](docs/proposals/virtualization-design.md#sources)** draws the range a scroll reaches as placeholders while its
  slice is on its way, where it kept the range it left drawn until the slice answered, and each spacer carries the
  room it counts an item at as `--forma-virtualize-item-size`, so an owner can draw placeholders in it.
- **`--loading-bg-color`** is the tone of a shape standing for content still loading, a placeholder's.
- **`CurrencyCatalog.FormatAmount`** writes an amount in a named currency as the reader's culture writes money, with the
  currency's symbol in that culture and its minor units, a symbol ending in a letter standing a no-break space from
  the digits. The `C` format string writes the culture's own currency instead, and `¤` for a culture such as `en`
  that names no country.

### Changed behavior

- **[`FormaTabs`](docs/component-catalog.md#formatabs)** keeps its tabs on one line, the strip scrolling behind an arrow at
  each end they continue past, named Scroll Tabs Back and Scroll Tabs Forward. Tabs past the strip's width wrapped onto
  a second line.

### Fixed issues

- **`InputRegistration.SyncAsync`** returns once what is registered matches the latest sync, waiting for a registration
  still in flight, so a [`FormaPopover`](docs/component-catalog.md#formapopover) rendered again while its scope
  registers opens, and hands its content the focus, only once that scope routes the keys typed into it. A sync made
  while a registration was in flight returned at once.
- **A [`FormaFreezePane`](docs/component-catalog.md#formafreezepane), and every strip of tabs or commands built on one**,
  keeps the element holding the focus inside it in view as an arrow appearing beside it narrows it, where the focused
  element ended under the arrow.
- **A [`FormaExplorer`](docs/component-catalog.md#formaexplorer) held short** keeps its header whole while its upload
  panel is open, the media beneath it giving way first and the panel then scrolling what it holds. The
  panel kept its full height, pushing the media out of the explorer.
- **A [`FormaDataView`](docs/proposals/data-view-design.md#accessibility-keyboard-and-direction)** hands the focus of an item taken away, held by the
  item or by a control inside it, to the item after it, else the one before it, else the first control its empty
  state draws, as a command run from a row's menu deleting the row takes the row. The focus fell to the page.
- **A host's own routes**, those its `InputRouterOptions` declares and its `IInputActionHandler` performs, answer on every
  interactive page that renders a Forma component, from that component's first render. They answered only once a
  component on the page had registered with the [input router](docs/proposals/input-router-design.md).
- **A [`FormaToastContainer`](docs/component-catalog.md#formatoastcontainer)** dismisses a toast, and a
  [`FormaFileUploader`](docs/component-catalog.md#formafileuploader) redraws its time measurements, by the
  `TimeProvider` the host registers, as a data view times its announcement of a slow load. They used the system clock
  whatever the host registered.
- **A [`FormaExplorer`](docs/component-catalog.md#formaexplorer)** draws the still an item's host gives as its
  `ThumbnailSource`, whatever its kind, and a video's first frame where its item offers `View`, each marked in its end
  corner with its kind's glyph, which a video also shows while its frame loads and wherever the frame can't be drawn.
  A video and every kind but an image drew their glyph alone, and an image drew its own source whatever its
  `ThumbnailSource` named.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 14 | The changes `1.0.0-preview.14` released | [Charts](docs/proposals/charts-design.md), [data view](docs/proposals/data-view-design.md), [virtualization](docs/proposals/virtualization-design.md) and [input router](docs/proposals/input-router-design.md) | 15.8 h |
| | **Total** | | **15.8 h** |

## `1.0.0-preview.13`

*November 21, 2026*

### Fixed issues

- **A form input** takes the validation messages it reports out of its form as it is removed, such as a number past its
  `Max` or a password drawing on a forbidden term, so the form's `GetValidationMessages()` holds only those of the
  inputs it shows, and a host can hold its save while any stands. A removed input left them in the form for good, and
  still followed the form's validation.
- **A [`FormaTextArea`](docs/component-catalog.md#formatextarea)** scrolls its text beneath its floating label, which holds
  the band across the area's top, so a line past its `Rows` and the caret's line stay clear of the label, and its
  scrollbar starts below the band. The lines scrolled under the label, which was drawn over them.
- **A `FormaTextArea` showing its character count** floats the count inside its end corner, over the strip it keeps beneath
  its text, and scrolls the line being typed above that strip. The count stood below the area, and the strip stayed
  empty.
- **A [`FormaExplorer`](docs/component-catalog.md#formaexplorer)** keeps its header's rows whole however short it is held,
  so only its media scroll. The header shrank with the media once they overflowed the explorer, clipping its address
  bar and its toolbar, or on a narrow page its one row.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 13 | The changes `1.0.0-preview.13` released | *Unknown* | 0.6 h |
| | **Total** | | **0.6 h** |

## `1.0.0-preview.12`

*November 20, 2026*

### Breaking changes

- **A key's values** pair with the arguments its expressions name as well as its holes, in the order each name first
  appears, so a key can carry a value no hole writes, such as a gender:
  `L["[$ [Rider] gender; other: {Name} is the best climber; $]", rider.Gender, rider.Name]`. A key whose expression
  names an argument ahead of that argument's first hole, with another hole between them, pairs the argument earlier
  than it did.
  - **Migration** — Pass the values in the order the names first appear.
- **`PluralExpressionEvaluator`** is `LocaleExpressionEvaluator`, which evaluates gender expressions too, and its
  `Keyword` is `PluralKeyword`, beside `GenderKeyword` and the set of both, `Keywords`.
  - **Migration** — Rename the type and the property.

### Added features

- **A gender expression** chooses a string's words by whom it is about, as a plural expression chooses them by a count:
  `[$ [Rider] gender; female: Escaladora; other: Escalador; $]`. Its fields are `female`, `male` and `other`, and an
  enum value or a string selects the field its name spells, whatever its case, so `Gender.Female` and `"female"`
  select `female`; a null, or a name without a field of its own, selects `other`.

### Changed behavior

- **The Spanish locale pack** is written throughout in Latin American Spanish, addressing the reader as *tú*: the table
  menu's *Agregar Fila Arriba* and the three like it, the inputs' *Agrega un número.* and *Agrega un símbolo.*, the
  composer's six prompts starting *Ingresa…*, the explorer's *Video*, and the input router's *Presiona una tecla, haz
  clic o desplázate…*. They read *Añadir…*, *Añade…*, *Introduce…*, *Vídeo* and *Pulse una tecla, haga clic o
  desplácese…*, Spain's words, and the last one addressed the reader as *usted*.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 12 | The changes `1.0.0-preview.12` released | *Unknown* | 2.5 h |
| | **Total** | | **2.5 h** |

## `1.0.0-preview.11`

*November 18, 2026*

### Breaking changes

- **`TypographyPluginOptions.TextColors` and `HighlightColors`** are `TypographyColor`s, each a color's English name and
  its `CssColor`, and the color menus label each color by its name, which Hebrew and Spanish localize. They labeled
  each by its hex code, which a screen reader reads out character by character.
  - **Migration** — Name each color: `new TypographyColor("Red", CssColor.FromHex(0xd32f2f))`.

### Fixed issues

- **`ToolbarOption.IsTitleVerbatim`** marks a title that is a value shown as written, such as a font's name or a size, and
  the composer leaves such a title as it is. Its font families, font sizes, line heights, special characters and zoom
  levels are verbatim. It looked each of them up as a key, so the rich text editor's toolbar threw under
  `RequireMatchingLocalization` in a language other than English, and `Diagnostics` reported every one missing.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 11 | The changes `1.0.0-preview.11` released | *Unknown* | 0.4 h |
| | **Total** | | **0.4 h** |

## `1.0.0-preview.10`

*November 17, 2026*

### Breaking changes

- **The composer's selection bar** is named by the selection row's label, *Selection Formatting*, which Hebrew and
  Spanish localize. The row's label had no entry in either language, and the bar carried a label of its own,
  *Selection formatting*. `ComposerSelectionBar` takes the label as its first argument, `Label`.
  - **Migration** — Pass the row's label ahead of the items.
- **`ComposerGroups`** names the toolbar groups the composer provides, `Media` the first, and the composer titles one in
  its own words whichever plugin declares it, as it labels a row `ComposerRows` names. A plugin's other titles are read
  from the locale its `LocaleSourceType` names alone. The composer read every title there first and fell back to its
  own, so a plugin from another package joining the media group, as `ExplorerPlugin` does, threw under
  `RequireMatchingLocalization` in a language other than English, and `Diagnostics` reported the title missing. The
  image, video and explorer plugins put their commands in `ComposerGroups.Media`, whose identifier is
  `composer.media`.
  - **Migration** — A plugin that named the group `media` names `ComposerGroups.Media`.

### Fixed issues

- **An application a test runner hosts**, as `WebApplicationFactory` does, reads the locale packs and files its build
  recorded: where the entry assembly's build didn't mark it as the application, every loaded assembly whose build did
  is read before it. A test hosting the application read only the test assembly's, so the application's components
  rendered in English unless the test referenced the packs as well.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 10 | The changes `1.0.0-preview.10` released | *Unknown* | 1.6 h |
| | **Total** | | **1.6 h** |

## `1.0.0-preview.9`

*November 17, 2026*

### Added features

- **`LocalizationOptions.Diagnostics`**, a `LocalizationDiagnostics`, checks every lookup the JSON localization makes, in
  the lookup's culture and in each culture its `Cultures` names, and logs each key it doesn't find an entry for as a
  warning, once per factory: `AssemblyNotLocalized` where none of the sources holds an entry for any of the
  assembly's types in the culture or a culture it falls back to, `TypeNotLocalized` where the assembly holds some and
  the type doesn't, and `KeyNotLocalized` otherwise, each carrying `Assembly`, `Type`, `Key` and `Culture` as fields.
  A culture of the source language is left unchecked, and a file a checked culture can't read is logged as
  `LocaleFileNotRead`, leaving the lookup's text as it is. Under the checks, a plural argument that isn't a count is a
  warning in place of `Debug`, and `PluralExpressionEvaluator` takes them as its third argument.
- **Localization's log messages carry stable event ids:** 1 for a plural argument that isn't a count, 2 for a locale pack
  that could not be loaded, 3 for a host locale assembly that could not be loaded, 4 for an entry two files give
  different texts, and 5 to 8 for `AssemblyNotLocalized`, `TypeNotLocalized`, `KeyNotLocalized` and
  `LocaleFileNotRead`.
- **`LocaleEntries.IsEmpty`** says whether a source holds anything for an assembly's types in a culture.

### Fixed issues

- **`RequireMatchingLocalization`** accepts the key itself in a culture of the source language and in the invariant
  culture, where the key is the text a reader sees. It threw there for every key that no file listed, so an English
  host requiring localization threw on its first lookup.
- **`FormaPopover`** registers its input scope before the focus moves into its content, so a key typed while it opens is
  routed to it. A key that landed on the content before the scope was in place was routed nowhere, and a space typed
  into `FormaSelect`'s label as its list opened chose the option it landed on.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 9 | The changes `1.0.0-preview.9` released | *Unknown* | 1.2 h |
| | **Total** | | **1.2 h** |

## `1.0.0-preview.8`

*November 17, 2026*

### Breaking changes

- **A path a `.locale.json` states reads an assembly's names as paths:** a `/` the path writes is a folder, and the
  segments `$AnchorName` and `$ParentName` stand for are separated by a folder or a dot, as the default reading
  separates a name's parts, so `strings-es/Accounts.Admin.json` and `strings-es/Accounts/Admin.json` both stand for
  `Accounts.Admin`. A dot anywhere in an embedded name stood for a folder.
  - **Migration** — Give a file a project embeds through an item of its own, and a path reads, a `LogicalName` with the
    folders the path writes.
- **An application's files for other assemblies** are read beneath its root and a `/`, as the build names them, so a file
  the application embeds through an item of its own for another assembly is read only under a name of that form; the
  SDK's name for it, with every folder made a dot, was read as well.
  - **Migration** — Give the item a `LogicalName` of that form, or leave the file to the build.
- **`formaui-net.Framework.Browser`** holds the browser layer's abstractions, which `Forma.Framework.Browser.Interop`
  implements: the observation interfaces, the options and states the watcher and the engine take and report, the
  registrations a session holds with `DomRoot`, and `INativeOperations`. They were in the interop assembly's
  namespaces, `IDomRegistration`, `IDomRegistrationHost<TOptions>` and `DomRoot` were internal, a watch returned a
  `DomObservation<TOptions, TState>`, and `TextRange` was `TextEntry.TextRange`.
  - **Migration** — Import `Forma.Framework.Browser`, hold an observation as the `IDomObservation<TOptions, TState>` a
    watch now returns, and name `TextRange` alone.
- **MAUI's native operations** ship as `formaui-net.Framework.Browser.Maui`, in the namespace `Forma.Framework.Browser.Maui`,
  built on `formaui-net.Framework.Browser` alone. They shipped as `formaui-net.AddOns.Operations.Maui`, in
  `Forma.Framework.Browser.Interop.Operations.Maui`, with the browser interop assembly behind them.
  - **Migration** — Reference the new package, import its namespace and register it with
    `AddFormaBrowserMauiIntegration()`, which was `AddFormaMauiOperations()`.
- **`LocaleKeyAttribute`** is gone, the Locali linter reading the key `LocalizableText.For<TSource>` is given itself. It
  marked a parameter whose argument is a key looked up in the locale of the call's type argument.
  - **Migration** — Remove `[LocaleKey]` from a parameter. Locali 1.0.0-preview.21 checks the key a method takes as a
    parameter and passes to a lookup or to `LocalizableText.For` at each call of the method that writes it as text,
    against the type that call passes; a key the method looks up only on some paths, or changes first, stays reported as
    `LOC0208`.
- **The type whose locale files a component's `L` reads** is `LocaleSourceType`, on `FormaComponentBase` and
  `FormaInputBase<TValue>`, and the type whose locale files hold a composer plugin's titles and labels is
  `IComposerPlugin.LocaleSourceType`. Each was `LocalizationSourceType`.
  - **Migration** — Override or implement `LocaleSourceType`.
- **`ICultureScopeInitializer`** initializes culture support for a user scope where the render mode does not, through
  `Initialize()`. It was `ICultureScopeStart`, through `Start()`.
  - **Migration** — Implement or resolve `ICultureScopeInitializer` and call `Initialize()`.
- **`LocaleSource.FolderSeparator`** is gone, every source's names being paths, and `LocalePathMatcher` and
  `LocalePathBinder` take no separator.
  `LocaleSource.GetRootDir` answers a root a `.locale.json` names beneath its folder with `/` between the two, as
  `Contoso.Widgets/Strings`.
  - **Migration** — A source written against them drops its override, and a caller the argument.
- **The type-ahead of `FormaSelect`, `FormaDropDownMenu` and `FormaDataTree`** measures its pause between the times the
  keys were pressed, which `InputKeyInfo.Timestamp` carries, so a key that reaches .NET late, behind a slow connection
  or a list still opening, extends the label it was typed into. The pause was measured as each key was handled, and
  such a key started the label again. `TypeAhead` takes no clock, and its `Find` takes the `InputKeyInfo` typed in
  place of its character.
  - **Migration** — Create a `TypeAhead` with no argument and pass `Find` the key.

### Added features

- **`formaui-net.Blazor`** ships `.locali-hints.json`, which tells the Locali linter that `FormaComponentBase.L` and
  `FormaInputBase<TValue>.L` read their strings for the type `LocaleSourceType` names, so an application that adds
  `"hints": { "packages": ["formaui-net.Blazor"] }` to its `.locali.json` has each key its components look up through
  `L` checked in that type's files.
- **`IComponentContextFactory`** makes the context each Forma component is given, from the component's type and the type
  its strings are read for, and `AddFormaUIServices` registers `ComponentContextFactory` for each user scope, so a host
  that registers its own first makes every component's context its way. A component's context is made with its first
  parameters.
- **`formaui-net.Framework.Localization.StringLocalizerAdapter`** puts Forma's localization behind Microsoft's
  `IStringLocalizer`, registered with `AddFormaStringLocalizerAdapter()`, so code written against `IStringLocalizer<T>`
  reads Forma's locale files. A key naming a Forma hole or expression is filled by Forma, and any other by
  `string.Format` in the formatting culture, as Microsoft's localizer fills it.

### Fixed issues

- **The build** embeds a locale file under the project's root namespace, a `/` and the file's path, as
  `Contoso.App/Uploads/.locales/he.json`, and a project's `.locale.json` as `Contoso.App/.locale.json`; a locale pack
  embeds its files under their paths. It wrote a path with every folder made a dot, as
  `Contoso.App.Uploads..locales.he.json`, so two files a folder and a dot tell apart, `Uploads/UploadStatus.he.json`
  and `Uploads.UploadStatus.he.json`, took one name and failed the build; they are embedded side by side and read
  together.
- **An application with no `.locale.json` whose root namespace isn't its name** has its files for other assemblies read:
  its build records the root namespace it names its files under on `LocaleApplicationAttribute`, which takes it as an
  argument, and the runtime reads the files beneath it. They were looked for beneath the application's name and went
  unread.
- **A file a satellite assembly holds under the name its item gave it**, culture and all, is read and reported under that
  name, where the source added its culture a second time, and a satellite's file named for another culture is left
  out.
- **`FormaShareMenu`'s Print reads in Hebrew and Spanish.** It read in English.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 8 | The changes `1.0.0-preview.8` released | *Unknown* | 4.7 h |
| | **Total** | | **4.7 h** |

## `1.0.0-preview.7`

*November 15, 2026*

### Added features

- **A `LocaleSource`** answers where an assembly's names begin through `GetRootDir`, and the folder of locale files they
  leave out through `GetLocalesDir`, as it answers the assembly's root namespace through `GetRootNamespace`. Both were
  internal.

### Fixed issues

- **A project whose `.locale.json` names a folder of locale files of its own**, as `"localesDir": ".strings"` does, has
  the files in it embedded, and an application reads its files there for other assemblies' strings. The build looked
  in `.locales` folders alone, so a folder whose name starts with a dot embedded nothing, and an application read its
  files for other assemblies with `.locales` left out whatever its config named.
- **A locale pack** embeds the files in a `.locales` folder too, as `Forma.Blazor.Explorer/.locales/he.json`, and holds
  them to the cultures it declares; it left them out, unchecked. A pack embeds the JSON files that carry the
  `$localization` entry, as a project does, where it embedded every JSON file beneath it.
- **Two locale files whose paths differ only where one has a folder and the other a dot**, `Uploads/UploadStatus.he.json`
  and `Uploads.UploadStatus.he.json`, fail the build naming both files and the resource name they would share. The
  compiler refused them, naming the resource alone.
- **A locale file in a culture folder** may name its culture again, so `.locales/es/es.json` is the root's file, as
  `.locales/es.json` is, and `.locales/es/Pages.Home.es.json` names `Pages.Home`, as `.locales/es/Pages.Home.json` and
  `.locales/Pages.Home.es.json` do. A part repeating the culture went on the name, so such a file was read for a
  namespace or type named for the culture.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 7 | The changes `1.0.0-preview.7` released | *Unknown* | 2.8 h |
| | **Total** | | **2.8 h** |

## `1.0.0-preview.6`

*November 15, 2026*

### Breaking changes

- **`HandleInputActionAsync`** is gone from `FormaToolbar`, `FormaComposer`, `FormaPlainTextEditor` and
  `FormaRichTextEditor`; only the input router called it.
  - **Migration** — A host runs a toolbar's or a composer's command through its `HandleCommandAsync`.
- **`IComposerInteraction`** takes an editor's focus through `JoinFocus`: it holds
  the focus the editor hands it until the registration it answers with is disposed.
  - **Migration** — An implementation of its own adds `JoinFocus`.
- **`IFileStore.SaveAsync` answers with a `FileSaveResult`:** `FileSaveResult.Saved(resource)` for a file it kept, or
  `FileSaveResult.Refused(refusal)` for one it turns away, its `FileRefusal` carrying a `FileRefusalReason`,
  `DisallowedType`, `TooLarge`, `TooWide` or `TooTall`, and the `Limit` the file went past.
  - **Migration** — A store of a host's own wraps the resource it returned in `FileSaveResult.Saved`, and answers with
    `FileSaveResult.Refused` where it threw to refuse a file, keeping exceptions for failures.
- **Two locale files of one source giving an entry different texts** are a conflict: the runtime shows the text of the
  file whose name sorts last, ordinally, and logs the conflict once as a warning naming both files. The file closer to
  the type won before. `LocaleSource.ReadEntries` reads what a source holds for an assembly's types in a culture once,
  with the `LocaleConflict`s among its files, each saying whether it is between shared entries, and the sections each
  type reads, whether their entries win or not; `LocaleSource.Read` answers one entry for each key; and
  `LocaleFileNames.TryRead` reads a file's name as the default reading does.
  - **Migration** — A project that laid a deeper file over a shallower one for the same key keeps the key in one of
    them, or gives both the same text.
- **Every locale file** is embedded under its project's root namespace and its path with every `/` made a `.`, named by
  the build, so a culture folder such as `es-419` keeps its name and a project's root `.locales` may hold a folder per
  culture, `.locales/es/Accounts.Admin.json`. An application's files for another assembly are embedded and named as its
  own are and read from beneath its root by `ApplicationLocaleSource`, so the reserved prefix `.locales.` is gone, with
  `LocalePackSource.HostResourcePrefix`, `LocalePackSource`'s `resourcePrefix` and
  `LocaleAssemblyLoader.EmbedsHostFiles`. A library embeds its files for another assembly too, which are read only from
  an application; an application is always read for other assemblies' strings; a server records each client it
  references that embeds a locale file; and a pack's culture check reads a culture folder as well as a file's name, as
  the runtime does.
  - **Migration** — A project that embedded a file under `.locales.` itself embeds it under its root namespace instead.

### Security

- **`AllowlistHtmlSanitizer`** reads an attribute's value with its character references resolved, as a browser reads it,
  judges what it reads and escapes it once, so a second pass over what it kept changes nothing. Each pass escaped a
  reference's ampersand again, so an address holding `&amp;`, a quoted font name in a style or an embed's settings came
  back corrupted from every save; an address spelling its scheme in references is now judged by the scheme it spells.

### Added features

- **Every input** takes a `Description`, instructions drawn beneath it and named in its `aria-describedby` after the host's
  own ids and ahead of the form's messages. Its [`FormaField`](docs/component-catalog.md#formafield) draws it, and an
  unlabeled `FormaTextBox` or `FormaNumberInput` given one draws a field to hold it; a `FormaCheckBox` draws it under its
  label, and a `FormaComposer` beneath its frame, where an editor plugin names it on its editable through
  `ComposerContext.DescribedBy`. `FormaField`'s `FooterContent` stays for anything else beneath a field, which no input
  reads as its description.
- **Every input** has a `FocusAsync`, which focuses the control it is worked in, a `FormaDateTimePicker`'s date or a
  `FormaComposer`'s editable among them, leaving the page where it stands when asked, and answers whether it asked an
  element for the focus. Before the input is drawn, once it is disposed, under a static render, while it is disabled and
  once its circuit is gone, it asks nothing and answers false. A `FormaCurrencyInput` hands it to the number input it
  draws.
- **A [`FormaToastContainer`](docs/component-catalog.md#formatoastcontainer)** stands as far from the viewport's block-start
  and inline-end edges as `--forma-toast-container-inset-block-start` and `--forma-toast-container-inset-inline-end`
  set, `--space-5` unless a host sets them, so a page with a sticky header moves its toasts below it, and a toast is
  never wider than the viewport between those offsets.
- **A [`FormaImagePicker`](docs/component-catalog.md#formaimagepicker) and a
  [`FormaFilePicker`](docs/component-catalog.md#formafilepicker)** have a `ClearAsync`, which lets go of the files chosen,
  the image picker's previews and the refusals shown, and empties the file input, so a file dialog choosing the same
  file again hands it over again. A host clears a picker once it has taken the files it was handed.
- **A [`FormaButton`](docs/component-catalog.md#formabutton) given an `Href`** is a link in the button's look, opening its
  address in the `Target` and with the `Rel` it is given, so a reader can copy it, open it in another tab or follow it
  with a middle click. Disabled or busy, the link names no address and stays a link, and it keeps its address under a
  static render; a link given a submit or reset `Type`, or `ReadsForm`, is refused.
- **`Glyph.Pause`**, two solid upright bars, joins the icon set, the pause to set beside `TriangleRight`'s solid play
  triangle.
- **A [`FormaSelect`](docs/component-catalog.md#formaselect) moves to the option whose label a reader types:** characters
  typed within half a second of each other build a prefix, a space among them, a character typed again on its own
  moves on through the options it starts, and labels compare in the culture in force. Typed on the closed select, they
  open its list on that option, and nothing is chosen until the reader chooses it. A `FormaDataTree` searches its nodes
  the same way, where it matched a single letter, and a [`FormaDropDownMenu`](docs/component-catalog.md#formadropdownmenu)
  its items, each by the label it is read by.
- **A `TypingBinding`** also matches a space typed within `TypeAhead.Pause` of the last character a typing binding matched,
  and the input router leaves that space to the typing route rather than to the button holding the focus, so a label
  typed into a type-ahead can hold one. `ElementLabels`, among the browser operations, reads the label each element is
  read by.
- **A [`FormaFileUploader`](docs/component-catalog.md#formafileuploader)** shows a file its store refused as refused, with
  a sentence beneath it in the reader's language naming the limit, and raises `OnRefused` with an `UploadRefusal`
  carrying that sentence; `StopOnFailure` and `RollbackOnFailure` treat a refusal as they treat a failure. A store
  could refuse only by throwing, and a refused file showed as failed, with nothing to say why. `UploadState.Refused`,
  between `Failed` and `Skipped`, marks such a file in an `UploadBatch`, which `RefuseFile` moves it to, its
  `UploadFile` holding the store's `Refusal`.
- **`CatalogConstraints`** takes a `MaxFileBytes`, the most bytes one file may hold, and a `FormaExplorer` refuses a file
  picked for upload past it, raising `OnRejected` with `CatalogRejectionReason.FileBytes`; the composer's
  `ExplorerPluginOptions` forwards one.
- **Under culture routing a page** can have an address of its own in each culture. A host's `ICultureDestinationResolver`
  names where a page leads in another culture, a `CultureDestination` that is its address there, `Localized`, or a
  `Fallback` the host sends the reader to in its place, and every switch by address goes there, through
  `ICultureSwitch` or `CultureSwitcher` and as a web view follows its application's culture. `CultureSwitcher`'s
  `GetDestinationAsync` and `GetDestinationUriAsync` give a link the same destination, `IsFallback` included. A switch
  went to the current page's address in the other culture alone.
- **`LocalizableText`** carries text to localize when it is shown, its source type, its key and its holes' values, as a
  registry's labels need, and `IStringLocaleFactory.Localize` looks it up in the current cultures or a culture
  state's, localizing a value that is a `LocalizableText` in turn. `LocalizableText.For<TSource>` marks its key
  `[LocaleKey]`.

### Changed behavior

- **A [`FormaFilePicker`](docs/component-catalog.md#formafilepicker) refusing a file too large** names the size it went
  past.
- **`CultureCoordinatorRegistration`** takes an `ICultureDestinationSource`, which culture routing registers, and its
  receiver answers the coordinator's `ResolveDestinationAsync`; the coordinator's `register` takes whether the scope
  names destinations.

### Fixed issues

- **A [`FormaTextBox`](docs/component-catalog.md#formatextbox), `FormaPasswordBox`, `FormaTimePicker`,
  `FormaDateTimePicker`, `FormaWindow`, `FormaDataTree`, `FormaComposer` or `FormaEmojiPicker`** taken away while the work
  of its first render still waits on the browser, as a page left the moment it appears takes what it shows, goes without
  an error. It went on to reach the browser through a context already disposed, whose `ObjectDisposedException` ended an
  interactive server circuit and showed WebAssembly's error bar.
- **A [`FormaToolbar`](docs/component-catalog.md#formatoolbar), a `FormaComposer` or a composer's plain or rich text
  editor** taken away while its shortcuts still register with the input router releases them once they do. They stayed
  registered, so a shortcut pressed on a toolbar's target afterward was still taken from the page, and the call into the
  toolbar gone logged an error to the console.
- **A [`FormaTabs`](docs/component-catalog.md#formatabs) inside a form** leaves it unsubmitted as a tab is chosen, by a
  press, Enter or Space. Its tab buttons were the form's submit buttons, so choosing a tab submitted the form.
- **A [`FormaExplorer`](docs/component-catalog.md#formaexplorer) whose store answers its first query asynchronously** lists
  what the store answered. On an interactive server and in a web view, an answer arriving before the page had taken the
  explorer's first render in left it showing that it loads until a refresh.
- **An item of a [`FormaDropDownMenu`](docs/component-catalog.md#formadropdownmenu) that doesn't keep the menu open**
  closes it, handing the focus back to its trigger, before its command runs. The command ran first, so one opening a
  dialog kept the menu open behind the dialog, and one removing the menu's row left the focus on an element gone from the
  page.
- **A [`FormaPopover`](docs/component-catalog.md#formapopover) closing after a press inside it in a WebKit browser**, as a
  menu does once an item is pressed or a select once an option is, hands the focus back to its trigger. WebKit focuses
  no button it presses, so the focus fell to the page and stayed there.
- **A paged `FormaDataView`** holds a full page's height only while another page is known to exist, by its count, by its
  source's `HasMore` or by a page before the one shown, and lets a height it held go once a filter or a deletion leaves
  one page. A set that fits one page, or that its source neither counts nor says more of, takes its natural height; it
  was held at a full page's height whenever the view paged.
- **A [`FormaPageTitle`](docs/component-catalog.md#formapagetitle)** moves its actions beneath its heading, still at the
  end, where the two don't fit one line, and its heading shrinks, a word too long for the line breaking; its row didn't
  wrap, so a long heading widened the page. A [`FormaDialog`](docs/component-catalog.md#formadialog)'s title shrinks
  beside its close button the same way.
- **A [`FormaExplorer`](docs/component-catalog.md#formaexplorer)'s upload panel** stays open while it shows a file that
  failed or that its store refused. It closed once any file of the set was stored, taking with it what the rest came to.
- **A `FormaExplorer`'s Hebrew refusal naming the most bytes it holds** reads the size in its own direction, where the unit
  stood before the number.
- **A `FormaExplorer`'s sidebar ends every folder's count at one edge.** A folder offering no actions, All Media among
  them, drew its count in the room the others keep for their actions' menu.
- **A `FormaFileUploader`'s Hebrew byte count and time left read in order.** The byte count read its total before what had
  been sent, and the time left its unit before its number.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 6 | The changes `1.0.0-preview.6` released | *Unknown* | 15.2 h |
| | **Total** | | **15.2 h** |

## `1.0.0-preview.5`

*November 12, 2026*

### Breaking changes

- **The framework's members and parameters named for a bare participle or adjective, or for a plural that counts**, are
  named for what they hold. Properties and constants: `CatalogRejection.Limit` was `Allowed`,
  `ExplorerHistory.CurrentSource` was `Current`, `IConfirmDialogService.CurrentRequest` was `Current`,
  `KeyBinding.MatchesRelease` was `Released`, `PluralOperands.AbsoluteValue` was `Absolute`,
  `LocaleExpressionParser.OpeningDelimiter`, `ClosingDelimiter` and `InterpolationDelimiter` were `Opening`, `Closing`
  and `Interpolated`, `WindowManager.CurrentWindow` was `Current`, and `WindowSelector.IsRecursive` was `Recursive`.
  Parameters, which a caller naming its arguments names anew: `Window.AttachAsync` and `PresentAsync` take
  `isPresented` and `isModal`, `DomReceiver.EditAsync` takes `startIndex`, `removedLength` and `insertedText`,
  `Download`, `Print` and `Share` take `nativeOperations`, `ComposerToolbarLayout.Coalesce` takes `placedItems`,
  `ICultureStateIntegration.ApplyAsync` takes `acceptedCulture`, `UploadBatch.UpdateFileProgress` takes
  `bytesTransferred`, `LocaleAssemblyLoader.GetApplicationAssemblies` takes `loadedAssemblies`,
  `LocaleExpressionParser.TryNormalize` gives `normalizedText`, `IMarkupPolicy.Allows` gives `canonicalSpelling`,
  `InputRegistration.SyncAsync` takes `shouldRegister` and `isActive`, and `IManagedWindow`'s setters take `isActive`,
  `isMinimized`, `isHidden` and `isBlocked`.
  - **Migration** — Name each member and argument by its new name.
- **Three component parameters are named for what they hold:** `FormaCalendar.MonthCount` was `Months`,
  `FormaPagination.TotalItemCount` was `TotalItems`, and `FormaEmojiPicker.RecentEmojis` and `RecentEmojisChanged`
  were `Recent` and `RecentChanged`, bound as `@bind-RecentEmojis`. A page still passing an old name renders it as an
  attribute of the component's root rather than failing to build.
  - **Migration** — Pass each parameter by its new name.
- **The composer's table counts are named as counts:** `TablePluginOptions.MaxRowCount`, `MaxColumnCount`,
  `DefaultRowCount` and `DefaultColumnCount` were `MaxRows`, `MaxColumns`, `DefaultRows` and `DefaultColumns`;
  `TableDialogResult.RowCount` and `ColumnCount` were `Rows` and `Columns`; and `FormaComposerTableDialog`'s
  `MaxRowCount` and `MaxColumnCount` parameters were `MaxRows` and `MaxColumns`. A composer dialog's `ReopeningResult`
  parameter was `Reopening`.
  - **Migration** — Name each option, result and parameter by its new name.
- **The data view's Booleans and items say what they hold:** `IDataView.IsAllSelected` and `IsPartiallySelected`, on
  `FormaDataView` too, were `AllSelected` and `PartiallySelected`, and `DataViewCurrentItemChange.PreviousItem` was
  `Previous`. Parameters, which a caller naming its arguments names anew: `IDataViewInteraction.ToggleSelectionAsync`
  takes `isSelected`, `FormaDataView`'s selection handlers take `isAdditive` and `HandleSeekAsync` takes `isLast`, and
  `DataViewSort.ThenApply` takes `orderedItems`.
  - **Migration** — Name each member and argument by its new name.
- **[`FormaExplorer`](docs/proposals/explorer-design.md)'s `SelectedItems` and `SelectedItemsChanged` parameters** were `Selected`
  and `SelectedChanged`, bound as `@bind-SelectedItems`. A page still passing an old name renders it as an attribute of
  the explorer's root rather than failing to build.
  - **Migration** — Pass `SelectedItems` and `SelectedItemsChanged` by their new names.
- **`CatalogProviderItems` is gone:**
  - **Migration** — [`FormaDataView`](docs/proposals/data-view-design.md) pages and appends a provider's items, and
    `ReadAllAsync` reads a whole query where a surface needs every item.
- **`CatalogHistory`** is `ExplorerHistory`, in `Forma.Framework.Explorer.Navigation`, the history of the folders an explorer
  has visited.
  - **Migration** — Name `ExplorerHistory`, in `Forma.Framework.Explorer.Navigation`, in place of `CatalogHistory`.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)** takes its selection from the data view it browses through,
  which decides what may be selected and how many, where the explorer kept a selection of its own beside it. Its parts
  read the selection as `IExplorerSelectionView`, folders first, and `IExplorerSelectionInteraction` takes an item out
  with `DeselectAsync`. `CatalogSelection` and `ICatalogSelectionView` are gone.
  - **Migration** — A part reads `IExplorerSelectionView` in their place.
- **`ExplorerItemGroup`, `ExplorerGrouping.GroupBy`, `IExplorerContentView.VisibleGroups` and `IsCollapsed`,
  `IExplorerContentInteraction.ToggleGroupAsync`, `IExplorerItemInteraction.ActivateAsync` and
  `ExplorerItemManager.OnActivate`** are gone with the explorer's own views.
  - **Migration** — The data view groups, folds and activates the explorer's items, and `ExplorerGrouping.Define` gives
    the groups it gathers them into.
- **The registrations** name what they add, the shared services or a host's integration. `AddFormaUI` is
  [`AddFormaUIServices`](README.md#what-the-registration-does), the shared services used by Forma UI components;
  `AddFormaUIServer`, `AddFormaUIWebAssembly` and `AddFormaUIWebView` are `AddFormaServerIntegration`,
  `AddFormaWebAssemblyIntegration` and `AddFormaWebViewIntegration`, each still registering those services, and
  their options `UIServerOptions`, `UIWebAssemblyOptions` and `UIWebViewOptions` are `ServerIntegrationOptions`,
  `WebAssemblyIntegrationOptions` and `WebViewIntegrationOptions`. `AddFormaCultureServer`,
  `AddFormaCultureWebAssembly` and `AddFormaCultureWebView` are `AddFormaCultureServerIntegration`,
  `AddFormaCultureWebAssemblyIntegration` and `AddFormaCultureWebViewIntegration`, `AddFormaBrowserServer` is
  `AddFormaBrowserServerIntegration`, and `AddFormaDataView` is `AddFormaDataViewServices`.
  - **Migration** — A host calls each by its new name, on the same builder or collection, and names the options types by
    theirs; what each registers is unchanged.
- **`LocalePackLoader`** is [`LocaleAssemblyLoader`](src/Framework/Forma.Framework.Localization/README.md#locale-packs),
  for the packs and the assemblies carrying a host's files it loads; its `Load` is `LoadPacks` and its `GetNames` is
  `GetPackNames`.
  - **Migration** — A test or a host that read a pack's assembly through it calls `LocaleAssemblyLoader.LoadPacks`, one
    that read the names of an assembly's packs calls `LocaleAssemblyLoader.GetPackNames`, and a host filtering its log
    by the loader's category names `Forma.Framework.Localization.LocaleAssemblyLoader`.
- **`AutofillTracker` is removed.** A field's autofill is a [DOM watcher](src/Framework/Forma.Framework.Browser.Interop/README.md#the-dom-watcher-and-engine)
  observation, `Text.WatchAutofillAsync`, which reports whether the browser filled the field as an `AutofillState`,
  starting from a fill made before the observation began.
  - **Migration** — A component that attached `AutofillTracker` to a field watches its autofill and draws its own class
    from the state, and an implementation of `IDomTextObservation`, which now declares `WatchAutofillAsync`, implements
    it.
- **A [`CatalogQuery`](src/Framework/Forma.Framework.Catalog/README.md#providers)** names the folder its slice was asked
  for, `FolderKey`, its first parameter, null for every folder's items, captured when the explorer asks; and items the
  sort ties stand in the ascending ordinal order of their keys in either direction, in the explorer's held items too.
  - **Migration** — A provider that read the host's current folder reads `query.FolderKey` instead, which keeps the
    folder the slice was asked for when the host moves on before the answer; one that ordered tied items its own way
    orders them by key; and code constructing a query passes the folder first.
- **A [`CatalogPage`](src/Framework/Forma.Framework.Catalog/README.md#providers)** says how many store positions its
  slice read, `ReadCount`, whether another slice follows, `HasMore`, and, from a store that applied the query's new
  `Filter` and left hidden items out, how many items the whole query lists, `ListedCount`. `FormaExplorer` reads by
  store position through a slice it leaves out whole, appended or paged, and an appending explorer says "Showing X of
  Y" only from a `ListedCount`, and "Showing X items" otherwise. It counted Y as the store's total less the items
  left out so far, which counted what the slices not yet read would leave out as listed.
  - **Migration** — `CatalogProviderItems.FetchedCount` is `ReadCount`, and `WasFull` and `ListedTotal` give way to
    `HasMore` and `ListedCount`.
- **A [`CatalogQuery`](src/Framework/Forma.Framework.Catalog/README.md#providers)** carries the `Grouping` its items
  gather into, groups whose keys hold in every culture and on every day and whose rules a store applies without the
  reader's culture or clock, and a page answers `IncludesGroupSizes` with `GroupSizes`. `FormaExplorer` groups the
  whole result rather than the items it has loaded: held items and a provider's order by the groups before the sort,
  a heading counts its whole group, the groups are defined once for each browsing sequence, so a page read after
  midnight joins the groups of the page before it, and dates are banded by the days of the `TimeProvider`'s time zone.
  A group heading counted the items on its page, and a provider's items were grouped a page at a time.
  - **Migration** — `ExplorerGrouping.GroupBy` takes the definition `ExplorerGrouping.Define` builds, an
    `ExplorerItemGroup` carries its `Key` and its whole `Count`, and a kind group's key is its `CatalogItemKind`, which
    `GetKind` reads from an item, where it was its label.
- **[`FormaDataView`](docs/proposals/data-view-design.md#selection)** takes `IsItemDisabled`, `CanSelectItem`, `CanActivateItem`
  and `CanFocusItem`, rules each view draws and every path applies: a disabled item is muted and neither selected
  nor activated, one that cannot be selected still activates and says nothing of whether it is selected, one that
  cannot be activated never becomes the current node, and one that cannot take the focus draws no marker, the keys
  passing over it and a focus it loses going to the nearest item that has one.
  - **Migration** — `IDataView` declares `IsDisabled`, `IsSelectable`, `CanActivate`, `CanFocus` and `IsMuted`, which a
    host's own view implementing it implements.
- **[`FormaDataView`](docs/proposals/data-view-design.md#sorting-paging-and-the-address)** takes `DefaultSort`, the sort it opens
  in before any view draws, which the address leaves out, and `RequiresSort`, which keeps a sort applied: a header
  turns its direction rather than clearing it, and a cleared sort returns to the default. A column's
  `IsDefaultSortColumn` is gone.
  - **Migration** — A grid that opened by a column names that column's sort as the data view's `DefaultSort`, by the
    column's sort name.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)'s sidebar** is the data view's tree over its folders, with All
  Media first among them, and chooses where the reader is without selecting: a folder is selected in the content,
  where it is listed beside the files, and the sidebar's rows draw no selection box. Every folder holding folders
  still starts open, and a folder's count, actions, drag and drop are where they were. `IExplorerSidebarView`,
  `IExplorerSidebarInteraction` and `FormaExplorerFolderNode` are gone.
  - **Migration** — A stylesheet addressing the sidebar's `.forma-explorer-folder-row`, `.forma-explorer-folder-target`,
    `.forma-explorer-folder-twisty` or `.forma-explorer-folder-name` finds the tree's `.forma-data-tree-node`, its
    disclosure and `.forma-data-tree-node-name`.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts) shows its content through a `FormaDataView`:** a location lists
  its child folders before its files, All Media leading with the top-level folders; its pager, its Load More action
  and its status are the data view's, under `.forma-explorer-footer`, the action staying beside the watch of the end
  where `InfiniteScroll` is `Automatic`; and a page appended raises no `OnPageChanged`. A move into another folder
  clears the selection, and the history records the move only once it lands, so Back or Forward onto a folder that
  can't be opened leaves the history where it was. It listed files alone, kept the selection across folders, and drew
  its own `.forma-explorer-pagination`, `.forma-explorer-load-more-button`, `.forma-explorer-scroll-sentinel` and
  `.forma-explorer-scroll-status`, which a stylesheet addressing them now finds as the data view's `.forma-pagination`,
  `.forma-data-view-more` and `.forma-data-view-status`.
  - **Migration** — `IExplorerContentView.Paging`, `ExplorerPagingInfo`, and
    `IExplorerContentInteraction.RequestNextPageAsync` and `ChangePageAsync` are gone, the paging being the data view's.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)'s selection** holds files and folders together, and
  `OnDelete`, `OnDrop` and `OnRename` each take files and folders alike. A deletion or a drop is validated whole before
  it is raised, and refused whole, `OnRejected` naming the item and `CatalogRejectionReason.NotPermitted` where it may
  not be deleted or moved, or `FolderCycle` where a folder would move into itself or a folder beneath it; a selected
  folder takes the selected folders beneath it with it. `CatalogDeleteRequest`, `CatalogDropRequest` and
  `CatalogRenameRequest` are classes a host answers with `Fail()` where it could not carry the request out, which keeps
  the selection. `OnFolderDelete`, `OnFolderDrop` and `OnFolderRename` are gone with `CatalogFolderDeleteRequest`,
  `CatalogFolderDropRequest` and `CatalogFolderRenameRequest`. `CatalogSelection` holds both kinds, `SelectionLimit`
  counting them together. Choosing a folder cleared the files selected and the reverse, a drop of a selection skipped
  the items that couldn't move, and several folders deleted raised one callback each.
  - **Migration** — A host handles a folder in `OnDelete`, `OnDrop` or `OnRename`, telling it apart by
    `ICatalogFolderItem`, and reads `Items` and `TargetFolder` or `Item` and `NewName` where it read `Folder`,
    `SourceFolder` and `TargetFolder`.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)'s list** is the data view's list at its dense step, the names
  flowing into as many columns as the width holds and the page growing downward, an item's actions leading its
  thumbnail and the selection mode's box taking their place; the rows take the focus as the thumbnails do. The list
  scrolled further columns sideways behind arrows. `FormaExplorerListView` is gone.
  - **Migration** — A stylesheet addressing its `.forma-explorer-list-item` or `.forma-explorer-list-item-name` finds
    the list's `.forma-data-list-item` and `.forma-data-list-item-name`.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)'s details** are the data view's grid, the actions and name
  columns frozen as the others scroll, and its sort is the data view's: a column's header and the toolbar's sort
  menu set one sort, which the header marks and the menu shows. In the selection mode the grid's box column stands
  where the actions column stood, and the rows take the focus as the thumbnails do. `FormaExplorerDetailsView` is
  gone.
  - **Migration** — A stylesheet addressing the table's `.forma-explorer-details-row` or `.forma-explorer-details-table`
    finds the grid's `.forma-data-grid-row` and `.forma-data-grid`.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#the-parts)'s thumbnails** are the data view's cards at their compact density,
  each the thumbnail and the name. They hold one tab stop with the selection mode off, the arrows moving the focus
  alone, a press or Enter opening a folder or previewing a file; in the selection mode a press or Space checks a
  card's box and Enter still opens it, the focus staying on its card as the mode changes. Their group headings and
  folding are the data view's, a group folded in one view staying folded in the others. A file's size no longer
  shows beneath its name, and a tile was a button the keyboard reached one by one. `FormaExplorerThumbnailsView` is
  gone.
  - **Migration** — A stylesheet addressing the tiles' `.forma-explorer-item`, `.forma-explorer-item-name` or
    `.forma-explorer-thumbnail-wrapper` finds the cards' `.forma-data-card`, `.forma-data-card-name` and
    `.forma-data-card-thumbnail`.
- **[`INativeOperations`](src/Framework/Forma.Framework.Browser.Interop/README.md#operations)** takes `CanSave`, whether
  the host keeps a file through its own surface, and `Print` composes the document it hands the host, as `Download`
  hands it a file, only where the host does.
  - **Migration** — An implementation of its own adds `CanSave`, true where its `TrySaveAsync` keeps a file.

### Security

- **Forma's packages** build against .NET 11.0.0 and depend on its released packages, `11.0.0` in place of the release
  candidate's `11.0.0-rc.3.26522.148`, whose ASP.NET Core packages carry published security advisories, and of
  `11.0.0-rc.2.26505.5` for the MAUI packages. A host builds with the .NET 11.0.100 SDK.

### Added features

- **A [`FormaExplorer`](docs/proposals/explorer-design.md#decision-summary) opened with `SelectOnOpen`** is a picker that keeps its
  choices as the reader moves between folders, where a move cleared them. Its selection bar stands beneath its
  toolbar throughout, its count a button opening the choices for review, each with the folder it stands in and a
  button removing it; where `AcceptedResourceKinds` names folders, Choose This Folder chooses the folder the reader is
  in. `IExplorerView` declares `CanSelect` and `GetSelectedItemLocation`, and `IExplorerSelectionInteraction` declares
  `DeselectAsync`.
- **The composer's [stored-files dialog](src/AddOns/Forma.AddOns.Composer.Plugins.Explorer/README.md#register)** browses
  the folders the host's `ICatalogProvider` lists, reading every one as it opens, a reader entering a folder to reach
  the files in it; a provider that lists none browses the files flat, as before. A file activated by Enter is inserted
  at once, and a folder is never chosen. With no `AcceptedResourceKinds`, the dialog lists and chooses every file.
- **A composer dialog's body** confirms the dialog itself through
  [`IComposerDialogInteraction`](src/Framework/Forma.Framework.Composer.Extensibility/README.md#dialogs-and-insertion),
  which the composer cascades to it. One confirmation runs at a time, so Insert pressed while one is under way inserts
  once, and a dialog closed while its body answers inserts nothing; the body's `TryConfirmAsync` is cancelled then. A
  plugin's dialog hands the focus back to what opened it as it closes; it left the page while still open, which
  dropped the focus.
- **A [`CatalogQuery`](src/Framework/Forma.Framework.Catalog/README.md#providers)** names the kinds of item it asks for in
  `Kinds`, null asking for every kind and an empty set for none, and `AsksFor` answers for one. A provider applies them
  before it pages, so its slice, positions and counts describe those kinds alone; a provider that ignores them answers
  wrongly once anything asks for one kind alone; `GetKind` answers a resource's kind as it does an item's.
  `ReadAllAsync` reads every item a query asks for, a slice at a time.
  [`FormaExplorer`](docs/proposals/explorer-design.md#decision-summary) asks its `ItemsProvider` for files alone, its folders
  coming from `Folders`; a folder a provider listed among its files was shown among them.
- **[`FormaInputInspector`](docs/component-catalog.md#formainputinspector)** carries `data-forma-inspecting` on its
  element while it listens.
- **[`CatalogConstraints`](src/Framework/Forma.Framework.Catalog/README.md#requests-and-constraints)** takes
  `AcceptedUploadKinds`, the kinds an upload may add where they differ from the kinds the catalog lists. The
  composer's stored-files dialog lists every kind its `AcceptedResourceKinds` names however few its
  `AcceptedUploadKinds` allows; it listed only the kinds both named, and offered nothing past the first slice it had
  filtered.
- **A [`DataViewRequest`](src/Blazor/Forma.Blazor.DataView/README.md#items-from-a-provider)** says whether it reads the
  content the views beside a tree show at the current node, or a node's children for the tree, in its `Kind`, so a
  provider tells the two apart even at the roots.
- **[`FormaDataView`](docs/proposals/data-view-design.md#extending-the-data-view)** takes `ItemAttributes`, the attributes and
  handlers a host gives the row, card, list item or node a view draws for an item, so the whole item can be a drag
  source or a drop target; the view's own attributes win. `IDataView` declares it.
- **[`FormaDataView`](docs/proposals/data-view-design.md#sorting-paging-and-the-address)** takes `AppendMode`, which appends each
  page to the items from a Load More action its views draw after them, and as the reader reaches their end where it
  is `Automatic`: one request answers both, a failed page is offered again, a new run drops a late page, a page that
  read positions it left out whole reads on, and the footer says how many items show. A `DataViewPage` says how many
  positions it read, `ReadCount`, whether more follow, `HasMore`, and how many positions the source holds,
  `PositionCount`, which the paginator counts pages in. `IDataView` declares `IsVirtualizing`, `ItemCount` and
  `MoreContent`, and `IDataViewInteraction` declares `LoadMoreAsync`.
- **[`FormaDataView`](docs/proposals/data-view-design.md#the-views)** takes `Layout`, which hands the arrangement of its views and
  footer to the host under `Host`: the host places the views, a sidebar tree among them, inside the data view's
  content, and the footer where it places the new `FormaDataViewFooter`, the data view drawing none of its own; its
  arrangement fills the data view's region, so each of its places scrolls within itself. `BuiltIn` keeps the data
  view's own arrangement. `IDataView` declares `Layout`. `IDataViewInteraction.UnregisterView` takes the
  registration a view made, rather than its key, so a view drawn afresh under the same key keeps its registration;
  it lost it as the one it replaced went, which left the data view with no view to show.
- **[`FormaDataView`](docs/proposals/data-view-design.md#accessibility-keyboard-and-direction)** takes `EnableItemFocus`, which gives
  the items of a list, cards or a grid the focus where no selection is on: one tab stop, the arrows moving the focus
  alone, and Enter and a press activating the item. `CheckedSelectionOptions.ChecksOnPress` has a press check an
  item's box rather than activate it, as a selection mode does, Enter still activating it, and turning a selection
  on or off keeps the focus on the item it stood on, and a list item or a card that takes the focus is named for its
  item. `IDataView` declares `FocusesItems`. A selection turned on or off redraws every view's items; a view drew its
  old markers until something else changed.
- **A sidebar [`FormaDataTree`](docs/proposals/data-view-design.md#the-tree)** takes `RootsItem`, an item of the host's that
  stands for the roots first among the top-level nodes, current while the roots are, so choosing it takes the
  reader back to them; a sidebar offered no way back to the roots of its own once a node was current.
- **[`FormaDataView`](docs/proposals/data-view-design.md#hierarchy)** raises `OnCurrentItemChanging` before a move into a node
  changes anything, with a `DataViewCurrentItemChange` naming the node and the one before it, whose `Refuse()`
  leaves the current node, the page and the items as they were; a move made while the host is still answering
  supersedes the one it answers.
- **[`FormaDataView`](docs/proposals/data-view-design.md#accessibility-keyboard-and-direction)** takes `TabOrder`, whose
  `ActiveItem` takes every item's own controls out of the Tab sequence but the active item's, the one holding the
  focus or a collection's tab stop, so Tab enters a collection of hundreds of items once and leaves it after one
  item's controls; `EveryItem`, the default, keeps every control in the sequence. Shift+F10 and the Menu key on an
  item press the control inside it that carries `data-item-actions`, and the focus comes back to the item as its
  actions close. A grid row being edited keeps its editors in the sequence.
- **[`FormaDataView`](docs/proposals/data-view-design.md#hierarchy)** takes `InitialOpenKeys`, the keys of the nodes that start
  open, each opened once as the level holding it first loads, so a provider is asked for the branches on the way to
  them alone and a named node the reader closes stays closed. A node that becomes current is revealed in any tree,
  plain or a sidebar, its ancestors opened once the data view knows the path from a root, which also reveals a
  current node the host names on load once the levels holding it arrive; it revealed only in a sidebar, and only
  where the way to the node was loaded as it became current. A node open while its children were on their way when
  the source changed is asked again; it stayed open with nothing under it. The content at the roots no longer
  overwrites the parent a tree learned for an item it lists.
- **[`DateRange`](docs/component-catalog.md#formadaterangepicker)** reads and writes itself as ISO 8601's interval of its
  two dates, `2026-03-14/2026-03-20`, the same in every culture, as `IParsable<DateRange>` and `IFormattable`, so
  Blazor's form binding reads a posted range back.
- **An [`InputProfile`](src/Framework/Forma.Framework.Input/README.md#what-an-action-carries)** takes `ItemAttribute`,
  and the `InputInfo` an action carries names, as `Item`, that attribute's value on the nearest element under the
  input that holds it, so an owner learns which item of a list a press landed on.
- **[`IComposerInteraction`](src/Framework/Forma.Framework.Composer.Extensibility/README.md#what-a-plugin-can-ask-for)**
  takes `ReportTextFault`, through which an editor shows on the composer's field that its text can't follow the
  reader's edits.

### Changed behavior

- **[`FormaExplorer`](docs/proposals/explorer-design.md#decision-summary)** lets a folder be chosen only where
  `CatalogConstraints.AcceptedResourceKinds` names folders, `contentType:image;folder`, and enters a folder a press
  lands on otherwise, in the selection mode too; an explorer whose accepted kinds name none chose folders all the same.
  `CatalogResourceFilter` takes `folder` as a content type, `AcceptsFolders` saying whether a filter takes folders,
  while a glob names files alone. `OnFileActivated` hands the host a file activated by a press or Enter, in place of
  opening its preview.
- **In a form, a submit [`FormaButton`](README.md#forms-and-long-text), and a `FormaButton` or `FormaInputScope` set to
  the new `ReadsForm`**, waits for the form's fields before it acts. Every other button and routed action acts at once,
  so a pager's steps, a dialog's Cancel and a composer's commands stay usable beside a field whose text didn't arrive.
  A host action that reads the whole form without submitting it, such as a preview, sets `ReadsForm`. A pager's page
  box and an explorer's name boxes no longer join the form around them.
- **A [`FormaDataView`](docs/proposals/data-view-design.md#selection) whose `CheckedSelectionOptions.Maximum` is one** replaces
  its choice: checking a second item chooses it in one change, a Shift range chooses the item it reached, and no
  master control is drawn. It refused the second item and muted the rest. A Shift range reaches the data view's
  owner in order from its anchor to the item reached.
- **[`ExplorerContentProvider`](src/Framework/Forma.Framework.Explorer/README.md)** answers a location's content, its
  child folders before its files, in either sort direction, under the grouping's leading group of folders, and
  `ExplorerGrouping.Define` leads every grouping with that group. Its slices split at the count of matching folders,
  so a slice of folders alone asks the file provider nothing. [`CatalogListProvider`](src/Framework/Forma.Framework.Catalog/README.md#building-a-surface)
  answers queries from a list it holds as a held collection is shaped.
- **[`WindowManager.ActivateVisibleAsync`](src/Framework/Forma.Framework.Windows/README.md#operations)** makes a window
  current while it is visible and leaves a hidden one as it is, as a window's own press and focus do.

### Fixed issues

- **A [`FormaDataView`](docs/proposals/data-view-design.md#accessibility-keyboard-and-direction)** gives the focus back to an item
  whose box went while holding it, as turning the selection mode off takes the boxes away, in Safari too, which drops
  such a focus without saying so; it fell to the page there.
- **[`FormaDialog`](docs/component-catalog.md#formadialog)** hands the focus back, as it closes, to what held it as the
  dialog opened, and where that has gone, as a menu item does once its menu closes, to the nearest element around it
  that can take the focus. A dialog opened from a menu, as an explorer item's Rename is, left the focus on the page.
- **[`FormaColorPicker`](docs/component-catalog.md#formacolorpicker)'s swatch** holds its color in lowercase, as the
  platform's color input does, which Safari kept in the case the value was typed in.
- **A [`FormaDataGrid`](docs/proposals/data-view-design.md#accessibility-keyboard-and-direction) row's box** is named for its item,
  "Select Hammer", where the data view's `ItemName` names the items, as the boxes of the list, the cards and the tree
  are; it said "Select Row" in every row. `IDataView` declares `NamesItems`.
- **[`FormaExplorer`](docs/proposals/explorer-design.md#decision-summary)** follows a move to another folder itself, so a host that
  leaves `CurrentFolder` unbound, as the composer's stored-files dialog does, sees the breadcrumbs, Up and a new
  folder's place follow the reader; they stayed at All Media.
- **[`FormaDataView`](docs/proposals/data-view-design.md#selection)** activates an item a press lands on where
  `CheckedSelectionOptions.ChecksOnPress` has a press check boxes and the item cannot be selected, so a reader opens a
  folder a picker will not let them choose; such a press did nothing.
- **On Android and iOS, the [locale packs](src/Framework/Forma.Framework.Localization/README.md#locale-packs) read** are
  the ones the application's build recorded, in its order, as on every other platform. A library that recorded a pack
  for its own use was read as well, and the assembly that loaded last put its packs first, so a pack could override
  the one the host named.
- **An in-place [culture switch](src/Framework/Forma.Framework.Culture.Router/README.md#switching) whose navigation a
  handler refuses** fails with `TimeoutException` once `CultureRouterOptions.SwitchTimeout`, 30 seconds by default, has
  passed, and the page still follows the navigation should it land. Under interactive routing such a switch never
  completed, and every later switch waited behind it; a newer switch now takes the place of one still waiting.
- **[`FormaTextBox`](docs/component-catalog.md#formatextbox) and `FormaPasswordBox`** hold their label above a value the
  browser filled in through every render, and over a fill made before the page became interactive. A render that
  changed the field's classes dropped the mark that held the label up, and a fill made before the box attached left
  it unmarked.
- **Tab** returns into a [`FormaDataTree`](docs/proposals/data-view-design.md#the-tree) at the node last focused in it, and into a
  sidebar at its current node, each falling back to the current node and then the first. A node Tab returns to that is
  removed or closed over while the focus is elsewhere hands the return to the node taking its place, and the page's
  focus stays where it is. A tree whose rows carry the focus returned it to the current node or the first.
- **A secondary or danger [`FormaButton`](docs/component-catalog.md#formabutton)** draws its label in its own
  `--button-secondary-text-color` or `--button-danger-text-color` at rest, under the pointer and pressed. It drew it in
  `--button-primary-text-color` there, so a theme giving those labels a color of their own showed it only while busy.
- **Under WebAssembly, a [`FormaCheckBox`](docs/component-catalog.md#formacheckbox) with `PreventDefault`** is drawn in the
  state its caller sets on a click, and so is every data view's box; the browser undid the click's toggle after the
  state was drawn, so a box stayed unchecked though its item was selected.
- **A selection the host hands [`FormaDataView`](docs/proposals/data-view-design.md#selection) through `SelectedItems`** redraws
  every view's items it changes; a view drawn in the host's content kept drawing the selection it last drew, so a
  box the host cleared, or one it refused, stayed checked.
- **A disabled item in a [`FormaDataView`](docs/proposals/data-view-design.md#selection)'s list, cards, grid or tree** is drawn muted
  with no selection on, and an item that takes the focus itself, or a tree's node, is `aria-disabled`; a view muted
  it only while a selection was on, and nothing announced it disabled.
- **In a [`FormaDataView`](docs/proposals/data-view-design.md#the-views), a list's items, the cards and a tree's nodes** draw in
  their views' styles: a row stands on the target step, a node is indented by its depth, a selected, current,
  disabled or hovered item shows it, and a group heading over the list's or the cards' groups reads from its start
  with its count in the supporting tone. They drew unstyled, each drawn outside its view's style scope.
- **A [`CatalogFolderTree`](src/Framework/Forma.Framework.Catalog/README.md#building-a-surface)** leaves out a folder whose
  key an earlier folder holds, as it found only the first by that key; it listed both among their parent's children,
  so a surface drew two folders for one key.
- **A [`FormaFreezePane`](docs/component-catalog.md#formafreezepane)** measures its frozen region again when a frozen part
  moves by a change of its style or class, as a grid's frozen columns do when a selection turns on; it kept the region
  it had measured, so the content came to rest beneath the frozen columns.
- **On a statically rendered page, [`FormaNumberInput`](docs/component-catalog.md#formanumberinput),
  `FormaCurrencyInput`, `FormaDatePicker`, `FormaTimePicker` and `FormaDateTimePicker`** are edited in the browser's own
  number, date, time and date-and-time inputs, and `FormaSelect` and `FormaMultiSelect` in the browser's own list,
  each posting its value in the invariant form Blazor's form binding reads, whatever culture the page renders in, as
  [the render modes](docs/proposals/component-foundations-design.md#render-modes) set out. `FormaDateRangePicker` posts its
  committed range, and a `FormaDateTimePicker` bound to a `DateTimeOffset` shows its value and posts it as it
  stands. They drew a disabled trigger or a field with no name, so a plain form sent none of their values.
- **[`FormaDatePicker`](docs/component-catalog.md#formadatepicker) and `FormaDateRangePicker`** take `Disabled`, as the
  other pickers do. Their trigger's own `disabled` overrode one a host passed, so neither could be disabled.
- **[`FormaTextBox`](docs/component-catalog.md#formatextbox), `FormaPasswordBox`, `FormaTextArea`, `FormaColorPicker`,
  `FormaCheckBox`, `FormaToggleSwitch` and `FormaSlider`** post their values from a plain form rendered statically,
  under the name Blazor's own inputs write for the bound value, which the server binds back. They wrote no name, so a
  browser sent none of their values.
- **A [`FormaWindow`](docs/component-catalog.md#formawindow) minimized as it opens, or right after a press or focus
  inside it**, stays minimized. The activation that opening, the press or the focus asked for applied after the
  minimize and restored the window.
- **A Blazor Hybrid page reloaded while a [`FormaWindow`](docs/component-catalog.md#formawindow) was being activated**
  starts again. The window's teardown waited for the activation, which waited on a script call the old page would
  never answer.
- **A call on a [`JSInterop`](src/Framework/Forma.Framework.JavaScript.Interop/README.md#writing-a-wrapper) wrapper's
  attached instance still in flight as the wrapper detaches or is disposed** reports that it didn't run.
- **A [`FormaComposer`](docs/component-catalog.md#formacomposer)'s rich text editor rendered statically, or prerendered**,
  shows its document and takes no typing. It showed an empty canvas that took typing nowhere. Its disabled and read-only
  states reach assistive technology as `aria-disabled="true"` and `aria-readonly="true"`, which a bare attribute
  didn't.
- **A press on a row of a sidebar [`FormaDataTree`](docs/proposals/data-view-design.md#the-tree)** chooses the node pressed. A grid
  beside the tree that drew twice on its own retired the tokens the tree's rows carried, so the press, and the report
  of the focus it moved, named a node the tree no longer knew and chose nothing; and a press whose focus report
  reached the tree after it chose the node before. `IDataViewInteraction.BeginItemPass` and
  `IDataView.GetItemToken` take the view drawing the items, whose passes retire only the tokens it drew.
- **A text field whose edit the [input router](docs/proposals/input-router-design.md#a-fields-pending-edit) commits ahead of
  an action it routes** reports its change once. The browser reported the same edit again as the field lost the
  focus, so a field's change handlers, `OnChange` among them, ran twice for one edit.
- **A `Try*` call on a [`JSModule`](src/Framework/Forma.Framework.JavaScript.Interop/README.md#writing-a-wrapper)
  whose import was still under way as the module was disposed** reports that it didn't run. The release could run
  first, and the call then threw `ObjectDisposedException` into the component that made it.
- **A [culture switch](docs/proposals/culture-design.md#blazor-hybrid) made while a Blazor Hybrid web view's page was starting**
  stands. The page took the culture it started in for a switch of its own and switched the application back to it.
- **[`IsCultureFollowing`](src/Framework/Forma.Framework.Culture.Blazor.WebView/README.md#culture-routing)** tells only
  the navigation that moves a web view's address into the application's culture. It also told Back or Forward onto
  the page that navigation landed at, so a handler guarding the user's work let that traversal through.
- **A web view that [follows](docs/proposals/culture-design.md#culture-addresses-across-web-views) two culture switches in quick
  succession** stays in the later one. The earlier switch's address, landing after the later switch, switched the
  application back.
- **A navigation a web view makes to another culture's
  [address](docs/proposals/culture-design.md#culture-addresses-across-web-views) after its navigation handler refused Back or
  Forward** switches the application. It took the application's culture instead, as a traversal does.
- **A [`FormaSearchBox`](docs/component-catalog.md#formasearchbox) with a `DebounceDelay`** raises `OnSearch` on the
  renderer under Blazor Server and in a Blazor Hybrid web view. It raised it on a timer's thread, where the search's
  render failed and ended the page's session.
- **A day the keyboard focuses in `FormaCalendar`, the calendar
  [`FormaDatePicker`](docs/component-catalog.md#formadatepicker),
  [`FormaDateTimePicker`](docs/component-catalog.md#formadatetimepicker) and
  [`FormaDateRangePicker`](docs/component-catalog.md#formadaterangepicker) open**, is drawn as any day the reader can
  choose. It was drawn as faintly as an unavailable day, its focus ring with it.
- **A [composer](docs/component-catalog.md#formacomposer) dialog's confirming action** waits for the text its fields are
  still receiving, such as a long inline picture's address. It went on with what had arrived, so the image dialog
  asked for an address already entered.
- **A field that leaves its form while its text can't follow the reader's edits** takes with it the message
  [the edit boundary](docs/proposals/browser-transfer-design.md#the-edit-boundary) shows on it. The message stayed in the form,
  which then never validated.
- **A [`FormaComposer`](docs/component-catalog.md#formacomposer) whose editor's text can't follow the reader's edits**
  says so on its field, as the text inputs do, and takes it off once it can. Its commands and its form's actions
  stopped without a word.
- **A [`FormaNumberInput`](docs/component-catalog.md#formanumberinput)'s arrow keys** step from the number the reader
  typed, and a [`FormaSearchBox`](docs/component-catalog.md#formasearchbox)'s Enter searches the text typed, where
  that text is still on its way as the key is pressed. They read the text that had arrived.
- **A form's actions** wait for the time a [`FormaTimePicker`](docs/component-catalog.md#formatimepicker) or a
  [`FormaDateTimePicker`](docs/component-catalog.md#formadatetimepicker) is still receiving, and the picker says on
  its field when its text can't follow the reader's edits, as the text inputs do. The form went on with the time
  that had arrived, and the picker stopped without a word.
- **A text field whose [edit](docs/proposals/browser-transfer-design.md#edits) was lost on its way** follows the reader again once
  the application writes a text of its own into it, and an edit still arriving as the write lands gives way to it.
  The field kept saying its text couldn't follow the reader's edits, and its form refused its actions, until the
  reader edited it again. The late edit was applied over the text written.
- **A text field with a maximum length**, holding a longer text the application gave it, takes its whole text again
  [through the transfer](docs/proposals/browser-transfer-design.md#the-transfer) after an edit was lost on its way. It refused
  that text as longer than it accepts, and its text couldn't follow the reader's edits.
- **[`JSTransfer.ReadTextAsync`](src/Framework/Forma.Framework.JavaScript.Interop/README.md#writing-a-wrapper)** reads a
  streamed value other than a text as `null`, as it reads one carried inline. It threw an
  `InvalidOperationException`.
- **A text field drawn anew, or taken off its page and drawn again**, goes on from the
  [edits](docs/proposals/browser-transfer-design.md#edits) it sent before and holds the text the reader left in it. Where its
  old element had already left the page, as it can on a slow Blazor Server connection, it numbered its edits afresh,
  so an edit could be dropped or applied to the wrong text, and text not yet sent was lost.
- **A form's actions** wait for the hex value a [`FormaColorPicker`](docs/component-catalog.md#formacolorpicker) is still
  receiving, and the picker says on its field when its text can't follow the reader's edits, as the text inputs do.
- **A [`FormaColorPicker`](docs/component-catalog.md#formacolorpicker) holding text that isn't a hex color** says so by
  its field's name, in the reader's language. It said so in English, quoting the text.
- **The [culture state](docs/proposals/culture-design.md#one-culture-state-per-user-scope)** notifies its subscribers once the call
  that switched it has returned. Under Blazor Hybrid the application's culture coordinator was held while they ran, so
  a subscriber waiting on another native window's thread stopped that window's web view from starting or switching.
- **[`Forma.AddOns.Operations.Maui`](src/Framework/Forma.Framework.Browser.Maui/README.md#what-the-reader-gets)** keeps
  the file it saved last alone in the application's cache. Each print and download left its document there.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 5 | The changes `1.0.0-preview.5` released | [Explorer](docs/proposals/explorer-design.md), [data view](docs/proposals/data-view-design.md), [component foundations](docs/proposals/component-foundations-design.md), [input router](docs/proposals/input-router-design.md), [culture](docs/proposals/culture-design.md) and [browser transfer](docs/proposals/browser-transfer-design.md) | 34.4 h |
| | **Total** | | **34.4 h** |

## `1.0.0-preview.4`

*November 7, 2026*

### Added features

- **[`FormaPageHead`](src/Blazor/Forma.Blazor.Server/README.md#the-document-head)** takes `PageRenderMode`, the render
  mode a host gives `Routes`, which its head outlet renders in, so a page's title and head content follow the page
  once it's interactive.

### Fixed issues

- **[`FormaPageHead`](src/Blazor/Forma.Blazor.Server/README.md#the-document-head) writes the document's one title:**
  the one a page sets with `PageTitle`, or `Title` where the page sets none. It wrote `Title` ahead of the page's
  own, and browsers and search engines showed that one.
- **A Blazor Hybrid page reloaded while its components were still
  [loading their scripts](src/Framework/Forma.Framework.JavaScript.Interop/README.md#writing-a-wrapper)** starts again.
  The old page's components waited, as they were released, on a script the old page would never load, and the new
  page never started.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 4 | The changes `1.0.0-preview.4` released | *Unknown* | 1 h |
| | **Total** | | **1 h** |

## `1.0.0-preview.3`

*November 7, 2026*

### Added features

- **[`FormaField`](docs/component-catalog.md#formafield)** takes `FooterContent`, the content beneath its box and ahead of
  its messages, such as [`FormaPasswordBox`](docs/component-catalog.md#formapasswordbox)'s strength meter.

### Fixed issues

- **Every [labeled field](docs/component-catalog.md#formafield)** centers its label, while the label rests in the box, on
  the box itself, and so does what sits over the box, such as
  [`FormaPasswordBox`](docs/component-catalog.md#formapasswordbox)'s reveal toggle. Inside a form, where a field keeps
  room for a message beneath the box, they sat at its bottom edge.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 3 | The changes `1.0.0-preview.3` released | *Unknown* | 0.9 h |
| | **Total** | | **0.9 h** |

## `1.0.0-preview.2`

*November 6, 2026*

### Fixed issues

- **[`FormaPagination`](docs/component-catalog.md#formapagination)** stays within the width it's given in every
  language: its navigation buttons show their glyphs only where the glyphs stand in for the words, and where a
  language's words need more room than English's, the page box or the steps give way.

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 2 | The changes `1.0.0-preview.2` released | *Unknown* | 1.7 h |
| | **Total** | | **1.7 h** |

## `1.0.0-preview.1`

*November 5, 2026*

### Added features

- **The first release of Forma's packages**, each described by its README, with what Forma held at the time in
  [the features status](https://github.com/FormaUI/Forma/blob/v1.0.0-preview.1/docs/features-status.md) and [the catalog](docs/component-catalog.md).

### Work

| # | Work | Proposal | Model time |
| ---: | --- | --- | ---: |
| 1 | The changes `1.0.0-preview.1` released | [Data view](docs/proposals/data-view-design.md), [composer](docs/proposals/composer-design.md), [component foundations](docs/proposals/component-foundations-design.md), [culture](docs/proposals/culture-design.md), [WebView](docs/proposals/webview-design.md), [localization](docs/proposals/localization-design.md), [input router](docs/proposals/input-router-design.md), [browser transfer](docs/proposals/browser-transfer-design.md), [verification](docs/proposals/verification-design.md), [time inputs](docs/proposals/time-inputs-design.md), [currency input](docs/proposals/currency-input-design.md), [virtualization](docs/proposals/virtualization-design.md), [WebAssembly](docs/proposals/webassembly-design.md), [DOM watcher and engine](docs/proposals/dom-watcher-engine-design.md), [screen reader checks](docs/proposals/screen-reader-checks-design.md), [popover](docs/proposals/popover-design.md), [window](docs/proposals/window-design.md), [toolbar](docs/proposals/toolbar-design.md), [share](docs/proposals/share-design.md), [explorer](docs/proposals/explorer-design.md), [resources](docs/proposals/resources-design.md) and [media](docs/proposals/media-design.md) | 283.1 h |
| | **Total** | | **283.1 h** |
