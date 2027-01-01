namespace Forma.Blazor.Components;

using Forma.Framework.Sanitization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

/// <summary>What a component does to a page through its context: the addresses it writes and the focus it moves.</summary>
public static class ComponentContextExtensions
{
    /// <summary>The address a component writes in place of an address of the kind.</summary>
    /// <remarks>
    /// An address its kind allows is written as it is, and one its kind doesn't is written as none, so the element keeps its
    /// text and takes no address; the component's log records the refusal at <c>Debug</c>, naming the address's scheme.
    /// </remarks>
    /// <param name="context">The context of the component writing the address.</param>
    /// <param name="address">The address the component was given.</param>
    /// <param name="kind">What the address is to the element written with it.</param>
    public static string? GetAllowedAddress(this IComponentContext context, string? address, AddressKind kind)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (address is null || AddressPolicy.Allows(address, kind))
        {
            return address;
        }

        AddressLog.AddressWrittenInert(context.Logger, AddressPolicy.GetScheme(address), kind, context.RuntimeId);

        return null;
    }

    /// <summary>Moves the focus to <paramref name="element"/>, answering whether the browser confirmed it.</summary>
    /// <remarks>
    /// An element not yet drawn is asked nothing, and the answer is false. The request waits while the connection the
    /// component's calls cross lasts, rather than for the runtime's own timeout, so one a dropped connection cut short ends as
    /// the next connection comes up, and one made as the circuit goes ends at once; each answers false, logged at <c>Debug</c>,
    /// and is never asked again, since the reader may have moved the focus since. A script that refuses the element, the
    /// runtime's timeout and any other failure reach the caller.
    /// </remarks>
    /// <param name="context">The context of the component moving the focus.</param>
    /// <param name="element">The element taking the focus.</param>
    /// <param name="preventScroll">Whether the page stays where it is rather than scrolling the element into view.</param>
    /// <returns>Whether the browser answered that it focused the element.</returns>
    public static async ValueTask<bool> TryFocusAsync(this IComponentContext context, ElementReference element, bool preventScroll = false)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (element.Id is null)
        {
            return false;
        }

        var connection = context.JS.Connection.Token;

        try
        {
            await context.JS.Connection.WaitAsync(element.FocusAsync(preventScroll).AsTask(), connection);

            return true;
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested)
        {
            FocusLog.FocusCutShort(context.Logger, context.RuntimeId);
        }
        catch (JSDisconnectedException)
        {
            FocusLog.CircuitDroppedWhileFocusing(context.Logger, context.RuntimeId);
        }

        return false;
    }
}
