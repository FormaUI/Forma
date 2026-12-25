# Suggestions Implementation Plan

The steps that carry out [the suggestions design](suggestions-design.md), in order, each landing with its tests and
its gate. They answer two of a host's requests, which [the requests record](../../REQUESTS.md#answered-for-other-projects)
records:

- **Request 60, text insertion and dialog cancellation,** is step 1. It is of use alone, so it lands and releases on
  its own, ahead of the rest.
- **Request 59, suggestions and labeled text,** is steps 2 to 8. Step 3, the visual viewport, is a fix of its own to every
  anchored popover, and lands as soon as it passes its checks.

Each step changes the READMEs and the changelog its change reaches in the commits that make it, and adds each term
it introduces to [the vocabulary](../repository-vocabulary.md) as its type lands. A step that breaks a
contract lists the break in the changelog with what changed, why and how to migrate, with an example, and has an entry
of its own in [the decision record](../../DECISIONS.md), as
[Forma's contract changes before `1.0.0`](../../DECISIONS.md#formas-contract-changes-before-100-wherever-a-better-design-calls-for-it)
sets out. Its package's `CompatibilitySuppressions.xml` admits the break where package validation finds it.

## Text insertion and dialog cancellation

1. **`TextInsertion`, `CancelAsync`, the frozen selection and the history's states.** ✅ The composer's half of
   [The composer](suggestions-design.md#the-composer):
   - `TextInsertion`, taken by both editors, written as text at the selection the editor held as the dialog opened,
     an empty one refused;
   - `RichTextEditorPlugin.JoinInsertions` taking `Func<ComposerInsertion, Task<bool>>`, and the plain text editor's
     plugin joining its editor the same way;
   - `IComposerDialogInteraction.CancelAsync`, with no default, implemented by `FormaComposer` and the test doubles;
   - the frozen selection carrying its document revision, released as its dialog closes or another replaces it, and an
     insertion refused where it no longer holds;
   - the dialog's three states, a cancel before the commit leaving the document unchanged;
   - `IComposerHistory.Undo` and `Redo` handing back a `ComposerHistoryState`, and the composer restoring its
     selection in the editor;
   - a text insertion recorded as one operation.

   The breaks are `CancelAsync`, `JoinInsertions`' delegate and the history's return type.
   - Gate: bUnit proves an insertion taken by each editor and an empty one refused, `CancelAsync` closing with no
     insertion, a cancel during the body's confirmation inserting nothing, a cancel during the insertion inserting
     once, a document replaced while the dialog is open refusing the insertion, and undo and redo restoring the
     document and the selection. Script tests prove the canvas writes the text as text at the frozen selection. A
     browser check inserts from a dialog's body into each editor, in every interactive runtime, and undoes and redoes
     it.
   - Departure: the composer freezes the selection of its own editors alone, and gives them alone the focus after a
     dialog's insertion, joined to them through an internal contract, since the design names no public one. A host's
     own editor has nothing frozen, so its dialog's insertion goes to the last selection the editor reported, and the
     focus returns to what opened the dialog.

## The shared contracts

2. **`Forma.Framework.Suggestions`.** ✅ The assembly and its four types,
   [The host's contract](suggestions-design.md#the-hosts-contract): a trigger checked as one character of the
   punctuation or symbol categories, `Suggestion` refusing an empty text or label, and the merge of
   [Several providers](suggestions-design.md#several-providers) as a type of the assembly's own, which the text
   fields and the composer both use.
   - Gate: unit tests prove the trigger rule over surrogate pairs, marks, letters, digits and white space, and the
     merge: registration order, the same text from two providers, the same label for two texts kept as given, each
     suggestion listed in its own group or its provider's, an empty group refused, a mixed `TotalCount`, answers
     arriving out of order and one provider failing.
   - The merge is `CompositeSuggestionProvider`, a provider made of the providers it merges. It checks each
     provider's triggers as it's given one, so a text field and the composer throw where each makes it, from its
     one provider or from the providers in an editor's scope. A provider's failure cancels the token the others
     were handed, and the search throws it once every provider asked has settled. A failure a provider throws as
     it is asked leaves the providers after it unasked.
   - `SuggestionMatches` refuses a `TotalCount` below its count of suggestions, which the design's contract states.

## Caret, placement and replacement

3. **The anchored popover's visual viewport.** ✅ [The anchored popover and the visual viewport](suggestions-design.md#the-anchored-popover-and-the-visual-viewport),
   for every popover the behavior places, landed on its own.
   - Gate: script tests prove the room measured against the visual viewport's offsets and size. Browser checks prove
     the combo box's list placed after the page and a scrolling ancestor scroll, a resize, a zoom, a direction change
     and, on the Android emulator, a phone's keyboard opening; the capped list kept where the reader scrolled it as
     it is placed again, and moved to the side it fits whole on as its matches widen, in Chromium and WebKit; and the
     popover design states the viewport.
   - Departure: the popover publishes its room as `--forma-popover-available-block-size`, and its content caps its
     height by it, where the design caps the popover's own height. A list scrolls its rows and a calendar's surface
     scrolls past the room, where a capped popover would cut off content that doesn't scroll. Where the popover fits
     on neither side, it takes the side with more room where its content caps itself there, and keeps the side asked
     for where it doesn't. A popover wider than the visible part keeps its place in the window.
   - The zoom is checked in the Server runtime in Chrome, the page scaled through Chrome's DevTools protocol, since
     headless Chrome takes no pinch a check synthesizes.
   - Departure: the keyboard isn't checked on the Android emulator. A check page there is laid out at the size the
     checks give it through Playwright, which holds while a keyboard opens, so the page measures no keyboard. The
     script tests prove the placement in the visual viewport a keyboard leaves. What a keyboard changes for a page in
     a web view at the device's own size is open.
   - The anchor as a rectangle, and the placement asked for again, land with the caret's rectangle in step 4, their
     first consumer.
4. **The caret's rectangle, the stretch and the replacement.** ✅ `CaretGeometry`, the anchored popover's rectangle
   anchor and its placement asked for again, the text source's three members, and `TextSuggestions` with its session,
   its pause, its routes, its dismissal and its checks before writing, as
   [Where a stretch starts and ends](suggestions-design.md#where-a-stretch-starts-and-ends),
   [A suggestion session](suggestions-design.md#a-suggestion-session) and
   [Accepting a suggestion](suggestions-design.md#accepting-a-suggestion) set out.
   - Gate: script tests prove every row of the design's table of stretches, the 64-character bound, a dismissed
     stretch, `isComposing` and `compositionend`, a `beforeinput` Enter, each check before writing rejecting a stale
     replacement, a replacement through a field's source and a provided one, and `CaretGeometry` against a mirror.
   - The browser's half landed, `text/TextSuggestions.js`. Its C# half, its options, its search and its session's end
     reaching .NET through the engine, lands with the text fields in step 5, its first consumer. Its DOMQL vocabulary,
     `@field.suggestions`, waits for the request model of
     [the DOM watcher and engine](dom-watcher-engine-implementation-plan.md), as every capability's does.
   - The listbox carries the search revision it was rendered for as `data-forma-search-revision`, and each option the
     text it writes as `data-forma-suggestion-text`. The browser marks the listbox `aria-busy` while its options
     aren't actionable, and accepts no option drawn `aria-disabled`.
   - Departure: a text field's document revision is its text itself, which its source compares as it replaces, where
     the design names the text edits' revision, since a field that updates on change advances no revision as the
     reader types.
   - Departure: a caret that moves from the stretch's end closes the list, a move within the stretch among them, since
     an acceptance writes only where the caret ends the stretch.

## The text fields

5. **`Suggestions` on `FormaTextBox` and `FormaTextArea`.** ✅ The list part, `FormaSuggestionList`, its strings in
   every language pack, and a suggestions tab on each field's Showcase page.
   - Gate: bUnit proves the list rendered for a search's answer, each search asked once after the pause and the one
     before it cancelled, a late answer dropped, an option too long for the field drawn unavailable, the ARIA of
     [Accessibility](suggestions-design.md#accessibility), each group's heading among it, a static render inert, a bad
     trigger throwing, and an email box refusing a provider. Browser checks, in every interactive runtime, WebKit and
     the web view, prove typing a trigger, narrowing, accepting by Enter and by a click, the caret left after the text
     written, Tab leaving, Escape, blur and a caret move dismissing, a field in a disabled fieldset opening no list, the
     list placed in left-to-right and right-to-left text and after a line wraps, the rows of
     [The list's rows](suggestions-design.md#the-lists-rows) aligned across groups, a separator after a group, and
     wrapped at a narrow width, a composition typed through CDP's IME events, an accepted suggestion reaching the
     bound value once with its validation and character count, a form submitted after an acceptance, and each page
     rendered statically. They also check which input types take the selection APIs in each engine, and record what
     each engine's undo does after an acceptance, which the fields' README states.
   - The engine's half landed, `DomTextSuggestions`: the engine attaches a field's suggestions and hands each search
     to its owner, cancelling the one it supersedes, and drops a search of a session that ended or at a revision the
     searches passed. The browser tells .NET a session's end once, whether the reader dismissed its list or accepted a
     suggestion, and sets the field's `aria-controls`, and a combobox's `aria-expanded`, while the list is open; step 8
     sets them from the list's first answer instead.
   - Departure: `FormaSuggestionList` is public, since Razor declares every component class public, and the sync a field
     drives it by is internal, so the list offers nothing outside a field. Its provider is the field's
     `CompositeSuggestionProvider`, which the field makes of the host's provider. `Forma.Blazor` makes its internals
     visible to `Forma.Blazor.Composer` with step 6, the list's second consumer.
   - Departure: the browser also reads the stretch as it attaches to a field that holds the focus, so a stretch typed
     before the field's scripts loaded opens the list, as the field's edits take the text typed before they listened.
   - Departure: a search the browser couldn't send to .NET, as one sent while a Server circuit is down, ends its
     session in the browser, so the list closes until the reader types on rather than staying open with nothing to
     answer it.
   - Found: in Chromium and in WebKit, an undo right after an acceptance leaves the text as the acceptance wrote it,
     which the README states and a browser check holds each engine to.
   - Found: Chromium reports a text box's client box without its padding, so the caret's measure reads a text box's
     padding box from its borders, and a text area's from its client box, which both engines report whole.
   - Found: on the Android emulator, Gboard 17.2 types into a text box and a text area in the web view one plain
     insertion to a key, outside any composition. A search goes out at each key, a tap on an option is accepted, a
     space ends the stretch and closes the list, and a Backspace into the stretch opens it again.
   - Found: a keyboard that composes each word as it is typed keeps a composition under way through the search text,
     so no search is sent until the word commits, and a tap on an option is refused while the composition lasts. It
     stays as it is until a keyboard a reader uses is seen composing in a field, as
     [the decision](../../DECISIONS.md#suggestions-wait-for-a-keyboard-seen-composing-as-it-types) records.

## The composer's editors

6. **Suggestions in the rich text canvas and the plain text editor.** ✅ A plugin that is a provider offers its
   suggestions in its scope, an acceptance is recorded as one history operation, and the composer's Showcase page has a
   suggestions tab.
   - Gate: bUnit proves the providers in scope asked and merged, an acceptance recorded as one operation, and undo and
     redo restoring the text and the selection on each side of it. Script tests prove a stretch read across inline
     formatting and ended at a block's boundary and at non-text content, and a replacement through the canvas's
     source. Browser checks prove each editor's suggestions as step 5's prove the fields', with an edit and an
     acceptance made together.
   - The editors attach their suggestions with `TextSuggestionOptions.CommitsAcceptance`, an option of the suggestions
     behavior that dispatches the field's `change` before it writes a suggestion and again after it. So the canvas and
     the textarea each commit the typing before an acceptance, then the acceptance, as
     [History](suggestions-design.md#history) states.
   - The canvas reads and writes its text around the caret through `CaretText`, behind its source's
     `readAroundCaret`, `measurePosition` and `replace`, and announces a replacement as an `insertReplacementText`
     edit, so its edits take where the replacement began. It writes and measures a stretch from the text holding its
     trigger, so a stretch that starts a block, or follows a line break or a picture, leaves what stands before it.
7. **Labeled text,** [Labeled text](suggestions-design.md#labeled-text): `IComposerTextLabelPlugin`, the canvas's
   matching of the blocks an edit touched, its asks, its refresh on `TextLabelsChanged`, and `TextLabels.js`. ✅ The
   composer's README has a section on a host's label plugin, and the composer's Showcase suggestions tab shows each
   member's handle by the member's name.
   - Gate: bUnit proves labels asked once for each changed set, a refresh dropping an earlier one's answer and making
     no history entry, a pattern that won't compile failing the component, and an accepted suggestion and a text
     insertion labeled before they're written. Script tests prove the pattern's rules, labels drawn and serialized
     away, a labeled text stepped over and deleted whole, copied, cut, pasted and dragged as its stored text, and the
     Source view showing the stored text. Browser checks prove a delayed label, a refresh keeping the caret, and undo
     and redo over labeled text.
   - The canvas's labels are `TextLabels.js`, beside the editor's other modules, which the folder names `.js`, where
     the step named `TextLabels.mjs`.
   - A suggestion's labels are asked as its list is about to show it, through `FormaSuggestionList`'s
     `PrepareSuggestionsAsync`, which the rich text editor gives its asks, and held until the suggestion is written.
     A text insertion's labels are asked before the editor writes it. Both meet the design's rule that a label is asked
     before its text is written, as [the decision record](../../DECISIONS.md#a-suggestions-labels-are-held-before-its-list-shows-it)
     sets out.
   - The Preview draws its labels through a script of its own, `RichTextPreview.js`, over the same `TextLabels`. Its
     renderer tracks only the top-level nodes of the markup it renders, so the document stands in one content element
     laid out as the page's own children, and the script labels every text inside it, as
     [the decision record](../../DECISIONS.md#the-previews-document-stands-in-one-element) sets out.
   - The canvas draws no label in the block an input method composes in until the composition ends, then matches that
     block, as [the decision record](../../DECISIONS.md#a-label-waits-out-a-composition-in-its-block) sets out.
   - The attribute holding a label's stored text is named afresh as each page loads the canvas, so a document's markup
     can't carry a labeled text the canvas didn't draw, as
     [the decision record](../../DECISIONS.md#a-labels-stored-text-is-held-under-a-name-each-page-load-makes) sets out.
   - After a refresh, the canvas holds again the labels of the suggestions an open list shows, since the refresh dropped
     them, and an answer to an ask made before the refresh is held nowhere.
   - `ComposerTextLabel` refuses an empty text or label, as `Suggestion` does.
   - Browser checks also prove a labeled text stepped over and deleted whole, the Preview showing its label and the
     Source view its stored text, a late label keeping the caret at the start of the paragraph after it, the Preview
     labeling a document whose text stands in no block, and no label drawn in the paragraph an input method composes
     in until it commits.
   - Script tests also prove the editor committing and copying the stored text and asking nothing during a
     composition, a bolded label kept whole, a span the canvas didn't draw taken as the text it shows, a block no edit
     touched left as it stands, the selection and the remembered and frozen ranges kept where they stand and in their
     direction as labels are drawn and revealed, an ask a refresh repeated kept until the later ask settles, and the
     Preview's copy and drag carrying the stored text.
   - bUnit also proves a stored file's name labeled before the canvas writes it, an answer given after a plugin's
     labels changed held nowhere, an open list's suggestions labeled again after a refresh and a closed list's not, a
     failed or malformed answer reported through the component, and the Preview's content element, its refresh and its
     refusal of a pattern that won't compile.

## Accessibility and integration

8. **The screen reader, phone and integration checks,** across the fields and both editors: ✅
   - NVDA's speech of the list's name, its count and the active option, once each, in a text box, a text area and the
     canvas, inside a modal dialog among them, which decides
     [the active option's announcement](suggestions-design.md#accessibility); ✅
   - a phone's screen reader, its keyboard, and a touch that scrolls the list accepting nothing, on the Android
     emulator; ✅
   - English, Spanish and Hebrew, mixed direction, zoom and forced colors; ✅
   - the regression cases: a delayed provider, a delayed label, an edit and an acceptance made together, a dismissal
     while a search is under way, a cancel during a confirmation, and a document replaced while a dialog is open; ✅
   - a host's integration cases, `@@` and `@member:`, as a provider's search texts. ✅
   - Gate: each check passes in the runtimes it names, and the READMEs and the composer's design say what a host does
     to offer suggestions and labels.
   - Browser checks prove, in every runtime, a host's `@@` and `@member:` handed as typed to a provider in a text box
     and to a plugin in each editor, and the text it gives written. They also prove a slow provider's list saying it is
     searching until the answer comes, an earlier search's late answer left unshown, and a list dismissed during a
     search staying closed. In the composer, a dialog cancelled while its body answers inserts nothing, and each editor
     refuses a dialog's text once the host replaced the document while the dialog was open. A delayed label is step 7's
     check, and an edit and an acceptance made together step 6's.
   - Browser checks prove the list placed within the part of a zoomed page the reader sees, on the Server; the active
     option outlined in the system's highlight under forced colors, on the Server and in WebKit; and a finger's drag
     scrolling the list and accepting nothing, on the Server, in the web view and on Android.
   - The Showcase's suggestions tabs, walked in English, Spanish and Hebrew, at 200% zoom and under forced colors, show
     the list in place in either direction, Latin names in a right-to-left list among them. The text area's tab has a
     field in a modal dialog, whose list opens inside the dialog.
   - Found: on the Android emulator, TalkBack speaks the status region once for each search, *8 suggestions*, *4
     suggestions*, *2 suggestions*, and *Searching…* where the answer takes longer than a moment. Escape closes the
     list and keeps the focus in the field, and a tap on an option accepts it with TalkBack on. Back hides the keyboard
     and leaves the list open.
   - Found: TalkBack stops on the list whole, as *Suggestions. List*, and on none of its options, so a reader using it
     can neither hear a suggestion nor accept one. Chromium on Android gives an option of a field's list the focusable
     state only while the field names an element as its `aria-activedescendant`, and no option is active as the list
     opens. With the field's `aria-activedescendant` naming the listbox, TalkBack speaks an option's description, name
     and position, *Sales. Ana Cohen. 2 of 2. In list Suggestions*, and a double-tap accepts it, the focus staying in
     the field. An option given `tabindex="-1"` is spoken too, but a double-tap moves the focus to it, the field's blur
     ends the session, and nothing is accepted.
   - Found: as a text box's list opens, Chromium on Android speaks the combo box's own *expanded, 0 autocomplete
     options available*, counting the options before the first answer is drawn, and then the status region's *8
     suggestions*. Where an answer is already drawn as the list opens, it speaks *expanded, 8 autocomplete options
     available*.
   - Departure: the field is marked open, controlling the list and a combobox expanded, from the first answer to the
     session's latest search, and while no option is active its `aria-activedescendant` names the listbox, so a
     phone's screen reader reaches each option, as
     [the decision](../../DECISIONS.md#a-field-names-its-suggestion-list-while-no-option-is-active) records. Script
     tests and browser checks hold the field's state while the list waits for its first answer, as it holds an answer
     and narrows, and as it closes. NVDA's scenarios fail where a step hears the list's name, the count or an option
     more than once.
   - Found: with the field naming the listbox, TalkBack's focus moves from the field onto the list as the list holds
     its first answer, speaking *Suggestions. List* in place of the field. A text box's combo box speaks *expanded, 8
     autocomplete options available* for that first answer alone. The input focus stays in the field, so typing goes on
     and narrows the list. A swipe from the list reaches each option, *Design. Ana Levi. 1 of 2. In list Suggestions*,
     and a double-tap on an option accepts it, the focus staying in the field: in a text area as built, and in a text
     box with the same attributes set by hand. Escape and an acceptance clear the field's state, and TalkBack's focus
     returns to the field.
   - Found: NVDA, in Chrome on Windows, speaks the list's name once, as the list holds its first answer, after the
     count: *Searching…*, *2 suggestions*, *Suggestions list*. Each option is spoken alone as the arrow keys make it
     active, its group with the first: *Members grouping*, *Yael Bianchi Engineering 1 of 2*, then *Yael Biton Design 2
     of 2*. The same holds in a text box, in a text area in a modal dialog and in the composer's canvas, in English and
     in Hebrew, and nothing is spoken twice.
