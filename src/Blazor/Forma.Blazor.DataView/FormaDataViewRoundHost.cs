namespace Forma.Blazor.Components.DataView;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

/// <summary>The part of a data view whose render each round of items draws in: it draws nothing itself, and as it renders it tells the items waiting for the round to draw again.</summary>
/// <remarks>
/// An item told to draw again outside a render would draw in a render of its own, one for each item; told while the host renders, it draws
/// in the host's, so a round of items lands in the browser as one change. The host's render ends the round as it lands.
/// </remarks>
[SuppressMessage("Performance", "CA1812:Avoid uninstantiated internal classes", Justification = "Constructed by the renderer as the data view draws it.")]
internal sealed class FormaDataViewRoundHost : FormaComponentBase
{
    [CascadingParameter] private ItemRounds Rounds { get; set; } = default!;

    /// <summary>Draws the host, and the round with it, in the render under way or in one of its own.</summary>
    public void Draw()
        => StateHasChanged();

    /// <summary>Draws the host, and the round with it, from outside the renderer, as the wait before a round ends.</summary>
    /// <returns>A task that completes once the round has drawn.</returns>
    public Task DrawAsync()
        => IsDisposed ? Task.CompletedTask : InvokeAsync(StateHasChanged);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Rounds is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataViewRoundHost)} must be rendered inside a {nameof(FormaDataView<>)}.");
        }

        Rounds.Attach(this);
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
        => Rounds.DrawRound();

    /// <inheritdoc />
    protected override void OnAfterRender(bool firstRender)
        => Rounds.EndRound();

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        Rounds.Detach(this);

        return base.DisposeAsyncCore();
    }
}
