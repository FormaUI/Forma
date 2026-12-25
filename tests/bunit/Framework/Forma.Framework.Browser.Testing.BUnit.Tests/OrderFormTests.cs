namespace Forma.Framework.Browser.Testing.BUnit.Tests;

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
