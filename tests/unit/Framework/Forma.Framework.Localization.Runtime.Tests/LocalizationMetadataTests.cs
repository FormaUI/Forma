namespace Forma.Framework.Localization.Runtime.Tests;

using Forma.Framework.Localization.Runtime.Tests.Fixtures;
using Forma.Tests.Shared;

public sealed class LocalizationMetadataTests
{
    [Fact]
    public void Should_reject_a_file_carrying_no_metadata()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<Unmarked>();

        // Act
        var thrown = Assert.Throws<LocalizationMetadataException>(() => strings["Save"]);

        // Assert
        Assert.Contains("$localization", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_reject_metadata_that_is_not_a_field_list()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<MalformedMetadata>();

        // Assert
        Assert.Throws<LocalizationMetadataException>(() => strings["Save"]);
    }

    [Fact]
    public void Should_reject_a_schema_major_this_build_does_not_read()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<FutureSchema>();

        // Act
        var thrown = Assert.Throws<LocalizationMetadataException>(() => strings["Save"]);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.Contains("2.0.0", thrown.Message, StringComparison.Ordinal);
            Assert.Contains("1.x", thrown.Message, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Should_read_a_later_minor_schema_and_ignore_what_it_adds()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<NewerMinor>();

        // Act
        var localized = strings["Save"];

        // Assert
        Assert.Equal("שמור", localized.Value);
    }

    [Fact]
    public void Should_reject_a_culture_the_file_name_does_not_give_it()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<MismatchedCulture>();

        // Act
        var thrown = Assert.Throws<LocalizationMetadataException>(() => strings["Save"]);

        // Assert
        Assert.Contains("es", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_keep_the_metadata_entry_out_of_lookups()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<Colocated>();

        // Act
        var localized = strings["$localization"];

        // Assert
        Assert.True(localized.ResourceNotFound);
    }

    [Fact]
    public void Should_keep_the_metadata_entry_out_of_every_string()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = CreateLocale<Colocated>();

        // Act
        var all = strings.GetAllStrings(includeParentCultures: true);

        // Assert
        Assert.DoesNotContain(all, localized => localized.Name == "$localization");
    }

    [Fact]
    public void Should_read_a_file_whatever_the_host_calls_its_primary_culture()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var strings = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()], SourceLanguage = "es" }).Create(typeof(Colocated));

        // Act
        var localized = strings["Today"];

        // Assert
        Assert.Equal("היום", localized.Value);
    }

    private static IStringLocale CreateLocale<TSource>()
        => new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] }).Create(typeof(TSource));
}
