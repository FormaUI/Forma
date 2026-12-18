namespace Forma.Blazor.Components.Explorer;

using Forma.Blazor.Components.DataView;
using Forma.Framework.Catalog;
using Forma.Framework.Catalog.Queries;
using Forma.Framework.Css;
using Forma.Framework.Explorer;
using Forma.Framework.Explorer.Selection;
using Forma.Framework.Explorer.Content;
using Forma.Framework.Explorer.Content.Queries;
using Forma.Framework.Explorer.Navigation;
using Forma.Framework.Resources.Extensions;

using Microsoft.AspNetCore.Components;

/// <summary>The view switch over the items an explorer shows, with the data view's footer.</summary>
public sealed partial class FormaExplorerContentArea : FormaComponentBase
{
    [Inject] private TimeProvider Clock { get; set; } = default!;

    [CascadingParameter] private IExplorerLocationView Location { get; set; } = default!;

    [CascadingParameter] private IExplorerContentView View { get; set; } = default!;

    [CascadingParameter] private IExplorerSearchView Search { get; set; } = default!;

    [CascadingParameter] private IExplorerView Explorer { get; set; } = default!;

    // The width a thumbnail packs at.
    private static readonly CssLength ThumbnailSize = CssLength.FromRem(8.125);

    // What a cell shows for a value the item does not have.
    private const string Placeholder = "—";

    private IExplorerSelectionView Selection
        => Explorer.Selection;

    private bool Shows(ExplorerDetailsColumns column)
        => View.DetailsColumns.HasFlag(column);

    private static string GetSortName(CatalogSortField field)
        => ExplorerDataViewSorts.GetName(field);

    private static DataViewSort<ICatalogItem> GetSort(CatalogSortField field)
        => ExplorerDataViewSorts.GetSort(field);

    private string FormatDate(DateTimeOffset? value)
        => value is { } date ? TimeZoneInfo.ConvertTime(date, Clock.LocalTimeZone).DateTime.ToString("g", Context.CultureState.Culture) : Placeholder;

    // The details a narrow row shows beneath an item's name, the values of the columns shown that the item has, in their order.
    private string FormatDetails(ICatalogItem item)
    {
        List<string> details = [];

        if (Shows(ExplorerDetailsColumns.Kind))
        {
            details.Add(item.GetLocalizedLabels(L).KindLabel);
        }

        if (Shows(ExplorerDetailsColumns.Size) && item.Resource?.FormatSize(Context.CultureState.Culture) is { } size)
        {
            details.Add(size);
        }

        if (Shows(ExplorerDetailsColumns.Modified) && item.ModifiedAt is { } modifiedAt)
        {
            details.Add(FormatDate(modifiedAt));
        }

        if (Shows(ExplorerDetailsColumns.Added) && item.CreatedAt is { } createdAt)
        {
            details.Add(FormatDate(createdAt));
        }

        return string.Join(" · ", details);
    }

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaExplorer);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Location is null || View is null || Search is null || Explorer is null)
        {
            throw new InvalidOperationException($"{nameof(FormaExplorerContentArea)} must be rendered inside a {nameof(FormaExplorer)}.");
        }
    }
}
