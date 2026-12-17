namespace Forma.Framework.Localization.Json.Tests;

using System.Text;
public sealed class JsonLocaleFileFormatTests
{
    private static LocaleFile Read(string json, string cultureName = "he")
        => new JsonLocaleFileFormat().Read(new MemoryStream(Encoding.UTF8.GetBytes(json)), "file.json", cultureName);

    [Fact]
    public void Should_name_its_extension()
    {
        // Assert
        Assert.Equal(".json", new JsonLocaleFileFormat().Extension);
    }

    [Fact]
    public void Should_read_text_and_null_as_entries_and_leave_the_marker_out()
    {
        // Arrange
        var file = Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": "שמור", "Reset": null }""");

        // Assert
        Assert.Equal(
            [new LocaleFileEntry(string.Empty, "Save", "שמור"), new LocaleFileEntry(string.Empty, "Reset", null)],
            file.GetEntries());
    }

    [Fact]
    public void Should_read_an_object_as_a_section()
    {
        // Arrange
        var file = Read("""
            {
              "$localization": "SchemaVersion: 1.0.0; Culture: he;",
              "Bars.Toolbar": { "Bold": "מודגש" },
              "Menus": { "ShareMenu": { "Share": "שיתוף" } },
            }
            """);

        // Assert
        Assert.Equal(
            [new LocaleFileEntry("Bars.Toolbar", "Bold", "מודגש"), new LocaleFileEntry("Menus.ShareMenu", "Share", "שיתוף")],
            file.GetEntries());
    }

    [Fact]
    public void Should_reject_a_key_shaped_like_a_reserved_entry_it_does_not_define()
    {
        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$import": "x" }"""));

        // Assert
        Assert.Contains("'$import'", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_reject_a_key_shaped_like_a_reserved_entry_inside_a_section_too()
    {
        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Toolbar": { "$import": "x" } }"""));

        // Assert
        Assert.Contains("'$import'", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_read_an_escaped_reserved_name_as_an_ordinary_entry()
    {
        // Arrange
        var file = Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$$localization": "a", "$$shared": "b", "$$tools": "c" }""");

        // Assert
        Assert.Equal(
            [new LocaleFileEntry(string.Empty, "$localization", "a"), new LocaleFileEntry(string.Empty, "$shared", "b"), new LocaleFileEntry(string.Empty, "$tools", "c")],
            file.GetEntries());
    }

    [Fact]
    public void Should_read_an_escaped_shared_name_as_an_ordinary_section()
    {
        // Arrange
        var file = Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$$shared": { "Bold": "x" } }""");

        // Assert
        Assert.Multiple(
            () => Assert.Equal("$shared", Assert.Single(file.Root.Sections).Key),
            () => Assert.Empty(file.Root.SharedEntries));
    }

    [Theory]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": { "Toolbar": { "Bold": "x" } } }""", "'Toolbar'")]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": { "$shared": { "Bold": "x" } } }""", "'$shared'")]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": { "$shared": {} } }""", "'$shared'")]
    public void Should_reject_a_section_nested_inside_the_shared_one(string content, string nested)
    {
        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => Read(content));

        // Assert
        Assert.Contains(nested, thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_reject_a_shared_entry_that_is_not_an_object()
    {
        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": "x" }"""));

        // Assert
        Assert.Contains("'$shared'", thrown.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("$")]
    [InlineData("$USD")]
    [InlineData("$5 off")]
    [InlineData("$camelCase")]
    [InlineData("$ per month")]
    public void Should_read_any_other_key_starting_with_a_dollar_as_text(string key)
    {
        // Arrange
        var file = Read($$"""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "{{key}}": "x" }""");

        // Assert
        Assert.Equal([new LocaleFileEntry(string.Empty, key, "x")], file.GetEntries());
    }

    [Fact]
    public void Should_unescape_a_doubled_dollar_in_a_key()
    {
        // Arrange
        var file = Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$$price": "מחיר", "Toolbar": { "$$price": "מחיר" } }""");

        // Assert
        Assert.Equal(
            [new LocaleFileEntry(string.Empty, "$price", "מחיר"), new LocaleFileEntry("Toolbar", "$price", "מחיר")],
            file.GetEntries());
    }

    [Fact]
    public void Should_read_the_shared_section_as_a_section()
    {
        // Arrange
        var file = Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": { "Bold": "מודגש" }, "Toolbar": { "Save": "שמור" } }""");

        // Assert
        Assert.Multiple(
            () => Assert.Equal([new KeyValuePair<string, string?>("Bold", "מודגש")], file.Root.SharedEntries),
            () => Assert.Equal(
                [new LocaleFileEntry("$shared", "Bold", "מודגש"), new LocaleFileEntry("Toolbar", "Save", "שמור")],
                file.GetEntries()));
    }

    [Fact]
    public void Should_reject_a_value_that_is_not_text()
    {
        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": 1 }"""));

        // Assert
        Assert.Contains("'Save'", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_reject_a_file_that_is_not_an_object()
    {
        // Assert
        Assert.Throws<LocaleFileException>(() => Read("""[ "Save" ]"""));
    }

    [Fact]
    public void Should_reject_a_file_whose_culture_contradicts_its_name()
    {
        // Assert
        Assert.Throws<LocalizationMetadataException>(() => Read("""{ "$localization": "SchemaVersion: 1.0.0; Culture: es;" }""", "he"));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("null")]
    [InlineData("""{ "Culture": "he" }""")]
    public void Should_reject_a_marker_that_is_not_text_as_one(string value)
    {
        // Act
        var thrown = Assert.Throws<LocalizationMetadataException>(() => Read($$"""{ "$localization": {{value}}, "Save": "x" }"""));

        // Assert
        Assert.Equal("'file.json' gives '$localization' a value that is not text, so it cannot be read as a localization file.", thrown.Message);
    }

    [Theory]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": "\ud83d" }""")]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "\ud83d": "x" }""")]
    public void Should_reject_text_that_ends_inside_a_surrogate_pair(string content)
    {
        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => Read(content));

        // Assert
        Assert.StartsWith("'file.json' is not readable JSON", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_reject_text_that_is_not_utf_8()
    {
        // Arrange
        byte[] content = [.. "{ \"Save\": \""u8, 0xFF, .. "\" }"u8];

        // Act
        var thrown = Assert.Throws<LocaleFileException>(() => new JsonLocaleFileFormat().Read(new MemoryStream(content), "file.json", "he"));

        // Assert
        Assert.StartsWith("'file.json' is not readable JSON", thrown.Message, StringComparison.Ordinal);
    }
}
