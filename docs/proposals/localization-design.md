# Forma Localization Design

## Scope

How localized strings are read from locale files and resolved. Authoritative for the entries
every file is read into, the default reading of a file's place and name, the paths a project may
state instead, the `.locale.json` config that shapes reading, the locale packs an assembly's
strings may ship in, the order entries apply in, how the runtime reports a lookup that doesn't
find an entry, how a tool inspects a file through the runtime's own parser, and how code written against
Microsoft's `IStringLocalizer` reads them. The contract a component reads strings
through, holes, plural and gender forms and the file format are the `Forma.Framework.Localization` README's;
the checks run over the files are the [Locali](https://github.com/FormaUI/Locali) linter's,
`dotnet locali`.

## Purpose

A project lays its locale files out the way that suits it: a `.locales` folder beside each
namespace's code, one folder per culture holding a file per namespace, a file per type, or a layout
it brings from another system. Which layout it chose never changes what a file means, which text
wins, or what the linter reports.

Forma answers this with one model, the **entry**: a culture, an assembly, a type and a key,
with the text the type shows for that key in that culture. Reading turns every file into
entries, by the default reading or by paths the project states, and reading is the one step
that knows a file's place or name. Everything after it works on entries alone: finding a
string, deciding which source wins, reporting a conflict, listing a type's strings, and the
linter's rules about coverage and holes. An entry remembers the file it came from only to name
it in a message.

## Locales

A locale provides text for a culture. Each entry identifies the assembly, type, and key the text belongs to:

```text
culture · assembly · type · key → text
es · Forma.Blazor · Forma.Blazor.Components.Bars.FormaToolbar · "Bold" → "Negrita"
```

| Part | What it is |
|---|---|
| Culture | The culture the text is for, as .NET names it: `es`, `es-419`, `zh-Hant`. |
| Assembly | The assembly the type lives in. |
| Type | The type's full name. |
| Key | The text the type looks up, written in the source language. |
| Text | What the type shows for the key in the culture, or the key itself where a file declares the source text right with a JSON `null`. |

The assembly is part of what a locale entry is for, because a type's full name doesn't identify its assembly:
`Forma.Blazor.Components.Bars.FormaToolbar` lives in `Forma.Blazor`, and
`Forma.Blazor.Components.DataView.FormaDataGrid` in `Forma.Blazor.DataView`, two assemblies whose
types share the start of a namespace. The runtime looks a type's strings up assembly by assembly.

An entry also has a **source**, the place that ships it: the type's own assembly, a locale
pack, an application, or the folder beside the running application. The source decides precedence,
which [Precedence](#precedence) sets out.

A source reads an assembly's files for a culture once, at the first lookup that needs them, and
keeps the entries they hold. The first lookup in a culture therefore reads every file the
assembly has for it; every later lookup in that culture finds an entry already read.

A culture's satellite assembly found missing is missing for the factory that looked, since
WebAssembly loads a culture's satellites when the culture is chosen, and a miss remembered longer
could hide one loaded since. A locale bound to a culture keeps what it read for that culture and its
parents itself, one for each component that binds one, since a cache shared by every component of a
type would be keyed by culture instances, which a host can create without end.

## Reading a file

A file is read into entries by its place, its name and its sections. Every source applies the
default reading below, unless a project states [paths](#paths) for its own files.

A file's name is read once, into its **canonical name**: its culture and the parts of the name it
spells, a folder and a dot alike, a folder of locale files left out. Everything after that reading
works on canonical names and the entries read at them, so `Uploads/.locales/he.json`,
`Uploads.he.json`, `.locales/he/Uploads.json` and `.locales/Uploads/he.json` in `Contoso.App` all
have the canonical name `he` · `Contoso.App.Uploads`, and files with one canonical name are read
together, as one file would be. A file keeps the name its source knows it by, its resource name in an
assembly or its path in a folder, only to name it in a message.

1. **Culture.** The first part of the name that is a culture, a folder or a part of the file's
   name: `.locales/es/Accounts.Admin.json`, `.locales/es.json`, `FormaToolbar.es.json`. A part
   repeating that culture is the culture again, so `.locales/es/es.json` is the root's file as
   `.locales/es.json` is, and `.locales/es/Accounts.Admin.es.json` names `Accounts.Admin` as
   `.locales/es/Accounts.Admin.json` and `.locales/Accounts.Admin.es.json` do. A part that is
   another culture is part of the name, so `.locales/es/he.json` names `he`, and the linter
   reports it. A culture is written as .NET names it and compared exactly, so the type `He` is
   never the culture `he`, and the linter reports a part of a name that is a culture in another
   case and names no type, as `ES` is.
2. **Name.** The folders from where the assembly's names begin, which [Roots](#roots) sets out,
   down to the file, then the file's name, leaving out folders of locale files, the culture and the
   extension. A folder of locale files is `.locales` unless the assembly's `localesDir` names
   another. A folder and a dot separate a name alike, so `Components/Bars/.locales/es.json`,
   `.locales/es/Components.Bars.json` and `.locales/es/Components/Bars.json` all name
   `Components.Bars`.
3. **Assembly.** The name counts from the assembly's root namespace, so `Components.Bars` in
   `Forma.Blazor` names `Forma.Blazor.Components.Bars`. In an application or a pack, a name that
   starts with an assembly's name holds that assembly's strings, which
   [Another assembly's strings](#another-assemblys-strings) sets out.
4. **Sections.** A file's name is a prefix of a type's full name, and its sections complete it, one
   segment or several at a time: a file named for `Components.Bars` holds a `FormaToolbar` section,
   a file named for `Components.Bars.FormaToolbar` holds that type's keys directly, and the root's
   file can hold `Components.Bars.FormaToolbar` as one section. A section whose name starts with
   `@.` completes the name from the root namespace instead, wherever its file sits. A file's
   `$shared` section holds keys every section of the file reads unless the section gives its own.

The parts of a name are the parts of a type's full name: namespace segments, a containing type's
name for a nested type, and the type's own name last. A folder is a namespace, never a type: a
type's own file is named for the type, as `Components/Bars/FormaToolbar.es.json` or
`.locales/es/Components.Bars.FormaToolbar.json` is. The runtime reads a folder named for a type all
the same, and the linter reports it.

A name can fit two readings. In an application whose root namespace is `Epica.App`,
`.locales/es/Forma.Blazor.Components.Bars.json` names the application's own
`Epica.App.Forma.Blazor.Components.Bars` and `Forma.Blazor`'s `Components.Bars` alike. A lookup
reads a file for the type it looks up, so each reading applies where its type exists, and the
linter reports a name that fits both.

### Another assembly's strings

An application words other assemblies' strings its own way, and adds languages they don't ship, in
files whose names start with the assembly's name. The culture folder sits before the assembly's name
or after it, and the name goes on from that assembly's root namespace:

```text
.locales/es/Forma.Blazor/Components.Bars.json      { "FormaToolbar": { "Bold": "Negritas" } }
.locales/Forma.Blazor/es/Components.Bars.json      the same
.locales/Forma.Blazor/Components/Bars/es.json      the same
.locales/es/Forma.Blazor.DataView.json             { "FormaDataGrid": { "Sort By": "Ordenar Por" } }
```

The last file names `Forma.Blazor.DataView`, whose root namespace is
`Forma.Blazor.Components.DataView`, so its section names
`Forma.Blazor.Components.DataView.FormaDataGrid`. A pack writes its files the same way, every name
starting with an assembly's.

Rewording another assembly's strings is an application's choice, so the runtime reads such names in
an application and in a pack, and the linter reports one in a library.

An assembly named for a culture would make `.locales/es/` both a culture folder and that assembly's
folder, and since an embedded file's name starts with the project's root namespace, a root namespace
with a part that is a culture, `Contoso.my.Widgets`, would give every file the project embeds that
culture. The culture wins, and the linter reports the root namespace where the assembly is built,
the assembly's name unless the project names another.

## Paths

A project may state another layout as paths in its `.locale.json`, which replace the default
reading for its files. A path is notation, as the default reading is: it says where a file sits and
how its name spells a type's, and what a file read by it holds is the same entries. A path
reads a layout the default reading has no rule for, such as a culture inside a folder's name,
`strings-es/Accounts.Admin.json`, read by `$RootDir/strings-$Culture/$AnchorName$Extension`.

A path runs from the source's root to a file, written with `/` between folders and tokens for
everything that varies:

| Token | Value |
|---|---|
| `$AssemblyName` | The name of the assembly the type being read lives in. |
| `$RootNamespace` | The root namespace names are counted from. |
| `$RootDir` | Where the source's names begin, which [Roots](#roots) sets out, written with `/` between folders. |
| `$AnchorName` | The name the file stands for, its segments joined with `/`, or with `.` in a name it reads; empty at the root. |
| `$ParentName` | The name's segments but the last, joined with `/`, or with `.` in a name it reads; empty at the root and one level below it. |
| `$CurrentName` | The name's last segment; empty at the root. |
| `$LocalesDir` | The name of a folder of locale files, `.locales` unless `localesDir` says otherwise. |
| `$Culture` | The culture the file is for, such as `he` or `es-419`. |
| `$Extension` | The extension of a format the source reads, such as `.json`; a path matches a file of each format, which that format reads. |

A token is `$` followed by a PascalCase name and ends at the first character that is not a letter,
so `$Culture$Extension` is two tokens. `$$` is a literal `$`, as it is in keys. A path names each
token at most once and names `$Culture` and `$Extension` exactly once, and a path naming a token
that does not exist is rejected where it is read. A token's value is written with `/` between
folders too, so `$LocalesDir` may name a nested folder.

A path matches a name as it is written, and every source's names are paths: a `/` the path writes
is a folder, and the segments `$AnchorName` and `$ParentName` stand for are separated by a folder or
a dot, as a name's parts are in the default reading, so `strings-es/Accounts.Admin.json` and
`strings-es/Accounts/Admin.json` both stand for `Accounts.Admin`.

A path spells the whole name its file stands for: it names `$AnchorName`, optionally with
`$CurrentName`; or `$ParentName` together with `$CurrentName`; or none of the three, and then stands
for the root alone. The tokens `$RootDir`, `$AnchorName`, `$ParentName` and `$CurrentName` can be
empty. An empty one takes the separator before it with it, so `$RootDir/$AnchorName.$Culture` is
`$RootDir.$Culture` at the root, and a name never starts with a separator. A path naming
`$ParentName` does not apply at the root, which has no parent.

A path that names `$AssemblyName` reads the strings of whichever assembly the type being read lives
in, so in an application it reads other assemblies' strings as well as the application's own.

## Embedded files and resource names

The build embeds every locale file itself, through the targets the library ships and the tasks they
run, compiled from a C# file beside them, so a project names none. A locale file is a file of a
format the build knows carrying the `$localization` entry, as
[a format declares itself once](#a-format-declares-itself-once), so the build finds the
files by that entry wherever they sit in the project, outside its build output and outside any
folder whose name starts with a dot but the folder of locale files the assembly's `localesDir`
names, `.locales` by default, and embeds each once.

An embedded file is known by its resource name: the project's root namespace, a `/`, then the
file's path, as `Forma.Blazor/Components/Bars/.locales/he.json`, with `/` between folders on every
platform; a pack's names are its paths alone. A resource name is a path, as a file's name in a
folder is, so every source holds names of one kind. The build names every file this way itself,
since the SDK's own naming would make every folder a dot and a culture folder `es-419` into
`es_419`, and it embeds the assembly's `.locale.json` as the root namespace, a `/` and
`.locale.json`. Two files whose paths differ only where one has a folder and the other a dot,
`Uploads/UploadStatus.he.json` and `Uploads.UploadStatus.he.json`, are two resources, read together
as any two files of one canonical name are. An assembly embeds one resource under a name, so two
files given one name, as an item of the project's own can give a locale file's, fail the build.

A file the project embeds through an item of its own is left to that item, under the name the item
gives it. The SDK's naming makes every folder a dot, as `Contoso.App.Uploads..locales.he.json`, which
the default reading reads as it reads a path, since a folder and a dot separate a name alike; a
stated path and an application's names for other assemblies match folders, so a file either of them
reads is given its folders, as the build gives them. A file an item in the project file copies
beside its output stays a file there; an embedded file is no content, so a server never also copies
it.

A culture's satellite assembly holds a file the SDK moved there without its culture, which the SDK
takes only from just before the extension, as in `Bars.he.json`, and holds a file an item named
under that name, culture and all. A source lists a satellite's files under the names they would
carry in the assembly itself, and leaves out a name holding another culture than the satellite's.

## Locale file formats

A locale file format reads one kind of file into the entries every source holds. JSON is one format, and a third party
adds another without Forma or a tool such as Locali knowing of it beforehand: the contract, the runtime and the build
name no format, and each format declares itself.

### A format is a package of its own

Localization ships as three kinds of package:

| Package | What it holds |
| --- | --- |
| `Forma.Framework.Localization` | The contract: the locale a component reads strings through, the format a locale file is read through, the sources files are read from, and the build that embeds every format's files |
| `Forma.Framework.Localization.Runtime` | The factory an application registers with `AddFormaLocalization()`, which reads every format the application's build records |
| `Forma.Framework.Localization.{Format}` | One format: its type, implementing `ILocaleFileFormat`, and its declaration. `Forma.Framework.Localization.Json` is JSON's |

A format's package references the contract alone. A library references the format its own locale files are written
in, since the application hosting it reads them through that format, so Forma's libraries reference JSON's package.
An application reads the formats of the packages it references and no other, so one whose files are all written in
YAML carries no JSON.

### A format declares itself once

A format declares itself with one `LocaleFileFormat` item in its own project file:

```xml
<ItemGroup>
    <LocaleFileFormat Include=".yaml" Marker="(?m)^\$localization\s*:" ImplementationType="Contoso.Localization.Yaml.YamlLocaleFileFormat" />
</ItemGroup>
```

- **`Include`** is the format's extension, written exactly as the format's `Extension` gives it, case and all, since
  the runtime matches a resource's name to it as written.
- **`Marker`** is a regular expression the format's locale files match where they write the `$localization` entry,
  run once over a file's whole text, so a marker anchored to a line's start opens with `(?m)`.
- **`ImplementationType`** is the full name of the format's type, which reads its files. The type is public,
  implements `ILocaleFileFormat`, has a public parameterless constructor, and is compiled in the project that declares
  the item.

The item is the format's only declaration, and the library's build derives everything else from it:

1. **The format's assembly** carries `LocaleFileFormatAttribute`, naming the implementation type and the extension,
   for a tool reading metadata, as [a format declares itself to tools](#a-format-declares-itself-to-tools) sets out.
   The build writes it for each item the project file itself declares.
2. **The format's package** carries the item in the build file it ships under `buildTransitive`, so the item reaches
   every project that references the package, directly or through other packages. The build writes that file,
   `buildTransitive/{PackageId}.props`, so a format package's own build logic goes in `{PackageId}.targets` beside it.
3. **A project referencing the format's project** asks it for its formats through its `GetLocaleFileFormats` target,
   since a package's build files never reach a project reference. A project answers with its own formats and those
   its references bring, so a format reaches through project references as it reaches through packages, and the
   referenced project needs no build to answer.

A project's formats are the items that reach it by these routes, and `GetLocaleFileFormats` returns them. Identical
declarations, one extension, marker and implementation type, reaching a project by several routes are one. A package
referenced without its build assets brings no format: the project neither embeds that format's files nor records it,
though it references the format's assembly. A project referenced without its assembly, as
`ReferenceOutputAssembly="false"` references one, brings none either.

Each question the build asks a referenced project, for its formats here and, as later sections set out, for a client's
files and for a pack's name, is declared as the SDK declares its own, with the questions its answer asks in turn. A
build of the project graph in isolation, as `-graph -isolate` runs one, then builds each answer ahead of the question.

An extension starts with a dot and names no folder or wildcard, a marker is a regular expression .NET reads, and an
implementation type is a full name C# writes, its namespaces and its name joined with dots. The build embeds a file as
the format's where its name ends with the extension as written, so a file whose extension differs in case is no
format's, on Windows as on Linux. Two distinct declarations whose files could share a name, one's extension the
other's or ending with it, compared without case, as `.json` and `.strings.json` are, fail the build, and so do two
naming one implementation type for two extensions, since a type reads the one extension its `Extension` gives. A
declaration breaking any of these rules fails it too, and each failure names the file that declared the format.

The build runs no format's code, so the runtime checks that an item's extension is its type's `Extension` as it
creates the format, and a tool checks it as it loads one.

### The build embeds every format's files

The library's build is the one step that finds, names and embeds locale files, for every format alike. It gathers the
files of each of the project's formats, keeps those its marker matches, and names, embeds and holds them to a pack's
cultures by the rules of [embedded files and resource names](#embedded-files-and-resource-names), with the format's
extension in the place `.json` takes. It embeds each file as written, so a format reads the bytes it was written in,
even where its extension is one the SDK compiles, as it compiles a `.resx` file into a binary stream. A format's
package adds no target of its own, and a locale pack carries a format's files once it references that format's package.
A project with no format embeds no locale file.

### The runtime reads every format the application's build records

An application's locale files and its libraries' may be written in several formats at once, Forma's own in JSON beside
an application's in another, so the runtime reads every format the application's build records, and reads each file
through the format its extension names.

- **The build records the formats.** An application's build, and any executable's, writes
  `LocaleFileFormatReferenceAttribute` into its assembly for each of its formats, naming the implementation type and
  the extension, as it records the locale packs it references, so an entry assembly the runtime reads, a test runner's
  among them, reads its packs through its formats. The attribute holds the type itself, so the application compiles
  against the format's assembly and trimming keeps the type and its constructor. A format whose assembly the project
  doesn't compile against fails the build before the compiler meets its type, naming the project or the package to
  reference: a format a referenced project takes from its own reference, where `DisableTransitiveProjectReferences`
  keeps that reference from the compile, or from a package it takes with `PrivateAssets="all"`. The build knows a
  format's assembly by its file name, which the format's package's build file and its project's answer carry, and
  looks for it among the files the compile references, which every compile lists, WPF's temporary assembly's among
  them. A host writes no code to read a format: it references the format's package.
- **The runtime creates each format once.** `AddFormaLocalization()` reads the recorded formats with the
  application's packs, each type once, creates each through its constructor, and refuses a format whose `Extension`
  isn't the extension its declaration gave, naming both. `LocalizationOptions.LocaleFileFormats` names formats beside
  them, for a factory a host creates itself, and a format it names stands in place of the one the build recorded of
  its type, so a host's own instance keeps its settings. A factory with no format reads no locale file, and logs a
  warning saying so once it is created.
- **A server reads its client's files through its own formats.** The formats are the server's build's record, and
  the client's formats reach the server as they reach any project referencing the client, through the client's
  package or its project.
- **Every source reads every format.** A file is read through the format whose extension its name ends with, and a
  name ending with none is no locale file.
- **No format takes precedence over another.** No two formats' extensions overlap, so at most one format reads any
  name, and the order formats are recorded or named in changes nothing. Files of one canonical name are read together
  whatever their formats, by the [precedence](#precedence) every file follows: a JSON file and a YAML file giving one
  entry two texts are a conflict, as two JSON files are, and a later source wins over an earlier one whatever their
  formats.
- **Two formats claiming the same files are refused,** by the rule the build applies, where the source is created.

## The application's files

An application's locale files for other assemblies are a source of their own, after every pack,
read beneath the application's root by names starting with an assembly's name, its own folder of
locale files left out; its files for its own types are its assembly's own, read first, as every
assembly's are. The application's root is a folder, the one its `.locale.json` sits in or, where it
has none, the root namespace its build names its files under, which the build records on the mark it
writes into the application, so its names for other assemblies begin with that root and a `/`, as
the build names them, whatever the application's own name. A file the application embeds through an
item of its own for another assembly is read only under a name of that form: the default reading
would read the SDK's name for it, with every folder made a dot, but this source never finds it. An
application is a WebAssembly client, a server built on the Web SDK, or a Blazor Hybrid or .NET MAUI
application, which the build knows as a project referencing its platform's web view package, WPF's,
Windows Forms' or MAUI's, or setting `UseMaui`, its output an executable or, on Android, the project
the Android SDK marks as an application. A WebAssembly client has no file system to read a folder from and an application MAUI
packages has none beside it, so the application's files are embedded as every assembly's are.

A Web App's server renders its client's components too, so it reads its client's files as well as
its own. As the server builds, it asks each project it references whether that project is an
application that embedded locale files, and records each one that did with
`LocaleReferenceAttribute`, naming its assembly; the server reads them before its own.

The runtime finds the application by its entry assembly where the entry assembly's build marked it
as the application, which only an application's build does. Where the entry assembly is unmarked,
as a test runner's is while it hosts the application under test, or absent, as under a native host
such as .NET for Android's or iOS's, it finds the application among the loaded assemblies as each
one its build marked, and reads what an unmarked entry assembly recorded after them.

After the application's own files it reads the folder beside the running application, which
`LocalizationOptions.LocalesPath` names, `.locales` beside the application by default. No build
fills that folder; a host places files in it to change a string without building again, and it has
the last word. The folder is read by the same rule, its names paths as an assembly's are. A
folder whose name starts with a dot is hidden from a default listing on Linux and macOS and is read
like any other.

## Roots

Reading needs two things: where an assembly's names begin, which `$RootDir` stands for, and the
root namespace names are counted from, which `$RootNamespace` stands for. The assembly's
`.locale.json` fixes both, and it sits at the assembly's root: embedded at the project's root, so
its resource name is the project's root namespace, a `/` and `.locale.json`, and nowhere else. An assembly
has one config file, so a second one anywhere among its files is refused, and the linter reports
one embedded beneath the root.

`$RootDir` is where that file sits, the project's root namespace as the build spells it, unless the
file names `rootDir`: a folder beneath it, written with `/`, where the assembly's names begin, so
`Strings` begins them at the root namespace followed by `Strings`, and the `Strings` folder is
never part of a name. The root namespace is the file's `rootNamespace`, or the assembly's name when
it names none. An assembly with no `.locale.json` is rooted at the project's root namespace, and its
root namespace is its name.

A name starting with another assembly's name goes on from that assembly's root namespace, which the
runtime carries over from the assembly's own embedded `.locale.json`. The root namespace is the
assembly's fact, stated once: an application states nothing about another assembly's names, and a
`.locale.json` laid beside its files for another assembly configures nothing, which the linter
reports.

A type whose name does not start with the root namespace is read by its full name, with the root
namespace left empty, so a file laid out by such a type's namespace spells its whole name. A type
outside any namespace belongs to the root.

A `.locale.json` applies to the whole assembly and nowhere else. Nothing above it is layered under
it and nothing beneath it overrides it, because it is a runtime file the assembly ships rather than
a compile-time file a tree cascades, as `.editorconfig` does.

## Locale packs

An assembly may embed its own locale files, and an application its own. A **locale pack** is a
third source beside them: an assembly carrying locale files for the types of *other* assemblies,
shipped as its own package.

What a pack is for is a language that need not be in the assembly it localizes. Forma's own
localizations ship in packs, one per language, so a host installs the languages it wants and the
assemblies it installs carry the language their keys are written in. A host that would rather
embed its own strings does so as with any library.

### A pack is an application's strings for other assemblies, shipped as an assembly

An application's files for other assemblies start every name with an assembly's name. A pack is
that arrangement embedded in an assembly of its own, so it is read by the same rule and needs no
mechanism of its own:

```text
Forma.Blazor/Components/Bars/he.json
Forma.Blazor/Components/Inputs/.locales/he.json
Forma.Blazor.Composer/he.json
Forma.Blazor.Explorer/he.json
```

Each file is embedded under its own path, which is the name the runtime reads it by, so a pack's
resource names spell the tree a reader sees in the repository. A pack holds no
`.locale.json`: where an assembly's names begin is that assembly's own fact, stated once in the
assembly, and each name goes on from the root namespace the runtime carries over.

A pack declares what it carries, as `<LocalePackCulture>he</LocalePackCulture>` or several
separated by semicolons, and the build refuses a pack that declares nothing and a file of any
culture but the declared, taking a file's culture as the runtime does, from a culture folder or the
file's name, so one package is one language by construction. The declaration is written into the
assembly as metadata, where a tool reading a built pack finds it. The runtime reads a pack for one
culture at a time, so a pack holding no file for a culture yields nothing for it. The build refuses
a pack that embeds no locale file at all, as one referencing no format's package does.

### A pack's name means nothing to the runtime

A pack is found by name and read by its resources, and no part of either is parsed for meaning. An
assembly named `Forma.AddOns.Resources.Office.Locale.Chinese`, one named
`Forma.AddOns.Resources.Office.Chinese` and one named for nothing in particular are read
identically, and a pack for Forma's assemblies can be published by someone Forma has never heard
of. Which assemblies a pack localizes is said by the names of its files and nowhere else.

Forma's own packs are named `Forma.Blazor.Locales.{Language}`, for the product family they carry.
Forma owns every assembly it localizes, so one package per language is one thing for a host to
install: a pack carries as many assemblies' strings as it has files for.

### An application names its packs, not a library

The attribute that records a pack is written into the project holding the reference, and the packs
that are read are the ones the application names, found as
[the application's files](#the-applications-files) describe. Which languages ship is therefore the
application's decision and cannot be made for it by a library it installs, so a library never
references a pack.

A class library that references a pack is stamped itself rather than stamping the application, so
its pack is not found from the application. A host arranged that way names its packs through
`LocalizationOptions`, which is also how a test that renders components without hosting an
application reaches a pack.

### Finding a pack

A pack declares no type, so nothing a host writes names one. The compiler therefore records no
reference to it, `GetReferencedAssemblies` never lists it, nothing loads it, and a trimmed publish
deletes it. Referencing a pack is a fact of the build, and the build is where it has to be written
down.

A project is a pack because it says `<IsLocalePack>true</IsLocalePack>`, which ships with the
library and makes a project of nothing but locale files into one, whoever writes it. A pack's
package then carries a targets file, which MSBuild imports into the project referencing it. It
stamps that project with an assembly attribute naming the pack, and roots the pack for the trimmer.
The application's own assembly then says which packs it was built against, in its own metadata, and
`AddFormaLocalization` reads those attributes and loads each pack named. A host writes one
`PackageReference` and no code. A pack named in an attribute but missing from the output is
reported and left out, so a deployment that lost a language still renders in the language its keys
are written in.

A host can keep a pack in its own solution and reference its project instead. A project reference
imports no targets file, so the library's own targets ask each project whose assembly the
application references whether it is a pack, and stamp and root each one that is, as a pack's
package does. They do it before the assembly's attributes are written and again before a publish,
which can trim without compiling, as a server publishing its client does.

## Configuration

### `.locale.json`

The runtime's config file carries the runtime's keys and nothing else. The linter reads it through
the runtime's own reader, so the two can never disagree about what a file holds, and keeps its own
`localeSources`, `ignoreDiagnostics` and `excludeFiles` in `.locali.json`, which the runtime never
reads. The keys:

| Key | Value |
|---|---|
| `rootNamespace` | The root namespace the assembly's names are counted from. |
| `rootDir` | The folder beneath the assembly's root where its names begin, written with `/`: `Strings`, `Localization/Strings`. |
| `localesDir` | The name of a folder of locale files, which `$LocalesDir` stands for. |
| `paths` | The paths the assembly's files are read by, in order, replacing the default reading. |

```json
{
  "rootNamespace": "Forma.Blazor.Components.Composer.Plugins"
}
```

A file applies to every file of its assembly, and an assembly with none reads by the defaults. The
runtime passes over a key it does not read, so a file written for a later runtime still loads; the
linter reports such a key, since a misspelled one steers nothing. An assembly's `.locale.json` sits
at the project root, and the build embeds it whenever it is there.

### `$localization`

A locale file's metadata entry carries facts about the file, `SchemaVersion`, `Culture`, `Author`
and `Revision`, and nothing that steers reading. What a file holds is its place's and its name's to
say, so a file declares no root and no path of its own.

## Precedence

For one type, one key and one reader's culture, the text is chosen in this order:

1. **The culture.** The reader's culture, then each of its parents: `es-419`, then `es`. A more
   specific culture wins over a later source, so an `es-419` reader sees a library's `es-419` text
   over an application's `es` text.
2. **The source.** The type's own assembly, then each locale pack in the order the application's
   attributes name them, then the clients the application names in the order its attributes name
   them, then the application itself, then the folder beside the running application. A later
   source wins, so an application rewords a library, and a pack overrides what the assembly ships,
   since a host installing a pack asked for it.
3. **Within one source,** an entry given two different texts is a conflict, whatever files and
   layouts gave them. The linter reports it as an error, and the runtime keeps the text from the
   file whose name sorts last, ordinally, so the outcome never depends on the order files are
   found, and logs the conflict once as a warning naming both files, for a host that runs no
   linter. Two files giving one entry the same text aren't a conflict.
4. **Within one file,** what the file's own rules say: a section's own key wins over the file's
   `$shared` one, and a deeper node's shared entries over a higher node's.

## Diagnostics

An application can have the runtime check the lookups it makes, in the culture each is made in and in
cultures it names, through the `Diagnostics` its `LocalizationOptions` set. The setting is an option rather
than a build symbol, since the packages are built in Release, and an application turns it on where it wants
it, in development or in a test run.

A check is the lookup's own resolution asked of another culture: the culture, then its parents, every
source in its order, a type's shared entries and its own. A parent's entry, a pack's or a host's, a shared
entry and a `null` entry are each found, and a text equal to its key is an entry like any other. The
culture the lookup is made in is checked by the lookup's own answer, and every other culture is asked the
same question without the reader's culture changing or any text being rendered, so a check and a lookup
never disagree about what is found. A culture of the source language is left unchecked, since the key is
its text, and so is the invariant culture, which locale files aren't written for.

A miss is reported as the broadest part of its location that none of the sources holds an entry for, in
the culture or a culture it falls back to:

1. **The assembly,** where no source holds an entry for any of its types.
2. **The type,** where the assembly holds entries and the type doesn't, its shared entries included.
3. **The key,** where the type holds entries, but not for the key.

The broader report stands for every narrower one beneath it, so an assembly that doesn't ship Hebrew is one
report rather than one for each of its keys, and an `es-419` without files of its own misses nothing `es`
answers. Each is logged once per factory, which reads each file once, so what it has reported follows what it
has read. The three are warnings, each its own event carrying the assembly, the type, the key and the culture
as fields, since grouping explains a miss without making it matter less; a plural argument that isn't a count,
or a gender argument that is neither an enum nor a string, is a warning under the checks too, and `Debug` without
them. A file that a culture checked beside the lookup's can't read is a warning of its own, once for each type
and culture, and leaves the text the reader sees as it is: the checks report what they find without changing
what a lookup shows.

The checks see the lookups that run. The [Locali](https://github.com/FormaUI/Locali) linter checks what it
can establish before the application runs, and where the two read the same files and settings they agree;
an entry that arrives later, through the folder beside the running application, is one the runtime sees
and the linter may not.

`RequireMatchingLocalization` asks the lookup's own culture the same question and throws where it doesn't
find an entry, unless the key is the text a reader should see there: in the source language, and in the
invariant culture.

## Inspecting a file

A tool reads a locale file through the runtime's own parser, and sees the file as it is written. The
[Locali](https://github.com/FormaUI/Locali) linter reads every file this way, so the runtime and the linter can't
disagree about whether a file loads, and the linter reads any format a package ships.

### A format reads and inspects through one parser

`ILocaleFileFormat` reads a file into the `LocaleFile` the runtime keeps, and refuses one it can't read with a
`LocaleFileException`. A format may also implement `ILocaleFileInspector`, which inspects a file: it parses the file
with the same parser and keeps what the read discards.

```csharp
public interface ILocaleFileInspector
{
    LocaleFileInspection Inspect(Stream stream, string fileName, string? cultureName);
}
```

`JsonLocaleFileFormat` implements both. Its parser is generic over a recorder, a struct that receives each name,
value, section and problem the parser meets. The read passes one that records nothing, which the JIT compiles away,
so reading pays nothing for inspection, in time or in allocations. The inspection passes one that keeps everything.

### An inspection keeps the file as written

An inspection holds:

- **The members,** the root's members in the order the file writes them, duplicates included, which a tool such
  as the linter judges, since a duplicate isn't a finding. Each member gives:
  - its name, as the format decodes it, which reserved names such as `$localization` are matched against;
  - its key, the name with the `$$` escape removed, which the runtime keys entries by;
  - its kind: text, a `null`, a section, or another value, one the format writes that the runtime doesn't read, such
    as a number, a Boolean or an array;
  - its text, where it is text;
  - a section's own members, where it is a section, an empty one included;
  - where its name and its value are written, each a line and a column at its start and its end, both counted from 1
    and the column in UTF-16 code units; a section's value runs over its whole object.
- **The findings,** every problem the parser recovers from and the one it stops at, each with an identifier, a kind,
  whether it makes the runtime refuse the file, its message and where it is written. Each problem is one finding, at
  the place it names: a `$shared` nesting three sections gives one for each, and a `$localization` entry whose value
  isn't text gives the one finding the read throws for.
- **Whether parsing reached the file's end.** Where it stopped, the members hold what was read before it, and the
  finding that stopped it says where.
- **Whether the runtime accepts the file** under the culture given: accepted, refused, or, where no culture is given,
  accepted with its culture left unchecked.
- **The `LocaleFile`** the read returns, where the runtime accepts the file, its culture checked or not.

### A finding's identifier is open

A finding's identifier is a string, dotted, its first segment naming what produced it: `Metadata.CultureMismatch`
comes from the core's check of the `$localization` entry, and `Json.ValueNotText` from the JSON format. A third
party's format adds identifiers under a first segment of its own, so two producers never collide, and an identifier
keeps its meaning once it ships.

A finding either refuses the file, as one the read throws for, or is advisory: it states something the read resolves
on its own, such as a second `$localization` entry, of which the read keeps the last.

### A finding's kind is closed

Every finding has one of five kinds, which every format shares, so a tool can treat a finding whose identifier it
doesn't know by what it is. A tool analyzing a project built for another version of the runtime uses the kind to tell
what is wrong in any version from what this version merely doesn't understand.

| Kind | What the finding is | Examples |
| --- | --- | --- |
| Unreadable | Parsing stopped, and the members end where it did | `Json.Unreadable` |
| Structure | The file's shape is wrong | `Json.TrailingValue`, `Json.NotObject`, `Json.SharedNotObject`, `Json.SharedNested`, `Json.ValueNotText`, `Metadata.Missing`, `Metadata.NotText` |
| Invalid | A construct the runtime defines, written wrongly | `Metadata.Malformed`, `Metadata.SchemaVersionMissing`, `Metadata.SchemaVersionInvalid`, `Metadata.CultureMissing`, `Metadata.CultureMismatch` |
| Unrecognized | A construct the runtime defines nothing for | `Json.ReservedShape` |
| Unsupported | A construct the runtime defines, at a value this version doesn't read | `Metadata.SchemaUnsupported` |

### Inspection and the read agree by construction

For one file, culture, format and core, the two agree:

- the read refuses the file exactly where the inspection says the runtime refuses it;
- the read throws the message of the inspection's first refusing finding;
- an accepted inspection's `LocaleFile` is the read's, section for section and entry for entry.

The findings stand in the order the read ranks them: what stops parsing, then the root, then the `$localization`
entry, then the rest in the order the file writes them. The core's check of the `$localization` entry is one rule for
both: it lists its findings, and the read throws for the first that refuses.

### A format declares itself to tools

`LocaleFileFormatAttribute`, at assembly level and repeatable, names a type of the assembly that is a format, its
`ImplementationType`, and the extension its files carry, the format's own `Extension`. The build writes it from the
format's item, as [a format declares itself once](#a-format-declares-itself-once) sets out, so a format's author writes
neither attribute. `Forma.Framework.Localization.Json` carries one naming `JsonLocaleFileFormat` and `.json`.

A tool reads the attribute from the assembly's metadata without running its code, so it knows which assembly holds each
implementation before it loads any, and loads only the one a file needs. Which formats a project reads is its build's
to say, never what its references happen to hold: the formats `GetLocaleFileFormats` returns for the project, which an
application's build records in `LocaleFileFormatReferenceAttribute`. A tool creates the format the attribute names,
checks that its `Extension` is the declared one, and inspects through it where it implements `ILocaleFileInspector`.
The runtime never reads `LocaleFileFormatAttribute`, since the application's build records the formats it reads, as
[the runtime reads every format the application's build records](#the-runtime-reads-every-format-the-applications-build-records)
sets out.

## Microsoft's string localizer

Code written against Microsoft's `IStringLocalizer` reads Forma's strings through
`Forma.Framework.Localization.StringLocalizerAdapter`, a Framework project connecting the localization to
Microsoft's contracts. Its factory makes a localizer over the locale the registered `IStringLocaleFactory`
makes, by a type or by a base name and a location alike, so both overloads find the same entries. A localizer
reads the thread's UI culture to choose a string and the formatting culture to fill it at each lookup, as an
unbound locale does, so the factory is a singleton that holds no reader's state. A missing string answers its
key with `ResourceNotFound`, and `GetAllStrings` lists the UI culture's texts as written.

The key a caller passes decides how its string is filled, never the text a culture gives it, so a string is
filled one way in every culture:

- **A Forma key** names a hole, `{Name}`, or holds an expression, `[$ … $]`, and Forma alone fills it, its
  arguments paired by position with the names the key uses, its holes and its expressions' arguments.
- **A composite key** holds a composite placeholder, `{0}`, or neither, and `string.Format` alone fills its
  text in the formatting culture, as Microsoft's localizer does, so code written for it keeps its keys. Read
  without arguments, its text is returned as written.
- **One formatter runs over a string,** so a doubled brace is an escape resolved once, and text one formatter
  writes is never read as syntax by the other.
- **A key mixing the two** throws `FormatException` naming the key, rather than leaving a placeholder unfilled
  in one culture.
- **A text using the syntax its key doesn't** is a translator's mistake, so the key's own text is shown in its
  place, in the source language, and the mistake is logged once at `Warning`, naming the key and the culture, as
  any localized text that can't be evaluated is.

The registrar adds the factory and `IStringLocalizer<T>` with `TryAdd`, as every Forma registrar adds its
services, so a factory registered first, a host's own or Microsoft's `AddLocalization()`, is the one used, and a
host wanting Forma's strings registers the adapter in its place or before it.

## Decisions

| # | Question | Decision |
|---|---|---|
| L1 | Is reading a file a build setting or a library feature? | A library feature. The build embeds every locale file wherever it sits, and files are read at runtime, so every consumer gets it by referencing the package. |
| L2 | What is canonical? | A file's canonical name, its culture and the parts of the name it spells, a folder and a dot alike, which its name is read into once; and the entry, a culture, an assembly, a type and a key with its text, which its sections are read into at that name. Every layout, the default reading or paths a project states, is notation read into these, and everything after reading works on them alone, so where a file sits never changes what it means, which text wins or what the linter reports. |
| L3 | Why `.locales` rather than `locales`? | A project may already have a folder named `Locales` for another reason, and on Windows `locales` and `Locales` are the same name. The dot also keeps it apart from every namespace, since no namespace segment starts with one, in a path and in a name the SDK makes with every folder a dot alike. |
| L4 | Where does the runtime's configuration live? | In `.locale.json`, one optional file per assembly, embedded at the assembly's root. The linter's own configuration is a separate `.locali.json`: a runtime file an assembly ships and a compile-time file a tool reads are two concerns, and a locale file holds localized strings alone, so neither carries the other's keys. |
| L5 | What marks an assembly's root? | Its `.locale.json`, which sits at the assembly's root and nowhere else; an assembly with none is rooted at its project's root namespace and read by the defaults. |
| L6 | Does an application's file for another assembly follow that assembly's layout? | No. It is read by the same rule as every file, its name starting with the assembly's name, whatever layout the assembly chose for its own files; the entry is the one currency every source trades in. |
| L7 | Can a file be named for an assembly whose root namespace is not its name? | Yes. A name starting with the assembly's name goes on from its root namespace, and a stated path names `$AssemblyName` outright. |
| L8 | Are a name's parts namespaces? | No. They are parts of a type's full name, which take in containing types and the type itself; a folder is related to a name only by the reading. |
| L9 | Does `.locale.json` cascade? | No. It is per assembly: one file, applying to every file of the assembly, with nothing layered above or beneath it. A cascade is how a compile-time file such as `.editorconfig` reaches a tree, and a runtime file an assembly ships has no tree to reach. |
| L10 | Does an application configure another assembly's names? | No. A name starting with an assembly's name goes on from the root namespace that assembly's own file declares, which the runtime carries over. The root namespace is the assembly's fact, stated once, and an application repeating it would give one fact two places to drift apart. |
| L11 | Can a file name a type it does not sit under? | Yes, with a top-level section whose name starts with `@.`, counted from the root namespace as a name is; a type outside the root namespace is spelled in full. It names one type or namespace exactly, never a pattern, so the linter can prove it exists and two types sharing a short name never share a file by accident. |
| L12 | Is a folder ever a type? | No. A folder is a namespace; a type's own file is named for the type, so a file always says what it localizes by its name or its sections. The runtime reads a type-named folder all the same, and the linter reports it. |
| L13 | Where do an assembly's locale files ship? | In the assembly, in a **locale pack** of its own, or both. A pack is an addition rather than a replacement: an assembly embedding its own files is an ordinary arrangement. Forma's own `he` and `es` ship in `Forma.Blazor.Locales.Hebrew` and `Forma.Blazor.Locales.Spanish`, so the assemblies a host installs carry the language their keys are written in and a host installs the languages it wants. |
| L14 | Is a pack a source of its own kind? | A source of its own in the order of precedence, read by the same rule as every file: an application's strings for other assemblies, shipped as an assembly, with no config file of its own. |
| L15 | How is a pack found? | By an assembly attribute the pack's own targets file stamps the referencing project with, which also roots the pack for the trimmer. A pack declares no type, so a reference to it survives nowhere else: the compiler records none, and a trimmed publish deletes the assembly. A host writes a `PackageReference` and no code. |
| L16 | Does the runtime read anything out of a pack's name? | No. A pack is loaded by name and read by its resources, neither of which is parsed, so any assembly can be a pack whatever it is called, for whichever assemblies its files name, published by anyone. `Forma.Blazor.Locales.{Language}` is this repository's convention for its own. |
| L17 | What does a project write to embed its locale files? | Nothing. The build finds them by the `$localization` entry every locale file carries and embeds each once, under the name its path forms, so configuration stays in `.locale.json` and `LocalizationOptions` and no fact about a locale file lives in a project file; a file a project embeds through an item of its own keeps that item's name. |
| L18 | Where does an application keep its strings for other assemblies, and how do they reach a runtime with no file system? | Among its locale files, in names starting with the assembly's name. The build embeds them as it embeds every locale file, so a WebAssembly client, a MAUI application and a server read them from the application's assembly. |
| L19 | How does a Web App's server read its client's files? | Through `LocaleReferenceAttribute`, which the server's build writes for each referenced application that embedded locale files, naming its assembly; the server reads them before its own. The runtime finds the application by the mark its build writes into the application alone (L36). |
| L20 | What decides which text a reader sees? | The culture first, then the source, and nothing about a file's place or name. A more specific culture wins over a later source, and a later source over an earlier one. |
| L21 | What happens when one source gives an entry two texts? | It is a conflict: the linter reports it as an error, and the runtime keeps the text from the file whose name sorts last, ordinally, so the outcome is fixed while the error stands, and logs the conflict once as a warning naming both files, since a host that runs no linter would otherwise show one of two texts without knowing. The same text twice isn't a conflict. |
| L22 | Can a culture be a folder? | Yes. A folder named for a culture holds files for it, a file per namespace or per type named with dots, and the root's file named for the culture again, `.locales/es/es.json`, so a project keeps each language in one folder instead of a `.locales` folder per namespace. |
| L23 | How is a culture told from a part of a name? | A culture is written as .NET names it and compared exactly, so `he` is a culture and the type `He` is not. The first part that is a culture is the file's, and a part repeating it is the culture again, so a file in a culture folder may name the culture as a file beside the folder does. A part that is another culture is part of the name, which the runtime reads and the linter reports, since a locale file named for one culture in another's folder is almost always in the wrong folder. The build, the runtime and the linter decide it the same way, and the linter reports a part of a name that is a culture in another case and names no type, which would otherwise be read as part of a name in silence. |
| L24 | What if an assembly is named for a culture? | The culture wins wherever the two meet, and the linter reports a culture in the root namespace the project embeds its files under, the assembly's name unless the project names another, where it is built, the one place the name can change. |
| L25 | Do stated paths remain? | Yes. A path is notation read into the same entries, and it reads layouts the default reading has no rule for, so a project bringing files from another system keeps them where they are. A project's paths replace the default reading for its files. |
| L26 | When is a file read? | Once per source and culture, at the first lookup that needs it; every later lookup finds an entry already read. |
| L27 | Why does a resource name keep its folders? | So every source holds names of one kind, paths, and a folder a stated path writes is a folder in every one of them. A name with every folder made a dot would lose which was which, and two files a folder and a dot tell apart would take one name. The SDK's naming, which an item of a project's own keeps, still reads by the default reading, since a folder and a dot separate a name alike. |
| L28 | How does a stated path read an anchor's segments? | Separated by a folder or a dot, as the default reading separates a name's parts, so `$AnchorName` reads `Accounts.Admin.json` and `Accounts/Admin.json` alike; only a folder the path writes itself must be a folder. One rule for a name's parts holds in every reading. |
| L29 | How does code written against Microsoft's `IStringLocalizer` read Forma's strings? | Through `Forma.Framework.Localization.StringLocalizerAdapter`, registered with `AddFormaStringLocalizerAdapter()`: a factory over the registered `IStringLocaleFactory` and `IStringLocalizer<T>`, reading the thread's cultures at each lookup, as an unbound locale does. |
| L30 | How does the adapter fill `{0}` and `{Name}`? | By the key alone: a key naming a Forma hole or holding an expression is Forma's, any other is composite and `string.Format` fills it in the formatting culture. One formatter runs over a string, and a key mixing the two throws `FormatException`. A text using the syntax its key doesn't shows the key's own text, logged once as a warning. |
| L31 | What if a host also calls Microsoft's `AddLocalization()`? | The factory registered first is used, since the adapter registers with `TryAdd` as every Forma registrar does; a host wanting Forma's strings registers the adapter in its place or before it. |
| L32 | How does the runtime report a lookup that doesn't find an entry? | Through diagnostics an application turns on in `LocalizationOptions`, which check every lookup in its own culture and in the cultures the application names, and log each miss once per factory as a warning with its own event. An option rather than a build symbol, since the packages are built in Release. |
| L33 | Does a check resolve a key its own way? | No. It asks the lookup's own resolution of another culture, without changing the reader's culture or rendering text, so a check and a lookup never disagree about what is found. |
| L34 | How broad is a reported miss? | As broad as the resolver establishes: the assembly where no source holds an entry for any of its types in the culture or a culture it falls back to, the type where the assembly holds some and the type doesn't, and the key otherwise. The broader report stands for the narrower ones beneath it. |
| L35 | What does `RequireMatchingLocalization` guarantee? | That a lookup finds its text: an entry in the UI culture or a culture it falls back to, or, in the source language and the invariant culture, the key itself. |
| L36 | How does the runtime find the application? | By the mark its build writes into the application alone. The entry assembly is read alone where its build marked it; where it is unmarked, as a test runner's is, or absent, as under a native host, every loaded assembly its build marked is read, then what an unmarked entry assembly recorded, so a test hosting the application reads the packs and files the application recorded without referencing them itself. |
| L37 | How does a tool read a locale file as the runtime does? | Through the format's own parser. A format may implement `ILocaleFileInspector` beside `ILocaleFileFormat`, and the JSON format does both through one parser, so the two can't disagree, a linter keeps no reader of its own to drift from the runtime's, and it reads any format a package ships. |
| L38 | Does inspection cost the read anything? | No. The parser is generic over a struct recorder, and the read's records nothing, which the JIT compiles away; paired measurements of the read, its time and its allocations, show it. |
| L39 | Why is a finding's identifier a string rather than an enum? | A third party's format adds findings of its own, which a closed enum in the core couldn't name. The identifier's first segment names what produced it, so two producers never collide. What a finding is stays closed: each has one of five kinds every format shares, so a tool treats a finding it doesn't know by its kind, and on a project built for another version of the runtime tells what is wrong in any version from what this one doesn't understand. |
| L40 | How does a tool find a format's implementation? | By `LocaleFileFormatAttribute`, read from the assembly's metadata, which names the implementation type and the extension its files carry, so a tool loads only the format a file needs, without running code to find it. Which formats a project reads comes from its build, as L41 sets out, so an assembly a project references without its build assets brings no format. |
| L41 | How does the runtime learn the formats an application's locale files are written in? | From the build of the application, and of any executable the runtime reads as the entry assembly, which records each format reaching it in `LocaleFileFormatReferenceAttribute`, so a host writes no code, trimming keeps each format, and the linter reads the formats the runtime reads. Every source reads every format, each file through the one its extension names. A host registering its formats at startup was turned down, since a linter can't read it and a host that forgot the call would have every lookup answered in the source language. |
| L42 | Why is a format declared by an MSBuild item rather than in its code? | The build needs the item to embed the format's files, by their extension and marker, so the build writes both attributes from it and a format is declared once. The build, the runtime and a tool then read one declaration, and a format reaching a project through a package or a project reference brings what the build embeds and what the runtime reads together. A source generator writing the application's record from its references' attributes was turned down: it keeps a second declaration beside the item embedding still needs, reads compile references rather than what the build embeds, and adds an analyzer to every compile. |
| L43 | Why do the contract and the runtime name no format? | So a third party's format works as JSON does, with no change to Forma or to a tool, and an application carries only the formats its packages bring. JSON is a format package like any other, which Forma's libraries reference because their own files are written in JSON. |
