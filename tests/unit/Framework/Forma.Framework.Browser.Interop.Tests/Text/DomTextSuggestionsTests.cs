namespace Forma.Framework.Browser.Interop.Tests.Text;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Text;
using Forma.Tests.Browser;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class DomTextSuggestionsTests
{
    private static readonly ElementReference Field = new("field");
    private static readonly ElementReference Redrawn = new("redrawn");
    private static readonly TextSuggestionOptions Mentions = new() { Triggers = ["@", "#"], List = new ElementReference("list") };

    // The browser attaches every interaction and answers each command with what the test gives it.
    private static FakeDomBrowser CreateBrowser(Func<string, object?>? invoke = null)
        => new((path, identifier, args) => (path, identifier) switch
        {
            (FakeDomBrowser.EnginePath, "attach") => true,
            (FakeDomBrowser.EnginePath, "invoke") => invoke?.Invoke((string)args[3]!),
            _ => null,
        });

    // The suggestions of the field, offered in it, recording each search and each end.
    private static async Task<DomTextSuggestions> OfferAsync(DomEngine engine, List<(TextSuggestionSearch Search, CancellationToken Token)> searches, List<string>? ends = null, Func<TextSuggestionSearch, CancellationToken, Task>? searchHandler = null)
    {
        var suggestions = new DomTextSuggestions(
            engine,
            (search, cancellationToken) =>
            {
                searches.Add((search, cancellationToken));
                return searchHandler?.Invoke(search, cancellationToken) ?? Task.CompletedTask;
            },
            () =>
            {
                ends?.Add("end");
                return Task.CompletedTask;
            });
        await suggestions.SyncAsync(Field, Mentions);

        return suggestions;
    }

    // The receiver and token of the field attached last.
    private static (DomReceiver Receiver, string Token) GetReceiver(FakeDomBrowser browser)
    {
        var attach = browser.Engine.Recorder.GetCalls("attach")[^1];

        return (((DotNetObjectReference<DomReceiver>)attach.Arguments[1]!).Value, (string)FakeDomBrowser.GetRequestField(attach, "token")!);
    }

    private static Task SearchAsync(FakeDomBrowser browser, int session, int revision, string text, string trigger = "@", int fieldLength = 12)
    {
        var (receiver, token) = GetReceiver(browser);

        return receiver.SearchSuggestionsAsync(token, session, revision, trigger, text, fieldLength);
    }

    private static Task EndAsync(FakeDomBrowser browser, int session)
    {
        var (receiver, token) = GetReceiver(browser);

        return receiver.EndSuggestionsAsync(token, session);
    }

    private static IReadOnlyList<RecordedCall> GetCommands(FakeDomBrowser browser, string command)
        => [.. browser.Engine.Recorder.GetCalls("invoke").Where(call => (string?)call.Arguments[3] == command)];

    public sealed class Offering
    {
        [Fact]
        public async Task Should_ask_the_browser_to_offer_suggestions_on_the_triggers_in_the_list()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);

            // Act
            await using var suggestions = await OfferAsync(engine, []);

            // Assert
            var attach = Assert.Single(browser.Engine.Recorder.GetCalls("attach"));
            Assert.Multiple(
                () => Assert.Equal("suggestions", FakeDomBrowser.GetRequestField(attach, "capability")),
                () => Assert.IsType<DotNetObjectReference<DomReceiver>>(attach.Arguments[1]),
                () => Assert.Equal(["@", "#"], (IEnumerable<string>)FakeDomBrowser.GetOption(attach, "triggers")!),
                () => Assert.Equal("list", ((ElementReference)FakeDomBrowser.GetOption(attach, "list")!).Id));
        }

        [Fact]
        public async Task Should_attach_once_for_options_equal_to_those_it_offers()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var suggestions = await OfferAsync(engine, []);

            // Act
            await suggestions.SyncAsync(Field, new TextSuggestionOptions { Triggers = ["@", "#"], List = new ElementReference("list") });

            // Assert
            Assert.Single(browser.Engine.Recorder.GetCalls("attach"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task Should_throw_for_a_trigger_that_is_null_or_empty(string? trigger)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var suggestions = new DomTextSuggestions(engine, (_, _) => Task.CompletedTask, () => Task.CompletedTask);

            // Act
            var syncing = Assert.ThrowsAnyAsync<ArgumentException>(() => suggestions.SyncAsync(Field, new TextSuggestionOptions { Triggers = ["@", trigger!], List = new ElementReference("list") }));

            // Assert
            await syncing;
            Assert.Empty(browser.Engine.Recorder.GetCalls("attach"));
        }
    }

    public sealed class Searching
    {
        [Fact]
        public async Task Should_hand_each_search_to_its_handler_as_the_latest_of_its_session()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);

            // Act
            await SearchAsync(browser, 1, 1, "an", trigger: "#", fieldLength: 7);

            // Assert
            var (search, token) = Assert.Single(searches);
            Assert.Multiple(
                () => Assert.Equal(new TextSuggestionSearch { Session = 1, Revision = 1, Trigger = "#", Text = "an", FieldLength = 7 }, search),
                () => Assert.True(suggestions.IsCurrent(search)),
                () => Assert.False(token.IsCancellationRequested));
        }

        [Fact]
        public async Task Should_cancel_the_search_a_later_one_of_its_session_supersedes()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            var answering = new TaskCompletionSource();
            await using var suggestions = await OfferAsync(engine, searches, searchHandler: (search, _) => search.Revision == 1 ? answering.Task : Task.CompletedTask);
            var first = SearchAsync(browser, 1, 1, "a");

            // Act
            await SearchAsync(browser, 1, 2, "an");
            answering.SetResult();
            await first;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(2, searches.Count),
                () => Assert.True(searches[0].Token.IsCancellationRequested),
                () => Assert.False(suggestions.IsCurrent(searches[0].Search)),
                () => Assert.False(searches[1].Token.IsCancellationRequested),
                () => Assert.True(suggestions.IsCurrent(searches[1].Search)));
        }

        [Fact]
        public async Task Should_drop_a_search_at_a_revision_the_searches_have_passed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);
            await SearchAsync(browser, 1, 2, "an");

            // Act
            await SearchAsync(browser, 1, 1, "a");
            await SearchAsync(browser, 1, 2, "an");

            // Assert
            var (search, _) = Assert.Single(searches);
            Assert.True(suggestions.IsCurrent(search));
        }

        [Fact]
        public async Task Should_pass_the_session_a_search_of_a_later_one_starts()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);
            await SearchAsync(browser, 1, 1, "a");

            // Act
            await SearchAsync(browser, 2, 2, "b");
            await SearchAsync(browser, 1, 3, "an");

            // Assert
            Assert.Multiple(
                () => Assert.Equal([1, 2], searches.Select(search => search.Search.Session)),
                () => Assert.True(searches[0].Token.IsCancellationRequested),
                () => Assert.True(suggestions.IsCurrent(searches[1].Search)));
        }

        [Fact]
        public async Task Should_drop_a_search_of_a_session_before_the_one_open()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);
            await SearchAsync(browser, 2, 1, "b");

            // Act
            await SearchAsync(browser, 1, 2, "a");

            // Assert
            var (search, _) = Assert.Single(searches);
            Assert.True(suggestions.IsCurrent(search));
        }

        [Fact]
        public async Task Should_take_a_search_text_of_64_characters_however_many_code_units_they_take()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);

            // Act
            await SearchAsync(browser, 1, 1, string.Concat(Enumerable.Repeat("😀", 64)));

            // Assert
            Assert.Single(searches);
        }

        [Theory]
        [InlineData(1, 1, "!", "an", 12)]
        [InlineData(1, 1, "@", "a\u0301", -1)]
        [InlineData(0, 1, "@", "an", 12)]
        [InlineData(1, 0, "@", "an", 12)]
        public async Task Should_refuse_a_search_its_field_could_not_send(int session, int revision, string trigger, string text, int fieldLength)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);

            // Act
            await SearchAsync(browser, session, revision, text, trigger, fieldLength);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(searches),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("isn't one its field's suggestions could send", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_refuse_a_search_text_of_more_than_64_characters()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);

            // Act
            await SearchAsync(browser, 1, 1, new string('a', 65));

            // Assert
            Assert.Multiple(
                () => Assert.Empty(searches),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("isn't one its field's suggestions could send", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_refuse_a_search_that_names_no_registration_or_carries_no_text()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);
            var (receiver, token) = GetReceiver(browser);

            // Act
            await receiver.SearchSuggestionsAsync(null!, 1, 1, "@", "an", 12);
            await receiver.SearchSuggestionsAsync(token, 1, 1, "@", null!, 12);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(searches),
                () => Assert.Equal(2, loggerFactory.Entries.Count(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("A search report", StringComparison.Ordinal))));
        }

        [Fact]
        public async Task Should_log_a_handler_that_throws_and_take_the_next_search()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches, searchHandler: (search, _) => search.Revision == 1 ? throw new InvalidOperationException("The provider broke.") : Task.CompletedTask);

            // Act
            await SearchAsync(browser, 1, 1, "a");
            await SearchAsync(browser, 1, 2, "an");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(2, searches.Count),
                () => Assert.Single(loggerFactory.Entries, entry => entry.Level == LogLevel.Error && entry.Message.Contains("suggestions handler", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_log_nothing_for_a_handler_that_stops_on_its_cancellation()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            var answering = new TaskCompletionSource();
            await using var suggestions = await OfferAsync(engine, searches, searchHandler: async (search, cancellationToken) =>
            {
                if (search.Revision == 1)
                {
                    await answering.Task;
                    cancellationToken.ThrowIfCancellationRequested();
                }
            });
            var first = SearchAsync(browser, 1, 1, "a");

            // Act
            await SearchAsync(browser, 1, 2, "an");
            answering.SetResult();
            await first;

            // Assert
            Assert.DoesNotContain(loggerFactory.Entries, entry => entry.Level >= LogLevel.Warning);
        }
    }

    public sealed class Ending
    {
        [Fact]
        public async Task Should_end_the_session_the_reader_ended_cancelling_its_search()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            List<string> ends = [];
            await using var suggestions = await OfferAsync(engine, searches, ends);
            await SearchAsync(browser, 1, 1, "an");

            // Act
            await EndAsync(browser, 1);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["end"], ends),
                () => Assert.True(searches[0].Token.IsCancellationRequested),
                () => Assert.False(suggestions.IsCurrent(searches[0].Search)));
        }

        [Fact]
        public async Task Should_drop_a_search_of_a_session_that_ended_and_take_one_of_the_next()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            await using var suggestions = await OfferAsync(engine, searches);
            await SearchAsync(browser, 1, 1, "a");
            await EndAsync(browser, 1);

            // Act
            await SearchAsync(browser, 1, 2, "an");
            await SearchAsync(browser, 2, 3, "b");

            // Assert
            Assert.Multiple(
                () => Assert.Equal([1, 2], searches.Select(search => search.Search.Session)),
                () => Assert.True(suggestions.IsCurrent(searches[1].Search)));
        }

        [Fact]
        public async Task Should_leave_the_open_session_alone_for_the_end_of_another()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            List<string> ends = [];
            await using var suggestions = await OfferAsync(engine, searches, ends);
            await SearchAsync(browser, 2, 1, "an");

            // Act
            await EndAsync(browser, 1);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(ends),
                () => Assert.True(suggestions.IsCurrent(searches[0].Search)));
        }

        [Fact]
        public async Task Should_close_the_list_where_a_session_is_open_as_it_is_dismissed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            List<string> ends = [];
            await using var suggestions = await OfferAsync(engine, searches, ends);
            await SearchAsync(browser, 1, 1, "an");

            // Act
            await suggestions.DismissAsync();

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "dismiss")),
                () => Assert.Equal(["end"], ends),
                () => Assert.True(searches[0].Token.IsCancellationRequested),
                () => Assert.DoesNotContain(loggerFactory.Entries, entry => entry.Message.Contains("refused", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_pass_the_session_before_the_browser_closes_its_list_as_it_is_dismissed()
        {
            // Arrange — the browser reads whether the search stands cancelled as it is asked to close the list
            using var loggerFactory = new FakeLoggerFactory();
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            bool? wasCancelled = null;
            var browser = CreateBrowser(command =>
            {
                wasCancelled = command == "dismiss" ? searches[0].Token.IsCancellationRequested : wasCancelled;
                return null;
            });
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var suggestions = await OfferAsync(engine, searches);
            await SearchAsync(browser, 1, 1, "an");

            // Act
            await suggestions.DismissAsync();

            // Assert
            Assert.True(wasCancelled);
        }

        [Fact]
        public async Task Should_pass_a_session_the_browser_opened_while_its_dismissal_was_on_its_way()
        {
            // Arrange — the browser sends the next session's search before it takes the dismissal, which closes that session
            using var loggerFactory = new FakeLoggerFactory();
            FakeDomBrowser? browser = null;
            Task? arriving = null;
            browser = CreateBrowser(command =>
            {
                arriving = command == "dismiss" ? SearchAsync(browser!, 2, 2, "b") : arriving;
                return null;
            });
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            List<string> ends = [];
            await using var suggestions = await OfferAsync(engine, searches, ends);
            await SearchAsync(browser, 1, 1, "an");

            // Act
            await suggestions.DismissAsync();
            await arriving!;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(2, searches.Count),
                () => Assert.True(searches[1].Token.IsCancellationRequested),
                () => Assert.False(suggestions.IsCurrent(searches[1].Search)),
                () => Assert.Equal(["end"], ends));
        }

        [Fact]
        public async Task Should_send_nothing_to_dismiss_where_no_session_is_open()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<string> ends = [];
            await using var suggestions = await OfferAsync(engine, [], ends);

            // Act
            await suggestions.DismissAsync();

            // Assert
            Assert.Multiple(
                () => Assert.Empty(GetCommands(browser, "dismiss")),
                () => Assert.Empty(ends));
        }

        [Fact]
        public async Task Should_pass_the_session_unheard_as_the_field_is_redrawn()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            List<string> ends = [];
            await using var suggestions = await OfferAsync(engine, searches, ends);
            await SearchAsync(browser, 1, 1, "a");

            // Act
            await suggestions.SyncAsync(Redrawn, Mentions);
            await SearchAsync(browser, 1, 2, "an");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(2, browser.Engine.Recorder.GetCalls("attach").Count),
                () => Assert.Single(searches),
                () => Assert.True(searches[0].Token.IsCancellationRequested),
                () => Assert.Empty(ends));
        }

        [Fact]
        public async Task Should_cancel_the_search_under_way_as_it_is_disposed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            var suggestions = await OfferAsync(engine, searches);
            await SearchAsync(browser, 1, 1, "an");

            // Act
            await suggestions.DisposeAsync();
            await SearchAsync(browser, 1, 2, "ana");

            // Assert
            Assert.Multiple(
                () => Assert.True(suggestions.IsDisposed),
                () => Assert.Single(searches),
                () => Assert.True(searches[0].Token.IsCancellationRequested),
                () => Assert.False(suggestions.IsCurrent(searches[0].Search)));
        }

        [Fact]
        public async Task Should_refuse_a_search_arriving_as_its_disposal_cancels_the_one_under_way()
        {
            // Arrange — the browser sends the next session's search as the search under way hears its cancellation
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<(TextSuggestionSearch Search, CancellationToken Token)> searches = [];
            Task? arriving = null;
            var suggestions = await OfferAsync(engine, searches, searchHandler: (_, cancellationToken) =>
            {
                cancellationToken.Register(() => arriving = SearchAsync(browser, 2, 2, "b"));
                return Task.CompletedTask;
            });
            await SearchAsync(browser, 1, 1, "an");

            // Act
            await suggestions.DisposeAsync();
            await arriving!;

            // Assert
            Assert.Single(searches);
        }
    }
}
