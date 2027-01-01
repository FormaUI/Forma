namespace Forma.Framework.JavaScript.Interop;

using Microsoft.JSInterop;

/// <summary>The instances an owner attaches in the browser through a module's exports, each held there under a key of the owner's.</summary>
/// <remarks>
/// The browser holds what an attach made under its key and generation, and an attach first releases what an earlier one
/// under the key made, so an attach a dropped connection cut short is made again over the connection that came up without
/// leaving two instances, whether or not the browser had run it. A release names the latest generation it ends, so it never
/// ends what a later attach made, and one a dropped connection cut short is sent again. Disposing waits for the attaches
/// still under way, so what one of them makes after the disposal is still released.
/// </remarks>
/// <param name="js">The owner's environment.</param>
/// <param name="path">The path of the module whose exports make the instances.</param>
public sealed class JSAttachments(IJSEnvironment js, string path) : IAsyncDisposable
{
    private const string ModulePath = "./_content/forma/core/scripts/Attachments.js";

    private readonly JSModule _module = new(js, ModulePath);
    private int _attachesUnderWay;
    private bool _isDisposed;

    /// <summary>Loads the module in the browser ahead of its first attach, and reports whether it loaded.</summary>
    public async ValueTask<bool> TryLoadAsync()
        => await _module.TryCallVoidAsync("load", [path], path) is JSCallOutcome.Ran;

    /// <summary>Attaches under <paramref name="key"/> and <paramref name="generation"/> what the module's <paramref name="identifier"/> makes of <paramref name="args"/>, while <paramref name="isCurrent"/> holds.</summary>
    /// <param name="key">The owner's key.</param>
    /// <param name="generation">The attach's generation.</param>
    /// <param name="identifier">The module's export making the instance.</param>
    /// <param name="isCurrent">Whether the attach is still the one the owner wants.</param>
    /// <param name="args">What the export takes.</param>
    /// <returns>The instance, where <see langword="null"/> means the attach didn't succeed or was superseded, and anything it made was released.</returns>
    public ValueTask<IJSObjectReference?> TryAttachAsync(Guid key, int generation, string identifier, Func<bool> isCurrent, params object?[] args)
        => TryAttachAsync(key, generation, identifier, isCurrent, static () => Task.CompletedTask, args);

    /// <summary>Attaches under <paramref name="key"/> and <paramref name="generation"/> what the module's <paramref name="identifier"/> makes of <paramref name="args"/>, while <paramref name="isCurrent"/> holds, making an attach a dropped connection cut short again once <paramref name="ahead"/> has ended.</summary>
    /// <param name="key">The owner's key.</param>
    /// <param name="generation">The attach's generation.</param>
    /// <param name="identifier">The module's export making the instance.</param>
    /// <param name="isCurrent">Whether the attach is still the one the owner wants.</param>
    /// <param name="ahead">What an attach a dropped connection cut short waits for before it is made again.</param>
    /// <param name="args">What the export takes.</param>
    /// <returns>The instance, where <see langword="null"/> means the attach didn't succeed or was superseded, and anything it made was released.</returns>
    public async ValueTask<IJSObjectReference?> TryAttachAsync(Guid key, int generation, string identifier, Func<bool> isCurrent, Func<Task> ahead, object?[] args)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identifier);
        ArgumentNullException.ThrowIfNull(isCurrent);
        ArgumentNullException.ThrowIfNull(ahead);
        ArgumentNullException.ThrowIfNull(args);

        _attachesUnderWay++;

        try
        {
            while (true)
            {
                var (instance, outcome) = await _module.TryCallAsync<IJSObjectReference>("attach", [key, generation, path, identifier, .. args], path);

                if (!isCurrent())
                {
                    if (instance is not null || outcome is JSCallOutcome.CutShort)
                    {
                        await ReleaseAsync(key, generation, instance);
                    }

                    return null;
                }

                if (outcome is not JSCallOutcome.CutShort)
                {
                    return instance;
                }

                await ahead();
            }
        }
        finally
        {
            _attachesUnderWay--;

            if (_isDisposed && _attachesUnderWay == 0)
            {
                await _module.DisposeAsync();
            }
        }
    }

    /// <summary>Releases what an attach under <paramref name="key"/> of <paramref name="generation"/>, or of an earlier one, made, and <paramref name="instance"/>, its reference.</summary>
    /// <param name="key">The owner's key.</param>
    /// <param name="generation">The latest generation released.</param>
    /// <param name="instance">The reference to the instance, where the owner holds one.</param>
    public async ValueTask ReleaseAsync(Guid key, int generation, IJSObjectReference? instance = null)
    {
        JSCallOutcome outcome;

        do
        {
            outcome = await _module.TryCallVoidAsync("release", [key, generation], path);
        }
        while (outcome is JSCallOutcome.CutShort);

        // A script whose dispose threw still has its reference released, which only a circuit that's gone can't release.
        if (instance is null || outcome is JSCallOutcome.Disconnected)
        {
            return;
        }

        // A reference releases once, so a release the connection cut short can't be made again.
        var connection = js.Connection.Token;

        try
        {
            await js.Connection.WaitAsync(instance.DisposeAsync().AsTask(), connection);
        }
        catch (OperationCanceledException) when (connection.IsCancellationRequested)
        {
            InteropLog.CallCutShort(js.Logger, "dispose", path, js.RuntimeId);
        }
        catch (JSDisconnectedException)
        {
            InteropLog.CircuitDroppedWhileCalling(js.Logger, "dispose", path, js.RuntimeId);
        }
        catch (OperationCanceledException)
        {
            InteropLog.CallCanceled(js.Logger, "dispose", path, js.RuntimeId);
        }
        catch (JSException ex)
        {
            InteropLog.ScriptThrewWhileCalling(js.Logger, ex, "dispose", path, js.RuntimeId);
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        _isDisposed = true;

        return _attachesUnderWay == 0 ? _module.DisposeAsync() : ValueTask.CompletedTask;
    }
}
