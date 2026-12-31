# Forma.Framework.State.Browser.Interop

Synchronizes a shared state value across the runtimes on one Blazor page, each Interactive Server circuit and
WebAssembly runtime, as the culture's and the theme's coordinators do. The synchronizer accepts changes in order,
assigns each accepted value the next number in its sequence, and initiates delivery to registered runtime states. It
follows Blazor's enhanced navigation, holding queued requests while one is under way and reapplying the accepted value
after page updates.

Acceptance is ordered and delivery is asynchronous: `accept()` can return while receivers are still applying the value.
The [culture design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/culture-design.md#the-coordinator) sets out the
rules it holds.

## Install

The package comes with the coordinators built on it, such as `formaui-net.Framework.Culture.Browser.Interop`, so a host
references it directly only to synchronize a value of its own.

```pwsh
dotnet add package formaui-net.Framework.State.Browser.Interop --prerelease
```

## In the browser

`scripts/PageStateSynchronizer.js`, served at `_content/forma/state-sync/scripts/PageStateSynchronizer.js`, exports two
classes a value's coordinator script builds on:

| Class | What it holds |
| --- | --- |
| `PageStateSynchronizer` | One shared value: the value accepted last with its number in the document's sequence, every runtime state's registration, the queue that accepts requests one at a time, and the hold through an enhanced navigation, after which it reads the landing and sets the accepted value again |
| `PageStateRegistration` | One runtime state's registration: its runtime, its receiver, and the place of each request and landing it reports, so a late one is refused |

```js
import { PageStateSynchronizer, PageStateRegistration } from '../../state-sync/scripts/PageStateSynchronizer.js';

const synchronizer = new PageStateSynchronizer({ write: applyToDocument, toArguments: value => [value.name] });
```

A synchronizer `start`s from the value the page started in, `accept`s each change as the next number, and delivers it to
each registration's receiver as `ApplyAsync(...arguments, documentKey, number)`. A state registering `adopt`s the accepted
value, after which its runtime counts as registered until its registration is released. `enqueue` runs a request once
every request before it settled and no navigation holds the document, and `track` follows Blazor's enhanced page updates.
Given `markRegistered`, the synchronizer names through it the runtimes registered, as `server webassembly`, each time they
change and after every page update, so a coordinator can show them to a check on the document.

## In .NET

`PageStateRegistration` is the base of a user scope's registration with a synchronizer. It makes each attempt to
register through the module holding the synchronizer, marks the registration unavailable as the connection to the
browser goes down, so a switch fails at once until it registers again, awaits each call on the browser's registration
while the connection lasts, so a switch the drop cut short fails at once too, and releases the browser's registration, its
receiver and its module as it's disposed. A value's registration derives from it, as `CultureCoordinatorRegistration`
does, and adds its own requests and its receiver's deliveries.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
