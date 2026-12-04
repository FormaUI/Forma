namespace Forma.Framework.Input.Keyboard;

/// <summary>Shortcuts written in <c>aria-keyshortcuts</c> notation, as the input router names the keys an action is bound to, written for the reader as a tooltip writes them.</summary>
public static class AriaKeyShortcuts
{
    /// <summary>The keys of each shortcut <paramref name="ariaKeyShortcuts"/> names, in the order a tooltip writes them, Control written as Ctrl, such as Ctrl, Shift and Z.</summary>
    /// <param name="ariaKeyShortcuts">The shortcuts, one apart from the next by a space, each key of one apart from the next by a plus.</param>
    /// <returns>The keys of each shortcut, none for a text that names no shortcut.</returns>
    public static IReadOnlyList<IReadOnlyList<string>> GetDisplayKeys(string ariaKeyShortcuts)
    {
        ArgumentNullException.ThrowIfNull(ariaKeyShortcuts);

        return [.. ariaKeyShortcuts
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(shortcut => (IReadOnlyList<string>)[.. shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries).Select(key => key == "Control" ? "Ctrl" : key)])];
    }

    /// <summary>Formats the shortcuts <paramref name="ariaKeyShortcuts"/> names as a tooltip writes them, such as Ctrl+Shift+Z, one apart from the next by a comma.</summary>
    /// <param name="ariaKeyShortcuts">The shortcuts, one apart from the next by a space, each key of one apart from the next by a plus.</param>
    /// <returns>The shortcuts' text, or <see langword="null"/> for a text that names no shortcut.</returns>
    public static string? FormatShortcuts(string ariaKeyShortcuts)
    {
        var shortcuts = GetDisplayKeys(ariaKeyShortcuts);

        return shortcuts.Count == 0 ? null : string.Join(", ", shortcuts.Select(keys => string.Join('+', keys)));
    }
}
