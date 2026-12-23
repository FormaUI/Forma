namespace Forma.Framework.Suggestions.Tests;

using Forma.Framework.Suggestions.Tests.Support;

using Xunit;

public sealed class CompositeSuggestionProviderTests
{
    private static readonly SuggestionSearch MemberSearch = new("@", "an");

    public static TheoryData<string> TriggerCharacters => [
        "@",            // Other punctuation
        "#",
        "/",
        ":",
        "_",            // Connector punctuation
        "-",            // Dash punctuation
        "(",            // Open punctuation
        "«",            // Initial quotation mark
        "+",            // Math symbol
        "$",            // Currency symbol
        "^",            // Modifier symbol
        "©",            // Other symbol
        "\uFF20",       // The fullwidth commercial at, a character of its own
        "\U0001F600",   // An emoji, one character over a surrogate pair
        "\U0001D10B",   // A musical sign, a symbol over a surrogate pair
    ];

    public static TheoryData<string> NonTriggers => [
        "",
        "@@",               // Two characters
        "@ ",
        "a",                // A letter
        "א",
        "\U0001D49C",       // A letter over a surrogate pair
        "\u0301",           // A combining mark
        "@\u0301",          // A trigger and a mark, two characters
        "\u0903",           // A spacing mark
        "1",                // A digit
        "\u0663",           // An Arabic-Indic digit
        "\U0001D7D9",       // A digit over a surrogate pair
        " ",                // White space
        "\u00A0",
        "\u2003",
        "\t",               // A control
        "\n",
        "\uD83D",           // A lone high surrogate
        "\uDE00",           // A lone low surrogate
        "\uDE00\uD83D",     // A surrogate pair in the wrong order
    ];

    private static CompositeSuggestionProvider CreateProvider(params ISuggestionProvider[] providers)
        => new(providers);

    public sealed class Triggers
    {
        [Theory]
        [MemberData(nameof(TriggerCharacters), MemberType = typeof(CompositeSuggestionProviderTests))]
        public void Should_take_one_character_of_the_punctuation_or_symbol_categories(string trigger)
        {
            // Act
            var provider = CreateProvider(new HeldSuggestionProvider(trigger));

            // Assert
            Assert.Equal([trigger], provider.Triggers);
        }

        [Theory]
        [MemberData(nameof(NonTriggers), MemberType = typeof(CompositeSuggestionProviderTests))]
        public void Should_refuse_a_provider_naming_anything_else(string trigger)
        {
            // Act
            var exception = Assert.Throws<ArgumentException>(() => CreateProvider(new HeldSuggestionProvider("#"), new HeldSuggestionProvider("@", trigger)));

            // Assert
            Assert.Equal("providers", exception.ParamName);
        }

        [Fact]
        public void Should_refuse_a_provider_naming_no_triggers()
        {
            // Act
            var exception = Assert.Throws<ArgumentException>(() => CreateProvider(new HeldSuggestionProvider(null!)));

            // Assert
            Assert.Equal("providers", exception.ParamName);
        }

        [Fact]
        public void Should_refuse_a_provider_naming_a_null_trigger()
        {
            // Act
            var exception = Assert.Throws<ArgumentException>(() => CreateProvider(new HeldSuggestionProvider("@", null!)));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("providers", exception.ParamName),
                () => Assert.Contains("a null trigger", exception.Message, StringComparison.Ordinal));
        }

        [Fact]
        public void Should_refuse_a_null_provider()
        {
            // Act
            var exception = Assert.Throws<ArgumentException>(() => CreateProvider(new HeldSuggestionProvider("@"), null!));

            // Assert
            Assert.Equal("providers", exception.ParamName);
        }

        [Fact]
        public void Should_name_each_trigger_once_in_the_order_the_providers_are_given()
        {
            // Act
            var provider = CreateProvider(new HeldSuggestionProvider("#", "@"), new HeldSuggestionProvider("@", "\uFF20"));

            // Assert
            Assert.Equal(["#", "@", "\uFF20"], provider.Triggers);
        }

        [Fact]
        public async Task Should_ask_only_the_providers_naming_the_trigger_typed()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var tags = new HeldSuggestionProvider("#");
            var people = new HeldSuggestionProvider("\uFF20", "@");
            var provider = CreateProvider(members, tags, people);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            people.Answer(new Suggestion("@anat", "Anat"));
            var matches = await search;

