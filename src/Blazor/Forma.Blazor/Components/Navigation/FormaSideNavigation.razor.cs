namespace Forma.Blazor.Components.Navigation;

using Forma.Framework.Css;
using Forma.Framework.Sanitization;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

/// <summary>
/// A section's pages listed under group headings beside the page, in a navigation landmark, the link of the page the reader is on
/// marked current, folded into a disclosure above the page at a narrow width.
/// </summary>
/// <remarks>
/// The component folds by its own width, through a container query, so a section in a narrow pane folds as one on a phone does. At
/// a wide width the disclosure's summary is hidden and its closed content drawn in place, so each link stands in the page once. A
/// link is current as a tab of <see cref="FormaLinkTabs"/> is: addresses are compared without their query and fragment, ignoring
/// case, a link matching by prefix is current on the pages beneath its address too, and of several such links the one whose
/// address is longest is current.
/// </remarks>
public sealed partial class FormaSideNavigation : FormaElementBase
{
    /// <summary>The groups of links the navigation lists, in order.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SideNavigationGroup> Groups { get; set; } = [];

    /// <summary>The accessible name of the navigation landmark, which the folded disclosure shows where no link is current.</summary>
    [Parameter, EditorRequired] public string Label { get; set; } = default!;

    /// <summary>The page the navigation stands beside.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Inject] private IServiceProvider Services { get; set; } = default!;

    // The groups and their links as the host last gave them, which the navigation draws until it gives them again, whatever its lists
    // hold meanwhile.
    private SideNavigationGroup[] _groups = [];

    // Every group's links, in order, which the indexes below count.
    private SideNavigationLink[] _links = [];

    // The address each link links to, which is none where a link doesn't allow the one it was given.
    private string?[] _linkAddresses = [];

    private int _currentIndex = -1;

    // The disclosure is drawn anew under each key, so it closes as the location changes.
    private int _disclosureKey;

    private string SummaryText
        => _currentIndex >= 0 ? _links[_currentIndex].Title : Label;

    /// <inheritdoc />
    protected override void OnInitialized()
        => Navigation.LocationChanged += HandleLocationChanged;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Groups);
        ArgumentException.ThrowIfNullOrWhiteSpace(Label);

        _groups = [.. Groups.Select(group => new SideNavigationGroup([.. group.Links]) { Title = group.Title })];
        _links = [.. _groups.SelectMany(group => group.Links)];
        _linkAddresses = [.. _links.Select(link => Context.GetAllowedAddress(link.Url, AddressKind.Link))];
        _currentIndex = FindCurrentIndex(CurrentLink.ReadLocation(Navigation, Services, RendererInfo));
    }

    // The navigation manager reports a location change outside the renderer, as an enhanced navigation does.
    private void HandleLocationChanged(object? sender, LocationChangedEventArgs args)
        => _ = InvokeAsync(() =>
        {
            if (IsDisposed)
            {
                return;
            }

            _currentIndex = FindCurrentIndex(args.Location);
            _disclosureKey++;
            StateHasChanged();
        });

    private int FindCurrentIndex(string location)
        => CurrentLink.FindIndex(_links.Select(link => (link.Url, link.Match)), location, Navigation);

    private string FormatCount(int count)
        => count.ToString("N0", Context.CultureState.Culture);

    private string GetGroupTitleId(int groupIndex)
        => $"{ElementId}-group-{groupIndex}";

    private string GetCountId(int linkIndex)
        => $"{ElementId}-count-{linkIndex}";

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => builder.Add("forma-side-navigation");

    /// <inheritdoc />
    protected override ValueTask DisposeAsyncCore()
    {
        Navigation.LocationChanged -= HandleLocationChanged;
        return base.DisposeAsyncCore();
    }
}
