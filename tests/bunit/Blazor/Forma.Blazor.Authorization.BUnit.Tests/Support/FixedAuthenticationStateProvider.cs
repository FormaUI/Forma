namespace Forma.Blazor.Authorization.BUnit.Tests.Support;

/// <summary>An authentication state provider answering the person the test sets, and reporting a change of person as the test makes it.</summary>
internal sealed class FixedAuthenticationStateProvider : AuthenticationStateProvider
{
    /// <summary>The person the provider answers.</summary>
    public ClaimsPrincipal User { get; set; } = People.Anonymous;

    /// <inheritdoc />
    public override Task<AuthenticationState> GetAuthenticationStateAsync()
        => People.GetState(User);

    /// <summary>Answers <paramref name="user"/> from now on, and reports the new authentication state.</summary>
    /// <param name="user">The person signed in next.</param>
    public void SignIn(ClaimsPrincipal user)
    {
        User = user;
        NotifyAuthenticationStateChanged(People.GetState(user));
    }
}
