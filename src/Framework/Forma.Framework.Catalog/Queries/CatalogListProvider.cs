namespace Forma.Framework.Catalog.Queries;

using System.Globalization;

/// <summary>A provider answering from a list of items it holds, searched, filtered, sorted, grouped and sliced as a <see cref="CatalogCollectionView"/> shapes them.</summary>
/// <remarks>It leaves hidden items, those of kinds the query does not ask for and those the query's filter rejects out before slicing, so its positions are its listed items and its total is the count of what is listed.</remarks>
public sealed class CatalogListProvider : ICatalogProvider
{
    private readonly IReadOnlyList<ICatalogItem> _items;
    private readonly Func<ICatalogItem, string> _kindLabel;
    private readonly Func<CultureInfo> _uiCulture;

    /// <summary>Creates the provider over <paramref name="items"/>.</summary>
    /// <param name="items">The items the provider answers from.</param>
    /// <param name="kindLabel">The label of an item's kind, which orders items by kind.</param>
    /// <param name="uiCulture">The culture the names and kind labels are compared in, read each time the items are ordered.</param>
    public CatalogListProvider(IReadOnlyList<ICatalogItem> items, Func<ICatalogItem, string> kindLabel, Func<CultureInfo> uiCulture)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(kindLabel);
        ArgumentNullException.ThrowIfNull(uiCulture);

        _items = items;
        _kindLabel = kindLabel;
        _uiCulture = uiCulture;
    }

    // Each query shapes the items in a view of its own, so queries asked at once, as a provider a host shares answers them, never
    // read one another's.
    /// <inheritdoc />
    public ValueTask<CatalogPage> GetItemsAsync(CatalogQuery query, CancellationToken cancellationToken)
    {
        var view = new CatalogCollectionView(_kindLabel, _uiCulture)
        {
            Source = _items,
            Filter = query.Filter,
            Kinds = query.Kinds,
            SearchQuery = query.Search ?? string.Empty,
            SortField = query.SortBy,
            SortDirection = query.Direction,
            Grouping = query.Grouping,
        };

        var matchingItems = view.MatchingItems;

        return ValueTask.FromResult(new CatalogPage([.. matchingItems.Skip(query.Skip).Take(query.Take)], matchingItems.Count)
        {
            ListedCount = matchingItems.Count,
            GroupSizes = query.IncludesGroupSizes ? view.GroupSizes : null
        });
    }
}
