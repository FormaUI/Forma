namespace Forma.Blazor.Components.Authorization;

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;

/// <summary>The route view a router draws in place of Blazor's <see cref="AuthorizeRouteView"/>, which keeps the displayed page and its layout on screen while the next page is authorized.</summary>
/// <remarks>
/// <para>
/// Each set of parameters starts an authorization attempt, which captures the route, the resource, the authentication state, its
/// own request generation and the authentication generation before it first waits. The attempt commits its destination, the page
/// it admitted or the refusal of it, only while its request is the latest, its authentication generation is the current one and
/// the route view isn't disposed. Until then a displayed page and its layout keep what they were last given, as the route view
/// doesn't render while a destination is checked.
/// </para>
/// <para>
/// A new authentication state task carrying another person advances the authentication generation and withdraws what was
/// committed, so the destination's layout stands with <see cref="Authorizing"/> until the new state is authorized. The generation
/// keys the layout's subtree, so a layout and a page built for one authentication context are never handed to the next.
/// </para>
/// <para>
/// The route view reads the person a task carries as the task completes: each identity in order, with its authentication type,
/// whether it is authenticated, its name and role claim types, its claims in order and its actor. A task that has already
/// completed carrying the person the current task carried keeps the generation and what was committed while the destination is
/// checked again, as when a reconnecting circuit sets its user again. A principal changed in place reads as the person it has
/// become. A task still pending carries a person that can't be told yet, and advances the generation as another person does.
/// </para>
/// <para>
/// Where no authentication state cascades, the route view draws a <see cref="CascadingAuthenticationState"/> holding a route view of
/// its own, which receives the same parameters and finds that state cascading.
/// </para>
/// </remarks>
[CacheBehavior(CacheBehavior.Throw)]
public sealed class FormaAuthorizeRouteView : FormaComponentBase
{
    // The latest authentication state, the person it carried as it completed, and the generation of the authentication context it
    // belongs to, which keys the layout's subtree.
    private Task<AuthenticationState>? _authenticationStateTask;
    private PersonIdentity[]? _person;
    private int _authenticationGeneration;

    // The generation of the latest authorization attempt.
    private int _requestGeneration;

    // The committed destination's route, and the authentication state that refused it, null where its page was admitted.
    private RouteData? _displayedRoute;
    private AuthenticationState? _refusingAuthenticationState;

    // Whether what the route view draws changed since it last rendered.
    private bool _isRenderDue;

    /// <summary>The page the router found, with the values its address gave.</summary>
    [Parameter, EditorRequired] public RouteData RouteData { get; set; } = default!;

    /// <summary>The layout of a page that names none.</summary>
    [Parameter, DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] public Type? DefaultLayout { get; set; }

    /// <summary>What a refused page draws, given the authentication state, in the layout the refused page names.</summary>
    [Parameter] public RenderFragment<AuthenticationState>? NotAuthorized { get; set; }

    /// <summary>What the destination's layout draws while nothing admitted can be shown.</summary>
    [Parameter] public RenderFragment? Authorizing { get; set; }

    /// <summary>The resource the page's policy is checked against.</summary>
    [Parameter] public object? Resource { get; set; }

    /// <summary>The selector of the element the focus moves to once a destination is committed.</summary>
    [Parameter] public string? FocusSelector { get; set; }

    [CascadingParameter] private Task<AuthenticationState>? ExistingCascadedAuthenticationState { get; set; }

    [Inject] private IAuthorizationPolicyProvider AuthorizationPolicyProvider { get; set; } = default!;

    [Inject] private IAuthorizationService AuthorizationService { get; set; } = default!;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(RouteData);

