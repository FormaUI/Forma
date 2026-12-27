namespace Forma.Blazor.Browser.Components.Checks.Probes;

/// <summary>What a command form probe's page and its components did in the render of one request, in the order they did it.</summary>
public sealed class CommandFormProbeLog
{
    private readonly List<string> _entries = [];

    /// <summary>What was done, in order.</summary>
    public IReadOnlyList<string> Entries
        => _entries;

    /// <summary>Adds what was just done.</summary>
    public void Add(string entry)
        => _entries.Add(entry);
}
