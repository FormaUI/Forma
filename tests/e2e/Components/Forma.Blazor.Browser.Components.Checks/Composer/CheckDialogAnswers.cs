namespace Forma.Blazor.Browser.Components.Checks.Composer;

/// <summary>The answers the check dialog's body gave, which the page it stands in counts.</summary>
public sealed class CheckDialogAnswers
{
    /// <summary>How many answers the body gave.</summary>
    public int Count { get; private set; }

    /// <summary>Raised as the body gives an answer.</summary>
    public event Action? Answered;

    /// <summary>Counts an answer the body gave.</summary>
    public void Record()
    {
        Count++;
        Answered?.Invoke();
    }
}
