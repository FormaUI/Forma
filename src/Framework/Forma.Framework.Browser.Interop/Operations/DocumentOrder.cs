namespace Forma.Framework.Browser.Interop.Operations;

using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;

/// <summary>The order elements stand in within the document.</summary>
public sealed class DocumentOrder(IJSEnvironment js) : IAsyncDisposable
{
    private readonly JSModule _module = new(js, "./_content/forma/browser/scripts/operations/DocumentOrder.js");

    /// <summary>The keys of the elements inside <paramref name="container"/> that <paramref name="selector"/> matches, in the order they stand in the document: the value each carries in <paramref name="keyAttribute"/>, those carrying none left out.</summary>
    /// <remarks>The browser answers in one query however many elements match, so an order of thousands costs one call.</remarks>
    /// <param name="container">The element the elements stand inside.</param>
    /// <param name="selector">The CSS selector the elements match.</param>
    /// <param name="keyAttribute">The attribute each element carries its key in.</param>
    /// <returns>The keys, none where the container is no longer in the document, or <see langword="null"/> where the browser can't be asked or answers something other than keys.</returns>
    public async ValueTask<string[]?> ReadAsync(ElementReference container, string selector, string keyAttribute)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selector);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyAttribute);

        if (await _module.TryInvokeJsonAsync("read", DomJsonContext.Default.StringArray, js.TransferOptions.MaximumLength, container, selector, keyAttribute) is not { } keys)
        {
            return null;
        }

        if (Array.Exists(keys, key => key is null))
        {
            DomLog.OrderRefused(js.Logger, js.RuntimeId);

            return null;
        }

        return keys;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => _module.DisposeAsync();
}
