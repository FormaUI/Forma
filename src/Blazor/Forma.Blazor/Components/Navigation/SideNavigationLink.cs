namespace Forma.Blazor.Components.Navigation;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Icons;

using Microsoft.AspNetCore.Components.Routing;

/// <summary>One link of a <see cref="FormaSideNavigation"/>, to a page of its section.</summary>
[SuppressMessage("Design", "CA1054:URI parameters should not be strings")]
[SuppressMessage("Design", "CA1056:URI properties should not be strings")]
public sealed record SideNavigationLink
{
    /// <summary>The link's title, shown in the navigation.</summary>
    public string Title { get; }

    /// <summary>The address the link links to.</summary>
    public string Url { get; }

    /// <summary>The icon shown before the title.</summary>
    public Icon? Icon { get; init; }

    /// <summary>How the address of the page the reader is on matches the link's.</summary>
    public NavLinkMatch Match { get; init; } = NavLinkMatch.Prefix;

    /// <summary>The count drawn beside the title.</summary>
    public int? Count
    {
        get;
        init
        {
            if (value is { } count)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(count, nameof(Count));
            }

            field = value;
        }
    }

    /// <summary>The text a screen reader reads for the count, naming what it counts.</summary>
    public string? CountLabel { get; init; }

    /// <summary>Creates a link from its title and the address it links to.</summary>
    public SideNavigationLink(string title, string url)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(url);
        Title = title;
        Url = url;
    }
}
