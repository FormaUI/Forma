namespace Forma.AddOns.Emojis.Twemoji.Tests;

using Forma.Framework.Emojis;
using Forma.Framework.Emojis.Twemoji;

using Xunit;

public sealed class TwemojiEmojiCatalogTests
{
    private static readonly string[] GroupIds =
        ["smileys", "people", "animals", "food", "activities", "travel", "objects", "symbols", "flags"];

    [Fact]
    public void Should_load_every_category()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Assert
        Assert.All(GroupIds, groupId =>
        {
            Assert.True(catalog.TryFindByGroupId(groupId, out var emojis));
            Assert.NotEmpty(emojis);
        });
    }

    [Fact]
    public void Should_refuse_a_group_it_does_not_hold()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var found = catalog.TryFindByGroupId("nonexistent", out var emojis);

        // Assert
        Assert.Multiple(
            () => Assert.False(found),
            () => Assert.Empty(emojis));
    }

    [Fact]
    public void Should_place_every_emoji_in_the_group_it_was_asked_for()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        catalog.TryFindByGroupId("smileys", out var smileys);

        // Assert
        Assert.NotEmpty(smileys);
        Assert.All(smileys, info => Assert.Equal("smileys", info.GroupId));
    }

    [Fact]
    public void Should_give_every_emoji_a_name_and_search_keywords()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Assert
        Assert.All(GroupIds, groupId =>
        {
            catalog.TryFindByGroupId(groupId, out var emojis);

            Assert.All(emojis, info =>
            {
                Assert.False(string.IsNullOrWhiteSpace(info.Name));
                Assert.NotEmpty(info.Keywords);
            });
        });
    }

    [Fact]
    public void Should_find_a_known_emoji_by_its_character()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var found = catalog.TryGetByEmoji("😀", out var info);

        // Assert
        Assert.True(found);
        Assert.NotNull(info);
        Assert.Equal("😀", info.Emoji.Sequence);
    }

    [Theory]
    [InlineData("⚠", "⚠️")]
    [InlineData("\U0001F3F3‍\U0001F308", "\U0001F3F3️‍\U0001F308")]
    public void Should_find_an_unqualified_spelling_as_its_qualified_emoji(string unqualified, string qualified)
    {
        // Arrange — a sequence written without the presentation selectors, which the provider draws as the qualified one
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var found = catalog.TryGetByEmoji(unqualified, out var info);

        // Assert
        Assert.Multiple(
            () => Assert.True(found),
            () => Assert.Equal(qualified, info?.Emoji.Sequence));
    }

    [Fact]
    public void Should_find_each_emoji_once_by_a_search()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var found = catalog.Find("warning");

        // Assert
        Assert.Single(found, info => info.Emoji.Sequence == "⚠️");
    }

    [Fact]
    public void Should_refuse_an_emoji_it_does_not_hold()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        // A joined sequence Unicode never defined.
        var found = catalog.TryGetByEmoji("👨‍🥑", out var info);

        // Assert
        Assert.Multiple(
            () => Assert.False(found),
            () => Assert.Null(info));
    }

    [Fact]
    public void Should_refuse_the_default_emoji_which_holds_no_sequence()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var found = catalog.TryGetByEmoji(default, out var info);

        // Assert
        Assert.Multiple(
            () => Assert.False(found),
            () => Assert.Null(info));
    }

    [Fact]
    public void Should_match_a_search_against_keywords_rather_than_the_name_alone()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var results = catalog.Find("grin");

        // Assert
        Assert.Contains(results, info => info.Emoji.Sequence == "😀");
    }

    [Fact]
    public void Should_match_a_word_rather_than_any_substring()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var results = catalog.Find("cat");

        // Assert
        Assert.Contains(results, info => info.Emoji.Sequence == "🐱");
        Assert.DoesNotContain(results, info => info.Emoji.Sequence == "🥴");
    }

    [Theory]
    [InlineData("grinning\tface")]
    [InlineData("grinning\u00A0face")]
    public void Should_take_any_space_between_the_words_of_a_search(string text)
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var results = catalog.Find(text);

        // Assert
        Assert.Contains(results, info => info.Emoji.Sequence == "😀");
    }

    [Fact]
    public void Should_match_a_word_that_is_not_the_first()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var results = catalog.Find("face");

        // Assert
        Assert.Contains(results, info => info.Emoji.Sequence == "😀");
    }

    [Fact]
    public void Should_require_every_term_to_match()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act
        var both = catalog.Find("flag colombia");
        var impossible = catalog.Find("grin colombia");

        // Assert
        Assert.Contains(both, info => info.Emoji.Sequence == "🇨🇴");
        Assert.Empty(impossible);
    }

    [Fact]
    public void Should_find_for_a_term_repeated_in_any_case_what_it_finds_once()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();
        var once = catalog.Find("flag");

        // Act
        var repeated = catalog.Find(string.Join(' ', Enumerable.Range(0, 1000).Select(index => index % 2 == 0 ? "flag" : "FLAG")));

        // Assert
        Assert.Equal(once.Select(info => info.Emoji.Sequence), repeated.Select(info => info.Emoji.Sequence));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_return_nothing_for_an_empty_query(string? query)
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Act & Assert
        Assert.Empty(catalog.Find(query!));
    }

    [Fact]
    public void Should_carry_no_skin_tone_variants()
    {
        // Arrange
        var catalog = new TwemojiEmojiCatalog();

        // Assert
        Assert.All(GroupIds, groupId =>
        {
            catalog.TryFindByGroupId(groupId, out var emojis);

            Assert.DoesNotContain(emojis, info => info.Emoji.Sequence.Contains("\U0001F3FB", StringComparison.Ordinal));
        });
    }
}
