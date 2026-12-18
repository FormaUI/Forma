namespace Forma.Blazor.Components.Navigation;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Behaviors;
using Forma.Framework.Css;
using Forma.Framework.Icons;
using Forma.Framework.Input.Interop;
using Forma.Framework.Sanitization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>A breadcrumb trail whose segments can be clicked, accept drops, and can open a menu of alternatives.</summary>
public sealed partial class FormaBreadcrumb<TItem> : FormaElementBase
{
    private const string DropAction = "breadcrumb.drop";

    // The trail is one drop zone; each segment that takes a drop is named by its position.
    private static readonly DropZoneOptions SegmentDropZoneOptions = new() { Targets = "[data-drop-key]" };

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    /// <summary>The items of the trail, root first.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<BreadcrumbItem<TItem>> Items { get; set; } = [];

    /// <summary>The icon drawn before the first segment.</summary>
    [Parameter] public Icon? RootIcon { get; set; }

    /// <summary>The accessible name of the trail.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>Raised when a segment without an address, or an alternative in a segment's menu, is clicked.</summary>
    [Parameter] public EventCallback<TItem?> OnItemClick { get; set; }

    /// <summary>Raised when something is dropped on a segment, with the segment's value and whether the drop carries a drag the page started.</summary>
    [Parameter] public EventCallback<BreadcrumbItemDrop<TItem>> OnItemDrop { get; set; }

    // The items as the host last gave them, which the trail draws until it gives them again, whatever its list holds meanwhile.
    private BreadcrumbItem<TItem>[] _items = [];

    // The address each item links to, which is none where a link doesn't allow the one it was given.
    private string?[] _itemAddresses = [];

    private DropZone _dropZone = default!;
    private DotNetObjectReference<FormaBreadcrumb<TItem>>? _selfReference;
    private bool _isDropZoneAttached;

    private string EffectiveAriaLabel
        => AriaLabel ?? L["Breadcrumb"].Value;

    /// <inheritdoc />
    protected override void OnInitialized()
        => _dropZone = new DropZone(Context.JS);

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _items = [.. Items];
        _itemAddresses = [.. _items.Select(item => Context.GetAllowedAddress(item.Url, AddressKind.Link))];
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_isDropZoneAttached || !OnItemDrop.HasDelegate)
        {
            return;
        }

        _selfReference ??= DotNetObjectReference.Create(this);

        // Claimed before the await, so a render arriving mid-call attaches no second drop zone.
        _isDropZoneAttached = true;

        // The drop is a route the script declares itself, so the host's policy reaches the router before it does.
        await InputRouter.ConfigureAsync();
        _isDropZoneAttached = await _dropZone.AttachAsync(RootElement, DropAction, _selfReference, SegmentDropZoneOptions);
    }

    /// <summary>Takes a drop on the segment at the position the key names.</summary>
    /// <param name="key">The segment's position in the trail.</param>
    /// <param name="isPageDrag">Whether the drop carries a drag the page started.</param>
    /// <remarks>A key naming no segment is refused and logged.</remarks>
    [JSInvokable]
    public Task HandleDropAsync(string? key, bool isPageDrag)
        => RunOnRendererAsync(() => DropAsync(key, isPageDrag));

    private Task DropAsync(string? key, bool isPageDrag)
    {
        if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= _items.Length)
        {
            BreadcrumbLog.DropRefused(Context.Logger, Context.RuntimeId);

            return Task.CompletedTask;
        }

        return OnItemDrop.InvokeAsync(new BreadcrumbItemDrop<TItem>(_items[index].Value, isPageDrag));
    }

    // The browser's script discards what a handler answers, so a host's failure in a callback a handler runs goes to the
    // renderer as an event's does.
    [SuppressMessage("Design", "CA1031", Justification = "A host's callback failing is the component's own failure, handed to the renderer as it would be from an event.")]
    private async Task RunOnRendererAsync(Func<Task> handle)
    {
        try
        {
            await InvokeAsync(handle);
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    // A segment takes a drop only while the host listens for one.
    private string? GetDropKey(int index)
        => OnItemDrop.HasDelegate ? index.ToString(CultureInfo.InvariantCulture) : null;

    private async Task HandleItemClickAsync(BreadcrumbItem<TItem> item)
        => await OnItemClick.InvokeAsync(item.Value);

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-breadcrumb");

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _dropZone.DisposeAsync();
        _selfReference?.Dispose();
        await base.DisposeAsyncCore();
    }
}
