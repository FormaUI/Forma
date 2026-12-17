namespace Forma.Framework.Localization.Json.Tests;

using System.Text;

public sealed class JsonLocaleFileInspectionTests
{
    private const string Marker = "\"$localization\": \"SchemaVersion: 1.0.0; Culture: he;\"";

    private static LocaleFileInspection Inspect(string json, string? cultureName = "he")
        => new JsonLocaleFileFormat().Inspect(new MemoryStream(Encoding.UTF8.GetBytes(json)), "file.json", cultureName);

    private static LocaleFilePosition At(int line, int column)
        => new(line, column);

    [Fact]
    public void Should_keep_the_members_as_written_in_order_duplicates_and_empty_sections_included()
    {
        // Act
        var inspection = Inspect($$"""{ {{Marker}}, "$$price": "מחיר", "Reset": null, "Reset": "x", "Toolbar": {}, "Count": 1 }""");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["$localization", "$$price", "Reset", "Reset", "Toolbar", "Count"], inspection.Members.Select(member => member.Name)),
            () => Assert.Equal(["$localization", "$price", "Reset", "Reset", "Toolbar", "Count"], inspection.Members.Select(member => member.Key)),
            () => Assert.Equal(
                [LocaleFileValueKind.Text, LocaleFileValueKind.Text, LocaleFileValueKind.Null, LocaleFileValueKind.Text, LocaleFileValueKind.Section, LocaleFileValueKind.Other],
                inspection.Members.Select(member => member.Kind)),
            () => Assert.Equal(["SchemaVersion: 1.0.0; Culture: he;", "מחיר", null, "x", null, null], inspection.Members.Select(member => member.Text)),
            () => Assert.Empty(inspection.Members[4].Members));
    }

    [Fact]
    public void Should_keep_a_section_s_members_and_the_shared_section_as_written()
    {
        // Act
        var inspection = Inspect($$"""{ {{Marker}}, "$shared": { "Bold": "מודגש" }, "Menus": { "ShareMenu": { "Share": "שיתוף" } } }""");

        // Assert
        var shared = inspection.Members[1];
        var share = Assert.Single(Assert.Single(inspection.Members[2].Members).Members);
        Assert.Multiple(
            () => Assert.Equal(("$shared", LocaleFileValueKind.Section), (shared.Name, shared.Kind)),
            () => Assert.Equal(("Bold", "מודגש"), (Assert.Single(shared.Members).Key, shared.Members[0].Text)),
            () => Assert.Equal(("Share", "שיתוף"), (share.Key, share.Text)));
    }

    [Fact]
    public void Should_place_names_and_values_by_line_and_column_counting_utf16_units()
    {
        // Act — the emoji is two UTF-16 units and four bytes, so the column after it counts units
        var inspection = Inspect($$"""
            {
              {{Marker}},
              "😀": "שמור", "Save": "x"
            }
            """);

        // Assert
        var emoji = inspection.Members[1];
        var save = inspection.Members[2];
        Assert.Multiple(
            () => Assert.Equal(new LocaleFileSpan(At(3, 3), At(3, 7)), emoji.NameSpan),
            () => Assert.Equal(new LocaleFileSpan(At(3, 9), At(3, 15)), emoji.ValueSpan),
            () => Assert.Equal(new LocaleFileSpan(At(3, 17), At(3, 23)), save.NameSpan));
    }

    [Fact]
    public void Should_run_a_section_s_value_over_its_whole_object()
    {
        // Act
        var inspection = Inspect($$"""
            { {{Marker}},
              "Toolbar": {
                "Bold": "x"
              }
            }
            """);

        // Assert
        Assert.Equal(new LocaleFileSpan(At(2, 14), At(4, 4)), inspection.Members[1].ValueSpan);
    }

    [Fact]
    public void Should_accept_a_file_the_read_accepts_and_give_the_file_it_reads()
    {
        // Act
        var inspection = Inspect($$"""{ {{Marker}}, "Save": "שמור" }""");

        // Assert
        Assert.Multiple(
            () => Assert.Equal(LocaleFileAcceptance.Accepted, inspection.Acceptance),
            () => Assert.True(inspection.IsComplete),
            () => Assert.Empty(inspection.Findings),
            () => Assert.Equal([new LocaleFileEntry(string.Empty, "Save", "שמור")], inspection.File!.GetEntries()));
    }

    [Fact]
    public void Should_leave_the_culture_unchecked_without_one_and_still_give_the_file()
    {
        // Act
        var inspection = Inspect("""{ "$localization": "SchemaVersion: 1.0.0; Culture: es;", "Save": "Guardar" }""", cultureName: null);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(LocaleFileAcceptance.CultureUnchecked, inspection.Acceptance),
            () => Assert.Equal([new LocaleFileEntry(string.Empty, "Save", "Guardar")], inspection.File!.GetEntries()));
    }

    [Theory]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": "x" """, "Json.Unreadable", LocaleFileFindingKind.Unreadable)]
    [InlineData("""[ "Save" ]""", "Json.NotObject", LocaleFileFindingKind.Structure)]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;" } { }""", "Json.TrailingValue", LocaleFileFindingKind.Structure)]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": "x" }""", "Json.SharedNotObject", LocaleFileFindingKind.Structure)]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$shared": { "Toolbar": {} } }""", "Json.SharedNested", LocaleFileFindingKind.Structure)]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": true }""", "Json.ValueNotText", LocaleFileFindingKind.Structure)]
    [InlineData("""{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "$foo": {} }""", "Json.ReservedShape", LocaleFileFindingKind.Unrecognized)]
    [InlineData("""{ "Save": "x" }""", "Metadata.Missing", LocaleFileFindingKind.Structure)]
    [InlineData("""{ "$localization": 1, "Save": "x" }""", "Metadata.NotText", LocaleFileFindingKind.Structure)]
    public void Should_refuse_a_file_for_each_problem_with_its_identifier_and_kind(string json, string id, LocaleFileFindingKind kind)
    {
        // Act
        var inspection = Inspect(json);

        // Assert
        var finding = Assert.Single(inspection.Findings);
        Assert.Multiple(
            () => Assert.Equal((id, kind, true), (finding.Id, finding.Kind, finding.RefusesFile)),
            () => Assert.Equal(LocaleFileAcceptance.Refused, inspection.Acceptance),
            () => Assert.Null(inspection.File));
    }

    [Fact]
    public void Should_list_every_problem_it_recovers_from_in_the_order_written()
    {
        // Act
        var inspection = Inspect($$"""{ {{Marker}}, "Save": 1, "Toolbar": { "$import": "x", "Bold": [ "x" ] } }""");

        // Assert
        Assert.Equal(["Json.ValueNotText", "Json.ReservedShape", "Json.ValueNotText"], inspection.Findings.Select(finding => finding.Id));
    }

    [Fact]
    public void Should_find_each_section_the_shared_one_nests_at_its_own_name()
    {
        // Act
        var inspection = Inspect($$"""
            { {{Marker}},
              "$shared": { "Toolbar": {}, "Menu": { "Open": "x" }, "$shared": {} }
            }
            """);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(["Json.SharedNested", "Json.SharedNested", "Json.SharedNested"], inspection.Findings.Select(finding => finding.Id)),
            () => Assert.Equal([At(2, 16), At(2, 31), At(2, 56)], inspection.Findings.Select(finding => finding.Span.Start)),
            () => Assert.Equal(["'Toolbar'", "'Menu'", "'$shared'"], inspection.Findings.Select(finding => finding.Message.Split(' ')[2])));
    }

    [Theory]
    [InlineData("1", LocaleFileValueKind.Other)]
    [InlineData("null", LocaleFileValueKind.Null)]
    [InlineData("""{ "Culture": "he" }""", LocaleFileValueKind.Other)]
    public void Should_find_a_marker_that_is_not_text_once_at_its_value(string value, LocaleFileValueKind kind)
    {
        // Act
        var inspection = Inspect($$"""{ "$localization": {{value}}, "Save": "x" }""");

        // Assert
        var finding = Assert.Single(inspection.Findings);
        Assert.Multiple(
            () => Assert.Equal(("Metadata.NotText", true), (finding.Id, finding.RefusesFile)),
            () => Assert.Equal((At(1, 20), At(1, 20 + value.Length)), (finding.Span.Start, finding.Span.End)),
            () => Assert.Equal(["$localization", "Save"], inspection.Members.Select(member => member.Key)),
            () => Assert.Equal(kind, inspection.Members[0].Kind),
            () => Assert.Null(inspection.Members[0].Text));
    }

    [Fact]
    public void Should_rank_the_problems_as_the_read_does_whatever_order_they_are_written_in()
    {
        // Act
        var inspection = Inspect("""{ "Save": 1, "$localization": "SchemaVersion: 1.0.0; Culture: es;" } [ ]""");

        // Assert
        Assert.Equal(["Json.TrailingValue", "Metadata.CultureMismatch", "Json.ValueNotText"], inspection.Findings.Select(finding => finding.Id));
    }

    [Fact]
    public void Should_stop_where_the_json_stops_being_readable_keeping_what_came_before()
    {
        // Act
        var inspection = Inspect($$"""
            { {{Marker}},
              "Toolbar": { "Bold": "x",
              "Save" "y"
            }
            """);

        // Assert
        var stop = Assert.Single(inspection.Findings);
        var toolbar = inspection.Members[1];
        Assert.Multiple(
            () => Assert.False(inspection.IsComplete),
            () => Assert.Equal(("Json.Unreadable", 3), (stop.Id, stop.Span.Start.Line)),
            () => Assert.Equal("Bold", Assert.Single(toolbar.Members).Key),
            () => Assert.Equal(LocaleFileAcceptance.Refused, inspection.Acceptance));
    }

    [Fact]
    public void Should_advise_of_a_repeated_marker_and_check_the_last_one_written()
    {
        // Act
        var inspection = Inspect("""
            { "$localization": "SchemaVersion: 1.0.0; Culture: es;",
              "$localization": "SchemaVersion: 1.0.0; Culture: he;" }
            """);

        // Assert
        var repeated = Assert.Single(inspection.Findings);
        Assert.Multiple(
            () => Assert.Equal(("Metadata.Repeated", false), (repeated.Id, repeated.RefusesFile)),
            () => Assert.Equal(At(2, 3), repeated.Span.Start),
            () => Assert.Equal(LocaleFileAcceptance.Accepted, inspection.Acceptance));
    }

    [Fact]
    public void Should_place_a_metadata_problem_at_the_marker_s_value()
    {
        // Act
        var inspection = Inspect("""
            {
              "$localization": "SchemaVersion: 1.0.0; Culture: es;"
            }
            """);

        // Assert
        Assert.Equal(new LocaleFileSpan(At(2, 20), At(2, 56)), Assert.Single(inspection.Findings).Span);
    }

    [Fact]
    public void Should_place_lines_and_columns_after_a_byte_order_mark_as_an_editor_does()
    {
        // Arrange
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes($$"""{ {{Marker}}, "Save": "x" }""")).ToArray();

        // Act
        var inspection = new JsonLocaleFileFormat().Inspect(new MemoryStream(bytes), "file.json", "he");

        // Assert
        Assert.Equal(At(1, 3), inspection.Members[0].NameSpan.Start);
    }

    [Fact]
    public void Should_stop_at_text_it_can_t_decode_keeping_what_came_before()
    {
        // Act
        var inspection = Inspect($$"""
            { {{Marker}},
              "Bold": "x",
              "Save": "\ud83d" }
            """);

        // Assert
        var stop = Assert.Single(inspection.Findings);
        Assert.Multiple(
            () => Assert.False(inspection.IsComplete),
            () => Assert.Equal(("Json.Unreadable", At(3, 11)), (stop.Id, stop.Span.Start)),
            () => Assert.Equal("Bold", inspection.Members[1].Key),
            () => Assert.Equal(LocaleFileAcceptance.Refused, inspection.Acceptance));
    }
}
