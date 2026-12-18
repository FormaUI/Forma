namespace Forma.Blazor.Components.Explorer;

using Forma.Blazor.Components.Navigation;
using Forma.Framework.Catalog;
using Forma.Framework.Catalog.Navigation;
using Forma.Framework.Explorer;
using Forma.Framework.Explorer.Items;
using Forma.Framework.Explorer.Navigation;

using Microsoft.AspNetCore.Components;

/// <summary>The explorer's folder path as a breadcrumb, from the root through the current folder, each crumb able to open a menu of its subfolders.</summary>
public sealed partial class FormaExplorerBreadcrumb : FormaComponentBase
{
    [CascadingParameter] private IExplorerConfigurationView Configuration { get; set; } = default!;

    [CascadingParameter] private IExplorerItemInteraction ItemInteraction { get; set; } = default!;

    [CascadingParameter] private IExplorerLocationView Location { get; set; } = default!;

    [CascadingParameter] private IExplorerLocationInteraction LocationInteraction { get; set; } = default!;

    /// <inheritdoc />
    protected override Type LocaleSourceType
        => typeof(FormaExplorer);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Configuration is null || ItemInteraction is null || Location is null || LocationInteraction is null)
        {
            throw new InvalidOperationException($"{nameof(FormaExplorerBreadcrumb)} must be rendered inside a {nameof(FormaExplorer)}.");
        }
    }

    private IReadOnlyList<BreadcrumbItem<ICatalogFolderItem>> Items
    {
        get
        {
            var items = new List<BreadcrumbItem<ICatalogFolderItem>>
            {
                new(L["All Media"].Value)
                {
                    IsCurrent = Location.CurrentFolder is null,
                    Children = GetChildItems(null)
                }
            };

            foreach (var segment in Location.Breadcrumbs)
            {
                items.Add(new BreadcrumbItem<ICatalogFolderItem>(segment.Name)
                {
                    Value = segment,
                    IsCurrent = Location.CurrentFolder?.Key == segment.Key,
                    Children = GetChildItems(segment.Key)
                });
            }

            return items;
        }
    }

    // A drop carrying no drag of the page's, such as a file from outside it, follows a drag the reader gave up, which it ends.
    private Task DropAsync(BreadcrumbItemDrop<ICatalogFolderItem> drop)
    {
        if (!drop.IsPageDrag)
        {
            ItemInteraction.EndDrag();

            return Task.CompletedTask;
        }

        return ItemInteraction.DropOnItemAsync(drop.Value);
    }

    private List<BreadcrumbItem<ICatalogFolderItem>>? GetChildItems(string? folderKey)
    {
        if (!Configuration.Options.ShowFolderMenu)
        {
            return null;
        }

        var children = Location.FolderTree.GetListedChildren(folderKey);

        return children.Count == 0
            ? null
            : [.. children.Select(child => new BreadcrumbItem<ICatalogFolderItem>(child.Name) { Value = child })];
    }
}
