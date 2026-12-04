namespace Forma.Blazor.Components.DataView;

using Microsoft.AspNetCore.Components;

/// <summary>The master box a grid's header draws above its selection column: the box selecting or clearing the items on screen, or the caption standing in for it, and the menu beside it offering the page, the set and clearing.</summary>
/// <typeparam name="TItem">The item a row shows.</typeparam>
/// <remarks>It draws again as the data view's state changes, the selection above all, for which the grid around it doesn't draw again.</remarks>
public sealed partial class FormaDataGridMaster<TItem> : FormaComponentBase
    where TItem : notnull
{
    private IDataView<TItem>? _observedDataView;

    /// <summary>The grid the master box selects for.</summary>
    [Parameter, EditorRequired] public FormaDataGrid<TItem> Grid { get; set; } = default!;

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    // The field the master box names to the input base as its value expression.
    private bool MasterSelection { get; }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataGrid<TItem>);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Grid);

        if (View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataGridMaster<>)} must be rendered inside a {nameof(FormaDataGrid<>)}.");
        }

        if (!ReferenceEquals(_observedDataView, View))
        {
            _observedDataView?.Unsubscribe(HandleDataViewChangedAsync);
            _observedDataView = View;
            _observedDataView.Subscribe(HandleDataViewChangedAsync);
        }
    }

    private Task HandleDataViewChangedAsync()
        => InvokeAsync(StateHasChanged);

    private Task HandleMasterClickAsync()
        => Interaction.ToggleMasterAsync();

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        _observedDataView?.Unsubscribe(HandleDataViewChangedAsync);

        return base.DisposeAsyncCore();
    }
}
