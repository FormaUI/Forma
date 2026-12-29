# Forma Reconnect Notice Implementation Plan

The steps that build [the reconnect notice's design](reconnect-notice-design.md), for
[a host's request 96](../requests.md#96-a-notice-in-formas-style-tells-the-reader-when-the-circuit-drops-and-while-it-reconnects).

## Steps

1. **The component.** `FormaReconnectNotice` in `Forma.Blazor.Server/Components/Page/`, composing `FormaDialog`,
   `FormaSpinner` and `FormaButton`, with its stylesheet, its Spanish and Hebrew locale files, and its bUnit tests.
2. **The script.** `ReconnectNotice.js` among `Forma.Framework.Browser.Interop`'s component scripts, installed by its
   initializer, with its script tests.
3. **The browser check.** A check page renders the notice, and a check drops the page's circuit and brings it back.
4. **The Showcase and the records.** A Showcase page shows each state; the Showcase's own `App.razor` renders the
   notice; the README of `Forma.Blazor.Server` shows a host how to use it and set the retries; the changelog's entry
   names it.
5. **The review.** The component goes to the maintainer.

Each step is open.
