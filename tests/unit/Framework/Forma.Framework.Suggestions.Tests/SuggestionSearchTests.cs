namespace Forma.Framework.Suggestions.Tests;

using Xunit;

public sealed class SuggestionSearchTests
{
    public sealed class Construction
    {
        [Fact]
        public void Should_keep_the_trigger_and_text_exactly_as_given()
        {
            // Act
            var search = new SuggestionSearch("@", " an ");

            // Assert
            Assert.Multiple(
                () => Assert.Equal("@", search.Trigger),
                () => Assert.Equal(" an ", search.Text));
        }

        [Fact]
        public void Should_refuse_a_null_trigger()
        {
            // Act
            var exception = Assert.Throws<ArgumentNullException>(() => new SuggestionSearch(null!, "an"));

            // Assert
            Assert.Equal("Trigger", exception.ParamName);
        }

        [Fact]
        public void Should_refuse_a_null_text()
        {
            // Act
            var exception = Assert.Throws<ArgumentNullException>(() => new SuggestionSearch("@", null!));

            // Assert
            Assert.Equal("Text", exception.ParamName);
        }
    }
}
