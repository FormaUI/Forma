# Forma Reconnect Notice Implementation Plan

The steps that build [the reconnect notice's design](reconnect-notice-design.md), for
[a host's request 96](../requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects).

## Steps

1. **The component.** ✅ `FormaReconnectNotice` in `Forma.Blazor.Server/Components/Page/`, composing `FormaDialog`,
   `FormaSpinner` and `FormaButton`, with its stylesheet, its Spanish and Hebrew locale files, and its bUnit tests.
   Departures: `FormaDialog` keeps the `aria-labelledby` its host gives a dialog that shows no title, so the notice's
   heading names it; `Forma.Blazor.Server` declares its root namespace, `Forma.Blazor`, in a `.locale.json`, so the
   language packs' files for it are found.
2. **The script.** ✅ `ReconnectNotice.js` among `Forma.Framework.Browser.Interop`'s component scripts, installed by its
   initializer, with its script tests. Departures: the script opens the notice again where a browser closes it while
   Blazor still holds the circuit down, and it exports `whenSettled`, the Retry or Resume in flight, for its tests.
3. **The browser check.** ✅ A check page renders the notice, and a check drops the page's circuit and brings it back.
   Departures: the check host renders the notice on that page alone, with three retries two seconds apart; the page
   shows an id of its circuit, so the Resume check waits for the resumed circuit before it presses; the culture host
   renders the notice with its router's cultures where a mode asks for it, so a culture check shows the notice in a
   page loaded in Hebrew and in one switched to it in place; both hosts take Forma's localization and the Hebrew pack.
4. **The Showcase and the records.** ✅ A Showcase page shows each state; the Showcase's own `App.razor` renders the
   notice; the README of `Forma.Blazor.Server` shows a host how to use it and set the retries; the changelog's entry
   names it. Departures: the Showcase page plays each state through a script of the Showcase's own, which dispatches
   Blazor's states on the notice, and pauses the circuit for the paused states; the Showcase's French locale file
   carries the notice's texts, since the Showcase serves French from its own files.
5. **The review.** The component goes to the maintainer.
6. **Reload on a press.** ✅ For
   [a host's request 104](../requests.md#104-a-reconnect-notice-reloads-the-page-only-when-reload-is-pressed), the
   notice's rejected state, with Resume and Reload, drawn as Blazor rejects the circuit and as a resume finds nothing,
   and the page reloaded only as Reload is pressed. The texts are in each pack and the Showcase's French, with the
   script's and bUnit's tests, two browser checks and the Showcase's rehearsal. Departures: the browser checks press
   Resume as the paused state reaches the notice, while Blazor is still pausing the circuit, the one way a check
   reaches a resume that finds nothing through Blazor itself; the Showcase rehearses the state over a paused circuit,
   so its Resume resumes it.
