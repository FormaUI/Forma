namespace Forma.Blazor.BUnit.Tests.Support;

/// <summary>A host's handler that performs no action.</summary>
public sealed class IgnoringInputActions : IInputActionHandler
{
    /// <inheritdoc />
    public Task HandleAsync(string action, InputInfo input)
        => Task.CompletedTask;
}
