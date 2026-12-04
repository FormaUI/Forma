namespace Forma.Blazor.Components.Composer;

using Forma.Framework.Composer.Plugins;
using Forma.Framework.Input;

/// <summary>Checks a composer's shortcut against the host's input policy.</summary>
internal static class ComposerKeyBindingExtensions
{
    /// <summary>Whether one of the host's preemptive routes claims the binding's keys, so a press of them never reaches the composer.</summary>
    public static bool IsClaimedBy(this ComposerKeyBinding binding, InputRouterOptions options)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(options);

        return options.IsShortcutPreempted(binding.AriaKeyShortcuts);
    }
}
