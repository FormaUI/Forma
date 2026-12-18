namespace Forma.Framework.Explorer.Content;

using Forma.Framework.Catalog.Queries;

using Forma.Framework.Resources;

/// <summary>The resource shown full-size, and the siblings a viewer can step through.</summary>
public sealed class ExplorerPreview
{
    private IReadOnlyList<ResourceInfo> _siblingResources = [];

    /// <summary>The resource the preview shows.</summary>
    public ResourceInfo? Resource { get; private set; }

    /// <summary>The sources of the siblings a viewer can step through.</summary>
    public IReadOnlyList<string> Siblings { get; private set; } = [];

    /// <summary>Opens the preview on the resource, among the siblings, which it keeps however the items on screen change while it is open.</summary>
    public void Open(ResourceInfo resource, IReadOnlyList<ResourceInfo> siblings)
    {
        ArgumentNullException.ThrowIfNull(resource);
        ArgumentNullException.ThrowIfNull(siblings);

        Resource = resource;
        _siblingResources = siblings;
        Siblings = [.. siblings.Select(sibling => sibling.Source)];
    }

    /// <summary>Steps the preview to the sibling at the source, staying where it is for a source no sibling is at.</summary>
    public void NavigateTo(string source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (_siblingResources.FirstOrDefault(sibling => string.Equals(sibling.Source, source, StringComparison.Ordinal)) is { } sibling)
        {
            Resource = sibling;
        }
    }

    /// <summary>Closes the preview.</summary>
    public void Close()
        => Resource = null;
}
