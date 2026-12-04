namespace Forma.Blazor.Components.DataView;

using Forma.Blazor.Components.Virtualization;
using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>The table a grid draws: its header row, its rows, and the state row that stands in for them while loading or empty.</summary>
/// <typeparam name="TItem">The item a row shows.</typeparam>
public sealed partial class FormaDataGridTable<TItem> : FormaElementBase
    where TItem : notnull
{
    /// <summary>The grid the table draws for.</summary>
    [Parameter, EditorRequired] public FormaDataGrid<TItem> Grid { get; set; } = default!;

    [CascadingParameter] private IDataView<TItem> View { get; set; } = default!;

    [CascadingParameter] private IDataViewInteraction<TItem> Interaction { get; set; } = default!;

    // The field the master box names to the input base as its value expression.
    private bool MasterSelection { get; }

    // Counts the table's renders while a row is edited.
    private int _editPass;

    /// <summary>The virtualization the table renders its rows through.</summary>
    internal FormaVirtualize<DataViewRow<TItem>>? Virtualizer { get; private set; }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaDataGrid<TItem>);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Grid);

        if (View is null || Interaction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaDataGridTable<TItem>)} must be rendered inside a {nameof(FormaDataGrid<TItem>)}.");
        }
    }

    private Task HandleMasterClickAsync()
        => Interaction.ToggleMasterAsync();

    // A render while a row is edited starts a pass of its own, which the edited row is handed, so it draws with every render of the table.
    private int BeginEditPass()
        => Grid.EditingItem is null ? 0 : ++_editPass;

    // The pass the row is drawn in, which changes with every render while it is edited and is none otherwise.
    private int GetEditPass(TItem item, int editPass)
        => editPass > 0 && Grid.IsEditing(item) ? editPass : 0;

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
    }
}
