namespace Forma.Framework.Explorer.Actions;

/// <summary>A pending explorer action that collects a name.</summary>
public abstract class ExplorerPendingNamedAction : ExplorerPendingAction
{
    /// <summary>The longest name the action confirms, in UTF-16 code units, which the file systems allowing the longest names take.</summary>
    public const int MaxNameLength = 255;

    /// <summary>The current draft name.</summary>
    public abstract string Name { get; protected internal set; }

    /// <summary>Whether the draft name, trimmed, is longer than <see cref="MaxNameLength"/>, which the action doesn't confirm.</summary>
    public bool IsNameTooLong
        => Name.Trim().Length > MaxNameLength;
}
