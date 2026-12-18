namespace Forma.Blazor.Components.Menus;

using Forma.Blazor.Components.Buttons;
using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.Icons;
using Forma.Framework.Sanitization;
using Forma.Framework.Share;

using Microsoft.AspNetCore.Components;

/// <summary>A menu of the ways to share one item: the social networks on a scrolling row, the built-in commands below them, and the consumer's own actions behind More.</summary>
/// <param name="connections">The accounts the user has connected for the targets that share through one.</param>
/// <param name="nativeOperations">The host's native operations, which share and print where its web view can't.</param>
public sealed partial class FormaShareMenu(IShareConnections? connections = null, INativeOperations? nativeOperations = null) : FormaElementBase
{
    /// <summary>The item the menu shares.</summary>
    [Parameter] public ShareItem? Item { get; set; }

    /// <summary>The actions the consumer adds to the menu.</summary>
    [Parameter] public IReadOnlyList<ShareAction> Actions { get; set; } = [];

    /// <summary>Raised with the command of the chosen action.</summary>
    [Parameter] public EventCallback<string> OnCommand { get; set; }

    /// <summary>The content of the trigger button, in place of the share icon and label.</summary>
    [Parameter] public RenderFragment? Trigger { get; set; }

    /// <summary>The appearance of the trigger button.</summary>
    [Parameter] public ButtonOptions TriggerOptions { get; set; } = ButtonOptions.Default;

    private FormaDropDownMenu Menu { get; set; } = default!;

    /// <inheritdoc />
    public override ElementReference RootElement
        => Menu is null ? default : Menu.RootElement;

    [Inject] private IEnumerable<IShareTarget> ShareTargets { get; set; } = [];

    private Share _share = default!;
    private Clipboard _clipboard = default!;
    private Print _print = default!;
    private readonly CancellationTokenSource _shareCancellation = new();
    private readonly HashSet<string> _sharingTargetIds = [with(StringComparer.Ordinal)];
    private Func<Task>? _refresh;
    private bool _canShareNatively;
    private bool _isExpanded;
    private string? _notice;
    private ShareItem? _noticedItem;

    private IReadOnlyList<IShareTarget> _supportedTargets = [];

    private bool HasSocialNetworks
        => _supportedTargets.Count > 0 || (_canShareNatively && Item is { Address: not null });

    private bool OffersEmail
        => Item is { Name: not null } && (Item.Kind is ShareItemKind.Contact || (Item.Kind is ShareItemKind.Link or ShareItemKind.Image && Item.Address is not null));

    private bool OffersCopyLink
        => Item is { Address: not null } && Item.Kind is not ShareItemKind.Contact;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _supportedTargets = Item is null ? [] : [.. ShareTargets.Where(target => target.Supports(Item))];

        // The notice belongs to the item it was made for, so only a change of item clears it.
        if (!ReferenceEquals(Item, _noticedItem))
        {
            _notice = null;
            _noticedItem = Item;
        }
    }

    private string EmailAddress
        => $"mailto:?subject={Uri.EscapeDataString(Item?.Name ?? string.Empty)}&body={Uri.EscapeDataString(Item?.Address ?? string.Empty)}";

    // The address a statically rendered sheet downloads the item's resource from.
    private string? SheetResourceAddress
        => Context.GetAllowedAddress(Item?.Resource?.Source, AddressKind.DownloadLink);

    private string SheetId
        => $"{ElementId}-sheet";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _share = new Share(Context.JS, nativeOperations);
        _clipboard = new Clipboard(Context.JS);
        _print = new Print(Context.JS, nativeOperations);

        if (connections is not null)
        {
            _refresh = () => InvokeAsync(StateHasChanged);
            connections.Subscribe(_refresh);
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender && await _share.IsAvailableAsync())
        {
            _canShareNatively = true;
            StateHasChanged();
        }
    }

    /// <summary>Whether the target shares through an account the host reports the user has not connected.</summary>
    private bool NeedsConnection(IShareTarget target)
        => target.RequiresAccount && connections is { } knownConnections && !knownConnections.IsConnected(target.Id);

    // The address a statically rendered sheet opens a target at.
    private string? GetTargetAddress(IShareTarget target)
        => Context.GetAllowedAddress(target.GetAddress(Item!), AddressKind.Link);

    /// <summary>Starts the host's connection of an account for the target, and reports one that fails as a share does.</summary>
    private async Task ConnectAsync(IShareTarget target)
    {
        try
        {
            await connections!.ConnectAsync(target.Id, _shareCancellation.Token);
        }
        catch (OperationCanceledException) when (_shareCancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException or OperationCanceledException)
        {
            ShareMenuLog.ConnectFailed(Context.Logger, exception, target.Id, Context.RuntimeId);
            _notice = L["Couldn't connect {Target}.", target.Title].Value;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            ShareMenuLog.ConnectThrew(Context.Logger, exception, target.Id, Context.RuntimeId);
            _notice = L["Couldn't connect {Target}.", target.Title].Value;
        }
    }

    /// <summary>Shares through a target that needs a call, and reports how it went.</summary>
    /// <remarks>
    /// A target that requires an account and answers that it didn't share reports the account as missing, whatever the host's connection status said.
    /// A share that fails is reported in the menu and logged once: the service's failure, an <see cref="HttpRequestException"/> or a timeout, at
    /// warning level, and any other exception at error level. A share the menu's disposal cancels ends silently,
    /// and a failed share is never retried, since a timeout can come after the service acted. A press on a target whose share is under way is
    /// ignored, so one share runs to each target at a time.
    /// </remarks>
    private async Task ShareAsync(IShareTarget target)
    {
        if (!_sharingTargetIds.Add(target.Id))
        {
            return;
        }

        var item = Item!;
        bool isShared;

        try
        {
            isShared = await target.ShareAsync(item, _shareCancellation.Token);
        }
        catch (OperationCanceledException) when (_shareCancellation.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception) when (exception is HttpRequestException or TimeoutException or OperationCanceledException)
        {
            ShareMenuLog.ShareFailed(Context.Logger, exception, target.Id, Context.RuntimeId);
            SetNotice(item, L["Couldn't share to {Target}.", target.Title].Value);

            return;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            ShareMenuLog.ShareThrew(Context.Logger, exception, target.Id, Context.RuntimeId);
            SetNotice(item, L["Couldn't share to {Target}.", target.Title].Value);

            return;
        }
        finally
        {
            _sharingTargetIds.Remove(target.Id);
        }

        SetNotice(item, isShared
            ? L["Shared to {Target}.", target.Title].Value
            : target.RequiresAccount ? L["{Target} needs a connected account.", target.Title].Value : null);
    }

    // A notice belongs to the item it was made for, so a share that ends once the menu holds another item writes none.
    private void SetNotice(ShareItem item, string? notice)
    {
        if (ReferenceEquals(item, Item))
        {
            _notice = notice;
        }
    }

    private void ToggleExpanded()
        => _isExpanded = !_isExpanded;

    private async Task ShareNativelyAsync()
        => await _share.ShareAsync(Item?.Name ?? string.Empty, Item?.Address ?? string.Empty);

    private async Task CopyLinkAsync()
        => await _clipboard.WriteAsync(Item?.Address ?? string.Empty);

    private async Task PrintAsync()
        => await _print.PrintPageAsync(Item?.Name ?? string.Empty);

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        if (_refresh is not null)
        {
            connections?.Unsubscribe(_refresh);
        }

        await _shareCancellation.CancelAsync();
        _shareCancellation.Dispose();

        await _share.DisposeAsync();
        await _clipboard.DisposeAsync();
        await _print.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
