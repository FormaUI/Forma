namespace Forma.Framework.Input;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Input.Keyboard;

/// <summary>Application-wide input policy: the ambient defaults a scope inherits, the host's own routes, and the bindings it remaps by action.</summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed record InputRouterOptions
{
    /// <summary>Escape and an outside press both dismiss, a close request does what Escape does, the host answers no route, and every action keeps its default bindings.</summary>
    public static InputRouterOptions Default { get; } = new();

    /// <summary>What a scope does with Escape by default.</summary>
    public DismissBehavior Escape { get; init; } = DismissBehavior.Dismiss;

    /// <summary>What a scope does with a platform close request by default; <see langword="null"/> makes it do what Escape does.</summary>
    public DismissBehavior? CloseRequest { get; init; }

    /// <summary>How a scope responds when pressed away from by default.</summary>
    public PressAwayBehavior PressAway { get; init; } = PressAwayBehavior.Dismiss;

    /// <summary>The routes the host answers through its <see cref="IInputActionHandler"/> once every component scope has declined.</summary>
    public IReadOnlyList<InputRoute> Routes { get; init; } = [];

    /// <summary>The routes the host answers through its <see cref="IInputActionHandler"/> ahead of every component scope, native control, and boundary.</summary>
    public IReadOnlyList<InputRoute> PreemptiveRoutes { get; init; } = [];

    /// <summary>The bindings the host changes, keyed by action.</summary>
    public IReadOnlyDictionary<string, InputBindingOverride> Bindings { get; init; } = new Dictionary<string, InputBindingOverride>();

    /// <summary>Whether one of the host's <see cref="PreemptiveRoutes"/> takes <paramref name="shortcut"/>, written in <c>aria-keyshortcuts</c> notation, before any component.</summary>
    /// <param name="shortcut">One shortcut, its keys apart by a plus, Control or Meta naming the platform's shortcut key.</param>
    /// <remarks>
    /// A preemptive key binding is read as the router matches it: Control and Alt count only where stated, a Shift left unstated matches
    /// either way, and a release binding or one requiring Meta takes nothing.
    /// </remarks>
    public bool IsShortcutPreempted(string shortcut)
    {
        ArgumentNullException.ThrowIfNull(shortcut);

        var keys = shortcut.Split('+', StringSplitOptions.RemoveEmptyEntries);

        if (keys.Length == 0)
        {
            return false;
        }

        var key = keys[^1];
        var isShortcutKey = keys.Contains("Control") || keys.Contains("Meta");
        var isAlt = keys.Contains("Alt");
        var isShift = keys.Contains("Shift");

        return PreemptiveRoutes
            .SelectMany(route => route.Bindings)
            .OfType<KeyBinding>()
            .Any(host => !host.MatchesRelease
                && string.Equals(host.Key, key, StringComparison.OrdinalIgnoreCase)
                && host.Modifiers.Meta is not true
                && (host.Modifiers.Primary || host.Modifiers.Control is true) == isShortcutKey
                && (host.Modifiers.Alt ?? false) == isAlt
                && (host.Modifiers.Shift ?? isShift) == isShift);
    }
}
