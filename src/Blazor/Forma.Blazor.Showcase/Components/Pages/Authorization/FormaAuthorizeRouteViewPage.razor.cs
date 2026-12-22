namespace Forma.Blazor.Showcase.Components.Pages.Authorization;

using System.Security.Claims;

using Microsoft.AspNetCore.Components.Authorization;

using RouteData = Microsoft.AspNetCore.Components.RouteData;

public sealed partial class FormaAuthorizeRouteViewPage
{
    private static readonly RouteData ScheduleRoute = new(typeof(RouteViewSchedulePage), new Dictionary<string, object?>());

    private static readonly RouteData StandingsRoute = new(typeof(RouteViewStandingsPage), new Dictionary<string, object?>());

    private static readonly Task<AuthenticationState> StaffState = CreateState(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ana"), new Claim(ClaimTypes.Role, SlowPolicyRequirement.StaffRole)], "Showcase"));

    private static readonly Task<AuthenticationState> VisitorState = CreateState(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ben")], "Showcase"));

    private static readonly Task<AuthenticationState> SignedOutState = CreateState(new ClaimsIdentity());

    // The demonstration of moves between two pages, and the page it shows.
    private readonly RouteViewDemo _movingDemo = new();
    private RouteData _movingRoute = ScheduleRoute;

    // The demonstration of a change of the person signed in, and the person's authentication state.
    private readonly RouteViewDemo _personDemo = new();
    private Task<AuthenticationState> _personState = StaffState;

    private static Task<AuthenticationState> CreateState(ClaimsIdentity identity)
        => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(identity)));
}
