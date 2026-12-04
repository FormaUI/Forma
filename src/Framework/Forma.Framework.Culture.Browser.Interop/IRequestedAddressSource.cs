namespace Forma.Framework.Culture.Browser.Interop;

/// <summary>The address the reader asked for, where a server renders a page for it at another: a status page or an error page a request re-executed renders while the browser shows the address the reader asked for.</summary>
public interface IRequestedAddressSource
{
    /// <summary>The absolute address the reader asked for, its query among it, where the page renders for it at another; <see langword="null"/> where the page renders at its own.</summary>
    Uri? GetRequestedUri();
}
