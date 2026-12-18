namespace Forma.Blazor.Components.Layout;

using Microsoft.AspNetCore.Components;

/// <summary>Starts each pass over a <see cref="FormaTabs"/>' content, which the renderer gives its tabs their parameters in the order the markup holds them.</summary>
/// <remarks>It renders nothing. Its owner is a parameter the renderer can't compare, so the marker takes its parameters on every pass, ahead of the tabs after it.</remarks>
internal sealed class TabPass : IComponent
{
    /// <summary>The tabbed panel whose pass the marker starts.</summary>
    [Parameter, EditorRequired] public FormaTabs Owner { get; set; } = default!;

    /// <inheritdoc />
    public void Attach(RenderHandle renderHandle)
    {
    }

    /// <inheritdoc />
    public Task SetParametersAsync(ParameterView parameters)
    {
        parameters.SetParameterProperties(this);
        Owner.BeginPass();

        return Task.CompletedTask;
    }
}
