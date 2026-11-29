namespace Forma.Framework.State.WebView;

/// <summary>One shared state value synchronized across an application's web views: its changes accepted one at a time, each numbered in the synchronizer's sequence, and each value accepted followed by every web view taking part, in the order the changes were accepted.</summary>
/// <typeparam name="TValue">The setting's value.</typeparam>
/// <param name="readAccepted">Reads the value the application holds, which a web view joining starts from.</param>
public sealed class ApplicationStateSynchronizer<TValue>(Func<TValue> readAccepted)
    where TValue : class
{
    private readonly Lock _lock = new();
    private readonly List<WebViewStateFollower<TValue>> _followers = [];
    private int _number;

    /// <summary>The identity of the synchronizer's sequence, within which a change's number is meaningful, which each switch's version carries beside its number.</summary>
    public string SequenceKey { get; } = $"application-{Guid.CreateVersion7()}";

    /// <summary>Accepts the application's next switch: <paramref name="accept"/> runs with the switch's number, one switch at a time, and every web view taking part follows the value it leaves.</summary>
    /// <typeparam name="TResult">What the switch returns.</typeparam>
    /// <param name="accept">Applies the switch numbered as it's handed, returning what the switch returns and the value every web view follows, or none where the switch changed nothing they draw.</param>
    /// <returns>What <paramref name="accept"/> returned.</returns>
    public TResult Accept<TResult>(Func<int, (TResult Result, TValue? Followed)> accept)
    {
        ArgumentNullException.ThrowIfNull(accept);

        lock (_lock)
        {
            var (result, followed) = accept(++_number);

            if (followed is not null)
            {
                foreach (var follower in _followers.ToArray())
                {
                    follower.Follow(followed);
                }
            }

            return result;
        }
    }

    /// <summary>Has <paramref name="follower"/> follow every value accepted from now on, its web view's UI thread taking the value the application holds at once.</summary>
    /// <param name="follower">The web view's follower.</param>
    /// <returns>The value the application holds, which the web view's document starts from.</returns>
    internal TValue Register(WebViewStateFollower<TValue> follower)
    {
        lock (_lock)
        {
            _followers.Add(follower);
            var accepted = readAccepted();
            follower.Take(accepted);

            return accepted;
        }
    }

    /// <summary>Releases <paramref name="follower"/>, leaving the setting to the application.</summary>
    /// <param name="follower">The web view's follower.</param>
    internal void Release(WebViewStateFollower<TValue> follower)
    {
        lock (_lock)
        {
            _followers.Remove(follower);
        }
    }
}
