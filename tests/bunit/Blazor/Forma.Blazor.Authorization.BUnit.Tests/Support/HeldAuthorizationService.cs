namespace Forma.Blazor.Authorization.BUnit.Tests.Support;

/// <summary>An authorization service that records each check it is asked for, answering it through the default service, or holding its answer while the test holds the checks.</summary>
/// <param name="defaultService">The service that answers a check the test doesn't hold.</param>
internal sealed class HeldAuthorizationService(IAuthorizationService defaultService) : IAuthorizationService
{
    /// <summary>Whether the checks asked for next are held until the test answers them.</summary>
    public bool IsHolding { get; set; }

    /// <summary>Every check the service was asked for, in the order asked.</summary>
    public List<HeldAuthorization> Authorizations { get; } = [];

    /// <inheritdoc />
    public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements)
    {
        if (!IsHolding)
        {
            Authorizations.Add(new HeldAuthorization(user, resource, Answer: null));

            return defaultService.AuthorizeAsync(user, resource, requirements);
        }

        var answer = new TaskCompletionSource<AuthorizationResult>();
        Authorizations.Add(new HeldAuthorization(user, resource, answer));

        return answer.Task;
    }

    /// <inheritdoc />
    public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName)
        => throw new NotSupportedException("The route view checks a combined policy, never one by its name.");
}

/// <summary>One check a <see cref="HeldAuthorizationService"/> was asked for.</summary>
/// <param name="User">The person checked.</param>
/// <param name="Resource">The resource checked against.</param>
/// <param name="Answer">The answer the test gives a held check, null where the default service answered it.</param>
internal sealed record HeldAuthorization(ClaimsPrincipal User, object? Resource, TaskCompletionSource<AuthorizationResult>? Answer)
{
    /// <summary>Admits the person.</summary>
    public void Admit()
        => Answer!.SetResult(AuthorizationResult.Success());

    /// <summary>Refuses the person.</summary>
    public void Refuse()
        => Answer!.SetResult(AuthorizationResult.Failed());

    /// <summary>Fails the check.</summary>
    /// <param name="exception">The failure.</param>
    public void Fail(Exception exception)
        => Answer!.SetException(exception);
}
