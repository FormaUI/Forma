# Forma Browser Transfer Design

## Scope

How a value travels from the browser to .NET. Authoritative for the transfer in the JavaScript interop
floor, every component and operation whose browser half sends .NET a value a reader can make large, the
edits a text field sends as its text changes, the edit boundary a participating action waits for, and the stand-in
for a text field's edits script a host's tests type through.

## Purpose

Under Interactive Server, every value the browser sends .NET travels in a circuit message, which the hub's
`MaximumReceiveMessageSize` caps, 32 KB by default. A value past that cap closes the circuit, and the reader's
unsaved work goes with it. Blazor's own event payloads carry a field's whole value, twice, JSON-escaped, on
every input event; a script's call into .NET, or its answer to one, carries whatever it is handed. A text a
reader types or pastes, a document an editor holds, the items a selection spans and a page composed for
printing all grow without a bound the transport respects, so each is a failure waiting for a large enough
value, whichever component carries it.

Forma answers this once, in the floor every script builds on, rather than per component: no value a reader can
make large travels in a single message, a text typed live sends what changed rather than all of it, and an
action that reads a field's text waits until the text it reads is the one the reader saw.

## Decision summary

- **One transfer.** Every value a reader can make large crosses from the browser to .NET through the transfer:
  inline while the call that carries it fits a fixed budget, and as a JavaScript-to-.NET stream beyond it,
  which Blazor sends in chunks under any message limit. The receiver names the size it accepts.
- **Edits, not values.** A text field sends .NET the edits its text undergoes, each a revision with what it
  removed and what it inserted, and .NET applies them to its copy; the whole text crosses only through the
  transfer, where the two copies disagree.
- **The browser holds the text it edits.** While a reader edits a field, its text is the browser's; .NET writes
  it, through the field's script, only for a change of its own.
- **No .NET handler takes a text field's events.** Blazor sends the value of an event's target with every event a
  .NET handler takes, wherever the handler is, so no Forma component takes in .NET an event a text field raises:
  presses and keys reach it through the input router, or through its own script where it only observes a press
  its content owns, and focus and a field's selection through the DOM watcher.
- **The edit boundary.** When a user invokes a participating action, validation and the action handler see
  every edit made in that form before the action, and none made after it. If Forma cannot apply an earlier edit,
  it reports the failure and stops the action before it saves stale data.
- **Participation.** Forma's buttons, its input router's actions and every form's submit and validation
  participate, an ordinary Blazor form among them, with nothing for its host to add.
- **A stand-in for the edits script.** A host's bUnit tests type into Forma's text fields through a driver that
  sends the edits a reader makes as the script does, and holds one on its way, so a test reaches the states a form
  meets in a browser. Forma's own tests type through the same driver.

## The transfer

The transfer is the one way a value a reader can make large crosses from the browser to .NET, in all three of
the ways a value crosses: a script calling .NET, a script answering a call .NET made, and the DOM watcher's
receiver delivering a state. Blazor's own handlers that carry a whole value, `@bind` on a text field's input or
change event among them, are not used on these paths, since a message they send beside the transfer would still
pass the cap.

Blazor sends the value of an event's target with every event a .NET handler takes, whichever element the handler
is on, so a handler on a text field, or on any element an event raised in a text field reaches, carries the
field's whole text. No Forma component takes such an event in .NET: its text crosses through the field's edits,
its presses and keys through the input router, a press a component only observes, as a window brought forward by
any press inside it, through that component's own script, and its focus and selection through the DOM watcher's
observations. A host's own handler is the host's to keep off its fields.

A value travels inline while the call that carries it fits the **budget**, a fixed size under Blazor's default
hub limit, measured on the call as it is encoded: its JSON, escaping included, with the call's other arguments
and the message's framing. The budget doesn't follow a host's configured limit, so a host on Blazor's default
is served as one that raised it. A value past the budget travels as a JavaScript-to-.NET stream of its UTF-8
bytes, which Blazor sends in chunks sized under the hub limit, and the call carries the stream in its place.

The receiver names the size it **accepts**, explicitly, wherever a value can stream: a field accepts what its
maximum length allows, and a receiver with no maximum of its own accepts the maximum the host configures where
it registers Forma, with a default the registrar documents. A stream's own default limit never decides it. A
value larger than the receiver accepts is refused, and a stream that breaks, stalls or ends short is a failure;
either is reported to the receiver, which applies nothing of it.

