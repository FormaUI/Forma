namespace Forma.Framework.Browser.Interop.Operations;

using Forma.Framework.JavaScript.Interop;

using Microsoft.AspNetCore.Components;

/// <summary>The labels elements are read by.</summary>
public sealed class ElementLabels(IJSEnvironment js) : IAsyncDisposable
{
    private readonly JSModule _module = new(js, "./_content/forma/browser/scripts/operations/ElementLabels.js");

    /// <summary>The label each element inside <paramref name="container"/> that <paramref name="selector"/> matches is read by, in the order they stand in the document, beside the key it carries in <paramref name="keyAttribute"/>: its own <c>aria-label</c>, or its text without what is hidden from assistive technology; those carrying no key are left out.</summary>
    /// <remarks>The browser answers in one query however many elements match, so the labels of thousands cost one call.</remarks>
    /// <param name="container">The element the elements stand inside.</param>
    /// <param name="selector">The CSS selector the elements match.</param>
    /// <param name="keyAttribute">The attribute each element carries its key in.</param>
    /// <returns>The labels, none where the container is no longer in the document, or <see langword="null"/> where the browser can't be asked or answers something other than a key and a label for each element.</returns>
    public async ValueTask<ElementLabel[]?> ReadAsync(ElementReference container, string selector, string keyAttribute)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selector);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyAttribute);

        if (await _module.TryInvokeJsonAsync("read", DomJsonContext.Default.ElementLabelArray, js.TransferOptions.MaximumLength, container, selector, keyAttribute) is not { } labels)
        {
            return null;
        }

        if (Array.Exists(labels, label => label is null || label.Key is null || label.Label is null))
        {
            DomLog.LabelsRefused(js.Logger, js.RuntimeId);

            return null;
        }

        return labels;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => _module.DisposeAsync();
}
