namespace Forma.Framework.Emojis.Twemoji;

using System.Diagnostics.CodeAnalysis;

using Forma.Framework.Emojis;

/// <summary>The catalog of the emoji this package ships, grouped by category and searchable by name and keyword.</summary>
public sealed class TwemojiEmojiCatalog : IEmojiCatalog
{
    // Variation Selector-16, the emoji presentation selector.
    private const string EmojiPresentation = "\uFE0F";

    private readonly Lazy<IReadOnlyList<EmojiInfo>> _all = new(() => [.. EmojiAssetLoader.LoadAll().Select(ToInfo)]);
    private readonly Lazy<IReadOnlyDictionary<string, EmojiInfo>> _bySequence;

    /// <summary>Creates the catalog, which reads the emoji it ships the first time it is asked.</summary>
    public TwemojiEmojiCatalog()
    {
        _bySequence = new(BuildIndex);
    }

    /// <inheritdoc />
    public bool TryFindByGroupId(string groupId, out IReadOnlyList<EmojiInfo> emojis)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(groupId);

        if (!EmojiAssetLoader.IsKnownGroup(groupId))
        {
            emojis = [];
            return false;
        }

        emojis = [.. EmojiAssetLoader.LoadGroup(groupId).Select(ToInfo)];
        return true;
    }

    /// <inheritdoc />
    /// <remarks>The default emoji holds no sequence, so the catalog holds no entry for it.</remarks>
    public bool TryGetByEmoji(Emoji emoji, [MaybeNullWhen(false)] out EmojiInfo info)
    {
        if (emoji.Sequence is null)
        {
            info = null;
            return false;
        }

        return _bySequence.Value.TryGetValue(emoji.Sequence, out info);
    }

    /// <inheritdoc />
    public IReadOnlyList<EmojiInfo> Find(string text)
    {
        // Any space parts the words, a tab or a no-break space among them. A term repeated in any case counts once, so an emoji is
        // checked against no more terms than its words have prefixes, and one more that ends the check.
        var terms = (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        if (terms.Length == 0)
        {
            return [];
        }

        return [.. _all.Value.Where(info => terms.All(term => Matches(info, term)))];
    }

    private static bool Matches(EmojiInfo info, string term)
        => StartsAWord(info.Name, term) || info.Keywords.Any(keyword => StartsAWord(keyword, term));

    // Whether any space-separated word of the text starts with the term.
    private static bool StartsAWord(string text, string term)
    {
        var index = 0;

        while (index <= text.Length - term.Length)
        {
            if (string.Compare(text, index, term, 0, term.Length, StringComparison.OrdinalIgnoreCase) == 0)
            {
                return true;
            }

            var nextSpaceIndex = text.IndexOf(' ', index, StringComparison.Ordinal);
            if (nextSpaceIndex < 0)
            {
                return false;
            }

            index = nextSpaceIndex + 1;
        }

        return false;
    }

    private static EmojiInfo ToInfo(EmojiAsset asset)
        => new()
        {
            Emoji = asset.Emoji,
            Name = asset.Name,
            Keywords = asset.Keywords,
            GroupId = asset.GroupId,
        };

    // Each emoji is also indexed under its unqualified spelling, its sequence without presentation selectors, as the provider
    // draws it.
    private Dictionary<string, EmojiInfo> BuildIndex()
    {
        var index = _all.Value.ToDictionary(info => info.Emoji.Sequence, StringComparer.Ordinal);

        foreach (var info in _all.Value)
        {
            index.TryAdd(info.Emoji.Sequence.Replace(EmojiPresentation, string.Empty, StringComparison.Ordinal), info);
        }

        return index;
    }
}
