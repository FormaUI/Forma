namespace Forma.Framework.Feedback;

using Forma.Framework.Events;


/// <summary>The in-memory <see cref="IConfirmDialogService"/>.</summary>
public sealed class ConfirmDialogService : IConfirmDialogService
{
    private readonly StateNotifier _notifier = new();

    /// <inheritdoc />
    public ConfirmDialogRequest? CurrentRequest { get; private set; }

    /// <inheritdoc />
    public async Task<bool> ConfirmAsync(
        string message,
        string confirmText,
        string cancelText,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmText);
        ArgumentException.ThrowIfNullOrWhiteSpace(cancelText);

        CurrentRequest?.Result.TrySetResult(false);

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new ConfirmDialogRequest
        {
            Message = message,
            ConfirmText = confirmText,
            CancelText = cancelText,
            Result = tcs
        };
        CurrentRequest = request;

        try
        {
            await _notifier.NotifyAsync(cancellationToken).ConfigureAwait(false);

            using var registration = cancellationToken.Register(static (state, token) => ((TaskCompletionSource<bool>)state!).TrySetCanceled(token), tcs);

            return await tcs.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ReferenceEquals(CurrentRequest, request))
        {
            // A request its caller gave up is no longer the current one, which its subscribers are told.
            CurrentRequest = null;
            await _notifier.NotifyAsync(CancellationToken.None).ConfigureAwait(false);

            throw;
        }
        finally
        {
            // A later ConfirmAsync may have superseded this request while it was awaited.
            if (ReferenceEquals(CurrentRequest, request))
            {
                CurrentRequest = null;
            }
        }
    }

    /// <inheritdoc />
    public void Subscribe(Func<Task> callback)
        => _notifier.Subscribe(callback);

    /// <inheritdoc />
    public void Unsubscribe(Func<Task> callback)
        => _notifier.Unsubscribe(callback);
}
