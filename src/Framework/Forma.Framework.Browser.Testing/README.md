# Forma.Framework.Browser.Testing

The stand-in for Forma's text fields a host's bUnit tests type through. A Forma text field sends what the reader types
through its edits script, which a bUnit context doesn't run. `TextFieldDriver` takes the script's place: it sends the
edits a reader's typing makes to the field, as the browser does, and holds an edit on its way, so a test can press a
form's Save while an edit is still arriving and check what the save waits for, as
[the browser transfer design's edit boundary](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/browser-transfer-design.md#the-edit-boundary)
sets out. It belongs in a test project, never in an application.

## Install

```pwsh
dotnet add package formaui-net.Framework.Browser.Testing --prerelease
```

The package depends on `formaui-net.Framework.Browser.Interop` at exactly its own version, since it stands in for that
version's script. A test project takes the release of this package that matches the release of Forma's packages its
application takes.

## Typing into a host's form

A test renders the host's own form, types into a Forma field, holds that edit on its way, presses Save, and checks that
the save waits for the edit and then reads it:

```csharp
using Bunit;
using Forma.Blazor;
using Forma.Framework.Browser.Testing;

public sealed class OrderFormTests : BunitContext
{
    [Fact]
    public async Task Should_save_the_quantity_the_reader_typed_once_it_arrives()
    {
        // Arrange
        Services.AddFormaUIServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var fields = new TextFieldDriver(this);
        var cut = Render<OrderForm>();
        var typing = fields.CommitHeld(cut.Find("#quantity"), "12");

        // Act
        var saving = cut.Find("button[type=submit]").ClickAsync(new());
        var isSavedAtOnce = saving.IsCompleted;
        await typing.ReleaseAsync();
        await saving;

        // Assert
        Assert.False(isSavedAtOnce);
        Assert.Equal(12, cut.Instance.SavedOrder?.Quantity);
    }
}
```

The context answers the rest of Forma's scripts in bUnit's loose mode, the input router's among them, and renders as an
interactive server circuit, where a text field's edits attach. The driver is made before the form renders, so it takes
each field's edits as they attach.

## What the driver does

Each member takes a field by the element a test finds, the `input` or `textarea` the field renders, and stands for a
state a field meets in a browser:

| Member | What the reader or the browser does |
| --- | --- |
| `TypeAsync` | Types a text into the field, which a field updating as each character is typed sends at once |
| `CommitAsync` | Leaves the field, committing what it holds |
| `ChangeAsync` | Types a text and leaves the field |
| `Select` | Leaves the caret or a selection in the field, which each edit from then on carries |
| `CommitHeld` | Commits a text too long for one message, its text held on its way until the test releases the `HeldEdit` it returns |
| `CommitBrokenAsync` | Commits a text too long for one message whose stream breaks, and whose whole text breaks too as the browser sends it in its place, so the field says its text couldn't be confirmed until the reader's next edit or an action asks for it again |
| `HoldAttach` | Holds the next field's script still loading, what the reader types meanwhile unsent, until the test releases the `HeldAttach` it returns |
| `RefuseWrites` | Has the field take none of the application's own writes, as a field the application's writes don't reach |
| `GetText` | Reads the text the field holds |

`HeldEdit.ReleaseAsync` lets the edit's text arrive and completes once the field has taken it. `HeldAttach.ReleaseAsync`
lets the field's edits listen, sending what the reader typed meanwhile, and completes once the field has taken it.

A test that sets the engine's module up itself, `./_content/forma/browser/scripts/DomEngine.js`, as one that answers
another of its calls does, passes the module to the constructor that takes it, `new TextFieldDriver(context, engine)`,
and the driver takes the text fields' calls on it.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