Under WebAssembly and in a web view no hub stands between the browser and .NET, and the transfer works there as
it does on the Server, so a value is carried one way in every runtime and keeps its order with the calls
around it. There .NET pulls a stream through the runtime one read at a time, a web view's each in a round trip of
its own, so the receiver reads a stream in pieces of 64 KB. Under WebAssembly .NET runs on the page's main thread
and each piece answers at once, so the receiver yields between the pieces of a text or of a value's JSON, which it decodes
once the whole of it has arrived, and the page goes on answering while megabytes arrive.

## Edits

A text field sends .NET what its text undergoes, never its whole text on an event. Each **edit** carries the
field's **revision**, the position it starts at, the length it removed and the text it inserted, computed
against the text the field last sent, with the caret the field holds after it and the one it held as the
edit's first input began, as
[the DOM watcher and engine design](dom-watcher-engine-design.md#formas-needs-as-queries) sets out. .NET applies it
to its copy, which then stands at that revision. An
edit never parts a surrogate pair, which its inserted text couldn't carry. An edit .NET can't apply, its
inserted text refused or broken on its way or its range outside the copy, is a disagreement, which .NET resolves
by asking the field for its whole text, which arrives through the transfer as a **replacement** in the stream of
the field's edits, standing at the field's revision; the edits it supersedes are dropped, and a commit among
them is carried by it. As the connection comes back, .NET asks each field for its whole text where its copy
stands at another revision, so an edit lost while the connection was down is replaced too.

Revisions number a field's edits across every registration of it. A field whose element is drawn anew, or whose
options change, goes on from the revision and the text its previous registration left, and an element drawn in
place of another takes the text the reader left there. A field the reader typed into before its edits attached
keeps what it holds, and sends what it holds beyond the copy as its first edit. That edit is a commit where the
reader has left the field, or where the field made a `change` before then, as an Enter does, which Forma's
initializer hears from Blazor's start.

A field updating as each character is typed sends an edit on each input; a field updating on change sends the
edits since its last commit as it commits, so in either mode a message's size follows the edit, not the text.

Edits are sent in the order they happen, each as it happens: never held back until .NET acknowledges the one
before it, which would let an action overtake an edit still waiting, and never coalesced to the latest, since
each revision builds on the one before. .NET applies them in revision order: an edit arriving ahead of its
predecessor, as one streaming past the budget can be overtaken by a smaller one after it, waits for it, and an
edit whose revision the copy has already passed is dropped, so an edit completing late never puts older text
back. Each change an applied edit makes is handed to the field's component in turn, the next applied once the
component has finished with the last, so a commit's work is done before the edit after it; a component's own
pause, such as a search's or a commit's debounce, runs apart from the change it follows.

The character count follows every keystroke in the browser, whichever mode the field updates in, as part of the
field's edits, so a text .NET writes is counted as it lands. An editor whose content is a document sends the
edits of its serialized content in the same way, at its own pace: its script provides the text its edits read
and write, the document as it serializes it, and commits it as the reader pauses, as the editor loses the focus,
as the input router commits it before an action, and as a command it runs leaves a document, ahead of the
command's answer. A command answers with what it alone carries, as the selection it leaves, never the document.

While a reader edits a field, its text belongs to the browser: .NET doesn't render it back, so typing that
outpaces a render is never reverted. The field renders the text it was last rendered or written with for as long
as the text its component shows is the copy's. A change .NET makes of its own, a host setting the bound value or
a field writing a number it read in its own format, is the text the component shows departing from the copy: the
field renders it and writes it through its script, which answers the revision the field then stands at; the edits
arriving meanwhile wait, and those the write supersedes are dropped. A write the field hasn't taken is made once
the field is attached again, or as the connection comes back. Rendered statically, a field renders its value and
edits nothing.

## The edit boundary

When a user invokes a participating action, validation and the action handler see every edit made in that form
before the action, and none made after it. If Forma cannot apply an earlier edit, it reports the failure and stops
the action before it saves stale data.

- **The boundary is the browser's own order.** The browser sends a field's edits, and the commit a field makes
  as the reader leaves it or as the input router routes an action from it, ahead of the action's own message, so
  every edit made before the action has reached .NET as the action starts. The action waits until each field in
  its form holds every edit received: applied, a handler's work on it included, not merely received, since a
  handler that awaits before it applies lets the action run in between. A field whose edits were still attaching
  as the action began commits what it holds once they land, since what the reader typed before they listened
  went unsent, and a pause a component keeps of its own, as a commit's debounce, is cut short by its action and
  by its form's.
  Later typing, or an upload in another form, never keeps the action waiting.
- **An edit made while the action waits ends it.** The action is of the text as the reader left it when they
  invoked it. An edit the reader makes in the form before every field holds the edits made ahead of the action
  ends it, whether the edited field was still waiting or had settled while another waited, and so does a whole
  text a field sends that carries such an edit. Invoking the action again reads the newer text. A submission the
  browser holds ends the same way, where the reader edits a field of the form before the edits it waits for land.
  A text .NET writes into a field meanwhile ends nothing, since the reader didn't make it.
- **The wait comes before validation.** A form's submission waits in the browser while an edit of a field in
  it is still on its way, a large paste streaming among them, and is made again, by the same submitter, once the
  edit is applied, so the form's own validators read what the reader typed and clicking Save and pressing Enter
  behave the same. The form's validation settles its fields too, as an asynchronous validator, for a field whose
  edits were attaching and for a validation a host runs itself. Edit delivery and its acknowledgement keep
  running while the action waits.
- **A failure stops the action.** An edit that can't be applied, a transfer refused or broken among them, is
  reported on its field and fails the form's validation, and the action it held back never runs: a valid submit
  isn't called, an invalid one is. An edit made while the action waits fails it the same way.
- **The field says which failure it met.** A field whose whole text was refused, for its length or because it
  can't be read, says the text is longer than it accepts, and keeps saying so, while its next edit asks for the
  text again, until a text it accepts arrives; an action finds it failed at once, since only the reader's edit can
  change the text. A field whose whole text was lost on its way, or couldn't be asked for, keeps the reader's text
  as it stands and says it couldn't be confirmed, and the next action that settles the field asks for its whole
  text once more, so the reader retries the text unchanged by invoking the action again; the reader's next edit
  and the connection coming back ask for it too.

A form's submit, by a submit button or by Enter, which clicks the form's submit button, any asynchronous
validation of the form, and a button or input scope declaring that it reads the form wait for the form's fields; any
other action in the form acts at once, and a component acting on its own field waits for that field alone. A field a
component keeps for itself, as a pager keeps its page box and an explorer the name box of its dialogs, belongs to a
form of the component's own, so the form the component stands in neither waits for it nor fails with it. A
composer in a form is one of its fields: the editor in its surface settles its edits, cuts its pause short and
reports its selection, as it does before any command the composer runs, before the composer converts the document
for another editor, and before a view takes the editor's place, since the editor's edits go with it. A host's form takes
part as it stands, on `OnValidSubmit`, `OnInvalidSubmit` or a submit of its own that awaits `ValidateAsync`, so a
host keeps its own components and forms. A synchronous `Validate`, which takes no asynchronous work, reads the
form as it stands, and so does a host's own control outside a participating action, which settles the form's
fields first through `SettleEditsAsync` where it reads them.

## The stand-in a host's tests type through

A bUnit context runs no script, so a text field rendered there sends nothing of what a test types, and a form's
submit reads the model as it stood. **`TextFieldDriver`** stands in for the edits script there. It answers the
engine's attach of a field's edits, and the engine's calls that commit what a field holds, write a text of .NET's own
into it and ask it for its whole text, through bUnit's JavaScript interop. It sends each edit the reader makes to the
field's receiver, the one the browser calls, computed as the script computes it against the text the field last sent,
so the field takes it as it takes the browser's. Nothing in a component knows the driver is there.

Each state the driver reaches is one a form meets in a browser, so a host's test can check what its form does there:

- the reader typing, which a field updating as each character is typed sends at once, and committing as they leave
  the field;
- a committed text too long for one message, streamed and held on its way until the test releases it, so an action
  invoked meanwhile waits for it;
- a long text whose stream breaks, and whose whole text breaks too as the browser sends it in its place, so the field
  says its text couldn't be confirmed;
- a field whose script is still loading as the reader types, its typing unsent until the test releases the attach;
- a field that takes none of the application's own writes.

The driver ships for a host's tests in a testing package of its own, **`Forma.Framework.Browser.Testing`**. It
connects the browser layer to bUnit, another library, so it's a Framework package, and it uses nothing of the product.
It stands in for the edits script of one version of `Forma.Framework.Browser.Interop`, so it depends on that package at
exactly its own version, a stable release's included, and is released with each release that changes the interop
package. It reads the engine's entry and an attach's request through the interop assembly's own types, which that
assembly makes visible to the package. It answers the text fields' calls alone, and leaves the input router's script
and every other call to the context, which a host's test answers in bUnit's loose mode.

Forma's own bUnit suites type into their fields through the same driver, so the stand-in for the script exists once
and every suite exercises what a host's tests get.
