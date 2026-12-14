# Forma Localization Implementation Plan

The steps that carry out [the localization design](localization-design.md)'s
[inspection of a file](localization-design.md#inspecting-a-file), Forma's request 44 in
[the features status](features-status.md#localis-requests), in order, each landing with its tests and its gate.
[Locali](https://github.com/FormaUI/Locali), the consumer, reads files through it and drops its own reader in the
commit that takes the release carrying it.

## Steps

1. **The contracts in the core.** ✅ In `Forma.Framework.Localization`: `ILocaleFileInspector`, the inspection, its
   members, its findings and their places, and `LocaleFileFormatAttribute`. The check of the `$localization` entry
   lists its findings, and the read throws for the first that refuses, its messages unchanged.
2. **One JSON parser for both.** ✅ `JsonLocaleFileFormat`'s parser made generic over a recorder, the read passing one
   that records nothing and the inspection one that keeps the file as written; `JsonLocaleFileFormat` implementing
   `ILocaleFileInspector`, and its assembly carrying `LocaleFileFormatAttribute`.
3. **The parity tests.** ✅ A set of files read and inspected side by side, holding the design's agreement for each:
   - the four kinds of file Locali's own reader passed and the read refuses: a second JSON value after the root
     object, a value that is neither text nor `null`, an empty section inside `$shared`, and an empty section named
     like a reserved entry the runtime doesn't define, `$foo: {}`;
   - two `$localization` entries, of which the read keeps the last;
   - a file for each finding's identifier, holding its kind, and a file stopping midway;
   - every locale file the repository ships, each accepted;
   - the extension `LocaleFileFormatAttribute` names, equal to the format's own.
4. **The read's cost measured.** ✅ Paired runs of the read over the repository's locale files, against the commit
   before step 2, comparing time and allocations, the result recorded here. The parser is kept only where the read
   pays nothing measurable.
   - **How it was measured.** The 100 locale files Forma ships, 616 KB, read whole in each round through each build
     loaded side by side in one process, the builds in shuffled order, 1,500 rounds after 400 of warmup, in three
     processes. Alternating the builds every few milliseconds evens out the load other runs put on the machine, which
     made separate runs of each build differ by up to 15%.
   - **The result.** The read takes the time it took before, its median round 0.993 to 1.002 times the earlier read's
     in the same round, and allocates 1,545 KB a round against 1,549 KB.
   - **What it changed.** As step 2 first built it, the read took 1% longer, 1.007 to 1.014 times, because the
     parser worked out where each token ends for a recorder that keeps no places. The parser now works that out only
     for a recorder that keeps places, which the JIT settles when it compiles the read.
5. **Documents and the release.** Both packages' READMEs and the changelog's entry for the release that carries the
   inspector, Forma's request 44 marked with that release, and Locali told its version.

## Departures and agreements

- **The consumer's answers, before step 1.** Locali agreed the design's details as the consumer: the decoded name and
  the key a member gives, places counted from 1 with columns in UTF-16 code units, dotted identifiers prefixed by
  their producer, the findings in the read's order, an inspection without a culture, no public equality on
  `LocaleFile`, a format created by its parameterless constructor, duplicates left to the linter, and a file that
  stops midway. It asked for two additions, both in the design: a closed kind on every finding, and the extension on
  `LocaleFileFormatAttribute`.
- **The consumer's pre-test of the release.** Locali's pre-test of the candidate passed, and found two cases where
  the inspection didn't list each problem once:
  - a `$shared` nesting several sections gave one `Json.SharedNested`, naming the first; it now gives one for each
    section a `$shared` nests, a nested `$shared` among them, at that section's name, and the read refuses an empty
    nested `$shared` as it refuses any other nested section;
  - a `$localization` entry whose value isn't text gave `Metadata.Missing` beside `Json.ValueNotText` at one span; it
    now gives `Metadata.NotText` alone, which the read throws, and the entry is no longer read as an entry or a section.
