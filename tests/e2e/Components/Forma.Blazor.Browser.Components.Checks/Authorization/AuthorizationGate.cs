namespace Forma.Blazor.Browser.Components.Checks.Authorization;

using Microsoft.AspNetCore.Authorization;

/// <summary>The gate the check pages' policy waits on, which a check shuts to hold a page's authorization and opens to let it complete.</summary>
public sealed class AuthorizationGate
{
    /// <summary>The policy that admits a person once the gate is open.</summary>
    public const string Policy = "check.gated";

    private TaskCompletionSource? _shutGate;

    /// <summary>Shuts the gate, so a check begun next waits until it opens.</summary>
    public void Shut()
        => _shutGate ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Opens the gate, letting every check waiting on it complete.</summary>
    public void Open()
    {
        var shutGate = _shutGate;
        _shutGate = null;
        shutGate?.SetResult();
    }

    /// <summary>Completes once the gate is open.</summary>
    /// <returns>The wait.</returns>
    public Task WaitAsync()
        => _shutGate?.Task ?? Task.CompletedTask;
}

/// <summary>The requirement of the gated policy.</summary>
public sealed class GatedRequirement : IAuthorizationRequirement;

/// <summary>Admits a person to a page of the gated policy once the gate is open, always after a turn, so its check completes asynchronously.</summary>
/// <param name="gate">The gate the check waits on.</param>
public sealed class GatedRequirementHandler(AuthorizationGate gate) : AuthorizationHandler<GatedRequirement>
{
    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, GatedRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);

        await gate.WaitAsync().ConfigureAwait(false);
        await Task.Yield();
        context.Succeed(requirement);
    }
}
