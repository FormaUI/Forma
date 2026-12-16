namespace Forma.Framework.Localization.Json.Tests;

using System.Reflection;
using System.Text;

public sealed class JsonLocaleFileParityTests
{
    private const string Marker = "\"$localization\": \"SchemaVersion: 1.0.0; Culture: he;\"";

    private static readonly string[] ShippedFolders = ["src", "examples"];

    public static TheoryData<string, string> Accepted { get; } = new()
    {
        { "sections, shared entries, null and escaped keys", $$"""{ {{Marker}}, "$$price": "מחיר", "Reset": null, "$shared": { "Bold": "מודגש" }, "Menus": { "ShareMenu": { "Share": "שיתוף" } }, "Toolbar": {} }""" },
        { "two markers, of which the last is the file's", $$"""{ "$localization": "SchemaVersion: 1.0.0; Culture: es;", {{Marker}}, "Save": "שמור" }""" },
        { "a later schema of the same major version", """{ "$localization": "SchemaVersion: 1.4.2; Culture: he;", "Save": "שמור" }""" },
        {
            "comments and trailing commas",
            $$"""
            {
              // The file's marker.
              {{Marker}},
              /* An entry. */ "Save": "שמור",
            }
            """
        },
        { "an entry repeated", $$"""{ {{Marker}}, "Save": "שמור", "Save": "שמירה" }""" },
    };

    public static TheoryData<string, string> Refused { get; } = new()
    {
        { "a value after the root object", $$"""{ {{Marker}} } { }""" },
        { "a value neither text nor null", $$"""{ {{Marker}}, "Save": 1 }""" },
        { "an empty section inside the shared section", $$"""{ {{Marker}}, "$shared": { "Toolbar": {} } }""" },
        { "sections inside the shared section", $$"""{ {{Marker}}, "$shared": { "Toolbar": {}, "Menu": { "Open": "x" } } }""" },
        { "an empty shared section inside the shared one", $$"""{ {{Marker}}, "$shared": { "$shared": {} } }""" },
        { "an empty section named like a reserved entry", $$"""{ {{Marker}}, "$foo": {} }""" },
        { "two markers, of which the last declares another culture", $$"""{ {{Marker}}, "$localization": "SchemaVersion: 1.0.0; Culture: es;" }""" },
        { "a shared section that isn't an object", $$"""{ {{Marker}}, "$shared": "x" }""" },
        { "a root that isn't an object", """[ "Save" ]""" },
        { "JSON that stops midway", $$"""{ {{Marker}}, "Toolbar": { "Bold": "x", """ },
        { "no marker", """{ "Save": "x" }""" },
        { "a marker that isn't text", """{ "$localization": 1, "Save": "x" }""" },
        { "a null marker", """{ "$localization": null, "Save": "x" }""" },
        { "a marker that is a section", """{ "$localization": { "Culture": "he" }, "Save": "x" }""" },
        { "a marker that isn't text after one that is", $$"""{ {{Marker}}, "$localization": [ ], "Save": "x" }""" },
        { "a malformed marker", """{ "$localization": "SchemaVersion 1.0.0", "Save": "x" }""" },
        { "a marker without a schema version", """{ "$localization": "Culture: he;", "Save": "x" }""" },
        { "a schema version that isn't three numbers", """{ "$localization": "SchemaVersion: 1.0; Culture: he;", "Save": "x" }""" },
        { "an unsupported schema", """{ "$localization": "SchemaVersion: 2.0.0; Culture: he;", "Save": "x" }""" },
        { "a marker without a culture", """{ "$localization": "SchemaVersion: 1.0.0;", "Save": "x" }""" },
        { "a marker declaring another culture", """{ "$localization": "SchemaVersion: 1.0.0; Culture: es;", "Save": "x" }""" },
        { "every problem at once", """{ "Save": 1, "$foo": {}, "$localization": "SchemaVersion: 2.0.0;" } [ ]""" },
    };

    private static LocaleFile Read(byte[] content, string fileName, string cultureName)
        => new JsonLocaleFileFormat().Read(new MemoryStream(content), fileName, cultureName);

    private static LocaleFileInspection Inspect(byte[] content, string fileName, string cultureName)
        => new JsonLocaleFileFormat().Inspect(new MemoryStream(content), fileName, cultureName);

    [Theory]
    [MemberData(nameof(Accepted))]
    public void Should_accept_what_the_read_accepts_and_give_the_entries_it_reads(string reason, string json)
    {
        // Arrange
        var content = Encoding.UTF8.GetBytes(json);

        // Act
        var entries = Read(content, "file.json", "he").GetEntries();
        var inspection = Inspect(content, "file.json", "he");

        // Assert
        Assert.True(inspection.Acceptance == LocaleFileAcceptance.Accepted, $"The inspection refused {reason}.");
        Assert.Equal(entries, inspection.File!.GetEntries());
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void Should_refuse_what_the_read_refuses_first_with_the_read_s_message(string reason, string json)
    {
        // Arrange
        var content = Encoding.UTF8.GetBytes(json);

        // Act
        var refusal = Assert.ThrowsAny<LocaleFileException>(() => Read(content, "file.json", "he"));
        var inspection = Inspect(content, "file.json", "he");

        // Assert
        Assert.True(inspection.Acceptance == LocaleFileAcceptance.Refused && inspection.File is null, $"The inspection accepted {reason}.");
        Assert.Equal(refusal.Message, inspection.Findings.First(finding => finding.RefusesFile).Message);
    }

    [Fact]
    public void Should_accept_every_locale_file_the_repository_ships_as_the_read_reads_it()
    {
        // Arrange
        var repository = RepositoryFolder.Find();
        var options = new EnumerationOptions { RecurseSubdirectories = true };
        var cultures = CultureInfo.GetCultures(CultureTypes.AllCultures).Select(culture => culture.Name).Where(name => name.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var paths = ShippedFolders
            .SelectMany(folder => Directory.EnumerateFiles(Path.Combine(repository, folder), "*.json", options))
            .Where(path => cultures.Contains(Path.GetFileNameWithoutExtension(path)))
            .Where(path => !path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(segment => segment is "bin" or "obj" or "node_modules"))
            .ToList();
        var departures = new List<string>();

        // Act
        foreach (var path in paths)
        {
            var content = File.ReadAllBytes(path);
            var fileName = Path.GetFileName(path);
            var culture = Path.GetFileNameWithoutExtension(path);
            var inspection = Inspect(content, fileName, culture);

            if (inspection.Acceptance != LocaleFileAcceptance.Accepted || inspection.Findings.Count > 0)
            {
                departures.Add($"{Path.GetRelativePath(repository, path)}: {string.Join(" ", inspection.Findings.Select(finding => finding.Message))}");
            }
            else if (!Read(content, fileName, culture).GetEntries().SequenceEqual(inspection.File!.GetEntries()))
            {
                departures.Add($"{Path.GetRelativePath(repository, path)}: the inspection's entries differ from the read's.");
            }
        }

        // Assert
        Assert.NotEmpty(paths);
        Assert.Empty(departures);
    }

    [Fact]
    public void Should_declare_the_format_to_tools_with_its_own_extension()
    {
        // Act
        var declaration = Assert.Single(typeof(JsonLocaleFileFormat).Assembly.GetCustomAttributes<LocaleFileFormatAttribute>());

        // Assert
        Assert.Equal((typeof(JsonLocaleFileFormat), new JsonLocaleFileFormat().Extension), (declaration.ImplementationType, declaration.Extension));
    }
}
