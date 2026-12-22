namespace Forma.Blazor.Browser.Components.Checks.Authorization;

/// <summary>Counts the instances of the authorize route view check's layout a user scope has made.</summary>
public sealed class LayoutInstances
{
    /// <summary>How many instances have been made.</summary>
    public int Count { get; private set; }

    /// <summary>Counts one more instance.</summary>
    /// <returns>The instance's ordinal, from one.</returns>
    public int Add()
        => ++Count;
}
