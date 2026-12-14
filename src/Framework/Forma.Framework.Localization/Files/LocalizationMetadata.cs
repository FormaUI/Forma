namespace Forma.Framework.Localization.Files;

using Forma.Framework.Localization.Parser;
using Forma.Framework.Localization.Parser.Syntax;

/// <summary>Checks the entry every localization file carries to declare what it is.</summary>
public static class LocalizationMetadata
{
    private const string MissingId = "Metadata.Missing";
    private const string NotTextId = "Metadata.NotText";
    private const string MalformedId = "Metadata.Malformed";
    private const string SchemaVersionMissingId = "Metadata.SchemaVersionMissing";
    private const string SchemaVersionInvalidId = "Metadata.SchemaVersionInvalid";
    private const string SchemaUnsupportedId = "Metadata.SchemaUnsupported";
    private const string CultureMissingId = "Metadata.CultureMissing";
    private const string CultureMismatchId = "Metadata.CultureMismatch";
    private const string RepeatedId = "Metadata.Repeated";

    /// <summary>Checks that a file's metadata entry lets the file be read.</summary>
    /// <param name="value">The entry's value.</param>
    /// <param name="fileName">The name of the file being read.</param>
    /// <param name="expectedCulture">The culture the file's own name gives it.</param>
    /// <exception cref="LocalizationMetadataException">The entry is missing or malformed, is written for a schema this build does not read, or declares another culture.</exception>
    public static void Validate(string? value, string fileName, string expectedCulture)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentException.ThrowIfNullOrEmpty(expectedCulture);

        if (Check(value, fileName, expectedCulture, default, findings: null) is { } refusal)
        {
            throw new LocalizationMetadataException(refusal.Message);
        }
    }

    /// <summary>Lists what is wrong with a file's metadata entry, each finding the read throws for, in the order it checks them.</summary>
    /// <param name="value">The entry's value.</param>
    /// <param name="fileName">The name of the file being inspected.</param>
    /// <param name="expectedCulture">The culture the file's own name gives it, or null to leave the culture the entry declares unchecked.</param>
    /// <param name="span">Where the entry's value is written, or where the entry belongs where the file carries none.</param>
    public static IReadOnlyList<LocaleFileFinding> Inspect(string? value, string fileName, string? expectedCulture, LocaleFileSpan span)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);

        var findings = new List<LocaleFileFinding>();
        Check(value, fileName, expectedCulture, span, findings);

        return findings;
    }

    /// <summary>Creates the advisory finding for a metadata entry a file writes after another, which the read keeps in its place.</summary>
    /// <param name="fileName">The name of the file being inspected.</param>
    /// <param name="span">Where the later entry's name is written.</param>
    public static LocaleFileFinding CreateRepeatedFinding(string fileName, LocaleFileSpan span)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);

        return new(RepeatedId, LocaleFileFindingKind.Structure, RefusesFile: false, $"'{fileName}' writes '{LocalizationSchema.Marker}' again; the last one written is the file's.", span);
    }

    /// <summary>Creates the finding for a metadata entry a file gives a value that isn't text, which the read throws for.</summary>
    /// <param name="fileName">The name of the file being read or inspected.</param>
    /// <param name="span">Where the entry's value is written.</param>
    public static LocaleFileFinding CreateNotTextFinding(string fileName, LocaleFileSpan span)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);

        return new(NotTextId, LocaleFileFindingKind.Structure, RefusesFile: true, $"'{fileName}' gives '{LocalizationSchema.Marker}' a value that is not text, so it cannot be read as a localization file.", span);
    }

    // Each finding is added where a list is given, and the first returned; without a list the check stops at the first.
    private static LocaleFileFinding? Check(string? value, string fileName, string? expectedCulture, LocaleFileSpan span, List<LocaleFileFinding>? findings)
    {
        if (value is null)
        {
            return Add(findings, new(MissingId, LocaleFileFindingKind.Structure, RefusesFile: true, $"'{fileName}' carries no '{LocalizationSchema.Marker}' entry, so it cannot be read as a localization file.", span));
        }

        var result = LocaleFieldParser.Parse(value);
        if (!result.IsValid)
        {
            return Add(findings, new(MalformedId, LocaleFileFindingKind.Invalid, RefusesFile: true, $"'{fileName}' has a malformed '{LocalizationSchema.Marker}' entry; expected 'SchemaVersion: {LocalizationSchema.CurrentVersion}; Culture: {expectedCulture ?? "<culture>"};'.", span));
        }

        var first = CheckSchemaVersion(result, value, fileName, span, findings);
        if (first is not null && findings is null)
        {
            return first;
        }

        var culture = CheckCulture(result, value, fileName, expectedCulture, span, findings);

        return first ?? culture;
    }

    private static LocaleFileFinding? CheckSchemaVersion(LocaleFieldResult result, string value, string fileName, LocaleFileSpan span, List<LocaleFileFinding>? findings)
    {
        if (Find(result, value, LocalizationSchema.SchemaVersionField) is not { } writtenVersion)
        {
            return Add(findings, new(SchemaVersionMissingId, LocaleFileFindingKind.Invalid, RefusesFile: true, $"'{fileName}' does not declare '{LocalizationSchema.SchemaVersionField}'.", span));
        }

        if (!Version.TryParse(writtenVersion, out var schema) || schema.Build < 0 || schema.Revision >= 0)
        {
            return Add(findings, new(SchemaVersionInvalidId, LocaleFileFindingKind.Invalid, RefusesFile: true, $"'{fileName}' declares '{LocalizationSchema.SchemaVersionField}: {writtenVersion}', which is not three numbers separated by dots.", span));
        }

        // Only the major version decides whether a file is readable.
        return schema.Major != LocalizationSchema.SupportedMajor
            ? Add(findings, new(SchemaUnsupportedId, LocaleFileFindingKind.Unsupported, RefusesFile: true, $"'{fileName}' is written for localization schema {writtenVersion}; this build reads {LocalizationSchema.SupportedMajor}.x.", span))
            : null;
    }

    private static LocaleFileFinding? CheckCulture(LocaleFieldResult result, string value, string fileName, string? expectedCulture, LocaleFileSpan span, List<LocaleFileFinding>? findings)
    {
        if (Find(result, value, LocalizationSchema.CultureField) is not { } writtenCulture)
        {
            return Add(findings, new(CultureMissingId, LocaleFileFindingKind.Invalid, RefusesFile: true, $"'{fileName}' does not declare '{LocalizationSchema.CultureField}'.", span));
        }

        return expectedCulture is not null && !string.Equals(writtenCulture, expectedCulture, StringComparison.OrdinalIgnoreCase)
            ? Add(findings, new(CultureMismatchId, LocaleFileFindingKind.Invalid, RefusesFile: true, $"'{fileName}' declares '{LocalizationSchema.CultureField}: {writtenCulture}' but is read as '{expectedCulture}'.", span))
            : null;
    }

    private static LocaleFileFinding Add(List<LocaleFileFinding>? findings, LocaleFileFinding finding)
    {
        findings?.Add(finding);

        return finding;
    }

    private static string? Find(LocaleFieldResult result, string value, string name)
    {
        foreach (var field in result.Fields)
        {
            if (field.NameSpan.Slice(value).Equals(name, StringComparison.Ordinal))
            {
                return field.ValueSpan.Slice(value).ToString();
            }
        }

        return null;
    }
}
