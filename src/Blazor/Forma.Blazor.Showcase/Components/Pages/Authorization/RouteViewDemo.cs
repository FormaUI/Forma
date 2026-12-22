namespace Forma.Blazor.Showcase.Components.Pages.Authorization;

/// <summary>One demonstration of the route view, which counts the instances of its layout.</summary>
public sealed class RouteViewDemo
{
    /// <summary>How many instances of the demonstration's layout have been made.</summary>
    public int LayoutInstanceCount { get; private set; }

    /// <summary>Counts one more instance of the layout.</summary>
    /// <returns>The instance's ordinal, from one.</returns>
    public int AddLayoutInstance()
        => ++LayoutInstanceCount;
}
