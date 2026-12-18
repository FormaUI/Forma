namespace Forma.Blazor.BUnit.Tests.Support;

using Forma.Framework.Media;

/// <summary>A player provider that holds its answer for each address until a test gives it one.</summary>
public sealed class HeldPlayerProvider : IPlayerProvider
{
    private readonly Dictionary<string, TaskCompletionSource<PlayerFrame?>> _holds = [];

    /// <summary>How many lookups the provider was asked for, whatever their address.</summary>
    public int Requests { get; private set; }

    /// <summary>Answers the address <paramref name="source"/> with a frame, whether the provider was asked for it yet or not.</summary>
    public void Release(string source, PlayerFrame frame)
        => GetHold(source).TrySetResult(frame);

    /// <inheritdoc />
    public ValueTask<PlayerFrame?> GetPlayerFrameAsync(string source, PlayerOptions options, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        Requests++;

        return new(GetHold(source).Task);
    }

    private TaskCompletionSource<PlayerFrame?> GetHold(string source)
    {
        if (!_holds.TryGetValue(source, out var hold))
        {
            hold = new TaskCompletionSource<PlayerFrame?>();
            _holds[source] = hold;
        }

        return hold;
    }
}
