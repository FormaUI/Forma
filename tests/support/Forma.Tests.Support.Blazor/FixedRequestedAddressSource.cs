namespace Forma.Tests.Blazor;

using Forma.Framework.Culture.Browser.Interop;

/// <summary>A source giving one address as the one the reader asked for, as the server gives a status page it re-executed a request for.</summary>
/// <param name="address">The address the reader asked for.</param>
public sealed class FixedRequestedAddressSource(Uri address) : IRequestedAddressSource
{
    /// <inheritdoc />
    public Uri? GetRequestedUri()
        => address;
}
