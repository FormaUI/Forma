namespace Forma.Blazor.Server.BUnit.Tests.Components.Page;

public sealed partial class FormaReconnectNoticeTests
{
    public FormaReconnectNoticeTests()
    {
        // The dialog attaches its script after an interactive render, which the notice never asks to open.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }
}
