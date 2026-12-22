namespace Forma.Blazor.Browser.Components.Checks.Authorization;

using System.Collections.Concurrent;

/// <summary>The gates the gated policy waits on for a page rendered statically, one for each token a page's address names, which a request to the host opens, since nothing on such a page can.</summary>
public sealed class AuthorizationGates
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource> _gates = new(StringComparer.Ordinal);

    /// <summary>Completes once the gate of <paramref name="token"/> is open.</summary>
    /// <param name="token">The token the page's address names.</param>
    /// <returns>The wait.</returns>
    public Task WaitAsync(string token)
        => GetGate(token).Task;

    /// <summary>Opens the gate of <paramref name="token"/>, letting every check waiting on it complete.</summary>
    /// <param name="token">The token the page's address names.</param>
    public void Open(string token)
        => GetGate(token).TrySetResult();

    private TaskCompletionSource GetGate(string token)
        => _gates.GetOrAdd(token, static _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
}
