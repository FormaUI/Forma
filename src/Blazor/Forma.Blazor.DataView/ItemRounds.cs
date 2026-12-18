namespace Forma.Blazor.Components.DataView;

/// <summary>The rounds a data view draws its items again in: the component each item is drawn through, by the item's key, and the components waiting for a round.</summary>
/// <remarks>
/// A round is one render, in which up to <see cref="RoundSize"/> items draw again. An item that has to draw again joins the round being
/// drawn while it has room and otherwise waits for a later one; the items the data view tells to draw again wait in the order it gives,
/// ahead of those waiting already, so the change made last lands first.
/// A round ends as the render it drew in lands, which the round host's render in every round tells the rounds of, and the next one starts
/// a moment after it on the data view's clock, which gives the browser its turn, so the page answers input between rounds however many
/// items have to draw again; a round whose render has yet to land by then, as a circuit's waits on the browser's answer, ends there. An
/// item waiting is drawn in its round by what it holds then, so the last change to it is the one that lands, and one already drawn as it
/// holds is passed over.
/// </remarks>
/// <param name="clock">The data view's clock, which the wait between rounds runs on.</param>
/// <param name="isInteractive">Whether the data view renders interactively, where a later render can draw what waits; a static render draws everything at once.</param>
internal sealed class ItemRounds(TimeProvider clock, bool isInteractive)
{
    /// <summary>How many items draw again in one round.</summary>
    /// <remarks>Each round costs the browser a frame over the whole of a view drawn in full, so the size weighs how long the whole change takes against how long each round holds the page.</remarks>
    public const int RoundSize = 250;

    // The wait between rounds, which yields to the browser; its length is the least the clock can wait.
    private static readonly TimeSpan RoundInterval = TimeSpan.FromMilliseconds(1);

    private readonly Dictionary<object, List<IDataViewItem>> _itemsByKey = [];
    private readonly LinkedList<IDataViewItem> _waitingItems = new();
    private readonly Dictionary<IDataViewItem, LinkedListNode<IDataViewItem>> _waitingNodes = [];
    private FormaDataViewRoundHost? _host;
    private int _drawnCount;
    private bool _isRoundOpen;
    private bool _isNextRoundAwaited;

    /// <summary>The keys of the items a component draws.</summary>
    public IEnumerable<object> ItemKeys
        => _itemsByKey.Keys;

    /// <summary>Whether a component draws the item <paramref name="key"/> names.</summary>
    /// <param name="key">The item's key.</param>
    public bool IsDrawn(object key)
        => _itemsByKey.ContainsKey(key);

    /// <summary>Takes the host whose render each round draws in.</summary>
    /// <param name="host">The round host.</param>
    public void Attach(FormaDataViewRoundHost host)
        => _host = host;

    /// <summary>Lets go of the round host, as the data view goes.</summary>
    /// <param name="host">The round host.</param>
    public void Detach(FormaDataViewRoundHost host)
    {
        if (ReferenceEquals(_host, host))
        {
            _host = null;
        }
    }

    /// <summary>Registers the component drawing an item.</summary>
    /// <param name="item">The component.</param>
    public void Register(IDataViewItem item)
    {
        if (!_itemsByKey.TryGetValue(item.ItemKey, out var items))
        {
            _itemsByKey[item.ItemKey] = items = [];
        }

        if (!items.Contains(item))
        {
            items.Add(item);
        }
    }

    /// <summary>Lets go of the component drawing an item, which no longer waits for a round.</summary>
    /// <param name="item">The component, under the key it registered with.</param>
    public void Unregister(IDataViewItem item)
    {
        if (_itemsByKey.TryGetValue(item.ItemKey, out var items) && items.Remove(item) && items.Count == 0)
        {
            _itemsByKey.Remove(item.ItemKey);
        }

        StopWaiting(item);
    }

    /// <summary>Has the components drawing the items <paramref name="keys"/> names draw again, in that order and ahead of any that wait
    /// already, drawing a round now where the one under way has room.</summary>
    /// <param name="keys">The keys of the items whose state changed.</param>
    public void Redraw(IEnumerable<object> keys)
    {
        LinkedListNode<IDataViewItem>? lastNode = null;

        foreach (var key in keys)
        {
            if (!_itemsByKey.TryGetValue(key, out var items))
            {
                continue;
            }

            foreach (var item in items)
            {
                StopWaiting(item);
                var node = lastNode is null ? _waitingItems.AddFirst(item) : _waitingItems.AddAfter(lastNode, item);
                _waitingNodes[item] = node;
                lastNode = node;
            }
        }

        if (_waitingItems.Count == 0)
        {
            return;
        }

        if (_drawnCount < RoundSize)
        {
            _host?.Draw();
        }
        else
        {
            AwaitNextRound();
        }
    }

    /// <summary>Whether a component that has to draw again draws in the round being drawn, which it joins; one finding the round full waits for a later round.</summary>
    /// <param name="item">The component.</param>
    public bool TryJoin(IDataViewItem item)
    {
        if (!isInteractive || _host is null)
        {
            return true;
        }

        if (_drawnCount >= RoundSize)
        {
            if (!_waitingNodes.ContainsKey(item))
            {
                _waitingNodes[item] = _waitingItems.AddLast(item);
            }

            AwaitNextRound();

            return false;
        }

        _drawnCount++;
        StopWaiting(item);

        // The host draws in the round too, so the round ends as the render the item draws in lands.
        if (!_isRoundOpen)
        {
            _isRoundOpen = true;
            _host.Draw();
        }

        return true;
    }

    /// <summary>Draws a round: the components waiting draw again, in their order, while the round has room.</summary>
    /// <remarks>The host calls it as it renders, so the components it tells draw in the same render.</remarks>
    public void DrawRound()
    {
        _isRoundOpen = true;

        while (_drawnCount < RoundSize && _waitingItems.First is { } node)
        {
            StopWaiting(node.Value);
            node.Value.Redraw();
        }

        if (_waitingItems.Count > 0)
        {
            AwaitNextRound();
        }
    }

    /// <summary>Ends the round as its render lands.</summary>
    public void EndRound()
    {
        _isRoundOpen = false;
        _drawnCount = 0;
    }

    private void StopWaiting(IDataViewItem item)
    {
        if (_waitingNodes.Remove(item, out var node))
        {
            _waitingItems.Remove(node);
        }
    }

    private void AwaitNextRound()
    {
        if (!_isNextRoundAwaited && _host is { } host)
        {
            _isNextRoundAwaited = true;
            _ = AwaitNextRoundAsync(host);
        }
    }

    // The next round comes a moment after the last whether or not its render has landed, so the rounds keep the clock's pace rather than
    // waiting on the browser's answer to each render, as a circuit's renders would.
    private async Task AwaitNextRoundAsync(FormaDataViewRoundHost host)
    {
        await Task.Delay(RoundInterval, clock);
        _isNextRoundAwaited = false;
        EndRound();
        await host.DrawAsync();
    }
}
