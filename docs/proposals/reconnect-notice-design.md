# Forma Reconnect Notice Design

## Scope

`FormaReconnectNotice`, the notice a host renders in place of .NET's own while a page's circuit is down: as it drops,
while Blazor retries, when Blazor gives up, and when the server pauses or rejects the circuit.

## Purpose

When an interactive server page loses its circuit, Blazor shows its own notice. That notice is drawn in .NET's look and
written in English alone, whatever the page's language. A host that gives the page Forma's look and a reader's language
then shows one notice that has neither, at the moment the reader most needs to understand what's happening.

`FormaReconnectNotice` is that notice drawn from Forma's components and tokens, written in the page's language through
Forma's localization, and announced to a screen reader. It changes nothing about how Blazor reconnects. Blazor still
decides when to retry and when to give up, and the notice tells the reader what Blazor is doing.

## Where it lives

The notice is a component of `Forma.Blazor.Server`, the library's server half, beside `FormaPageHead`, since only a
server circuit reconnects.

Its script is a component script of `Forma.Framework.Browser.Interop`, installed by that assembly's initializer as the
statically rendered share menu's and stepper's are. It needs no wrapper, since nothing in C# calls it. In a page with no
circuit, the event it listens for never fires, so it costs such a page nothing beyond its load.

## How a host uses it

A host renders the notice once, in `App.razor`, after its routes, where .NET's template renders its own:

```razor
<body>
    <Routes @rendermode="InteractiveServer" />
    <FormaReconnectNotice />
    <script src="@Assets["_framework/blazor.web.js"]"></script>
</body>
```

The notice is rendered statically, outside every circuit, because it has to work while the circuit is down. A culture
switched in place doesn't render it again, so it carries its texts in each culture the host offers, and shows the
texts of the page's language as it shows. A host that offers more than one culture hands the notice its cultures,
such as its culture router's:

```razor
<FormaReconnectNotice Cultures="Cultures" />

@code {
    private static readonly IReadOnlyList<CultureInfo> Cultures = [new("en"), new("es-419"), new("he")];
}
```

Without them, the notice carries the texts of the culture the request that rendered the page was rendered in.

**Blazor's own options set the retries.** A host that wants more attempts, or attempts further apart, sets them where
Blazor reads them, as the README shows:

```js
Blazor.start({
    circuit: {
        reconnectionOptions: { maxRetries: 8, retryIntervalMilliseconds: attempt => attempt * 1000 }
    }
});
```

The notice takes no parameter for them, so the retries the reader sees and the retries Blazor runs can't disagree.

## What it is made of

- **A `FormaDialog`,** with the id `components-reconnect-modal`, the element Blazor looks for. Finding it, Blazor
  hands the notice its states in place of drawing its own notice.
- **A heading,** which names the dialog for a screen reader.
- **A `FormaSpinner`,** shown while Blazor retries.
- **A message for each state,** shown alone in the state it belongs to.
- **Three `FormaButton`s:**
  - Retry, shown once Blazor gives up;
  - Resume, shown while the server has paused the circuit, once resuming it fails, and where the server can't bring
    it back;
  - Reload, the primary action beside Resume where the server can't bring the circuit back.

The dialog shows no close button and no default actions. Closing the notice by hand would only uncover a page that
doesn't respond.

## The states

Blazor dispatches each state as a `components-reconnect-state-changed` event on the notice's element. Blazor's states
map to the notice's as follows.

| Blazor's state | The notice | What it does |
| --- | --- | --- |
| `show` | Reconnecting, with the spinner | Opens as a modal dialog |
| `retrying` | Reconnecting, with the time to the next attempt | Writes the time, each second |
| `failed` | Couldn't reconnect, with Retry | Moves the focus to Retry, and retries once the page is shown again |
| `paused` | The server paused the session, with Resume | Moves the focus to Resume |
| `resume-failed` | Couldn't resume the session, with Resume | Moves the focus to Resume |
| `rejected` | The server couldn't restore the session, with Resume and Reload | Moves the focus to Resume |
| `hide` | — | Closes |

**The page reloads only as Reload is pressed.** Where the server can't bring the circuit back, the notice draws its
rejected state. It does so as Blazor rejects the circuit, and as a Retry, a Resume or the retry once the page is shown
again finds nothing to resume. A reload drops whatever the screen showed and nobody saved, so the notice says why it's
needed and waits for the reader's press.

**Resume takes the focus in the rejected state.** Pressing Resume loses nothing, where Reload drops the screen, so a
reader who presses Enter at once keeps the screen. Reload is the primary action beside it, the one that brings a
working page back where the server holds nothing.

