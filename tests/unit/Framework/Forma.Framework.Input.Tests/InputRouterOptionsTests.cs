namespace Forma.Framework.Input.Tests;

using Forma.Framework.Input.Keyboard;

using Xunit;

public sealed class InputRouterOptionsTests
{
    public sealed class Preemption
    {
        private static readonly InputRouterOptions Options = new()
        {
            PreemptiveRoutes =
            [
                new InputRoute("app.palette", KeyBinding.Shortcut("k")),
                new InputRoute("app.help", new KeyBinding("F1") { Modifiers = new ModifierRequirement { Alt = true } }),
                new InputRoute("app.release", new KeyBinding("F2") { MatchesRelease = true }),
                new InputRoute("app.close", new KeyBinding("F4") { Modifiers = new ModifierRequirement { Control = true } }),
            ],
            Routes = [new InputRoute("app.search", new KeyBinding("F3"))],
        };

        [Theory]
        [InlineData("Control+K")]
        [InlineData("Meta+k")]
        [InlineData("Alt+F1")]
        [InlineData("Control+F4")]
        [InlineData("Control+Shift+F4")]
        public void Should_take_a_shortcut_a_preemptive_key_binding_matches(string shortcut)
        {
            // Act
            var isPreempted = Options.IsShortcutPreempted(shortcut);

            // Assert
            Assert.True(isPreempted);
        }

        [Theory]
        [InlineData("K")]
        [InlineData("Control+Alt+K")]
        [InlineData("Control+Shift+K")]
        [InlineData("F1")]
        [InlineData("F2")]
        [InlineData("F3")]
        [InlineData("")]
        public void Should_leave_a_shortcut_no_preemptive_key_binding_matches(string shortcut)
        {
            // Act
            var isPreempted = Options.IsShortcutPreempted(shortcut);

            // Assert
            Assert.False(isPreempted);
        }
    }
}