        if (FocusSelector is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(FocusSelector);
        }
    }

    /// <inheritdoc />
    protected override Task OnParametersSetAsync()
    {
        if (ExistingCascadedAuthenticationState is not { } authenticationStateTask)
        {
            _isRenderDue = true;

            return Task.CompletedTask;
        }

        if (authenticationStateTask != _authenticationStateTask)
        {
            var person = ReadCompletedPerson(authenticationStateTask);
            var isSamePerson = IsSamePerson(_person, person);
            _authenticationStateTask = authenticationStateTask;
            _person = person;

            if (!isSamePerson)
            {
                _authenticationGeneration++;
                _displayedRoute = null;
                _refusingAuthenticationState = null;
            }
        }

        // A displayed page and its layout keep what they were given until the destination is committed, while the authorizing
        // state stands in the latest destination's layout.
        _isRenderDue |= _displayedRoute is null;

        return AuthorizeAsync(new AuthorizationAttempt(RouteData, Resource, authenticationStateTask, ++_requestGeneration, _authenticationGeneration));
    }

    /// <inheritdoc />
    protected override bool ShouldRender()
        => _isRenderDue;

    /// <inheritdoc />
    [UnconditionalSuppressMessage("Trimming", "IL2110", Justification = "OpenComponent keeps every member of the layout view it opens, its annotated layout among them.")]
    [UnconditionalSuppressMessage("Trimming", "IL2111", Justification = "OpenComponent keeps every member of the layout view it opens, its annotated layout among them.")]
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _isRenderDue = false;

        if (ExistingCascadedAuthenticationState is null)
        {
            builder.OpenComponent<CascadingAuthenticationState>(0);
            builder.AddComponentParameter(1, nameof(CascadingAuthenticationState.ChildContent), (RenderFragment)RenderRouteView);
            builder.CloseComponent();

            return;
        }

        var layoutRoute = _displayedRoute ?? RouteData;
        builder.OpenComponent<LayoutView>(2);
        builder.SetKey(_authenticationGeneration);
        builder.AddComponentParameter(3, nameof(LayoutView.Layout), layoutRoute.PageType.GetCustomAttribute<LayoutAttribute>()?.LayoutType ?? DefaultLayout);
        builder.AddComponentParameter(4, nameof(LayoutView.ChildContent), (RenderFragment)RenderContent);
        builder.CloseComponent();

        if (FocusSelector is { } focusSelector && _displayedRoute is { } displayedRoute)
        {
            // Keyed by the authentication context too, so its first commit moves the focus as a new FocusOnNavigate does.
            builder.OpenComponent<FocusOnNavigate>(5);
            builder.SetKey(new FocusKey(_authenticationGeneration));
            builder.AddComponentParameter(6, nameof(FocusOnNavigate.RouteData), displayedRoute);
            builder.AddComponentParameter(7, nameof(FocusOnNavigate.Selector), focusSelector);
            builder.CloseComponent();
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2110", Justification = "OpenComponent keeps every member of the route view it opens, its annotated default layout among them.")]
    [UnconditionalSuppressMessage("Trimming", "IL2111", Justification = "OpenComponent keeps every member of the route view it opens, its annotated default layout among them.")]
    private void RenderRouteView(RenderTreeBuilder builder)
    {
        builder.OpenComponent<FormaAuthorizeRouteView>(0);
        builder.AddComponentParameter(1, nameof(RouteData), RouteData);
        builder.AddComponentParameter(2, nameof(DefaultLayout), DefaultLayout);
        builder.AddComponentParameter(3, nameof(NotAuthorized), NotAuthorized);
        builder.AddComponentParameter(4, nameof(Authorizing), Authorizing);
        builder.AddComponentParameter(5, nameof(Resource), Resource);
        builder.AddComponentParameter(6, nameof(FocusSelector), FocusSelector);
        builder.CloseComponent();
    }

    private void RenderContent(RenderTreeBuilder builder)
    {
        if (_displayedRoute is not { } displayedRoute)
        {
            if (Authorizing is { } authorizing)
            {
                builder.AddContent(0, authorizing);
            }
            else
            {
                builder.OpenComponent<FormaAuthorizingText>(1);
                builder.CloseComponent();
            }
        }
        else if (_refusingAuthenticationState is { } refusingAuthenticationState)
        {
            if (NotAuthorized is { } notAuthorized)
            {
                builder.AddContent(2, notAuthorized(refusingAuthenticationState));
            }
            else
            {
                builder.OpenComponent<FormaNotAuthorizedText>(3);
                builder.CloseComponent();
            }
        }
        else
        {
            builder.OpenComponent(4, displayedRoute.PageType);
            foreach (var routeValue in displayedRoute.RouteValues)
            {
                builder.AddComponentParameter(5, routeValue.Key, routeValue.Value);
            }

            builder.CloseComponent();
        }
    }

    // An attempt's failure is the renderer's while it can still commit, and is logged once it can't.
    private async Task AuthorizeAsync(AuthorizationAttempt attempt)
    {
        AuthenticationState authenticationState;
        bool isAuthorized;

        try
        {
            authenticationState = await attempt.AuthenticationStateTask;

            // A state still pending as it arrived is read as it completes.
            if (attempt.AuthenticationStateTask == _authenticationStateTask && _person is null)
            {
                _person = ReadPerson(authenticationState.User);
            }

            isAuthorized = await IsAuthorizedAsync(attempt, authenticationState.User);
        }
        catch (Exception exception) when (!IsCurrent(attempt))
        {
            AuthorizationLog.EndedAttemptFailed(Context.Logger, exception, Context.RuntimeId);

            return;
        }

        if (IsCurrent(attempt))
        {
            _displayedRoute = attempt.RouteData;
            _refusingAuthenticationState = isAuthorized ? null : authenticationState;
            _isRenderDue = true;
        }
    }

    // The person a state that has completed carries, as it stands.
    private static PersonIdentity[]? ReadCompletedPerson(Task<AuthenticationState> authenticationStateTask)
        => authenticationStateTask.IsCompletedSuccessfully ? ReadPerson(authenticationStateTask.Result.User) : null;

    // The person a principal carries as it stands: each of its identities, in order.
    private static PersonIdentity[] ReadPerson(ClaimsPrincipal user)
        => [.. user.Identities.Select(PersonIdentity.Read)];

    // Whether both people were read, and their identities are alike in order.
    private static bool IsSamePerson(PersonIdentity[]? current, PersonIdentity[]? next)
        => current is not null
            && next is not null
            && current.Length == next.Length
            && current.Zip(next).All(pair => pair.First.IsSame(pair.Second));

    private bool IsCurrent(AuthorizationAttempt attempt)
        => attempt.RequestGeneration == _requestGeneration
            && attempt.AuthenticationGeneration == _authenticationGeneration
            && !IsDisposed;

    // The page is admitted as AuthorizeRouteView admits it: every attribute of a page that allows no anonymous access, its route among
    // them, combined into one policy, the fallback policy where none of them contributes one.
    private async Task<bool> IsAuthorizedAsync(AuthorizationAttempt attempt, ClaimsPrincipal user)
    {
        var metadata = attempt.RouteData.PageType.GetCustomAttributes(inherit: true);
        if (metadata.Length == 0 || metadata.Any(attribute => attribute is IAllowAnonymous))
        {
            return true;
        }

        if (metadata.OfType<IAuthorizeData>().FirstOrDefault(data => !string.IsNullOrEmpty(data.AuthenticationSchemes)) is { } schemedData)
        {
            throw new NotSupportedException($"The authorization data specifies an authentication scheme with value '{schemedData.AuthenticationSchemes}'. Authentication schemes cannot be specified for components.");
        }

        var policy = await AuthorizationPolicy.CombineAsync(AuthorizationPolicyProvider, metadata);
        if (policy is null)
        {
            return true;
        }

        var result = await AuthorizationService.AuthorizeAsync(user, attempt.Resource, policy);

        return result.Succeeded;
    }

    // What an authorization attempt reads, captured as it starts.
    private readonly record struct AuthorizationAttempt(
        RouteData RouteData,
        object? Resource,
        Task<AuthenticationState> AuthenticationStateTask,
        int RequestGeneration,
        int AuthenticationGeneration);

    // The key of the focus frame, apart from the layout's, which takes the generation itself.
    private readonly record struct FocusKey(int AuthenticationGeneration);

    // An identity of a person as it was read, compared through IsSame, since a record compares its claims' array by reference.
    private sealed record PersonIdentity(
        string? AuthenticationType,
        bool IsAuthenticated,
        string NameClaimType,
        string RoleClaimType,
        PersonClaim[] Claims,
        PersonIdentity? Actor)
    {
        public static PersonIdentity Read(ClaimsIdentity identity)
            => new(
                identity.AuthenticationType,
                identity.IsAuthenticated,
                identity.NameClaimType,
                identity.RoleClaimType,
                [.. identity.Claims.Select(claim => new PersonClaim(claim.Type, claim.Value, claim.ValueType, claim.Issuer, claim.OriginalIssuer))],
                identity.Actor is { } actor ? Read(actor) : null);

        public bool IsSame(PersonIdentity other)
            => AuthenticationType == other.AuthenticationType
                && IsAuthenticated == other.IsAuthenticated
                && NameClaimType == other.NameClaimType
                && RoleClaimType == other.RoleClaimType
                && Claims.AsSpan().SequenceEqual(other.Claims)
                && (Actor is null ? other.Actor is null : other.Actor is { } otherActor && Actor.IsSame(otherActor));
    }

    // A claim of an identity as it was read.
    private readonly record struct PersonClaim(string Type, string Value, string ValueType, string Issuer, string OriginalIssuer);
}
