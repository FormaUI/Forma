namespace Forma.Blazor.Showcase.Components.Pages.Authorization;

using Microsoft.AspNetCore.Authorization;

/// <summary>The slow policy of the route view's demonstration pages, which admits the staff a moment after it is asked.</summary>
public sealed class SlowPolicyRequirement : IAuthorizationRequirement
{
    /// <summary>The name of the policy.</summary>
    public const string Policy = "showcase.slow";

    /// <summary>The role the policy admits.</summary>
    public const string StaffRole = "staff";

    /// <summary>How long the policy takes to answer.</summary>
    public static TimeSpan Delay { get; } = TimeSpan.FromSeconds(1.5);
}

/// <summary>Admits a person holding the staff role, once the slow policy's delay has passed.</summary>
public sealed class SlowPolicyHandler : AuthorizationHandler<SlowPolicyRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SlowPolicyRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        await Task.Delay(SlowPolicyRequirement.Delay).ConfigureAwait(false);

        if (context.User.IsInRole(SlowPolicyRequirement.StaffRole))
        {
            context.Succeed(requirement);
        }
    }
}
