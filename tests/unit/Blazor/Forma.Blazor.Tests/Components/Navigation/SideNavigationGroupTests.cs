namespace Forma.Blazor.Tests.Components.Navigation;

using Forma.Blazor.Components.Navigation;

using Xunit;

public sealed class SideNavigationGroupTests
{
    public sealed class Creation
    {
        [Fact]
        public void Should_take_its_links_in_order_under_no_title()
        {
            // Arrange
            SideNavigationLink[] links = [new("General", "settings/general"), new("Members", "settings/members")];

            // Act
            var group = new SideNavigationGroup(links);

            // Assert
            Assert.Equal(["General", "Members"], group.Links.Select(link => link.Title));
            Assert.Null(group.Title);
        }

        [Fact]
        public void Should_take_a_title()
        {
            // Act
            var group = new SideNavigationGroup([new("General", "settings/general")]) { Title = "Workspace" };

            // Assert
            Assert.Equal("Workspace", group.Title);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        public void Should_refuse_a_title_with_nothing_to_read(string title)
        {
            // Act
            var exception = Record.Exception(() => new SideNavigationGroup([new("General", "settings/general")]) { Title = title });

            // Assert
            Assert.IsType<ArgumentException>(exception);
        }

        [Fact]
        public void Should_refuse_a_missing_list_of_links()
        {
            // Act
            var exception = Record.Exception(() => new SideNavigationGroup(null!));

            // Assert
            Assert.IsType<ArgumentNullException>(exception);
        }
    }
}
