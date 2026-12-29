namespace Forma.Blazor.Authorization.BUnit.Tests.Support;

/// <summary>An identity carrying the claims and authentication type of <paramref name="identity"/> that reports itself not authenticated.</summary>
/// <param name="identity">The identity whose claims it carries.</param>
internal sealed class UnauthenticatedIdentity(ClaimsIdentity identity) : ClaimsIdentity(identity, StringComparison.OrdinalIgnoreCase)
{
    /// <inheritdoc />
    public override bool IsAuthenticated
        => false;
}
