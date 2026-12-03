namespace Forma.Tests.Blazor;

using Bunit;

using Microsoft.JSInterop.Infrastructure;

/// <summary>A bUnit invocation handler that holds every call to <c>identifier</c> until the test answers them, then answers each later call at once.</summary>
/// <remarks>
/// The calls wait on a plain <see cref="TaskCompletionSource{TResult}"/> of the handler's own, so each caller's continuation runs inline where
/// <see cref="SetResult"/> answers it, and the calls wait however long the test takes. A handler bUnit sets up keeps its calls apart and fails
/// each one it holds unanswered with <c>JSRuntimeInvocationNotSetException</c> once <see cref="BunitContext.DefaultWaitTimeout"/> has passed.
/// </remarks>
/// <typeparam name="TResult">The type the calls answer.</typeparam>
/// <param name="identifier">The function the handler answers.</param>
public class HeldCallHandler<TResult>(string identifier)
    : JSRuntimeInvocationHandlerBase<TResult>(invocation => invocation.Identifier == identifier, isCatchAllHandler: false)
{
    private readonly TaskCompletionSource<TResult> _answer = new();

    private readonly List<JSRuntimeInvocation> _heldCalls = [];

    /// <summary>The calls made so far, in order.</summary>
    public IReadOnlyList<JSRuntimeInvocation> HeldCalls
        => [.. _heldCalls];

    /// <summary>Answers every call held with <paramref name="result"/>, and every later call.</summary>
    /// <param name="result">The answer.</param>
    public void SetResult(TResult result)
        => _answer.SetResult(result);

    /// <inheritdoc />
    protected override Task<TResult> HandleAsync(JSRuntimeInvocation invocation)
    {
        _heldCalls.Add(invocation);

        return _answer.Task;
    }
}

/// <summary>A bUnit invocation handler that holds every call to <c>identifier</c> answering nothing until the test answers them, then answers each later call at once.</summary>
/// <param name="identifier">The function the handler answers.</param>
public sealed class HeldVoidCallHandler(string identifier)
    : HeldCallHandler<IJSVoidResult>(identifier)
{
    /// <inheritdoc />
    public override bool IsVoidResultHandler
        => true;

    /// <summary>Answers every call held, and every later call.</summary>
    public void SetVoidResult()
        => SetResult(null!);
}
