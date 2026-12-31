namespace Forma.Tests.Interop;

using Microsoft.JSInterop;

/// <summary>A JS runtime that records every call, answering each through one function or holding it open where the test holds its identifier.</summary>
/// <param name="respond">The function that answers a call from its identifier and arguments.</param>
/// <remarks>The attachments script's module is the runtime's own <see cref="FakeAttachments"/>, so an attach reaches the recorder as the import of its module and the call of its export.</remarks>
public sealed class RecordingJSRuntime(Func<string, object?[], object?> respond) : IJSRuntime
{
    private FakeAttachments? _attachments;

    /// <summary>The calls the runtime took.</summary>
    public JSCallRecorder Recorder { get; } = new(respond);

    /// <summary>The attachments script's module.</summary>
    public FakeAttachments Attachments
        => _attachments ??= new FakeAttachments(this);

    /// <summary>Creates a runtime whose import of the module at <paramref name="path"/> yields <paramref name="module"/>, and of every other module <paramref name="otherModule"/>.</summary>
    public static RecordingJSRuntime Importing(string path, RecordingJSObjectReference module, RecordingJSObjectReference otherModule)
        => new((identifier, args) => identifier == "import" ? (args[0] is string imported && imported == path ? module : otherModule) : null);

    /// <inheritdoc />
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    /// <inheritdoc />
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => identifier == "import" && args is [FakeAttachments.ModulePath]
            ? ValueTask.FromResult((TValue)(object)Attachments)
            : Recorder.TakeAsync<TValue>(identifier, args, cancellationToken);
}
