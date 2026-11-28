namespace Forma.Blazor.Browser.WebView;

using Forma.Framework.Themes;

/// <summary>The check host's theme store, holding the choice a check starts the application in, written <c>theme scheme</c>, and each choice the application keeps after it.</summary>
/// <param name="stored">The choice the store holds as the application starts, its theme and its scheme preference separated by a space.</param>
internal sealed class ProbeThemeStore(string stored) : IThemePreferenceStore
{
    private ThemePreference? _preference = Parse(stored);

    /// <inheritdoc />
    public ValueTask<ThemePreference?> ReadAsync(CancellationToken cancellationToken)
        => ValueTask.FromResult(_preference);

    /// <inheritdoc />
    public ValueTask WriteAsync(ThemePreference preference, CancellationToken cancellationToken)
    {
        _preference = preference;

        return ValueTask.CompletedTask;
    }

    private static ThemePreference Parse(string stored)
    {
        var parts = stored.Split(' ');

        return ThemeAttributes.TryParseScheme(parts[1], out var scheme)
            ? new ThemePreference(new ThemeChoice(parts[0], scheme), 1)
            : throw new InvalidOperationException($"The stored theme '{stored}' names no scheme preference.");
    }
}
