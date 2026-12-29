namespace Forma.Blazor.Authorization.BUnit.Tests.Support;

/// <summary>The people the tests authorize, and the policies their pages name.</summary>
internal static class People
{
    /// <summary>The policy of the staff's pages.</summary>
    public const string StaffPolicy = "Staff";

    /// <summary>The policy of a page whose resource must be open.</summary>
    public const string OpenResourcePolicy = "OpenResource";

    /// <summary>The resource <see cref="OpenResourcePolicy"/> admits.</summary>
    public const string OpenResource = "open";

    /// <summary>The claim a person's level is written in.</summary>
    public const string LevelClaim = "level";

    /// <summary>Someone not signed in.</summary>
    public static ClaimsPrincipal Anonymous { get; } = new(new ClaimsIdentity());

    /// <summary>A member signed in, not among the staff, at level 3.</summary>
    public static ClaimsPrincipal Member { get; } = Create("Ana", level: 3);

    /// <summary>One of the staff at level 1.</summary>
    public static ClaimsPrincipal Staff { get; } = Create("Ben", level: 1, "staff");

    /// <summary>One of the staff at level 3.</summary>
    public static ClaimsPrincipal SeniorStaff { get; } = Create("Cleo", level: 3, "staff");

    /// <summary>Another of the staff at level 3, signed in after <see cref="SeniorStaff"/>.</summary>
    public static ClaimsPrincipal OtherStaff { get; } = Create("Dan", level: 3, "staff");

    /// <summary>A principal of its own carrying the person <paramref name="user"/> carries, each identity and claim made anew.</summary>
    /// <param name="user">The person.</param>
    public static ClaimsPrincipal Copy(ClaimsPrincipal user)
        => new(user.Identities.Select(CopyIdentity));

    /// <summary>The authentication state of <paramref name="user"/>, as a completed task.</summary>
    /// <param name="user">The person.</param>
    public static Task<AuthenticationState> GetState(ClaimsPrincipal user)
        => Task.FromResult(new AuthenticationState(user));

    /// <summary>Registers the policies the pages name, and the held service answering through the default one.</summary>
    /// <param name="services">The test's services.</param>
    /// <param name="fallbackPolicy">The policy of a page without authorization attributes, or none.</param>
    public static void AddPolicies(IServiceCollection services, AuthorizationPolicy? fallbackPolicy = null)
    {
        services.AddAuthorizationCore(options =>
        {
            options.AddPolicy(StaffPolicy, policy => policy.RequireRole("staff"));
            options.AddPolicy(OpenResourcePolicy, policy => policy.RequireAssertion(context => Equals(context.Resource, OpenResource)));
            options.FallbackPolicy = fallbackPolicy;
        });
        services.AddSingleton(provider => new HeldAuthorizationService(ActivatorUtilities.CreateInstance<DefaultAuthorizationService>(provider)));
        services.AddSingleton<IAuthorizationService>(provider => provider.GetRequiredService<HeldAuthorizationService>());
    }

    private static ClaimsPrincipal Create(string name, int level, params string[] roles)
        => new(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, name), new Claim(LevelClaim, level.ToString(System.Globalization.CultureInfo.InvariantCulture)), .. roles.Select(role => new Claim(ClaimTypes.Role, role))],
            authenticationType: "Test"));

    private static ClaimsIdentity CopyIdentity(ClaimsIdentity identity)
        => new(identity.Claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType)
        {
            Actor = identity.Actor is { } actor ? CopyIdentity(actor) : null,
        };
}
