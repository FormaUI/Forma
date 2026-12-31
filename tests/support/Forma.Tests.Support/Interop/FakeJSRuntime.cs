namespace Forma.Tests.Interop;

using System.Diagnostics.CodeAnalysis;

using Microsoft.JSInterop;

/// <summary>A JS runtime that answers every call through one function, in JSON where the call reads JSON, and faults the call with whatever the function throws.</summary>
/// <param name="respond">The function that answers a call from its identifier and arguments.</param>
/// <remarks>The attachments script's module is the runtime's own <see cref="FakeAttachments"/>, so an attach reaches <paramref name="respond"/> as the import of its module and the call of its export, as it did before the browser held attaches.</remarks>
/// <param name="servesAttachments">Whether the runtime serves the attachments script's module itself, rather than through <paramref name="respond"/>.</param>
public sealed class FakeJSRuntime(Func<string, object?[]?, object?> respond, bool servesAttachments = true) : IJSRuntime
{
    private FakeAttachments? _attachments;

    /// <summary>The attachments script's module.</summary>
    public FakeAttachments Attachments
        => _attachments ??= new FakeAttachments(this);

    /// <summary>Creates a runtime whose module import yields <paramref name="moduleReference"/>.</summary>
    public static FakeJSRuntime Importing(FakeJSObjectReference moduleReference)
        => new((identifier, _) => identifier == "import" ? moduleReference : throw new JSException($"'{identifier}' is not an import."));

    /// <summary>Creates a runtime whose every call, the module import included, throws <paramref name="exception"/>.</summary>
    public static FakeJSRuntime Throwing(Exception exception)
        => new((_, _) => throw exception, servesAttachments: false);

    /// <inheritdoc />
    [SuppressMessage("Design", "CA1031", Justification = "The call faults with whatever the function throws, as a runtime call does.")]
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        if (servesAttachments && identifier == "import" && args is [FakeAttachments.ModulePath])
        {
            return ValueTask.FromResult((TValue)(object)Attachments);
        }

        try
        {
            return ValueTask.FromResult(InteropAnswer.As<TValue>(respond(identifier, args)));
        }
        catch (Exception ex)
        {
            return ValueTask.FromException<TValue>(ex);
        }
    }

    /// <inheritdoc />
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => InvokeAsync<TValue>(identifier, args);
}