**Retry reconnects the circuit, or resumes it where it's gone.** Retry asks Blazor to reconnect. Where the server no
longer holds the circuit, it asks Blazor to resume it, and offers Reload where that fails too. Where the server can't
be reached, the notice stays in its failed state.

**Resume asks Blazor to resume the circuit.** Where the server can't resume it, the notice offers Reload beside it.
Where the server can't be reached, the notice shows its resume-failed state.

**Resume stays offered beside Reload.** Blazor answers `resumeCircuit()` with `false` while it is still pausing the
circuit, as it answers for a circuit the server can't resume, and dispatches no state as the pause ends. The notice
can't tell the two apart, so a Resume pressed again once the pause ends brings the circuit back.

**A page hidden while it failed retries once shown.** A phone that sleeps through Blazor's last attempt retries as the
reader comes back to it, rather than waiting for the reader to press Retry.

## The script

The script handles the states Blazor dispatches, and draws each one into the notice. Three rules keep it right when
the page changes under it.

- **It hears the element Blazor holds.** Blazor finds the notice's element at the first drop and keeps it for the
  page's life. The script hears the first state at the document, in the capture phase, then listens on the element
  that state came from. An element enhanced navigation takes out of the document still hears what Blazor dispatches
  on it.
- **It draws into the notice the page holds now.** Each state is drawn into the element the id names when the state
  arrives, so a notice drawn anew shows what Blazor said to the one before it. Retry, Resume and the dialog's cancel
  are heard at the document, so a new element's buttons work too.
- **It ignores a state from a retry loop already let go of.** Every reconnection Blazor starts dispatches `show`
  first. Where something outside Blazor's retry loop reconnects the circuit while the loop waits for its next attempt,
  such as a call to `Blazor.reconnect()`, the circuit coming back dispatches `hide` and lets the loop go, and the loop
  dispatches `failed` as its wait ends. A state that arrives after `hide` and before the next `show` is ignored, so
  the notice never reopens over a page that works.

## Localization

The notice's texts are written through Forma's localization, from the locale files of `Forma.Blazor.Server`'s
category in each language pack, once for each culture the notice carries. Each culture's texts stand in a set of
their own, which names its language and its direction. As the notice shows, its script shows the set of the page's
language, matched by the full culture name first and then by the language alone, and the request's culture's set where
none matches. So a page switched in place shows its new culture, and the notice never mixes two.

The time to the next attempt is written by the script. It takes the shown set's sentence, which holds a hole for the
time, and fills the hole with the number of seconds formatted by `Intl.NumberFormat` as a unit, in the shown set's
language. Each language then says "1 second" and "5 seconds" in its own words and its own plural forms.

## Accessibility

- **The page behind is inert.** The notice opens as a modal dialog, which holds the keyboard's focus inside it and
  takes the page behind it out of reach of the pointer and of a screen reader.
- **Escape doesn't close it.** The dialog's cancel is prevented, since the page behind it doesn't respond.
- **Each change of state is announced once.** A polite status region inside the notice holds the state's message.
  The time to the next attempt changes each second outside that region, so it isn't announced at every tick. The
  region also describes the dialog, so the state current as the notice opens, which enters the page with the region,
  is read with the notice's name.
- **The focus goes to the action.** Retry takes the focus as Blazor gives up, and Resume as the server pauses the
  circuit or resuming it fails.
- **Nothing depends on color.** Each state is told by its words, and the spinner is labeled.
- **The buttons keep their targets,** and the notice mirrors in a right-to-left page, as `FormaDialog` and `FormaButton`
  do.

## Render modes

- **Interactive Server and Auto's server phase:** the notice shows each state of the circuit.
- **WebAssembly, and Auto once it runs in WebAssembly:** the page has no circuit, so the notice never opens.
- **Static rendering:** the page has no circuit, so the notice never opens.
- **Blazor Hybrid:** a web view has no circuit, and its host renders no `App.razor` for the notice.

## Verification

- **bUnit** shows the notice's markup: the element's id, each state's message and button, the heading naming the
  dialog, and the texts in another culture.
- **The script's tests** drive each state through a dispatched event, and check what the notice shows, where the focus
  goes, what Retry and Resume call, Reload offered where the server can't bring the circuit back and the page reloaded
  only as Reload is pressed, a stale state ignored after `hide`, and a notice drawn anew.
- **The browser checks** drop a page's circuit and bring it back, and see the notice open, retry and close, left to
  right and right to left. They press Resume while Blazor is still pausing the circuit, and see Reload offered and the
  page kept, then the circuit resumed once the pause ends, or the page reloaded as Reload is pressed.
