# Forma.Framework.Localization.Runtime

The runtime for `Forma.Framework.Localization`. It reads localized strings from locale files, in every locale file
format the application's build records, embedded in the assembly whose types they localize, from the locale packs the
application references, and from the host's own `.locales` folder, and serves them through `IStringLocale<T>`.

## Install and register

An application installs the runtime and the format its locale files are written in, such as JSON:

```pwsh
dotnet add package formaui-net.Framework.Localization.Runtime --prerelease
dotnet add package formaui-net.Framework.Localization.Json --prerelease
```

```csharp
using Forma.Framework.Localization;
using Forma.Framework.Localization.Runtime;

builder.Services.AddFormaLocalization();

// or, with settings
builder.Services.AddFormaLocalization(new LocalizationOptions
{
    Diagnostics = builder.Environment.IsDevelopment() ? new() : null,
});
```

That registers `IStringLocaleFactory` and `IStringLocale<T>` as singletons, with `TryAdd`, so a host that registered
either first keeps its own. It also finds the locale packs the application references, and the locale file formats
its build records. The settings are `Forma.Framework.Localization`'s `LocalizationOptions`.

The runtime names no format. An application reads the formats of the packages it references, directly or through
another package such as a locale pack, and no other, so one whose files are all written in another format carries no
JSON. [`Forma.Framework.Localization`'s README](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization/README.md#locale-files-in-another-format)
sets out how a format declares itself.

## Localizing a type

Put a file for each culture in a `.locales` folder beside the type, named for the culture. In JSON:

```text
Uploads/UploadStatus.cs
Uploads/.locales/es.json
Uploads/.locales/he.json
```

```json
{
  "$localization": "SchemaVersion: 1.0.0; Culture: es;",
  "UploadStatus": {
    "Saved": "Guardado",
    "Stored {Stored} of {Total}.": "Se guardaron {Stored} de {Total}.",
    "[$ plural; one: # file; other: # files; $]": "[$ plural; one: # archivo; other: # archivos; $]"
  }
}
```

The build embeds each file by the `$localization` entry it opens with, so the project names none of them.

Then look each string up by its source text:

```csharp
using Forma.Framework.Localization;

public sealed class UploadStatus(IStringLocale<UploadStatus> locale)
{
    public string Progress(int stored, int total)
        => locale["Stored {Stored} of {Total}.", stored, total];

    public string FileCount(int count)
        => locale["[$ plural; one: # file; other: # files; $]", count];
}
```

Under `es`, `Progress(3, 9)` renders `Se guardaron 3 de 9.` and `FileCount(1)` renders `1 archivo`; under `en` they
render `Stored 3 of 9.` and `1 file` from the keys themselves. `Forma.Framework.Localization` documents the hole,
plural and gender syntax, where else a file may sit, and how a host overrides one, and
[`Forma.Framework.Localization.Json`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization.Json/README.md)
the JSON file.

## How a lookup resolves

A lookup walks the locale's UI culture, `CultureInfo.CurrentUICulture` unless the locale was bound to another through
`WithCulture`, out through its parents, taking the first culture whose files carry the key: an `es-419` reader gets
the `es` entry where no `es-419` file has one.

Within a culture, the assembly's own files are read first, then the locale packs, then each client the application
names, then the application's own files, then the folder beside it, each overriding the one before. Each file is read
through the format its extension names, and the formats take no precedence over one another.

Within one of those sources, two files giving a key different texts are a conflict, whatever their formats, settled by
the file whose name sorts last and logged once as a warning. Each file is read once per factory.

## Finding what is missing

`Diagnostics` checks every lookup and logs, as a warning, each key it doesn't find an entry for:

```csharp
builder.Services.AddFormaLocalization(new LocalizationOptions
{
    Diagnostics = builder.Environment.IsDevelopment() ? new() { Cultures = ["he", "es"] } : null,
});
```

`new()` checks a lookup in the culture it is made in, and `Cultures` in each culture it names as well, so a session in
English finds what Hebrew and Spanish lack. A culture of the source language is left unchecked, since the key is its
text, and a name that isn't a culture throws `ArgumentException`.

A key resolves as the lookup resolves it: through the culture's parents, every source, shared entries and `null`
entries, so an `es-419` lookup that `es` answers, or a text equal to its key, is found. Each miss is logged once per
factory, as the broadest part of its location that the culture and the cultures it falls back to don't hold an entry
for:

| Event | Id | Logged where |
| --- | --- | --- |
| `AssemblyNotLocalized` | 5 | No source holds an entry for any of the assembly's types. |
| `TypeNotLocalized` | 6 | The assembly holds entries, and the type doesn't, its shared entries included. |
| `KeyNotLocalized` | 7 | The type holds entries, but not for the key. |

Each carries `Assembly`, `Type`, `Key` and `Culture` as fields, the type and key those of the lookup that found the
miss, so a test run can fail on these three events. A file that a culture `Cultures` names can't read is logged once
for each type as `LocaleFileNotRead`, event 8, with `Assembly`, `Type`, `Culture` and the `Reason`, and leaves the
lookup's text as it is.

All four are logged under `Forma.Framework.Localization.Runtime.StringLocaleFactory`. A plural argument that isn't a
count is a warning as well, event 1, and so is a gender argument that is neither an enum nor a string, event 9, both
under `Forma.Framework.Localization.Language.LocaleExpressionEvaluator` and logged at `Debug` without `Diagnostics`.

The checks see the lookups that run, so a clean run covers the strings those lookups reached. They check the locales
`StringLocaleFactory` makes.

## Outside the container

```csharp
using Forma.Framework.Localization;
using Forma.Framework.Localization.Json;
using Forma.Framework.Localization.Runtime;

var factory = new StringLocaleFactory(new LocalizationOptions
{
    LocaleFileFormats = [new JsonLocaleFileFormat()],
    LocalesPath = string.Empty,
});

IStringLocale locale = factory.Create(typeof(UploadStatus));
```

A factory constructed this way reads only the formats and the locale packs its options name, in `LocaleFileFormats`
and `LocalePacks`; with no format it reads no locale file.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
