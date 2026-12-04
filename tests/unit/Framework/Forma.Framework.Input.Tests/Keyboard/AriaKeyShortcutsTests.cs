namespace Forma.Framework.Input.Tests.Keyboard;

using Forma.Framework.Input.Keyboard;

using Xunit;

public sealed class AriaKeyShortcutsTests
{
    public sealed class DisplayKeys
    {
        [Fact]
        public void Should_read_each_shortcut_s_keys_as_a_tooltip_writes_them()
        {
            // Act
            var keys = AriaKeyShortcuts.GetDisplayKeys("Control+Shift+Z Meta+Z H");

            // Assert
            Assert.Equal(["Ctrl Shift Z", "Meta Z", "H"], keys.Select(shortcut => string.Join(' ', shortcut)));
        }

        [Fact]
        public void Should_read_no_shortcut_from_a_text_naming_none()
        {
            // Act
            var keys = AriaKeyShortcuts.GetDisplayKeys(" ");

            // Assert
            Assert.Empty(keys);
        }
    }

    public sealed class Format
    {
        [Fact]
        public void Should_write_each_shortcut_as_a_tooltip_writes_it_one_apart_from_the_next_by_a_comma()
        {
            // Act
            var text = AriaKeyShortcuts.FormatShortcuts("Control+B H");

            // Assert
            Assert.Equal("Ctrl+B, H", text);
        }

        [Fact]
        public void Should_write_nothing_for_a_text_naming_no_shortcut()
        {
            // Act
            var text = AriaKeyShortcuts.FormatShortcuts(string.Empty);

            // Assert
            Assert.Null(text);
        }
    }
}
