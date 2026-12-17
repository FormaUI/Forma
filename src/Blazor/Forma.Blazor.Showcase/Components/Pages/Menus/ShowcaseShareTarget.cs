namespace Forma.Blazor.Showcase.Components.Pages.Menus;

using Forma.Framework.Icons;
using Forma.Framework.Share;

/// <summary>A sample cloud drive share target taking files under the visitor's account.</summary>
/// <param name="tokens">The source of the visitor's tokens.</param>
public sealed class ShowcaseShareTarget(IShareTokenSource tokens) : IShareTarget
{
    /// <summary>The vault's target id.</summary>
    public const string VaultId = "showcase-vault";

    /// <summary>The item last shared to the vault.</summary>
    public ShareItem? LastSharedItem { get; private set; }

    /// <summary>Whether the vault's service is unreachable, so a share to it fails.</summary>
    public bool IsOffline { get; set; }

    /// <summary>Raised when an item is shared to the vault.</summary>
    public event Action? Shared;

    /// <inheritdoc />
    public string Id => VaultId;

    /// <inheritdoc />
    public string Title => "Vault";

    /// <inheritdoc />
    public Icon Icon => Glyph.Folder;

    /// <inheritdoc />
    public bool RequiresAccount => true;

    /// <inheritdoc />
    public bool Supports(ShareItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        return item.Kind == ShareItemKind.File;
    }

    /// <inheritdoc />
    public async Task<bool> ShareAsync(ShareItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (await tokens.GetTokenAsync(Id, cancellationToken).ConfigureAwait(false) is null)
        {
            return false;
        }

        if (IsOffline)
        {
            throw new HttpRequestException("The Vault is offline.");
        }

        LastSharedItem = item;
        Shared?.Invoke();

        return true;
    }
}
