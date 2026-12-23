namespace Forma.Framework.Suggestions.Tests;

using Xunit;

public sealed class SuggestionMatchesTests
{
    public sealed class TotalCount
    {
        [Theory]
        [InlineData(null)]
        [InlineData(2)]
        [InlineData(40)]
        public void Should_take_a_total_count_of_at_least_the_suggestions_found(int? totalCount)
        {
            // Act
            var matches = new SuggestionMatches([new Suggestion("@ana", "Ana"), new Suggestion("@anat", "Anat")]) { TotalCount = totalCount };

            // Assert
            Assert.Equal(totalCount, matches.TotalCount);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(1)]
        public void Should_refuse_a_total_count_below_the_suggestions_found(int totalCount)
        {
            // Act
            var exception = Assert.Throws<ArgumentOutOfRangeException>(
                () => new SuggestionMatches([new Suggestion("@ana", "Ana"), new Suggestion("@anat", "Anat")]) { TotalCount = totalCount });

            // Assert
            Assert.Equal("TotalCount", exception.ParamName);
        }
    }

    public sealed class Construction
    {
        [Fact]
        public void Should_refuse_null_suggestions()
        {
            // Act
            var exception = Assert.Throws<ArgumentNullException>(() => new SuggestionMatches(null!));

            // Assert
            Assert.Equal("Suggestions", exception.ParamName);
        }
    }
}
