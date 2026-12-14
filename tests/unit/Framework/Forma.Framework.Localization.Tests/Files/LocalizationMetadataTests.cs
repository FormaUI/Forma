namespace Forma.Framework.Localization.Tests.Files;

public sealed class LocalizationMetadataTests
{
    [Fact]
    public void Should_accept_an_entry_declaring_the_required_fields()
        => Assert.Null(Record.Exception(() => LocalizationMetadata.Validate("SchemaVersion: 1.0.0; Culture: he;", "file", "he")));

    [Fact]
    public void Should_pass_over_a_root_namespace_the_entry_still_declares()
        => Assert.Null(Record.Exception(() => LocalizationMetadata.Validate("SchemaVersion: 1.0.0; Culture: he; RootNamespace: Contoso.Widgets;", "file", "he")));

    [Fact]
    public void Should_reject_an_absent_entry()
    {
        // Act
        var thrown = Assert.Throws<LocalizationMetadataException>(() => LocalizationMetadata.Validate(null, "file", "he"));

        // Assert
        Assert.Contains("file", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Should_reject_a_culture_the_file_name_contradicts()
    {
        // Assert
        Assert.Throws<LocalizationMetadataException>(() => LocalizationMetadata.Validate("SchemaVersion: 1.0.0; Culture: es;", "file", "he"));
    }

    [Fact]
    public void Should_reject_a_schema_major_this_build_does_not_read()
    {
        // Assert
        Assert.Throws<LocalizationMetadataException>(() => LocalizationMetadata.Validate("SchemaVersion: 2.0.0; Culture: he;", "file", "he"));
    }

    [Fact]
    public void Should_accept_a_later_minor_schema()
        => Assert.Null(Record.Exception(() => LocalizationMetadata.Validate("SchemaVersion: 1.4.0; Culture: he; Future: whatever;", "file", "he")));

    [Theory]
    [InlineData(null, "Metadata.Missing", LocaleFileFindingKind.Structure)]
    [InlineData("SchemaVersion 1.0.0", "Metadata.Malformed", LocaleFileFindingKind.Invalid)]
    [InlineData("Culture: he;", "Metadata.SchemaVersionMissing", LocaleFileFindingKind.Invalid)]
    [InlineData("SchemaVersion: one; Culture: he;", "Metadata.SchemaVersionInvalid", LocaleFileFindingKind.Invalid)]
    [InlineData("SchemaVersion: 2.0.0; Culture: he;", "Metadata.SchemaUnsupported", LocaleFileFindingKind.Unsupported)]
    [InlineData("SchemaVersion: 1.0.0;", "Metadata.CultureMissing", LocaleFileFindingKind.Invalid)]
    [InlineData("SchemaVersion: 1.0.0; Culture: es;", "Metadata.CultureMismatch", LocaleFileFindingKind.Invalid)]
    public void Should_inspect_each_problem_as_a_refusal_carrying_the_message_the_read_throws(string? value, string id, LocaleFileFindingKind kind)
    {
        // Act
        var finding = Assert.Single(LocalizationMetadata.Inspect(value, "file", "he", default));

        // Assert
        var thrown = Assert.Throws<LocalizationMetadataException>(() => LocalizationMetadata.Validate(value, "file", "he"));
        Assert.Multiple(
            () => Assert.Equal(id, finding.Id),
            () => Assert.Equal(kind, finding.Kind),
            () => Assert.True(finding.RefusesFile),
            () => Assert.Equal(thrown.Message, finding.Message));
    }

    [Fact]
    public void Should_inspect_every_problem_and_have_the_read_throw_for_the_first()
    {
        // Act
        var findings = LocalizationMetadata.Inspect("SchemaVersion: 2.0.0; Culture: es;", "file", "he", default);

        // Assert
        var thrown = Assert.Throws<LocalizationMetadataException>(() => LocalizationMetadata.Validate("SchemaVersion: 2.0.0; Culture: es;", "file", "he"));
        Assert.Multiple(
            () => Assert.Equal(["Metadata.SchemaUnsupported", "Metadata.CultureMismatch"], findings.Select(finding => finding.Id)),
            () => Assert.Equal(findings[0].Message, thrown.Message));
    }

    [Fact]
    public void Should_leave_the_culture_unchecked_without_one_to_check()
        => Assert.Empty(LocalizationMetadata.Inspect("SchemaVersion: 1.0.0; Culture: es;", "file", null, default));

    [Fact]
    public void Should_place_each_finding_where_it_is_told()
    {
        // Arrange
        var span = new LocaleFileSpan(new(2, 21), new(2, 39));

        // Act
        var finding = Assert.Single(LocalizationMetadata.Inspect("SchemaVersion: 1.0.0;", "file", "he", span));

        // Assert
        Assert.Equal(span, finding.Span);
    }

    [Fact]
    public void Should_create_an_advisory_finding_for_a_repeated_entry()
    {
        // Act
        var finding = LocalizationMetadata.CreateRepeatedFinding("file", default);

        // Assert
        Assert.Multiple(
            () => Assert.Equal("Metadata.Repeated", finding.Id),
            () => Assert.False(finding.RefusesFile));
    }

    [Fact]
    public void Should_create_a_refusing_finding_for_an_entry_that_is_not_text()
    {
        // Arrange
        var span = new LocaleFileSpan(new(2, 20), new(2, 24));

        // Act
        var finding = LocalizationMetadata.CreateNotTextFinding("file", span);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(("Metadata.NotText", LocaleFileFindingKind.Structure, true), (finding.Id, finding.Kind, finding.RefusesFile)),
            () => Assert.Equal("'file' gives '$localization' a value that is not text, so it cannot be read as a localization file.", finding.Message),
            () => Assert.Equal(span, finding.Span));
    }
}
