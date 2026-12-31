# Suggestions and labeled text design

This design covers three capabilities a host asked of Forma's text fields and its composer, and the rules a change to
them must keep. [The implementation plan at its last commit](https://github.com/FormaUI/Forma/blob/a86a49c718207a3dac890145017046a62ac30e5e/docs/accepted/suggestions-implementation-plan.md) keeps the order it was built in and what each
step found.

- **Suggestions.** `FormaTextBox`, `FormaTextArea` and both of the composer's editors open a host's list at the caret
  when the reader types a character the host names, such as `@`. What the reader types after it narrows the list, the
  host answers each narrowing, and accepting a suggestion replaces what was typed with the text the suggestion carries.
- **Labeled text.** The composer's rich text canvas shows a stretch of its text, which a host's pattern matches, by a
  label the host gives. The document keeps the text itself.
- **Text insertion and dialog cancellation.** A composer dialog's body can put text into the document at the selection
  the editor held as the dialog opened, and can close its dialog as its cancelling action does.

In this document:

- [Concepts](#concepts)
- [The host's contract](#the-hosts-contract)
- [What a character is](#what-a-character-is)
- [Where a stretch starts and ends](#where-a-stretch-starts-and-ends)
- [A suggestion session](#a-suggestion-session)
- [Accepting a suggestion](#accepting-a-suggestion)
- [Several providers](#several-providers)
- [The list's rows](#the-lists-rows)
- [Keyboard, pointer and composition](#keyboard-pointer-and-composition)
- [Accessibility](#accessibility)
- [The text fields](#the-text-fields)
- [The composer](#the-composer)
- [Labeled text](#labeled-text)
- [The anchored popover and the visual viewport](#the-anchored-popover-and-the-visual-viewport)
- [Render modes](#render-modes)
- [Where each part lives](#where-each-part-lives)
- [Strings](#strings)

## Concepts

| Concept | Name | Meaning |
| --- | --- | --- |
| A choice a field offers to write at the caret | **suggestion**, `Suggestion` | Forma's word for a choice a field offers, as the time box's `Suggestions` are |
| The character that opens the list | **trigger** | One character a provider names, such as `@` |
| What the reader typed after the trigger, up to the caret | **search text**, `SuggestionSearch.Text` | What a provider matches, as the combo box's search text is |
| The trigger and the search text, as they stand in the field | **stretch** | The run of text an accepted suggestion replaces |
| What finds suggestions | **suggestion provider**, `ISuggestionProvider` | The host's source of suggestions |
| The suggestions the list shows under one heading | **suggestion group**, named by `Suggestion.Group` | Where the suggestions in it come from, named by their provider's `Group` unless a suggestion names its own |
| One open list, from the stretch that opens it to its close | **suggestion session** | The unit every answer and every acceptance is checked against |
| A stretch of the composer's text shown by a host's label | **labeled text**, `ComposerTextLabel` | The document holds the text, and the canvas shows the label |
| Text a dialog puts into the document | **text insertion**, `TextInsertion` | A `ComposerInsertion` beside `ResourceInsertion` |

The composer's `ComposerInputTrigger` is a different concept: typed text that fires a command. A *trigger* in this
design is always a suggestion's trigger. Whether the two share the text observation and matching described here is
decided before `ComposerInputTrigger` gains an editor that fires it.

Five values stay distinct, and none is derived from another:

| Value | Where it is | What it is |
| --- | --- | --- |
| The text searched | `SuggestionSearch.Text` | What the reader typed after the trigger |
| The text inserted | `Suggestion.Text` | The canonical value an accepted suggestion writes, exactly as given |
| The list's label | `Suggestion.Label` | What the list shows for the suggestion |
| The composer's label | `ComposerTextLabel.Label` | What the canvas shows in place of a stored text |
| The description and icon | `Suggestion.Description`, `Suggestion.Icon` | A column and a glyph the list shows beside the label |

## The host's contract

The contract is its own Framework assembly, `Forma.Framework.Suggestions`, with the namespace of its name. It
references neither Blazor, ASP.NET Core nor the composer, so a host writes one provider and hands it to a text box, a
text area and a composer alike, with no adapter.

```csharp
public interface ISuggestionProvider
{
    /// <summary>The characters that open the list.</summary>
    IReadOnlyList<string> Triggers { get; }

    /// <summary>The name of the group the list shows the provider's suggestions in.</summary>
    string? Group => null;

    /// <summary>Finds the suggestions for what the reader typed after a trigger.</summary>
    Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken);
}

public sealed record SuggestionSearch(string Trigger, string Text);

public sealed record Suggestion(string Text, string Label)
{
    public string? Description { get; init; }
    public Icon? Icon { get; init; }
    public string? IconLabel { get; init; }
    public string? Group { get; init; }
}

public sealed record SuggestionMatches(IReadOnlyList<Suggestion> Suggestions)
{
    public int? TotalCount { get; init; }
}
```

- **A trigger is one character of Unicode's punctuation or symbol categories,** as
  [What a character is](#what-a-character-is) defines one, so a letter, a mark, a digit, white space or a control is
  never a trigger. A provider whose triggers break this rule throws `ArgumentException` where it is given: from
  `OnParametersSet` in a text field, and as the composer activates its plugins.
- **`Suggestion` refuses an empty `Text` or `Label`,** throwing `ArgumentException` as it is constructed, so a provider
  fails where it builds one.
- **`TotalCount` is how many suggestions match in all,** at least as many as `Suggestions` holds, as
  `SelectOptionMatches.TotalCount` is. Null means the list shows them all.
- **A `Group` is never empty or white space,** since the list shows it as a heading. `Suggestion` refuses one with
  `ArgumentException`, and a provider whose `Group` is one fails the search with `InvalidOperationException`.
- **The host localizes `Text`, `Label`, `Description` and `Group`,** a suggestion's and a provider's. Forma writes
  `Text` and shows the others as given.
- **A provider that throws fails the component** through `DispatchExceptionAsync`, as the combo box's `OptionSearch`
  does. An `OperationCanceledException` for a search Forma cancelled is the cancellation, never a failure.

Host syntax stays the host's. A provider decides what its search text means: a provider of tags can read `now:year`,
and one of members can read `@ana`, where `@@ana` was typed. Forma's rules decide only where a stretch stands.

## What a character is

A **character** is a Unicode scalar value, in C# and in script alike: a `Rune` in .NET, and one element of a string's
iterator in JavaScript, which steps by code points. Both count a surrogate pair as one character and a combining mark
as one character of its own.

- **A trigger is one character,** so `＠` (U+FF20) is a trigger of its own, which a host names beside `@` where it
  wants both.
- **A search text holds at most 64 characters.** A longer one closes the list, which opens again where the reader
  shortens the stretch.
- **A field's maximum length and its character count stay in UTF-16 code units,** which the browser's `maxlength`
  counts and .NET's `string.Length` counts, so an accepted suggestion is held to the same length the reader's typing
  is.

## Where a stretch starts and ends

The browser finds the stretch after each `input` event, at `compositionend`, and as it attaches to a field that holds
the focus, so a stretch typed before the field's scripts loaded opens the list. Every rule is about the text as it
stands, never about the keys that made it.

- **A trigger starts a stretch** where it stands at the start of the text, at the start of a block, or after white
  space, a line break, non-text content, an opening bracket or an initial quotation mark (Unicode `Ps` and `Pi`), or
  the quotation mark `"` or the apostrophe `'`.
- **The search text runs from after the trigger to the caret,** through every character but white space. Punctuation,
  letters of any script, digits, marks and further triggers are all search text.
- **White space ends the search.** White space is what ECMAScript's `\s` matches, the one test the browser applies.
- **The stretch starts at the qualifying trigger nearest before the caret** with no white space between them.
- **A caret mid-word opens nothing:** the list opens only where the character after the caret is white space,
  punctuation, a line break, non-text content, a block's end or the text's end. A stretch therefore never reaches past
  the caret, and accepting a suggestion never replaces text after it.
- **In the composer's canvas, a stretch lies within one block.** It reads across inline formatting, so
  `@a<b>na</b>` is the search text `ana`. A block's boundary, a line break and non-text content, such as an image or a
  labeled text, end it.

| Text, `\|` the caret | Stretch | Why |
| --- | --- | --- |
| `Hi @an\|` | `@an` | A trigger after white space |
| `ana@exam\|` | none | A trigger after a letter, as in an email address |
| `(@an\|)` | `@an` | A trigger after an opening bracket, the caret before punctuation |
| `\@an\|` | none | A trigger after a backslash, which a host's escape can use |
| `@@an\|` | `@@an`, search text `@an` | The second `@` follows a trigger, so the first starts the stretch |
| `@now:ye\|` | `@now:ye`, search text `now:ye` | Punctuation is search text |
| `@an\|a` | none | A caret mid-word |
| `@é\|`, typed as `e` and U+0301 | `@é`, search text of 2 characters | A combining mark is a character of its own |
| `שלום @אנ\|` | `@אנ` | Direction doesn't change the rules |

## A suggestion session

A suggestion session is one open list. Every answer, every key and every acceptance is checked against it, so a
suggestion never overwrites later typing, and a late answer never acts.

### What identifies a session

A session is identified by:

- **the editing surface:** the element it opened in, by its runtime identity;
- **the session number:** a number the browser mints for each stretch it opens a list on;
- **the trigger, and the replacement range:** where the stretch starts and the caret ends it;
- **the search revision:** a number the browser advances with each search it sends;
- **the document revision:** the revision of the surface's text the search was sent at. In a text field it is the
  text itself, which the field's source compares as it replaces, since a field that updates on change advances no
  revision as the reader types. In the composer it is the canvas's own.

### Who owns what

Each piece of state has one owner, and there is no round-trip for a key the list acts on.

| The browser owns | C# owns |
| --- | --- |
| Finding the trigger and the stretch | The provider's calls, and cancelling a superseded one |
| The 300 ms pause before a search is sent | The matching rules: which providers are asked, and how their answers merge |
| Measuring the caret, and placing and following the list | The suggestions' models, and rendering the options |
| The active option, its highlight and scrolling it into view, among the options received | Localization and the announcements |
| Dismissing the list at once, on Escape, blur, a press outside or the caret moving from the stretch's end | The document: its changes, validation and history |
| Checking a replacement is still valid, and writing it | Writing a text insertion's place in the document, through the editor that takes it |

### The search

1. **The browser opens a session** on the first stretch it finds, sending nothing yet.
2. **After 300 ms without a change to the search text,** the browser advances the search revision and sends the
   search: the session, the revision, the trigger, the search text and the field's length. The list opens busy, its
   previous options kept and not actionable.
3. **C# asks the providers,** cancelling the search the session had under way, and awaits their answers.
4. **C# renders the answer only where its revision is the session's latest,** checking after the await whatever the
   provider did with the token, so a provider that ignores cancellation can't put an old answer on the list. The
   listbox carries the revision it was rendered for.
5. **The browser takes the options as actionable** once the rendered revision is the latest it sent.

A search the browser can't send to .NET, as one sent while a Server circuit is down, ends its session in the browser.
The list closes until the reader types on, rather than staying open with nothing to answer it.

A stale answer is never actionable:

- **A change to the search text** clears the active option and blocks acceptance until the answer to the new search
  is rendered.
- **A late answer never replaces a newer one,** never reopens a dismissed list, never restores an active option of an
  older answer, and never reaches another surface or a newer document revision, since each check above is the
  session's and the revision's.
- **Dismissing the list ends the session in the browser at once,** and tells C#, which cancels the search and drops
  what answers after it.

## Accepting a suggestion

Accepting writes the suggestion's `Text` in place of the stretch, with nothing added, and leaves the caret after it.
The browser accepts on Enter while an option is active, and on a click on an option.

### The check before writing

Just before it writes, the browser checks that:

1. the session is open, on the surface the reader is in;
2. the options are those of the session's latest search;
3. the surface's text stands at the document revision the latest search was sent at;
4. the text in the replacement range is still the trigger and the search text, with the caret at its end;
5. the surface is neither disabled nor read-only.

A replacement that fails any check is rejected: nothing is written, and the list goes busy again, or closes where the
stretch has gone.

### Writing it

- **A text field's replacement is written in the browser** through the field's text source, `setRangeText` over the
  stretch, and the `input` event that follows. The field's text edits carry it to .NET as they carry typing, so the
  value, `ValueChanged`, validation, the `EditContext`'s notifications and the character count each hear it once.
  The acceptance C# hears afterwards closes the list and announces nothing to the value.
- **A suggestion longer than the field has room for is refused whole,** never truncated. The browser checks the length
  the replacement leaves against the field's maximum length, and C# draws such an option unavailable, measured by the
  field's length the search carried.
- **The update mode is the field's own:** a field that updates on change commits the accepted text with the rest of
  its draft, as it commits typing.
- **An accepted suggestion is an edit like typing** for a form's submission and its pending edits, which settle before
  the form submits.
- **The composer's editors write it in the browser too,** each through its own source, and commit it at once, so the
  composer records it as one operation in its history, as [The composer](#the-composer) sets out.
- **After a suggestion is accepted, the session ends,** and typing on after it, punctuation included, opens no list
  until a trigger starts a stretch again.

## Several providers

A text field takes one provider, which it asks through the merge as the composer asks several, so a lone provider's
suggestions are listed in its group too. The composer asks every plugin in an editor's scope that is a provider and
names the trigger typed. Their answers merge in registration order, and the result is the same however their answers
arrive.

- **Every provider asked is awaited** before the answer is rendered, so the merged order never depends on which
  provider answers first.
- **Each provider's suggestions keep their own order,** after those of the providers registered before it.
- **The same `Text` from two providers is one suggestion:** the first, since accepting either writes the same text,
  and the document can't hold which provider gave it. A host whose sources share a text gives each its own, such as
  `@team:design` beside `@member:design`.
- **Each suggestion is listed in its group:** the `Group` it names, or else its provider's `Group`, which the merge
  writes into it. A suggestion that names neither is listed in no group.
- **Each suggestion shows its label and description as its provider gives them.** Suggestions are never merged by
  label, and making each one distinct to the reader is the host's: its provider gives each a label or a description
  of its own, as a member's unique username.
- **The merged `TotalCount` is the sum, for each provider, of its `TotalCount` or its count of suggestions,** where
  any provider gives one, and null where none does.
- **A provider that throws fails the component,** as a single provider's failure does, and the others' answers to
  that search aren't shown. Its failure cancels the token the others were handed, and the search throws it once every
  provider asked has settled. A failure a provider throws as it is asked leaves the providers after it unasked.
- **The merge is `CompositeSuggestionProvider`,** a provider made of the providers it merges, in the contract's
  assembly. It checks each provider's triggers as it is given one, so a text field and the composer each throw where
  they make it.

## The list's rows

The list shows the suggestions in the merged order, each group under a heading naming it, with their labels and
descriptions in two columns:

```text
Members
  Ana Levi       Design
  Ana Cohen      Sales
Dynamic tags
  Year           2026
  Date           December 23, 2026
```

- **The list keeps the merged order,** so a group's heading stands above its first suggestion and again wherever the
  group comes back after another, and a group's suggestions are never gathered from where their providers put them.
- **A suggestion of no group stands under no heading,** and a separator sets it apart from a group before it, so it
  never reads as one of that group's.
- **Labels and descriptions stand in two columns, aligned across the whole list,** groups included: every label starts
  at one edge and every description at another. The label column is as wide as the widest label the list shows, up
  to half the list's width, and a wider label wraps within it.
- **The icon stands before the label,** in a column of its own wherever any suggestion has one.
- **A list too narrow for both columns draws every description under its label,** every row alike, so neither is cut
  short.

## Keyboard, pointer and composition

### Keyboard

The list's routes are registered on the input router only while the list is open, ahead of the field's own routes and
the composer's bindings, so a host's remapping reaches them and a closed list takes no key. The focus stays in the
field throughout.

| Key | While the list is open |
| --- | --- |
| ArrowDown | With no option active, activates the first; otherwise the next, staying at the last |
| ArrowUp | With no option active, activates the last; otherwise the previous, staying at the first |
| Enter | Accepts the active option. With none active, Enter is the field's own |
| Tab, Shift+Tab | The page's focus navigation, which closes the list as the field loses the focus |
| Escape | Closes the list and dismisses the stretch. The next Escape is the field's or its container's, such as a dialog's |
| ArrowLeft, ArrowRight, Home, End | The caret's, closing the list as the caret moves from the stretch's end, within the stretch too, since an acceptance writes only where the caret ends the stretch |

- **No option is active as the list opens, or as an answer replaces another,** so Enter never inserts what the reader
  didn't choose.
- **A dismissed stretch stays dismissed:** typing on in it opens no list, until the caret leaves it and a trigger
  starts a stretch again.
- **Moving the caret alone never opens the list,** so a click or an arrow into an old stretch leaves it closed until
  the reader types there.

### Pointer and touch

- **A click on an option accepts it.** A press on the list keeps the focus in the field, as the combo box's list does,
  so a phone's keyboard stays up. A touch that scrolls the list makes no click, so it accepts nothing.
- **Hover tints an option only under `@media (hover: hover)`,** and never makes it active.
- **Each option is at least 24 px high, and 44 px under `(pointer: coarse)`.**

### Composition and virtual keyboards

- **IME composition takes precedence.** A key pressed while a composition is under way is never taken, and an input
  while composing sends nothing. The stretch is read again at `compositionend`, so a reader typing in Japanese or
  Chinese searches on the committed text.
- **A keyboard that composes each word as it is typed is held to the same rule:** no search is sent until the word
  commits, and a tap on an option is refused while the composition lasts, as
  [the decision](../decisions.md#suggestions-wait-for-a-keyboard-seen-composing-as-it-types) records. Gboard on
  Android types into a field one plain insertion to a key, outside any composition.
- **The stretch is read from the text after each input,** never from `keydown`, since a virtual keyboard reports a
  typed character's key as `Unidentified`, and predictive text replaces a whole word in one input.
- **An Enter a keyboard sends as `beforeinput` alone,** an `insertLineBreak` or an `insertParagraph` with no Enter key,
  as some Android keyboards do, accepts the active option where one is active.

### Direction

- **The list hangs from the trigger's reading-start edge,** mirrored in right-to-left text. The direction is read from
  the element holding the trigger, so a block's own `dir` in the composer is respected.
- **Each label and description is drawn with `dir="auto"`,** so a left-to-right tag such as `@now:year` in a
  right-to-left list reads whole.
- **ArrowUp and ArrowDown are the same in both directions.** The horizontal arrows stay the caret's, which the browser
  moves in bidirectional text.

## Accessibility

The text box follows the [APG combobox pattern](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/) and its
[editable combobox with list autocomplete](https://www.w3.org/WAI/ARIA/apg/patterns/combobox/examples/combobox-autocomplete-list/).
APG has no pattern for a list opened inside a multi-line field, so the text area and the composer's editors keep their
`textbox` role and take the properties that role supports.

| | `FormaTextBox`'s `input` | `FormaTextArea`'s `textarea`, the composer's editors |
| --- | --- | --- |
| Role | `combobox`, where `Suggestions` is set and the render is interactive | `textbox`, as before, the canvas with `aria-multiline` |
| `aria-autocomplete` | `list` | `list` |
| `aria-expanded` | `true` from the list's first answer until it closes, otherwise `false` | left off, since `textbox` doesn't support it |
| `aria-controls` | the list's id from its first answer until it closes | the list's id from its first answer until it closes |
| `aria-activedescendant` | the active option's id, or the list's id while the field controls it and no option is active | the same |

- **The list is a `listbox` named *Suggestions*.** Each suggestion is an `option` with `aria-setsize` and
  `aria-posinset`, and its description is its `aria-describedby`. The active option carries `aria-selected` and a mark
  beside its tint, never the tint alone, which forced colors draw in `Highlight`.
- **Each group is a `group` within the listbox,** named by its heading through `aria-labelledby`. The heading and a
  separator are `presentation` elements, so the arrow keys move from suggestion to suggestion past them, and
  `aria-setsize` and `aria-posinset` count the suggestions of the whole list.
- **The browser sets the active state,** `aria-activedescendant` and `aria-selected`, since it owns the active option.
  C# never renders them, so a render never undoes what the browser set.
- **The field is marked open once the list holds the answer to the session's latest search.** Before then, the list
  shows busy and the field is marked closed. A screen reader that counts the options as the field expands, as TalkBack
  does, then counts the answer the status region speaks, never an empty list.
- **While no option is active, the field's active descendant is the list.** Chromium makes an option reachable by a
  phone's screen reader only while the field's active descendant names an element and the field controls the option.
  With the list named, TalkBack's focus moves onto the list as it holds its first answer, while the input focus stays
  in the field, so typing goes on and narrows the list. A swipe reaches each option, and a double tap accepts one with
  the focus staying in the field. Enter still accepts only the active option, which the arrow keys set. A desktop
  screen reader names the list once, as it opens, and then speaks each option alone as the arrow keys make it active,
  as [the decision](../decisions.md#a-field-names-its-suggestion-list-while-no-option-is-active) records.
- **A status region, in the page from the field's first render,** says what the list holds as it opens and narrows:
  *Searching…*, *No matches*, the count, or that more match than are shown. It speaks the count alone, so the active
  option is spoken once, through `aria-activedescendant`.
- **The list is rendered beside its field,** so a field in a modal dialog has its list inside the dialog, where it
  stays reachable. A list shown in the top layer from outside the dialog would be inert, as the toast container is.
- **The active option is kept in view** within the list as it moves, and the list's height follows the visual
  viewport, so zoom and a phone's keyboard leave it scrollable.

## The text fields

`FormaTextBox` and `FormaTextArea` each take one optional parameter:

```csharp
/// <summary>The provider of the suggestions the field offers as the reader types one of its triggers.</summary>
[Parameter] public ISuggestionProvider? Suggestions { get; set; }
```

```razor
<FormaTextBox @bind-Value="_title" Suggestions="_dynamicTags" />
<FormaTextArea @bind-Value="_lead" Suggestions="_dynamicTags" />
```

- **It stays a parameter** rather than joining `TextBoxOptions`, since a host derives it from its own state, such as
  which tags a field offers.
- **A field with no provider renders as it does without one.**
- **A text box whose input type lacks the selection APIs refuses a provider.** The HTML standard gives
  `selectionStart` and `setRangeText` to the `text`, `search`, `tel`, `url` and `password` types alone, so
  `TextInputType.Email` with `Suggestions` set throws `InvalidOperationException` from `OnParametersSet`.
- **A disabled or read-only field opens no list,** and a field made disabled or read-only closes its list.
- **An accepted suggestion isn't on the browser's own undo.** Only the deprecated `execCommand` puts an edit there, and
  Forma neither uses it nor keeps a second undo stack for a text field. The fields' README states what each engine's
  undo does after an acceptance.

## The composer

### Suggestions in both editors

A composer plugin that is also an `ISuggestionProvider` offers its suggestions in the editors of the scope it is
registered in, as a type test, the way a designer plugin excludes itself by its own type (C9). The rich text canvas
and the plain text editor each take them, with the same session, acceptance and history rules. The plain text editor
is a `<textarea>`, so it renders the list part the text area renders.

### History

An accepted suggestion, and a text insertion, are each one operation on the composer's history:

1. **The editor settles what the reader typed before it,** so the typing is a state of its own.
2. **The editor writes the operation and commits it at once,** and the composer records the new document with the
   selection it left, and with the selection the editor held just before the operation as the state's previous
   selection. An operation that left the document as it was records nothing, so the state the document holds keeps the
   selection it was committed with.

**The document the composer starts with is its first state, recorded with no selection,** since no editor has reported
one. An undo reaching it leaves the focus where it was, unless the change undone began at a selection of its own.

**A document the host bound since the history's last state becomes a state of its own** before the history records
another state or moves, whatever records it or moves it: typing, an editor switch, an operation, an undo or a redo. So
an undo of the state recorded next goes back to the host's document, rather than past it, an undo right after the bind
goes back to the state the host's document replaced, and the toolbar offers that undo once such a document stands. It
is recorded with no selection, since none was committed with it. A history holding a single state, as it does before
anything is recorded, takes the host's document in that state's place, so a host loading its document after the first
render adds no undo step. Two documents are the same where their format, their content and their
attachments are, the attachments compared item by item, so a host binding back a copy of the document the composer
raised, in a list of its own, adds no state.

**A document the host binds in answer to the composer's own change takes that change's place.** The composer invokes
the host's `ValueChanged` handler itself and keeps the task it returns. Until every handler it started has completed and
a render the composer began after them has ended, the composer's document is its own: a document the host binds
meanwhile, as the first render of a host whose handler awaits binds the document from before the change, changes nothing
it shows or records. The document the host has bound by then answers the changes raised while they ran. Blazor renders a
host once its handler completes, and the host queues that render before the composer's, even where it waits: within an
event, whose renders the renderer runs once the event's handler returns, and where the handler resumes within another
event that completes what it awaits, as a confirmation's button does under WebAssembly, or within another component's
after-render. A render that isn't interactive runs no after-render, so there the composer raises its document unheld.

- **An answer the same as the last change's document** leaves the states as they are.
- **An answer other than the last change's document,** as a host normalizing what it takes binds, replaces the state
  that change recorded, keeping that state's two selections, so an undo of the change takes one step and a redo comes
  back to the host's document.
- **The document the composer held before the first of the changes,** as a host refusing them binds, refuses them: they
  come off the history, the state below them stands as an undo of them shows it, and nothing is left to redo.

An undo or a redo is answered the same way: its restored document stands, and any other document the host answers with
is a state of its own, as is the document a host refusing the undo binds back. A document the host binds while no
handler runs is a state of its own, as above.

A handler that throws still completes the wait, and the composer hands its exception to the renderer through
`ComponentBase.DispatchExceptionAsync`, as Blazor treats an event handler that throws, so it reaches the host's error
boundary. A form's settle doesn't wait for a handler under way.

**Each state keeps two selections:** its `Selection`, the caret as it stood when the state was committed, and its
`PreviousSelection`, where the caret stood in the state below as the change to it began. A state the reader's typing
committed holds the caret its commit read and the one the typing began at, and an operation's holds the selection
after it and the one before it. Undo answers the state below with the undone state's previous selection, where it has
one, and redo answers the redone state as it stands. So undo puts the caret where the undone change began, and redo
puts back the caret as it stood when the redone state was committed, and neither overwrites the other: a state's own
selection stays the one recorded as it was committed, for a redo back to it. A record of a document the same as the
top state's, compared as above, replaces that state, its previous selection only where the record names one, so a
state stays one state on every path, a canvas commit whose sanitized content is unchanged among them.

The history hands back a state, the document with the selection recorded with it, and the editor that shows the
restored document, where it is the active one, takes the focus with its caret there, as a toolbar command gives it the
focus:

```csharp
public interface IComposerHistory
{
    void Record(ComposerDocument document, ComposerSelection? selection, ComposerSelection? previousSelection)
        => Record(document, selection);
    ComposerHistoryState? Undo();
    ComposerHistoryState? Redo();
    // CanUndo, CanRedo, the two-parameter Record and Clear as before
}

public sealed record ComposerHistoryState(ComposerDocument Document, ComposerSelection? Selection)
{
    public ComposerSelection? PreviousSelection { get; init; }
}
```

A history of a host's own that implements only the two-parameter `Record` keeps working: the new overload's default
drops the previous selection, so its undo answers the state below with the selection that state recorded.

The text edits that bring the typing to .NET carry the caret it began at, and the rich text canvas's commit the caret
it left too, in the offsets the canvas reports its selection in, as
[the DOM watcher and engine design](dom-watcher-engine-design.md#formas-needs-as-queries) sets out. A state recorded
with no selection restores the document alone, the caret and the focus staying where the reader has them.

**A restored state shows its selection only in the editor that recorded it.** A selection is in the terms of its
editor, offsets into the canvas's text or into the textarea's, so an undo or a redo that changes the active editor
restores the document alone, and no editor takes the focus.

### Text insertion

```csharp
/// <summary>Text to put into the document at the selection the editor held as the dialog opened.</summary>
public sealed record TextInsertion : ComposerInsertion
{
    /// <summary>The text to put into the document.</summary>
    public required string Text { get; init; }
}
```

- **The editor decides which insertions it takes,** and refuses the rest through `TryInsertAsync` answering false, the
  existing compatibility check (C16). The rich text editor takes a `ResourceInsertion` and a `TextInsertion`; the plain
  text editor takes a `TextInsertion`.
- **An editor's canvas joins its plugin for every insertion:** `RichTextEditorPlugin.JoinInsertions` takes
  `Func<ComposerInsertion, Task<bool>>`, and the canvas answers for each kind, so a new kind of insertion needs no new
  delegate. The plain text editor's plugin joins its editor the same way.
- **The text is written as text,** never as markup, and an empty one is refused, so the dialog stays open with the
  composer's refusal.
- **A text insertion is one history operation,** as [History](#history) sets out.

### A dialog's selection

- **The composer freezes the editor's selection as a plugin's dialog opens,** as the link dialog's opening does, so the
  selection a body's own controls take doesn't move it. The frozen selection carries the document revision it was
  taken at.
- **The composer freezes the selection of its own editors alone,** and gives them alone the focus after a dialog's
  insertion. A host's own editor has nothing frozen, so its dialog's insertion goes to the last selection the editor
  reported, and the focus returns to what opened the dialog.
- **Closing the dialog, or opening another in its place, releases the frozen selection.**
- **An insertion is refused where the frozen selection no longer holds:** the document was replaced, as by the host
  binding another value, or changed so the selection's range is gone.

### Confirming and cancelling

```csharp
public interface IComposerDialogInteraction
{
    Task ConfirmAsync();

    Task CancelAsync();
}
```

A dialog moves through three states: *open*, *confirming* while its body answers, and *inserting* once the composer has
handed the body's answer to the editor. The insertion commits as it is handed over.

- **The editor that takes the insertion takes the focus** in the step that closes the dialog, with its selection where
  the insertion left it, so the reader types on there. A dialog whose insertion the editor refused stays open with the
  composer's refusal, the focus in it, and a cancel returns the focus to what opened the dialog. The rich text
  editor's own dialogs stay open while the canvas tries their insertion. One the canvas took closes onto the canvas,
  as a plugin's dialog closes onto its editor, and one the canvas refused closes handing the focus back to what opened
  it.
- **A cancel before the insertion commits leaves the document unchanged.** It cancels the body's work through the
  dialog's token, drops whatever the body answers, closes the dialog and returns the focus to what opened it, as the
  cancelling action does.
- **The dialog is busy while it inserts,** through `FormaDialog.Busy`, so it takes no dismissal: Escape, its close
  button, its cancel action and a click on its scrim leave it open. It closes as the insertion lands, onto the editor
  that took it, or follows the rule for a refusal. The rich text editor's own dialogs are busy while the canvas tries
  their insertion.
- **A body's own cancel once the insertion has committed** completes as the insertion lands and closes the dialog, so
  the document holds the insertion once.
- **One confirmation runs at a time,** whichever of the confirming action and the body asks for it, so a confirmation
  never inserts twice.
- **`FormaComposer` implements `CancelAsync`** through the path its cancelling action takes. The interface declares it
  with no default, so every implementation says what cancelling does.

## Labeled text

A labeled text is a stretch of the composer's text that a host's pattern matches, shown in the rich text canvas by a
label the host gives. The stored document is authoritative: a label is never stored, and what a reader copies, saves
or sees in the source is the text.

```csharp
public interface IComposerTextLabelPlugin : IComposerPlugin
{
    /// <summary>The pattern a stretch of the text matches to be shown by a label, as an ECMAScript regular expression's source.</summary>
    string TextLabelPattern { get; }

    /// <summary>Gives the label each text is shown by, leaving out a text it has none for.</summary>
    ValueTask<IReadOnlyList<ComposerTextLabel>> GetTextLabelsAsync(IReadOnlyCollection<string> texts, CancellationToken cancellationToken = default);

    /// <summary>Raised when the labels the plugin gives have changed.</summary>
    event Action? TextLabelsChanged;
}

public sealed record ComposerTextLabel(string Text, string Label);
```

`ComposerTextLabel` refuses an empty `Text` or `Label`, as `Suggestion` does.

### The pattern

- **The browser's `RegExp` is authoritative.** The canvas builds the pattern with the flags `g` and `u`, so it matches
  by code points, as [What a character is](#what-a-character-is) counts them. A pattern has no other flags.
- **A pattern that won't compile fails the component,** as the canvas attaches: the canvas reports it, and the composer
  dispatches an `ArgumentException` naming the plugin and the pattern.
- **Patterns come from the host's registration,** trusted configuration, never from the document or the reader.
- **A zero-length match labels nothing.**
- **A match lies within one text node of one block.** One that would span inline formatting, a block's boundary, a
  line break or non-text content is left as text.
- **Plugins match in registration order,** and a match overlapping an earlier plugin's is left to the earlier one.

### When the canvas asks

- **The canvas matches only the blocks an edit touched,** as it commits, and every block as it loads a document, so a
  keystroke never rescans the document.
- **It asks a plugin for the texts whose labels it doesn't hold,** and only when the set of matched texts changes.
- **An accepted suggestion and a text insertion are labeled as they're written,** so neither shows unlabeled first. A
  suggestion's labels are asked as its list is about to show it, and held until it is written. A text insertion's are
  asked before the editor writes it, as
  [the decision record](../decisions.md#a-suggestions-labels-are-held-before-its-list-shows-it) sets out.
- **The canvas draws no label in the block an input method composes in** until the composition ends, then matches
  that block, as [the decision record](../decisions.md#a-label-waits-out-a-composition-in-its-block) sets out.
- **A text with no label is shown as the text itself.**

### Refreshing the labels

A plugin raises `TextLabelsChanged` where its labels change, such as a member's display name, without the document
changing. The canvas then asks again for every text that plugin matched in its scope, and:

- keeps the document's text as it is, and the caret where it was, where it is outside the labels redrawn;
- makes no history entry, and doesn't mark the document modified;
- drops an answer to an earlier refresh;
- holds again the labels of the suggestions an open list shows, which the refresh dropped, and holds an answer to an
  ask made before the refresh nowhere;
- refreshes only the editors in the plugin's scope.

### How a labeled text behaves

- **A label is text,** written as the inline's text content, never as markup.
- **A labeled text behaves as one character:** the caret steps over it, Backspace and Delete take it whole, and
  formatting a range that holds it formats the stored text.
- **Copy and cut put the stored text on the clipboard,** as plain text and as markup, and a paste or a drop whose text
  matches the pattern is labeled as it lands. Dragging a labeled text moves the stored text.
- **Undo and redo restore the stored text,** and the restored document is labeled from what the canvas holds.
- **A screen reader reads the label,** with the stored text hidden from it.
- **The attribute holding a label's stored text is named afresh as each page loads the canvas,** so a document's
  markup can't carry a labeled text the canvas didn't draw, as
  [the decision record](../decisions.md#a-labels-stored-text-is-held-under-a-name-each-page-load-makes) sets out.
- **The Preview view shows labels, and the Source view shows the stored text.** The Preview's document stands in one
  content element, laid out as the page's own children, and every text inside it is labeled, as
  [the decision record](../decisions.md#the-previews-document-stands-in-one-element) sets out.

## The anchored popover and the visual viewport

The list stands in the top layer, as an anchored popover, and hangs from the trigger, so it holds still as the reader
types. The anchored popover measures the room it has against the visual viewport, for every popover it places:

- its offsets, `offsetTop` and `offsetLeft`, as a pinch zoom or a phone's keyboard moves them;
- its size, which a phone's keyboard shrinks and zoom changes;
- scrolling, of the page and of every scrolling ancestor of the anchor;
- resizing, and the anchor's direction changing.

It takes the side its content fits on, and publishes the room it has there, which the list caps its height by,
scrolling its rows within it. The anchor can be a rectangle with an element giving its context, such as the caret's
rectangle in a field, and the handle places the popover again on request, as the stretch grows or a line wraps.
[The popover design](popover-design.md) states the popover itself.

## Render modes

- **Static rendering:** the field renders as it does with no provider, with no `combobox` role and no list, and nothing
  waits on a script. A composer rendered statically shows its text as stored, without labels.
- **Interactive Server:** the browser finds the stretch, moves the active option, dismisses and writes a replacement,
  so the circuit hears one call for each search after the pause, one for the acceptance, and one for a dismissal.
- **WebAssembly and Auto:** the same contract in process. Auto behaves on each runtime as on that runtime alone.
- **Blazor Hybrid's web view:** the same as WebAssembly. WebKit's composition events, on iOS and macOS, and WebView2's,
  on Windows, are each checked, since a virtual keyboard's events differ by engine.

## Where each part lives

| Part | Assembly and folder | Kind |
| --- | --- | --- |
| `ISuggestionProvider`, `SuggestionSearch`, `Suggestion`, `SuggestionMatches`, `CompositeSuggestionProvider` | `Forma.Framework.Suggestions`, at its root | Contracts, and the merge |
| `TextSuggestions`: the behavior's options, its session state and its actions | `Forma.Framework.Browser.Interop`, `Text/` | An engine behavior, whose state a component reads as the capability's facts |
| `text/TextSuggestions.js` | `Forma.Framework.Browser.Interop`, `wwwroot/scripts/text/` | A behavior, composing the anchored popover and its router registration in script, so C# holds only the outermost behavior |
| `text/CaretGeometry.js` | the same folder | A concept class: the rectangle of a position in an `input` or a `textarea`, measured through a mirror of the field's text and style |
| `TextSources`: the stretch before the caret, the rectangle of a position, and a replacement of a range at a revision | the same folder | Members of a text source. A field's own source implements them over `selectionStart`, `setRangeText` and `CaretGeometry`, and each composer editor provides its own |
| The anchored popover's rectangle anchor, re-placing and visual viewport | `behaviors/AnchoredPopover.js` | Script alone; its C# contract stays as it is |
| `FormaSuggestionList`, the list part | `Forma.Blazor`, `Components/Inputs/` | A part a field drives through an internal sync, so it offers nothing outside a field, though Razor declares it public. `Forma.Blazor` makes its internals visible to `Forma.Blazor.Composer` |
| `Suggestions` on `FormaTextBox` and `FormaTextArea` | `Forma.Blazor`, `Components/Inputs/` | Parameters |
| `IComposerTextLabelPlugin`, `ComposerTextLabel`, `TextInsertion`, `ComposerHistoryState`, `IComposerDialogInteraction.CancelAsync` | `Forma.Framework.Composer.Extensibility`: `Plugins/`, `Editing/` and `Dialogs/` | Contracts |
| The canvas's suggestions and labels | `Forma.Blazor.Composer`: `FormaRichTextEditor` renders the list part, and `wwwroot/scripts/RichTextEditor/TextLabels.js` draws and strips labeled text as the canvas serializes, as the canvas strips its pending-format markers, and `wwwroot/scripts/RichTextPreview.js` draws the Preview's labels over the same module | A module of the editor's component script, and the Preview's component script |
| The plain text editor's suggestions | `Forma.Blazor.Composer`: `FormaPlainTextEditor` renders the list part over its `<textarea>` | The text area's mechanism |

## Strings

All are in `Forma.Blazor/Components/Inputs`, in every language pack. The section `FormaSuggestionList` holds the
list's own:

- `Suggestions`, the list's name, a label;
- `[$ plural; one: # suggestion; other: # suggestions; $]`;
- `Too long for this field`, the description of an option whose text the field hasn't room for.

The file's shared section holds `Searching…`, `No matches`, and
`Showing {Shown} of {Total} matches. Type more to narrow them.`, the wording the list shares word for word with the
combo box and the multi-select, so a pack carries one translation of each.

The composer's refusal of a text insertion it can't take is its existing *This could not be inserted into the
document.*
