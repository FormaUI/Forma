# Forma.Framework.Suggestions

The suggestion contracts. `ISuggestionProvider` is a host's source of the suggestions a field
offers at the caret as the reader types a trigger, such as `@`, and narrows as the reader types on.
`SuggestionSearch` is what the reader typed after the trigger, `Suggestion` one choice, and
`SuggestionMatches` a search's answer. `CompositeSuggestionProvider` asks several providers and
merges their answers. The package depends on `Forma.Framework.Icons` alone, so a provider can live
in whatever library holds the data it searches.

## Install

```pwsh
dotnet add package formaui-net.Framework.Suggestions --prerelease
```

The contracts register nothing.

## Write a provider

A provider names its triggers and answers each search with the suggestions it finds, in the order
the list shows them:

```csharp
using Forma.Framework.Icons;
using Forma.Framework.Suggestions;

public sealed class MemberSuggestions(IMemberDirectory directory) : ISuggestionProvider
{
    public IReadOnlyList<string> Triggers { get; } = ["@"];

    public async Task<SuggestionMatches> FindSuggestionsAsync(SuggestionSearch search, CancellationToken cancellationToken)
    {
        var page = await directory.FindAsync(search.Text, take: 20, cancellationToken);

        return new SuggestionMatches([.. page.Members.Select(member => new Suggestion($"@{member.Handle}", member.Name)
        {
            Description = member.Team,
            Icon = Glyph.User,
        })])
        {
            TotalCount = page.TotalCount,
        };
    }
}
```

The provider decides what its search text means. A provider of tags can read `now:year`, and one
of members can read `@ana`, where `@@ana` was typed.

## The contract

| Type | What it is |
| --- | --- |
| `ISuggestionProvider` | `Triggers`, the characters that open the list; `Group`, the name of the group the list shows its suggestions in, null by default; and `FindSuggestionsAsync(search, cancellationToken)`, which answers a search. |
| `SuggestionSearch` | `Trigger`, the trigger typed, and `Text`, the search text, what the reader typed after the trigger up to the caret. |
| `Suggestion` | `Text`, what an accepted suggestion writes, exactly as given; `Label`, what the list shows; and the optional `Description`, shown beside the label in a column aligned across the list, `Icon`, `IconLabel`, the icon's accessible name, and `Group`, the name of the group it is listed in. |
| `SuggestionMatches` | `Suggestions`, the suggestions found, and the optional `TotalCount`, how many match in all. |

- **A trigger is one character of Unicode's punctuation or symbol categories,** a character being
  a scalar value, a `Rune`. A surrogate pair is one character, so an emoji can be a trigger, and a
  combining mark is a character of its own, so `@` with a mark after it is two. A letter, a mark,
  a digit, white space or a control is never a trigger. `＠` (U+FF20) is a trigger of its own,
  which a provider names beside `@` where it wants both.
- **`Suggestion` refuses an empty `Text` or `Label`,** throwing `ArgumentException` as it is
  constructed.
- **`TotalCount` is at least as many as `Suggestions` holds,** and `SuggestionMatches` refuses a
  smaller one with `ArgumentOutOfRangeException`. Null means the list shows every suggestion found.
- **A `Group` is never empty or white space.** `Suggestion` refuses one with `ArgumentException`,
  and a provider whose `Group` is one fails the search with `InvalidOperationException`.
- **The host localizes `Text`, `Label`, `Description` and `Group`,** a suggestion's and a
  provider's. Forma writes `Text` and shows the others as given.
- **A cancelled search ends in its cancellation.** A provider passes the token to the work it does,
  and the `OperationCanceledException` it throws for a cancelled search is the cancellation, never
  a failure. Any other exception a provider throws is the search's failure.

## Several providers

`CompositeSuggestionProvider` is a provider made of others, which asks each one naming the trigger
typed and merges their answers in the order the providers are given:

```csharp
using Forma.Framework.Suggestions;

var provider = new CompositeSuggestionProvider(members, tags, emoji);
```

Where several providers answer, give each a `Group`, so the reader sees where each suggestion
comes from. The list shows the suggestions of each group under its name, with every label and
description aligned in two columns across the list:

```text
Members
  Ana Levi       Design
  Ana Cohen      Sales
Dynamic tags
  Year           2026
```

```csharp
public sealed class MemberSuggestions(IMemberDirectory directory, IStringLocale locale) : ISuggestionProvider
{
    public string? Group => locale["Members"];

    // Triggers and FindSuggestionsAsync as above
}
```

- **Each provider's triggers are checked as it is given,** and one naming a trigger that breaks the
  rule above throws `ArgumentException`. `Triggers` lists the providers' triggers, each once.
- **Every provider asked is awaited** before the merged answer is made, so its order is the same
  however the answers arrive.
- **Each provider's suggestions keep their own order,** after those of the providers before it.
- **The same `Text` from two providers is one suggestion,** the first, since accepting either
  writes the same text. A host whose sources share a text gives each its own, such as
  `@team:design` beside `@member:design`.
- **Each suggestion is listed in its group:** the `Group` it names, or else its provider's
  `Group`, which the merge writes into it. A suggestion naming neither is listed in no group,
  and a separator sets it apart from a group before it.
- **Each suggestion shows its `Label` and `Description` as its provider gives them,** and
  suggestions are never merged by label. Making each one distinct to the reader is the host's:
  give two suggestions that share a label descriptions of their own, such as each member's
  unique username, so the reader can tell which one they choose.
- **The merged `TotalCount` is the sum, for each provider, of its `TotalCount` or its count of
  suggestions,** where any provider gives a `TotalCount`, and null where none does.
- **A provider's failure fails the search.** It cancels the other providers' token, and once every
  provider asked has settled, the search throws the first failure and answers none of the others'
  suggestions. A failure a provider throws as it is asked leaves the providers after it unasked.
- **Cancelling the search** cancels every provider's token, and the search throws its
  `OperationCanceledException` once every provider has settled, whatever each answered.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
