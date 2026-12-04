namespace Forma.Tests.Blazor;

using Bunit;

using Microsoft.AspNetCore.Components;

/// <summary>Releases the completion a rendered component awaits, on the renderer or off it, returning once the component has acted on it.</summary>
public static class RenderedComponentExtensions
{
    /// <summary>Runs a release on the renderer, such as completing a gate a fake holds, and returns once the component has acted on it.</summary>
    /// <remarks>The release runs on the renderer, and a second turn there follows it. A plain <see cref="TaskCompletionSource"/> runs the component's continuation inline where the release completes it; one created to run its continuations asynchronously, as bUnit's held script answers are, queues the continuation on the renderer, where the second turn runs after it.</remarks>
    /// <typeparam name="TComponent">The rendered component's type.</typeparam>
    /// <param name="cut">The rendered component.</param>
    /// <param name="release">The action that lets the component continue.</param>
    public static async Task ReleaseAsync<TComponent>(this IRenderedComponent<TComponent> cut, Action release)
        where TComponent : IComponent
    {
        ArgumentNullException.ThrowIfNull(cut);
        ArgumentNullException.ThrowIfNull(release);

        await cut.InvokeAsync(release).ConfigureAwait(false);
        await cut.InvokeAsync(static () => { }).ConfigureAwait(false);
    }

    /// <summary>Runs a release off the renderer, such as completing a gate a fake holds whose answer reaches the component through a library resuming off the renderer, and returns once the component has acted on it.</summary>
    /// <remarks>The release runs on a thread-pool thread, where a plain <see cref="TaskCompletionSource"/> runs the library's continuation inline, so the component's continuation is queued on the renderer by the time the release returns, and a turn there follows it. A release on the renderer would queue the library's continuation, awaited with <c>ConfigureAwait(false)</c>, to the thread pool instead, where nothing the renderer runs can wait for it.</remarks>
    /// <typeparam name="TComponent">The rendered component's type.</typeparam>
    /// <param name="cut">The rendered component.</param>
    /// <param name="release">The action that lets the component continue.</param>
    public static async Task ReleaseOffRendererAsync<TComponent>(this IRenderedComponent<TComponent> cut, Action release)
        where TComponent : IComponent
    {
        ArgumentNullException.ThrowIfNull(cut);
        ArgumentNullException.ThrowIfNull(release);

        await Task.Run(release).ConfigureAwait(false);
        await cut.InvokeAsync(static () => { }).ConfigureAwait(false);
    }
}
