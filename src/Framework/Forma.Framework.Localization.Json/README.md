# Forma.Framework.Localization.Json

The JSON locale file format for `Forma.Framework.Localization`. A project whose locale files are written in JSON
references it, and the runtime then reads them through `JsonLocaleFileFormat`.

## Install

A project with JSON locale files of its own, a library or an application, references the format:

```pwsh
dotnet add package formaui-net.Framework.Localization.Json --prerelease
```

The package brings the format to every project referencing it, directly or through another package. The build embeds
the project's JSON locale files, and an application's build records the format, which
[`Forma.Framework.Localization.Runtime`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization.Runtime/README.md)
reads every JSON file through, an application's own and its libraries' alike. A project that references no format
embeds no locale file, and an application that references none reads none.

A file for each culture sits in a `.locales` folder beside the type it localizes, named for the culture,
`Uploads/.locales/es.json`, and the build embeds each file by the `$localization` entry it opens with, so the project
names none of them.

## The file

A locale file is a JSON object. Comments and trailing commas are allowed.

| Entry | What it is |
| --- | --- |
| `"$localization"` | The metadata, required: `SchemaVersion` and `Culture`, optionally `Author` and `Revision`. |
| `"Key": "text"` | A localized string, keyed by the source text. |
| `"Key": null` | A localized string that is the source text itself, for an acronym, a brand or a borrowed term. |
| `"Name": { … }` | A section completing a type's name from where the file sits, `"Bars.FormaSelectionToolbar"` or one segment at a time. |
| `"@.Name": { … }` | A top-level section spelling the type's name from the assembly's root namespace, wherever the file sits. |
| `"$shared": { … }` | Localized strings every type beneath this node gets; a type's own entry wins. |
| `"$$key"` | The key `$key`, for a key shaped like a reserved entry. |

```json
{
  "$localization": "SchemaVersion: 1.0.0; Culture: he;",
  "$shared": { "Bold": "מודגש", "Italic": "נטוי" },
  "FormaComposer": {
    "PDF": null,
    "Rich Text": "טקסט עשיר"
  }
}
```

`Culture` must match the culture in the file's name. A differing major `SchemaVersion` is refused,
a differing minor is read, and a field the reader does not know is ignored. A file that cannot be
read throws `LocaleFileException`, or `LocalizationMetadataException` for bad metadata.

A `null` entry and a missing one both render the source text; the `null` entry counts as
localized, so `RequireMatchingLocalization` and `Diagnostics` accept it and `GetAllStrings` lists it.

## Inspecting a file

A tool that checks locale files reads each through `JsonLocaleFileFormat`, the parser the runtime reads it with, so the
tool and the runtime agree on every file. `Read` gives what the runtime keeps, and throws `LocaleFileException` where
the runtime refuses the file. `Inspect` gives the file as written:

```csharp
using Forma.Framework.Localization.Files;
using Forma.Framework.Localization.Json;

using var stream = File.OpenRead("Components/.locales/he.json");
var inspection = new JsonLocaleFileFormat().Inspect(stream, "he.json", "he");

foreach (var finding in inspection.Findings)
{
    var start = finding.Span.Start;
    Console.WriteLine($"{start.Line}:{start.Column} {finding.Id}: {finding.Message}");
}
```

| Member | What it gives |
| --- | --- |
| `Members` | The file's members in the order it writes them, duplicates included, each with its name, its key, the kind and text of its value, a section's own members, and where its name and value are written. |
| `Findings` | Each thing the file writes wrongly: an identifier such as `Json.ValueNotText`, a kind shared by every format, whether the runtime refuses the file for it, the message the read throws, and where it is written. |
| `IsComplete` | Whether parsing reached the file's end; where it stopped, the members hold what came before. |
| `Acceptance` | Whether the runtime accepts the file: `Accepted`, `Refused`, or `CultureUnchecked` where no culture is given. |
| `File` | The file the read gives, where the runtime accepts it. |

A place is a line and a column, both counted from 1, the column in UTF-16 code units. The findings stand in the order
the read ranks them, and the read throws the message of the first that refuses the file.

## The format's declaration

The package declares the format once, with the `LocaleFileFormat` item in its project file. The build derives the
rest from it:

- `LocaleFileFormatAttribute` in the assembly, naming `JsonLocaleFileFormat` and the extension `.json`, which a tool
  reads from the assembly's metadata without running its code.
- The item in the build file the package carries under `buildTransitive`, which reaches every project referencing the
  package, directly or through another.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
