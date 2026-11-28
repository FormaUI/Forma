namespace Forma.Framework.Culture.Router;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;

/// <summary>The scope of a router's render tree, within which a <see cref="CultureRoutePage"/> an interactive router renders follows its route.</summary>
/// <remarks>
/// The scope cascades as a fixed value, which stops where the render mode changes, so it reaches every page the router
/// renders and never the interactive instance of a page that is an island of its own. Rendered interactively where culture
/// addresses route, it follows each location the router moves to once the router has rendered it, since a page the router
/// keeps there is handed no parameters that would have it follow its route itself.
/// </remarks>
public sealed class CultureRouteScope : ComponentBase, IDisposable
{
    private CultureSwitcher? _cultureSwitcher;
    private bool _isDisposed;

    /// <summary>The router the scope surrounds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Inject] private NavigationManager NavigationManager { get; set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    /// <inheritdoc />
    public void Dispose()
    {
        if (_cultureSwitcher is not null)
        {
            NavigationManager.LocationChanged -= OnLocationChanged;
        }

        _isDisposed = true;
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        // Subscribed before the router it surrounds, so each location change is noted before the router renders it.
        if (RendererInfo.IsInteractive && Services.GetService<CultureSwitcher>() is { } cultureSwitcher)
        {
            _cultureSwitcher = cultureSwitcher;
            NavigationManager.LocationChanged += OnLocationChanged;
        }
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.OpenComponent<CascadingValue<CultureRouteScope>>(0);
        builder.AddComponentParameter(1, nameof(CascadingValue<>.Value), this);
        builder.AddComponentParameter(2, nameof(CascadingValue<>.IsFixed), true);
        builder.AddComponentParameter(3, nameof(CascadingValue<>.ChildContent), ChildContent);
        builder.CloseComponent();
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        _cultureSwitcher!.NoteLocationChange();
        _ = InvokeAsync(FollowLocationAsync);
    }

    // Follows the location once the router, whose handler runs after the scope's, has rendered it.
    private async Task FollowLocationAsync()
    {
        await Task.Yield();

        if (!_isDisposed)
        {
            _cultureSwitcher!.FollowLocation();
        }
    }
}
