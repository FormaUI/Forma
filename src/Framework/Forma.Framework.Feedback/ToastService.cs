namespace Forma.Framework.Feedback;

using Forma.Framework.Events;


/// <summary>The in-memory <see cref="IToastService"/>.</summary>
public sealed class ToastService : IToastService
{
    private readonly StateNotifier _notifier = new();
    private readonly List<ToastMessage> _toasts = [];

    /// <inheritdoc />
    public IReadOnlyList<ToastMessage> Toasts
        => _toasts;

    /// <inheritdoc />
    public async Task RemoveAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        _toasts.RemoveAll(t => t.Id == id);
        await _notifier.NotifyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ShowAsync(
        string message,
        ToastType type = ToastType.Success,
        TimeSpan? duration = null,
        ToastAction? action = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (duration is { } requested)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(requested, TimeSpan.Zero, nameof(duration));
        }

        if (action is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(action.Label, nameof(action));

            if ((action.Url is null) == (action.Run is null))
            {
                throw new ArgumentException($"The action '{action.Label}' must have exactly one of {nameof(ToastAction.Url)} and {nameof(ToastAction.Run)}.", nameof(action));
            }

            if (duration is not null)
            {
                throw new ArgumentException($"A toast with an action stays until it is dismissed or its action is used, so it takes no {nameof(duration)}.", nameof(duration));
            }
        }

        var toast = new ToastMessage
        {
            Id = Guid.NewGuid().ToString("N"),
            Message = message,
            Type = type,
            Action = action,
            Duration = action is null ? duration ?? TimeSpan.FromSeconds(3) : null,
        };

        _toasts.Add(toast);
        await _notifier.NotifyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Subscribe(Func<Task> callback)
        => _notifier.Subscribe(callback);

    /// <inheritdoc />
    public void Unsubscribe(Func<Task> callback)
        => _notifier.Unsubscribe(callback);
}
