namespace Forma.Blazor.Components.Navigation;

/// <summary>A group of a <see cref="FormaSideNavigation"/>'s links, under the title that names them.</summary>
public sealed record SideNavigationGroup
{
    /// <summary>The group's links, in order.</summary>
    public IReadOnlyList<SideNavigationLink> Links { get; }

    /// <summary>The group's title, which names its links.</summary>
    public string? Title
    {
        get;
        init
        {
            if (value is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(value, nameof(Title));
            }

            field = value;
        }
    }

    /// <summary>Creates a group from its links.</summary>
    public SideNavigationGroup(IReadOnlyList<SideNavigationLink> links)
    {
        ArgumentNullException.ThrowIfNull(links);
        Links = links;
    }
}
