namespace Forma.Framework.Suggestions.Tests;

using Xunit;

public sealed class SuggestionTests
{
    public sealed class Construction
    {
        [Fact]
        public void Should_keep_the_text_and_label_exactly_as_given()
        {
            // Act
            var suggestion = new Suggestion(" @ana ", " Ana ");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(" @ana ", suggestion.Text),
                () => Assert.Equal(" Ana ", suggestion.Label));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Should_refuse_an_empty_text(string? text)
        {
            // Act
            var exception = Assert.ThrowsAny<ArgumentException>(() => new Suggestion(text!, "Ana"));

            // Assert
            Assert.Equal("Text", exception.ParamName);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Should_refuse_an_empty_label(string? label)
        {
            // Act
            var exception = Assert.ThrowsAny<ArgumentException>(() => new Suggestion("@ana", label!));

            // Assert
            Assert.Equal("Label", exception.ParamName);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(" Members ")]
        public void Should_keep_the_group_as_given(string? group)
        {
            // Act
            var suggestion = new Suggestion("@ana", "Ana") { Group = group };

            // Assert
            Assert.Equal(group, suggestion.Group);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Should_refuse_an_empty_group(string group)
        {
            // Act
            var exception = Assert.Throws<ArgumentException>(() => new Suggestion("@ana", "Ana") { Group = group });

            // Assert
            Assert.Equal("Group", exception.ParamName);
        }
    }
}