            // Assert
            Assert.Multiple(
                () => Assert.Equal([MemberSearch], members.Searches),
                () => Assert.Empty(tags.Searches),
                () => Assert.Equal([MemberSearch], people.Searches),
                () => Assert.Equal(["@ana", "@anat"], matches.Suggestions.Select(suggestion => suggestion.Text)));
        }

        [Fact]
        public async Task Should_answer_nothing_where_no_provider_names_the_trigger()
        {
            // Arrange
            var tags = new HeldSuggestionProvider("#");
            var provider = CreateProvider(tags);

            // Act
            var matches = await provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(matches.Suggestions),
                () => Assert.Null(matches.TotalCount),
                () => Assert.Empty(tags.Searches));
        }
    }

    public sealed class Merge
    {
        [Fact]
        public async Task Should_list_each_providers_suggestions_in_their_order_after_the_providers_before_it()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new Suggestion("@zoe", "Zoe"), new Suggestion("@ana", "Ana"));
            second.Answer(new Suggestion("@yael", "Yael"), new Suggestion("@ben", "Ben"));
            var matches = await search;

            // Assert
            Assert.Equal(["@zoe", "@ana", "@yael", "@ben"], matches.Suggestions.Select(suggestion => suggestion.Text));
        }

        [Fact]
        public async Task Should_merge_the_same_answer_however_the_answers_arrive()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            second.Answer(new Suggestion("@yael", "Yael"));
            var isCompletedBeforeTheFirstAnswer = search.IsCompleted;
            first.Answer(new Suggestion("@ana", "Ana"));
            var matches = await search;

            // Assert
            Assert.Multiple(
                () => Assert.False(isCompletedBeforeTheFirstAnswer),
                () => Assert.Equal(["@ana", "@yael"], matches.Suggestions.Select(suggestion => suggestion.Text)));
        }

        [Fact]
        public async Task Should_keep_the_first_of_the_suggestions_with_the_same_text()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);
            var firstAna = new Suggestion("@ana", "Ana") { Description = "Design" };

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            second.Answer(new Suggestion("@ana", "Ana Levi") { Description = "Sales" }, new Suggestion("@anat", "Anat"));
            first.Answer(firstAna);
            var matches = await search;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["@ana", "@anat"], matches.Suggestions.Select(suggestion => suggestion.Text)),
                () => Assert.Same(firstAna, matches.Suggestions[0]));
        }

        [Fact]
        public async Task Should_keep_the_first_of_the_suggestions_with_the_same_text_from_one_provider()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"), new Suggestion("@ana", "Ana Levi"));
            var matches = await search;

            // Assert
            Assert.Equal(["Ana"], matches.Suggestions.Select(suggestion => suggestion.Label));
        }

        [Fact]
        public async Task Should_list_each_suggestion_in_its_providers_group()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@") { Group = "Members" };
            var tags = new HeldSuggestionProvider("@") { Group = "Dynamic tags" };
            var provider = CreateProvider(members, tags);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana.levi", "Ana Levi"), new Suggestion("@ana.cohen", "Ana Cohen"));
            tags.Answer(new Suggestion("@now:year", "Year"));
            var matches = await search;

            // Assert
            Assert.Equal(
                [("@ana.levi", "Members"), ("@ana.cohen", "Members"), ("@now:year", "Dynamic tags")],
                matches.Suggestions.Select(suggestion => (suggestion.Text, suggestion.Group)));
        }

        [Fact]
        public async Task Should_list_each_suggestion_in_the_group_of_the_provider_asked_past_one_not_asked()
        {
            // Arrange
            var tags = new HeldSuggestionProvider("#") { Group = "Tags" };
            var members = new HeldSuggestionProvider("@") { Group = "Members" };
            var teams = new HeldSuggestionProvider("@") { Group = "Teams" };
            var provider = CreateProvider(tags, members, teams);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            teams.Answer(new Suggestion("@design", "Design"));
            var matches = await search;

            // Assert
            Assert.Equal(
                [("@ana", "Members"), ("@design", "Teams")],
                matches.Suggestions.Select(suggestion => (suggestion.Text, suggestion.Group)));
        }

        [Fact]
        public async Task Should_list_a_suggestion_two_providers_answer_in_the_first_ones_group()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@") { Group = "Members" };
            var second = new HeldSuggestionProvider("@") { Group = "Teams" };
            var provider = CreateProvider(first, second);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new Suggestion("@ana", "Ana"));
            second.Answer(new Suggestion("@ana", "Ana"));
            var matches = await search;

            // Assert
            Assert.Equal([("@ana", "Members")], matches.Suggestions.Select(suggestion => (suggestion.Text, suggestion.Group)));
        }

        [Fact]
        public async Task Should_keep_the_group_a_suggestion_names()
        {
            // Arrange
            var people = new HeldSuggestionProvider("@") { Group = "Members" };
            var provider = CreateProvider(people);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            people.Answer(new Suggestion("@ana", "Ana"), new Suggestion("@design", "Design") { Group = "Teams" });
            var matches = await search;

            // Assert
            Assert.Equal(["Members", "Teams"], matches.Suggestions.Select(suggestion => suggestion.Group));
        }

        [Fact]
        public async Task Should_keep_the_groups_a_provider_made_of_others_lists()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@") { Group = "Members" };
            var teams = new HeldSuggestionProvider("@") { Group = "Teams" };
            var emoji = new HeldSuggestionProvider("@") { Group = "Emoji" };
            var provider = CreateProvider(CreateProvider(members, teams), emoji);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            teams.Answer(new Suggestion("@design", "Design"));
            emoji.Answer(new Suggestion("@smile", "Smile"));
            var matches = await search;

            // Assert
            Assert.Equal(["Members", "Teams", "Emoji"], matches.Suggestions.Select(suggestion => suggestion.Group));
        }

        [Fact]
        public async Task Should_read_a_providers_group_again_for_each_search()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@") { Group = "Members" };
            var provider = CreateProvider(members);
            var firstSearch = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            await firstSearch;
            members.Group = "Miembros";

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            var matches = await search;

            // Assert
            Assert.Equal("Miembros", Assert.Single(matches.Suggestions).Group);
        }

        [Fact]
        public async Task Should_list_a_suggestion_in_no_group_where_neither_it_nor_its_provider_names_one()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            var matches = await search;

            // Assert
            Assert.Null(Assert.Single(matches.Suggestions).Group);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Should_fail_a_search_whose_provider_names_an_empty_group(string group)
        {
            // Arrange
            var members = new HeldSuggestionProvider("@") { Group = group };
            var provider = CreateProvider(members);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"));
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Contains(typeof(HeldSuggestionProvider).FullName!, exception.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_keep_each_suggestion_sharing_a_label_as_its_provider_gave_it()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new Suggestion("@ana.levi", "Ana") { Description = "Design" }, new Suggestion("@ana.mor", "Ana"));
            second.Answer(new Suggestion("@ana.cohen", "Ana") { Description = "Design" }, new Suggestion("@ana.ruiz", "Ana"));
            var matches = await search;

            // Assert
            Assert.Equal(
                [
                    ("@ana.levi", "Ana", "Design"),
                    ("@ana.mor", "Ana", null),
                    ("@ana.cohen", "Ana", "Design"),
                    ("@ana.ruiz", "Ana", null),
                ],
                matches.Suggestions.Select(suggestion => (suggestion.Text, suggestion.Label, suggestion.Description)));
        }

        [Fact]
        public async Task Should_sum_each_providers_total_count_or_count_of_suggestions()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var third = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second, third);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new SuggestionMatches([new Suggestion("@ana", "Ana"), new Suggestion("@anat", "Anat")]) { TotalCount = 40 });
            second.Answer(new Suggestion("@ana", "Ana"), new Suggestion("@yael", "Yael"), new Suggestion("@ben", "Ben"));
            third.Answer(new SuggestionMatches([]) { TotalCount = 0 });
            var matches = await search;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(4, matches.Suggestions.Count),
                () => Assert.Equal(43, matches.TotalCount));
        }

        [Fact]
        public async Task Should_give_no_total_count_where_no_provider_gives_one()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new Suggestion("@ana", "Ana"));
            second.Answer(new Suggestion("@yael", "Yael"));
            var matches = await search;

            // Assert
            Assert.Null(matches.TotalCount);
        }

        [Fact]
        public async Task Should_hold_a_total_count_too_large_for_an_int_to_the_largest()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new SuggestionMatches([new Suggestion("@ana", "Ana")]) { TotalCount = int.MaxValue });
            second.Answer(new SuggestionMatches([new Suggestion("@yael", "Yael")]) { TotalCount = int.MaxValue });
            var matches = await search;

            // Assert
            Assert.Equal(int.MaxValue, matches.TotalCount);
        }
    }

    public sealed class Failure
    {
        [Fact]
        public async Task Should_throw_a_providers_failure_once_every_provider_has_settled()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);
            var failure = new InvalidOperationException("The directory is unreachable.");

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            second.Fail(failure);
            var isFirstTokenCancelled = first.CancellationToken.IsCancellationRequested;
            var isCompletedBeforeTheFirstSettles = search.IsCompleted;
            first.Cancel();
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Multiple(
                () => Assert.True(isFirstTokenCancelled),
                () => Assert.False(isCompletedBeforeTheFirstSettles),
                () => Assert.Same(failure, exception));
        }

        [Fact]
        public async Task Should_throw_a_providers_failure_where_another_answered()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);
            var failure = new InvalidOperationException("The directory is unreachable.");

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            first.Answer(new Suggestion("@ana", "Ana"));
            second.Fail(failure);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Same(failure, exception);
        }

        [Fact]
        public async Task Should_throw_the_first_failure_where_another_follows_it()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);
            var failure = new InvalidOperationException("The directory is unreachable.");

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            second.Fail(failure);
            first.Fail(new TimeoutException());
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Same(failure, exception);
        }

        [Fact]
        public async Task Should_throw_a_failure_a_provider_throws_as_it_is_asked()
        {
            // Arrange
            var failure = new InvalidOperationException("The directory is unreachable.");
            var held = new HeldSuggestionProvider("@");
            var provider = CreateProvider(held, new ThrowingSuggestionProvider(failure));

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            var isHeldTokenCancelled = held.CancellationToken.IsCancellationRequested;
            held.Answer(new Suggestion("@ana", "Ana"));
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Multiple(
                () => Assert.True(isHeldTokenCancelled),
                () => Assert.Same(failure, exception));
        }

        [Fact]
        public async Task Should_ask_none_of_the_providers_after_one_that_throws_as_it_is_asked()
        {
            // Arrange
            var failure = new InvalidOperationException("The directory is unreachable.");
            var held = new HeldSuggestionProvider("@");
            var provider = CreateProvider(new ThrowingSuggestionProvider(failure), held);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            var heldSearches = held.Searches;
            held.AnswerEach();
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Multiple(
                () => Assert.Same(failure, exception),
                () => Assert.Empty(heldSearches));
        }

        [Fact]
        public async Task Should_refuse_an_answer_holding_no_task()
        {
            // Arrange
            var provider = CreateProvider(new TasklessSuggestionProvider());

            // Act
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken));

            // Assert
            Assert.Contains(nameof(TasklessSuggestionProvider), exception.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_refuse_a_null_search()
        {
            // Arrange
            var provider = CreateProvider(new HeldSuggestionProvider("@"));

            // Act
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => provider.FindSuggestionsAsync(null!, TestContext.Current.CancellationToken));

            // Assert
            Assert.Equal("search", exception.ParamName);
        }

        [Fact]
        public async Task Should_refuse_an_answer_holding_no_matches()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer((SuggestionMatches)null!);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Contains(nameof(HeldSuggestionProvider), exception.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_refuse_an_answer_holding_a_null_suggestion()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, TestContext.Current.CancellationToken);
            members.Answer(new Suggestion("@ana", "Ana"), null!);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => search);

            // Assert
            Assert.Contains(nameof(HeldSuggestionProvider), exception.Message, StringComparison.Ordinal);
        }
    }

    public sealed class Cancellation
    {
        [Fact]
        public async Task Should_ask_no_provider_for_a_search_cancelled_before_it_starts()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);

            // Act
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.FindSuggestionsAsync(MemberSearch, new CancellationToken(canceled: true)));

            // Assert
            Assert.Empty(members.Searches);
        }

        [Fact]
        public async Task Should_cancel_every_provider_and_throw_the_cancellation_once_every_provider_has_settled()
        {
            // Arrange
            var first = new HeldSuggestionProvider("@");
            var second = new HeldSuggestionProvider("@");
            var provider = CreateProvider(first, second);
            using var searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, searchCancellation.Token);
            await searchCancellation.CancelAsync();
            var areTokensCancelled = first.CancellationToken.IsCancellationRequested && second.CancellationToken.IsCancellationRequested;
            first.Cancel();
            var isCompletedBeforeTheSecondSettles = search.IsCompleted;
            second.Cancel();
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search);

            // Assert
            Assert.Multiple(
                () => Assert.True(areTokensCancelled),
                () => Assert.False(isCompletedBeforeTheSecondSettles),
                () => Assert.Equal(searchCancellation.Token, exception.CancellationToken));
        }

        [Fact]
        public async Task Should_throw_the_cancellation_where_the_providers_answer_regardless()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);
            using var searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, searchCancellation.Token);
            await searchCancellation.CancelAsync();
            members.Answer(new Suggestion("@ana", "Ana"));
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search);

            // Assert
            Assert.Equal(searchCancellation.Token, exception.CancellationToken);
        }

        [Fact]
        public async Task Should_throw_the_cancellation_where_a_provider_fails_once_it_is_cancelled()
        {
            // Arrange
            var members = new HeldSuggestionProvider("@");
            var provider = CreateProvider(members);
            using var searchCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

            // Act
            var search = provider.FindSuggestionsAsync(MemberSearch, searchCancellation.Token);
            await searchCancellation.CancelAsync();
            members.Fail(new InvalidOperationException("The directory closed the connection."));
            var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => search);

            // Assert
            Assert.Equal(searchCancellation.Token, exception.CancellationToken);
        }
    }
}
