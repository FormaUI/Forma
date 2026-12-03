namespace Forma.Framework.Catalog.Tests.Queries;

using Forma.Framework.Catalog.Queries;
using Forma.Framework.Resources;

using Xunit;

public sealed class CatalogResourceFilterTests
{
    [Fact]
    public void Should_read_nothing_from_a_blank_pattern()
    {
        // Assert
        Assert.Multiple(
            () => Assert.Null(CatalogResourceFilter.Parse(null)),
            () => Assert.Null(CatalogResourceFilter.Parse(string.Empty)),
            () => Assert.Null(CatalogResourceFilter.Parse("   ")));
    }

    [Fact]
    public void Should_refuse_a_pattern_naming_neither_globs_nor_content_types()
    {
        // Assert
        Assert.Throws<ArgumentException>(() => CatalogResourceFilter.Parse("*.jpg"));
    }

    [Fact]
    public void Should_keep_the_pattern_as_written()
    {
        // Act
        var filter = CatalogResourceFilter.Parse("globs:*.jpg;*.pdf");

        // Assert
        Assert.Equal("globs:*.jpg;*.pdf", filter!.Pattern);
    }

    [Theory]
    [InlineData("photo.jpg", true)]
    [InlineData("report.pdf", true)]
    [InlineData("clip.mp4", false)]
    public void Should_accept_by_glob(string name, bool accepted)
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("globs:*.jpg;*.pdf");

        // Assert
        Assert.Equal(accepted, filter!.Accepts(name, contentType: null));
    }

    [Theory]
    [InlineData("image/png", true)]
    [InlineData("video/mp4", true)]
    [InlineData("audio/mpeg", false)]
    public void Should_accept_by_content_type(string contentType, bool accepted)
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("contentType:image;video");

        // Assert
        Assert.Equal(accepted, filter!.Accepts("anything", contentType));
    }

    [Fact]
    public void Should_fall_back_to_the_kind_a_resource_type_stands_for()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("contentType:image");
        var image = new ImageResourceInfo("/media/poster.svg") { Name = "poster.svg" };

        // Assert
        Assert.True(filter!.Accepts(image));
    }

    [Fact]
    public void Should_refuse_a_resource_whose_kind_is_not_named()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("contentType:image");
        var video = new VideoResourceInfo("/media/clip.mp4") { Name = "clip.mp4" };

        // Assert
        Assert.False(filter!.Accepts(video));
    }

    [Fact]
    public void Should_match_a_glob_against_a_resource_name()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("globs:*.svg");
        var image = new ImageResourceInfo("/media/poster.svg") { Name = "poster.svg" };
        var clip = new VideoResourceInfo("/media/clip.mp4") { Name = "clip.mp4" };

        // Assert
        Assert.Multiple(
            () => Assert.True(filter!.Accepts(image)),
            () => Assert.False(filter!.Accepts(clip)));
    }

    private static readonly string[] FolderPatterns = ["contentType:image;folder", "contentType:image", "globs:*", "globs:*.svg"];

    [Fact]
    public void Should_accept_a_folder_only_where_the_content_types_name_folders()
    {
        // Arrange
        var folder = new FolderResourceInfo("/media/covers") { Name = "covers.svg" };

        // Act
        var accepted = FolderPatterns
            .Select(pattern => CatalogResourceFilter.Parse(pattern)!)
            .Select(filter => (filter.AcceptsFolders, Folder: filter.Accepts(folder)));

        // Assert - a glob names files, whatever a folder is called
        Assert.Equal([(true, true), (false, false), (false, false), (false, false)], accepted);
    }

    [Fact]
    public void Should_accept_folders_where_the_filter_names_nothing()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("contentType:");

        // Assert
        Assert.Multiple(
            () => Assert.True(filter!.AcceptsFolders),
            () => Assert.True(filter!.Accepts(new FolderResourceInfo("/media/covers") { Name = "Covers" })));
    }

    [Fact]
    public void Should_accept_every_file_and_no_folder_for_a_glob_naming_any_name()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("globs:*");

        // Assert
        Assert.Multiple(
            () => Assert.True(filter!.Accepts(new FileResourceInfo("/media/notes") { Name = "notes" })),
            () => Assert.True(filter!.Accepts(new VideoResourceInfo("/media/clip.mp4") { Name = "clip.mp4" })),
            () => Assert.False(filter!.Accepts(new FolderResourceInfo("/media/covers") { Name = "Covers" })));
    }

    [Fact]
    public void Should_give_the_globs_it_was_parsed_from()
    {
        // Act
        var filter = CatalogResourceFilter.Parse("globs: *.jpg ;*.pdf;;");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["*.jpg", "*.pdf"], filter!.Globs),
            () => Assert.Empty(filter!.ContentTypes));
    }

    [Fact]
    public void Should_give_the_content_types_it_was_parsed_from()
    {
        // Act
        var filter = CatalogResourceFilter.Parse("contentType:image;application/pdf;folder");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["image", "application/pdf", "folder"], filter!.ContentTypes),
            () => Assert.Empty(filter!.Globs));
    }

    [Theory]
    [InlineData(CatalogItemKind.Folder, true)]
    [InlineData(CatalogItemKind.Image, true)]
    [InlineData(CatalogItemKind.Document, true)]
    [InlineData(CatalogItemKind.Video, false)]
    [InlineData(CatalogItemKind.Audio, false)]
    [InlineData(CatalogItemKind.Archive, false)]
    [InlineData(CatalogItemKind.File, false)]
    [InlineData(CatalogItemKind.Unknown, false)]
    public void Should_accept_a_kind_whole_where_its_content_types_name_the_kind(CatalogItemKind kind, bool accepted)
    {
        // Arrange - a document's kind is text, and a media type alone takes only part of its kind
        var filter = CatalogResourceFilter.Parse("contentType:IMAGE;text;folder;video/mp4");

        // Assert
        Assert.Equal(accepted, filter!.AcceptsAll(kind));
    }

    [Fact]
    public void Should_accept_no_kind_whole_by_globs_naming_some_names()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("globs:*.jpg;*.mp4");

        // Assert
        Assert.DoesNotContain(Enum.GetValues<CatalogItemKind>(), filter!.AcceptsAll);
    }

    [Fact]
    public void Should_accept_every_kind_of_file_whole_by_a_glob_naming_any_name()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("globs:*.svg;*");

        // Assert
        Assert.Equal(
            [CatalogItemKind.Image, CatalogItemKind.Video, CatalogItemKind.Audio, CatalogItemKind.Archive, CatalogItemKind.Document, CatalogItemKind.File, CatalogItemKind.Unknown],
            Enum.GetValues<CatalogItemKind>().Where(filter!.AcceptsAll));
    }

    [Fact]
    public void Should_accept_every_kind_whole_where_the_filter_names_nothing()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("contentType:");

        // Assert
        Assert.All(Enum.GetValues<CatalogItemKind>(), kind => Assert.True(filter!.AcceptsAll(kind)));
    }

    [Fact]
    public void Should_refuse_a_kind_outside_the_kinds_an_item_can_be()
    {
        // Arrange
        var filter = CatalogResourceFilter.Parse("contentType:image");

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => filter!.AcceptsAll((CatalogItemKind)99));
    }
}
