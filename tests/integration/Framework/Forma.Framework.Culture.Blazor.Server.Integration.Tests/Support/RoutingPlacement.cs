namespace Forma.Framework.Culture.Blazor.Server.Integration.Tests.Support;

/// <summary>Where an application routes, relative to culture routing.</summary>
public enum RoutingPlacement
{
    /// <summary>A <c>UseRouting</c> call after culture routing.</summary>
    After,

    /// <summary>A <c>UseRouting</c> call before culture routing.</summary>
    Before,

    /// <summary>No <c>UseRouting</c> call, so the application routes at its pipeline's start.</summary>
    Implicit,
}
