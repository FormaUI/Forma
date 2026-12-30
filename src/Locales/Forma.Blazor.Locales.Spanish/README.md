# Forma.Blazor.Locales.Spanish

The Spanish localization of Forma, as a locale pack: a package of locale files alone, carrying the
Spanish strings of `Forma.Blazor`, `Forma.Blazor.Authorization`, `Forma.Blazor.Charts`, `Forma.Blazor.Composer`,
`Forma.Blazor.DataView`, `Forma.Blazor.Explorer`, `Forma.Blazor.Maps` and `Forma.Blazor.Server`. Installing it is all an application does to show Forma's components in
Spanish. The strings are written in Latin American Spanish and address the reader as *tú*.

## Install

```pwsh
dotnet add package formaui-net.Blazor.Locales.Spanish --prerelease
dotnet add package formaui-net.Framework.Localization.Runtime --prerelease
```

Reference the pack from the application itself. The package records the pack in the application
when it builds, and `AddFormaLocalization()` reads it:

```csharp
using Forma.Blazor;
using Forma.Framework.Localization.Runtime;

builder.Services.AddFormaLocalization();
builder.AddFormaServerIntegration();
```

Forma's strings then appear in Spanish wherever the culture state's UI culture is `es` or a culture
beneath it, such as `es-419` or `es-MX`. The pack carries strings for each of these
assemblies, so it serves whichever of them the application installs.

## Rewording a string

An application's own `.locales` folder overrides the pack. A file there, in a folder named for the
assembly and laid out by the type's namespace, holds only the keys it changes:

```text
.locales/Forma.Blazor/Components/Bars/es.json
```

```json
{
  "$localization": "SchemaVersion: 1.0.0; Culture: es;",
  "FormaSelectionToolbar": {
    "Clear Selection": "Quitar Selección"
  }
}
```

[`Forma.Framework.Localization`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Localization/README.md)
documents how a host lays out its files and copies them to the output, and how a class library or
a test names a pack in `LocalizationOptions.LocalePacks`.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE). The
countries' names the world map shows come from [Unicode CLDR](https://cldr.unicode.org), under the Unicode License,
whose notice the package carries in
[`THIRD-PARTY-NOTICES.md`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Locales/Forma.Blazor.Locales.Spanish/THIRD-PARTY-NOTICES.md).
