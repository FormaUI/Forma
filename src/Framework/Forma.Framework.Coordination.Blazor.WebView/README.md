# Forma.Framework.Coordination.Blazor.WebView

The order a Blazor Hybrid application accepts the switches of a setting every web view shares, as the culture's and the
theme's coordinators do: one switch at a time, each numbered in the sequence of the application's run, and each value a
switch leaves followed by every web view taking part, on the web view's own UI thread, in the order the switches were
accepted. It holds the rules the switch coordinator holds in the browser, which
[the culture design](https://github.com/FormaUI/Forma/blob/main/docs/culture-design.md#the-coordinator) sets out, for an
application whose web views have no server between them.

## Install

The package comes with the Blazor Hybrid halves built on it, such as `formaui-net.Framework.Culture.Blazor.WebView`, so
a host references it directly only to coordinate a setting of its own.

```pwsh
dotnet add package formaui-net.Framework.Coordination.Blazor.WebView --prerelease
```

## Use it

A setting's application coordinator holds an `ApplicationSwitchSequence<TValue>`, which reads the value the application
holds, and accepts each switch through it:

```csharp
using Forma.Framework.Coordination.Blazor.WebView;

var sequence = new ApplicationSwitchSequence<ThemeChoice>(() => state.Choice);

// The callback runs one switch at a time with the switch's number, and every web view follows the value it returns.
var notification = sequence.Accept<Task>(number =>
{
    var applied = integration.ApplyAsync(new AcceptedTheme(choice, new ThemeVersion(sequence.DocumentKey, number)));

    return (applied, state.Choice);
});
```

Each web view takes part through a `WebViewFollower<TValue>` of its own:

| Member | What it does |
| --- | --- |
| `Join()` | Called on the web view's UI thread, joins the sequence and returns the value the application holds, which the web view's document starts from |
| `StartFollowing()` | Has the document follow each value accepted after it joined, the latest of any accepted before this alone |
| `ApplyToThread(value)` | Overridden to apply a value on the web view's UI thread as the thread takes it, as the culture sets the thread's cultures |
| `FollowDocumentAsync(value, cancellationToken)` | Overridden to have the web view's document follow a value, answering whether it did |
| `Release()` | Leaves the sequence, as a web view's scope does when it's disposed |

A web view whose UI thread no longer takes work, or whose document can't follow a value or leaves a follow unanswered for
a minute, leaves the sequence on its own, logged at `Debug` under the follower's logger.
