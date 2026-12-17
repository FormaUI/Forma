namespace Forma.Framework.Themes.Tests;

using Xunit;

public sealed class ThemePreferenceTests
{
    private static readonly ThemeChoice Harbor = new("harbor", ColorSchemePreference.Dark);

    [Fact]
    public void Should_take_the_highest_revision_a_browser_s_script_holds_exactly()
    {
        // Act
        var preference = new ThemePreference(Harbor, 9_007_199_254_740_991);

        // Assert
        Assert.Equal(9_007_199_254_740_991, preference.Revision);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(9_007_199_254_740_992)]
    [InlineData(long.MaxValue)]
    public void Should_reject_a_revision_below_zero_or_past_the_highest(long revision)
    {
        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new ThemePreference(Harbor, revision));
    }
}
