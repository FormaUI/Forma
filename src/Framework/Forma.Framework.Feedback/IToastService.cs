namespace Forma.Framework.Feedback;

using Forma.Framework.Events;


/// <summary>Manages the transient toast notifications shown to the user.</summary>
public interface IToastService : INotifyStateChanged
{
    /// <summary>The currently visible toasts.</summary>
    IReadOnlyList<ToastMessage> Toasts { get; }

    /// <summary>Removes the toast with the given identifier.</summary>
    Task RemoveAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Adds a toast with the given message, severity, lifetime and action.</summary>
    /// <remarks>A toast with an action stays until it is dismissed or its action is used, so it takes no duration.</remarks>
    Task ShowAsync(
        string message,
        ToastType type = ToastType.Success,
        TimeSpan? duration = null,
        ToastAction? action = null,
        CancellationToken cancellationToken = default);
}
