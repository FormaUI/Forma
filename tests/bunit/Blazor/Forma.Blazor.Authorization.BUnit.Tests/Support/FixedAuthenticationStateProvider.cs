namespace Forma.Blazor.Authorization.BUnit.Tests.Support;

/// <summary>An authentication state provider answering the person the test sets.</summary>
internal sealed class FixedAuthenticationStateProvider : AuthenticationStateProvider
{
    /// <summary>The person the provider answers.</summary>
    public ClaimsPrincipal User { get; set; } = People.Anonymous;

    /// <inheritdoc />
    public override Task<AuthenticationState> GetAuthenticationStateAsync()
        => People.GetState(User);
}
