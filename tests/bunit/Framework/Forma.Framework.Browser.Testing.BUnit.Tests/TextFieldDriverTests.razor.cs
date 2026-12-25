namespace Forma.Framework.Browser.Testing.BUnit.Tests;

public sealed partial class TextFieldDriverTests
{
    public TextFieldDriverTests()
    {
        Services.AddFormaUIServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }
}
