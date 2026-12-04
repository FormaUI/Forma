namespace Forma.Blazor.Components.DataView;

using Forma.Blazor.Components.Symbols;
using Forma.Framework.Icons;

using Microsoft.AspNetCore.Components;

/// <summary>A mark the items of a view draw, a selected item's check or a node's disclosure: made once for the view from the artwork the icon provider answers, and written into each item that shows it as markup, rather than an icon for each item.</summary>
/// <param name="icon">The icon the mark draws.</param>
/// <param name="cssClass">The classes the view gives the mark, where it gives any.</param>
/// <param name="registeredProvider">The registered icon provider, which answers what the view's own declines.</param>
internal sealed class ItemMark(Icon icon, string? cssClass, IIconProvider? registeredProvider)
{
    private IIconProvider? _provider;
    private bool _isMade;

    /// <summary>The mark's markup.</summary>
    public RenderFragment Content { get; private set; } = static _ => { };

    /// <summary>Makes the mark from the view's icon provider, where it changed since the mark was last made.</summary>
    /// <param name="provider">The provider of the view's subtree, which answers first, as it does for an icon there.</param>
    /// <returns>Whether a mark made before was made again, which every item showing it draws again for.</returns>
    public bool Update(IIconProvider? provider)
    {
        if (_isMade && ReferenceEquals(provider, _provider))
        {
            return false;
        }

        var isRemade = _isMade;
        _provider = provider;
        _isMade = true;
        Content = FormaIcon.RenderIcon(icon, IconSize.Small, provider, registeredProvider, cssClass);

        return isRemade;
    }
}
