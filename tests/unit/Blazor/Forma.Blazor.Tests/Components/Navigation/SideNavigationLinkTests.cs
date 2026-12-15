namespace Forma.Blazor.Tests.Components.Navigation;

using Forma.Blazor.Components.Navigation;

using Microsoft.AspNetCore.Components.Routing;

using Xunit;

public sealed class SideNavigationLinkTests
{
    public sealed class Creation
    {
        [Fact]
        public void Should_take_its_title_and_address_and_match_the_pages_beneath_its_address()
        {
            // Act
            var link = new SideNavigationLink("Members", "settings/members");

            // Assert
            Assert.Equal("Members", link.Title);
            Assert.Equal("settings/members", link.Url);
            Assert.Equal(NavLinkMatch.Prefix, link.Match);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void Should_refuse_a_link_with_no_title(string title)
        {
            // Act
            var exception = Record.Exception(() => new SideNavigationLink(title, "settings/members"));

            // Assert
            Assert.IsType<ArgumentException>(exception);
        }

        [Fact]
        public void Should_refuse_a_link_with_no_address()
        {
            // Act
            var exception = Record.Exception(() => new SideNavigationLink("Members", null!));

            // Assert
            Assert.IsType<ArgumentNullException>(exception);
        }
    }

    public sealed class Counts
    {
        [Fact]
        public void Should_take_a_count_of_none()
        {
            // Act
            var link = new SideNavigationLink("Failures", "monitoring/failures") { Count = 0 };

            // Assert
            Assert.Equal(0, link.Count);
        }

        [Fact]
        public void Should_refuse_a_negative_count()
        {
            // Act
            var exception = Record.Exception(() => new SideNavigationLink("Failures", "monitoring/failures") { Count = -1 });

            // Assert
            Assert.IsType<ArgumentOutOfRangeException>(exception);
        }
    }
}
