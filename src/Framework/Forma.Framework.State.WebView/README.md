# Forma.Framework.State.WebView

Synchronizes a shared state value across an application's web views, as the culture's and the theme's coordinators do
in a Blazor Hybrid application. A joining web view receives the value the application currently holds. Each
participating web view follows subsequent accepted values on its own UI thread. If several values arrive before its
document starts following, the document applies the latest pending value when following begins.

Changes are accepted one at a time, each numbered in the synchronizer's sequence. It holds the rules the page state
synchronizer holds in the browser, which
[the culture design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/culture-design.md#the-coordinator) sets out, for an
application whose web views have no server between them.

## Install

The package comes with the Blazor Hybrid halves built on it, such as `formaui-net.Framework.Culture.Blazor.WebView`, so
a host references it directly only to synchronize a value of its own.

```pwsh
dotnet add package formaui-net.Framework.State.WebView --prerelease
```

## Use it

A value's application coordinator holds an `ApplicationStateSynchronizer<TValue>`, which reads the value the application
holds, and accepts each change through it:

```csharp
using Forma.Framework.State.WebView;

var synchronizer = new ApplicationStateSynchronizer<ThemeChoice>(() => state.Choice);

// The callback runs one change at a time with its number, and every web view follows the value it returns.
var notification = synchronizer.Accept<Task>(number =>
{
    var applied = integration.ApplyAsync(new AcceptedTheme(choice, new ThemeVersion(synchronizer.SequenceKey, number)));

    return (applied, state.Choice);
});
```

`SequenceKey` identifies the sequence within which a change's number is meaningful. Each synchronizer creates its own,
so the culture's and the theme's are distinct in the same run of the application.

Each web view takes part through a `WebViewStateFollower<TValue>` of its own:

| Member | What it does |
| --- | --- |
| `Join()` | Called on the web view's UI thread, joins the synchronizer and returns the value the application holds, which the web view's document starts from |
| `StartFollowing()` | Has the document follow each value accepted after it joined, the latest of any accepted before this alone |
| `ApplyToThread(value)` | Overridden to apply a value on the web view's UI thread as the thread takes it, as the culture sets the thread's cultures |
| `FollowDocumentAsync(value, cancellationToken)` | Overridden to have the web view's document follow a value, answering whether it did |
| `Release()` | Leaves the synchronizer, as a web view's scope does when it's disposed |

A web view whose UI thread no longer takes work, or whose document can't follow a value or leaves a follow unanswered for
a minute, leaves the synchronizer on its own, logged at `Debug` under the follower's logger.
