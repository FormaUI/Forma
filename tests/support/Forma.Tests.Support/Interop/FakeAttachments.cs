namespace Forma.Tests.Interop;

using System.Text.Json;

using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

/// <summary>The attachments script's module, which makes each instance through the runtime's own import of the module an attach names and holds it under its owner's key, as the browser's does.</summary>
/// <param name="runtime">The runtime whose imports the attaches go through.</param>
/// <remarks>The module resumes where its caller awaits, as the browser's answers reach the renderer, so a test answering a held call on the renderer finds the component acted on it.</remarks>
public sealed class FakeAttachments(IJSRuntime runtime) : IJSObjectReference
{
    /// <summary>The module's path.</summary>
    public const string ModulePath = "./_content/forma/core/scripts/Attachments.js";

    private readonly Dictionary<string, (int Generation, IJSObjectReference Instance)> _attachments = [];
    private readonly Dictionary<string, Task<IJSObjectReference>> _modules = [];

    /// <summary>The keys an instance is held under.</summary>
    public IReadOnlyCollection<string> Keys
        => _attachments.Keys;

    /// <summary>Whether a call made now is lost on its way to the module, as one sent over a connection that dropped.</summary>
    public bool LosesCalls { get; set; }

    /// <summary>Whether what a call made now answers is lost on its way back, as an answer sent over a connection that dropped.</summary>
    public bool LosesAnswers { get; set; }

    /// <inheritdoc />
    /// <remarks>A call whose answer is lost has run in the module, as the browser goes on with a call whose answer a dropped connection loses.</remarks>
    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        var losesAnswer = LosesAnswers;

        if (LosesCalls)
        {
            await Task.Delay(Timeout.Infinite).ConfigureAwait(true);
        }

        var answer = await RunAsync<TValue>(identifier, args).ConfigureAwait(true);

        if (losesAnswer)
        {
            await Task.Delay(Timeout.Infinite).ConfigureAwait(true);
        }

        return answer;
    }

    /// <inheritdoc />
    public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        => await InvokeAsync<TValue>(identifier, args).AsTask().WaitAsync(cancellationToken).ConfigureAwait(true);

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;

    // A key crosses as the browser receives it, its text.
    private static string KeyOf(object? key)
        => key is JsonElement element ? element.GetString()! : key!.ToString()!;

    private async ValueTask<TValue> RunAsync<TValue>(string identifier, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(args);

        switch (identifier)
        {
            case "attach":
                var key = KeyOf(args[0]);
                var generation = (int)args[1]!;
                var module = await LoadAsync((string)args[2]!).ConfigureAwait(true);
                await ReleaseAsync(key, generation).ConfigureAwait(true);
                var instance = await module.InvokeAsync<IJSObjectReference?>((string)args[3]!, args[4..]).ConfigureAwait(true);

                if (instance is not null)
                {
                    _attachments[key] = (generation, instance);
                }

                return (TValue)(object?)instance!;
            case "release":
                await ReleaseAsync(KeyOf(args[0]), (int)args[1]!).ConfigureAwait(true);
                return default!;
            case "load":
                await LoadAsync((string)args[0]!).ConfigureAwait(true);
                return default!;
            default:
                throw new JSException($"'{identifier}' is not an export of the attachments module.");
        }
    }

    // A load is shared once made, as the browser's is, and one that failed is made again.
    private Task<IJSObjectReference> LoadAsync(string path)
    {
        if (!_modules.TryGetValue(path, out var module) || module.IsFaulted || module.IsCanceled)
        {
            module = runtime.InvokeAsync<IJSObjectReference>("import", path).AsTask();
            _modules[path] = module;
        }

        return module;
    }

    private async ValueTask ReleaseAsync(string key, int generation)
    {
        if (_attachments.TryGetValue(key, out var attachment) && attachment.Generation <= generation)
        {
            _attachments.Remove(key);
            await attachment.Instance.InvokeAsync<IJSVoidResult>("dispose", []).ConfigureAwait(true);
        }
    }
}
