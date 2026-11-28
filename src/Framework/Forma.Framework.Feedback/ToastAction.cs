namespace Forma.Framework.Feedback;

/// <summary>The action a toast offers beside its message: its label, and the address it goes to or the action it runs.</summary>
/// <param name="Label">The action's label, the text of the button the toast draws for it.</param>
/// <remarks>An action goes to its <see cref="Url"/> or runs its <see cref="Run"/>, exactly one of the two.</remarks>
public sealed record ToastAction(string Label)
{
    /// <summary>The address the action goes to.</summary>
    public Uri? Url { get; init; }

    /// <summary>The callback the action runs.</summary>
    public Func<Task>? Run { get; init; }
}
