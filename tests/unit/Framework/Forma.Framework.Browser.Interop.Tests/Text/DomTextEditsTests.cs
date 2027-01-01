namespace Forma.Framework.Browser.Interop.Tests.Text;

using System.Text;
using System.Text.Json;

using Forma.Framework.Browser;
using Forma.Framework.Browser.Interop.Text;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Browser;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

using Xunit;

public sealed class DomTextEditsTests
{
    private static readonly ElementReference Field = new("field");
    private static readonly ElementReference Redrawn = new("redrawn");
    private static readonly TextEditOptions Live = new() { SendsOnInput = true };

    // The browser attaches every interaction, answers each write with the revision after the last it numbered, and resends where asked.
    private static FakeDomBrowser CreateBrowser(Func<string, object?[], object?>? invoke = null)
        => new((path, identifier, args) => (path, identifier) switch
        {
            (FakeDomBrowser.EnginePath, "attach") => true,
            (FakeDomBrowser.EnginePath, "invoke") => invoke?.Invoke((string)args[3]!, args),
            _ => null,
        });

    // The edits of the field, attached to it.
    private static async Task<DomTextEdits> FollowAsync(DomEngine engine, string? text, TextEditOptions options, Func<TextChange, Task> handler)
    {
        var edits = new DomTextEdits(engine, text, handler);
        await edits.SyncAsync(Field, text, options);

        return edits;
    }

    // The receiver and token of the field attached last, or of the one attached at the position given.
    private static (DomReceiver Receiver, string Token) GetReceiver(FakeDomBrowser browser, Index? attachIndex = null)
    {
        var attach = browser.Engine.Recorder.GetCalls("attach")[attachIndex ?? ^1];

        return (((DotNetObjectReference<DomReceiver>)attach.Arguments[1]!).Value, (string)FakeDomBrowser.GetRequestField(attach, "token")!);
    }

    private static Task EditAsync(FakeDomBrowser browser, int revision, int start, int removed, string inserted, bool isCommit = false, Index? attachIndex = null, TextRange? selection = null, TextRange? previousSelection = null)
    {
        var (receiver, token) = GetReceiver(browser, attachIndex);

        return receiver.EditAsync(token, revision, start, removed, InlineTransfer.Of(inserted), isCommit, selection, previousSelection);
    }

    // A whole text whose stream breaks on its way.
    private static JSTransfer CreateBrokenTransfer(string text)
        => new() { Stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(text), new IOException("The stream broke on its way.")), IsText = true };

    private static Task ReplaceAsync(FakeDomBrowser browser, int revision, string text)
    {
        var (receiver, token) = GetReceiver(browser);

        return receiver.ReplaceAsync(token, revision, InlineTransfer.Of(text));
    }

    private static IReadOnlyList<RecordedCall> GetCommands(FakeDomBrowser browser, string command)
        => [.. browser.Engine.Recorder.GetCalls("invoke").Where(call => (string?)call.Arguments[3] == command)];

    // A command the edits send from work of their own, which resumes apart from the test.
    private static Task<RecordedCall> WaitForCommandAsync(FakeDomBrowser browser, string command)
        => browser.Engine.Recorder.WaitForCallAsync("invoke", call => (string?)call.Arguments[3] == command);

    public sealed class Following
    {
        [Fact]
        public async Task Should_ask_the_browser_to_send_the_field_s_edits_from_the_text_net_holds()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);

            // Act
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);

            // Assert
            var attach = Assert.Single(browser.Engine.Recorder.GetCalls("attach"));
            Assert.Multiple(
                () => Assert.Equal("edits", FakeDomBrowser.GetRequestField(attach, "capability")),
                () => Assert.IsType<DotNetObjectReference<DomReceiver>>(attach.Arguments[1]),
                () => Assert.True((bool)FakeDomBrowser.GetOption(attach, "sendsOnInput")!),
                () => Assert.Equal("Ada", FakeDomBrowser.GetOption(attach, "text")),
                () => Assert.Equal(0, FakeDomBrowser.GetOption(attach, "revision")),
                () => Assert.Equal("Ada", edits.Text));
        }

        [Fact]
        public async Task Should_apply_each_edit_in_revision_order_handing_each_change_to_its_handler()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act
            await EditAsync(browser, 1, 3, 0, " L");
            await EditAsync(browser, 2, 5, 0, "ovelace");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Ada L", "Ada Lovelace"], changes.Select(change => change.Text)),
                () => Assert.All(changes, change => Assert.False(change.IsCommit)),
                () => Assert.Equal("Ada Lovelace", edits.Text));
        }

        [Fact]
        public async Task Should_hand_its_handler_the_selection_each_edit_carries_and_none_with_a_whole_text()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act — an edit leaving the caret after it, one sent from a field holding no selection, and a whole text
            await EditAsync(browser, 1, 3, 0, " L", selection: new TextRange { Start = 5, End = 5 });
            await EditAsync(browser, 2, 5, 0, "ovelace", isCommit: true);
            await ReplaceAsync(browser, 3, "Ada Lovelace!");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Ada L", "Ada Lovelace", "Ada Lovelace!"], changes.Select(change => change.Text)),
                () => Assert.Equal([new TextRange { Start = 5, End = 5 }, null, null], changes.Select(change => change.Selection)));
        }

        [Theory]
        [InlineData(-1, 2)]
        [InlineData(4, 3)]
        [InlineData(0, 5)]
        public async Task Should_take_an_edit_without_a_selection_that_starts_before_its_text_ends_before_it_starts_or_ends_past_it(int start, int end)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act
            await EditAsync(browser, 1, 3, 0, "!", selection: new TextRange { Start = start, End = end });

            // Assert
            var change = Assert.Single(changes);
            Assert.Multiple(
                () => Assert.Equal("Ada!", change.Text),
                () => Assert.Null(change.Selection),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("carries a selection that starts before its text", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_hand_its_handler_the_selection_each_edit_s_first_input_began_at_and_none_with_a_whole_text()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act — an edit whose input began with a selection over the whole text, one sent without one, and a whole text
            await EditAsync(browser, 1, 0, 3, "Al", previousSelection: new TextRange { Start = 0, End = 3 });
            await EditAsync(browser, 2, 2, 0, "an", isCommit: true);
            await ReplaceAsync(browser, 3, "Alan!");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Al", "Alan", "Alan!"], changes.Select(change => change.Text)),
                () => Assert.Equal([new TextRange { Start = 0, End = 3 }, null, null], changes.Select(change => change.PreviousSelection)));
        }

        [Theory]
        [InlineData(-1, 2)]
        [InlineData(3, 2)]
        [InlineData(0, 4)]
        public async Task Should_take_an_edit_without_a_previous_selection_that_falls_outside_the_text_before_it(int start, int end)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act — the text before the edit is "Ada", so its last offset is 3, though the text after it is longer
            await EditAsync(browser, 1, 3, 0, "!", selection: new TextRange { Start = 4, End = 4 }, previousSelection: new TextRange { Start = start, End = end });

            // Assert
            var change = Assert.Single(changes);
            Assert.Multiple(
                () => Assert.Equal("Ada!", change.Text),
                () => Assert.Equal(new TextRange { Start = 4, End = 4 }, change.Selection),
                () => Assert.Null(change.PreviousSelection),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("carries a selection that starts before its text", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_hold_an_edit_that_arrives_ahead_of_its_predecessor_until_the_predecessor_arrives()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<string> texts = [];
            await using var edits = await FollowAsync(engine, string.Empty, Live, change =>
            {
                texts.Add(change.Text);
                return Task.CompletedTask;
            });

            // Act
            await EditAsync(browser, 2, 1, 0, "b");
            var held = edits.Text;
            await EditAsync(browser, 1, 0, 0, "a");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(string.Empty, held),
                () => Assert.Equal(["a", "ab"], texts));
        }

        [Fact]
        public async Task Should_drop_an_edit_whose_revision_its_text_has_passed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, "!");
            await using var stale = new FakeJSStreamReference("?"u8.ToArray());
            var (receiver, token) = GetReceiver(browser);

            // Act
            await receiver.EditAsync(token, 1, 3, 0, new JSTransfer { Stream = stale, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Ada!", edits.Text),
                () => Assert.Null(stale.OpenedWith),
                () => Assert.True(stale.IsDisposed));
        }

        [Fact]
        public async Task Should_take_an_inserted_text_streamed_past_the_transfer_s_budget()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, string.Empty, Live, _ => Task.CompletedTask);
            var pasted = new string('x', 100_000);
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(pasted));
            var (receiver, token) = GetReceiver(browser);

            // Act
            await receiver.EditAsync(token, 1, 0, 0, new JSTransfer { Stream = stream, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(pasted, edits.Text),
                () => Assert.Equal(JSTransferOptions.Default.MaximumLength, stream.OpenedWith));
        }

        [Fact]
        public async Task Should_accept_as_much_as_the_field_s_maximum_length_allows()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, string.Empty, Live with { MaxLength = 280 }, _ => Task.CompletedTask);
            await using var stream = new FakeJSStreamReference("Notes"u8.ToArray());
            var (receiver, token) = GetReceiver(browser);

            // Act
            await receiver.EditAsync(token, 1, 0, 0, new JSTransfer { Stream = stream, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Assert
            Assert.Equal(3 * 280, stream.OpenedWith);
        }

        [Fact]
        public async Task Should_hand_its_handler_a_commit_with_the_text_committed()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { SendsOnInput = false }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act
            await EditAsync(browser, 1, 3, 0, " Lovelace", isCommit: true);

            // Assert
            var change = Assert.Single(changes);
            Assert.Multiple(
                () => Assert.Equal("Ada Lovelace", change.Text),
                () => Assert.True(change.IsCommit));
        }

        [Fact]
        public async Task Should_hand_its_handler_the_string_it_holds_for_a_commit_that_changes_nothing()
        {
            // Arrange — a text the field sent as it was typed, committed unchanged as the reader leaves the field
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            await EditAsync(browser, 1, 3, 0, " Lovelace");

            // Act
            await EditAsync(browser, 2, 12, 0, string.Empty, isCommit: true);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(2, changes.Count),
                () => Assert.True(changes[^1].IsCommit),
                () => Assert.Same(changes[0].Text, changes[^1].Text));
        }

        [Fact]
        public async Task Should_go_on_applying_once_its_handler_throws_logging_the_failure()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, string.Empty, Live, _ => throw new InvalidOperationException("The host's handler broke."));

            // Act
            await EditAsync(browser, 1, 0, 0, "a");
            await EditAsync(browser, 2, 1, 0, "b");

            // Assert
            Assert.Multiple(
                () => Assert.Equal("ab", edits.Text),
                () => Assert.Equal(2, loggerFactory.Entries.Count(entry => entry.Message.Contains("handler", StringComparison.Ordinal))));
        }

        [Fact]
        public async Task Should_apply_the_next_edit_once_its_handler_has_finished_with_the_last()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var working = new TaskCompletionSource();
            List<string> texts = [];
            await using var edits = await FollowAsync(engine, string.Empty, Live, change =>
            {
                texts.Add(change.Text);
                return working.Task;
            });

            // Act
            var first = EditAsync(browser, 1, 0, 0, "a");
            var second = EditAsync(browser, 2, 1, 0, "b");
            var whileWorking = texts.ToList();
            working.SetResult();
            await first;
            await second;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["a"], whileWorking),
                () => Assert.Equal(["a", "ab"], texts));
        }

        [Fact]
        public async Task Should_log_a_handler_whose_work_fails_and_go_on_applying()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var working = new TaskCompletionSource();
            await using var edits = await FollowAsync(engine, string.Empty, Live, _ => working.Task);
            var first = EditAsync(browser, 1, 0, 0, "a");
            var second = EditAsync(browser, 2, 1, 0, "b");

            // Act
            working.SetException(new InvalidOperationException("The host's handler broke later."));
            await first;
            await second;

            // Assert
            Assert.Multiple(
                () => Assert.Equal("ab", edits.Text),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Message.Contains("handler", StringComparison.Ordinal)));
        }
    }

    public sealed class Disagreeing
    {
        [Fact]
        public async Task Should_have_the_field_send_its_whole_text_in_place_of_an_inserted_text_larger_than_it_accepts()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<string> texts = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, change =>
            {
                texts.Add(change.Text);
                return Task.CompletedTask;
            });

            // Act
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await ReplaceAsync(browser, 2, "Ad");

            // Assert
            var resend = Assert.Single(GetCommands(browser, "resend"));
            Assert.Multiple(
                () => Assert.Equal(0, resend.Arguments[4]),
                () => Assert.Equal(["Ad"], texts),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Message.Contains("was lost on its way", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_have_the_field_send_its_whole_text_in_place_of_an_edit_lengthening_it_past_its_maximum_length()
        {
            // Arrange — an edit within the bytes the field's maximum allows, but past its length, as only a browser ignoring the attribute sends
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 5 }, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 3, 0, " Lovelace");

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.Equal("Ada", edits.Text),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("past its field's maximum length", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_have_a_field_with_no_maximum_length_send_its_whole_text_in_place_of_an_edit_lengthening_it_past_what_a_whole_text_carries()
        {
            // Arrange — edits each within what the transfer accepts, which together would grow the text without end
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            var environment = new JSEnvironment(browser.Runtime, loggerFactory.CreateLogger("Owner"), Guid.CreateVersion7(), new JSTransferOptions { MaximumLength = 8 });
            await using var watcher = new DomWatcher(environment);
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 3, 0, " Love");
            await EditAsync(browser, 2, 8, 0, "lace");

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.Equal("Ada Love", edits.Text));
        }

        [Fact]
        public async Task Should_take_an_edit_that_shortens_a_text_of_net_s_own_longer_than_its_maximum_length()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada Lovelace", Live with { MaxLength = 3 }, _ => Task.CompletedTask);

            // Act — a letter replaced by another, and one removed
            await EditAsync(browser, 1, 0, 1, "E");
            await EditAsync(browser, 2, 11, 1, string.Empty);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(GetCommands(browser, "resend")),
                () => Assert.Equal("Eda Lovelac", edits.Text));
        }

        [Fact]
        public async Task Should_refuse_a_whole_text_longer_than_its_field_can_hold()
        {
            // Arrange — the field's whole text within the bytes it accepts, but past its length
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 3 }, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 9, 0, "x");
            await ReplaceAsync(browser, 1, "Adam");

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Ada", edits.Text),
                () => Assert.True(edits.IsFaulted),
                () => Assert.True(edits.IsRefused),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("longer than its field's maximum length", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_tell_its_handler_whether_the_whole_text_was_refused_or_lost_on_its_way()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 3 }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            var (receiver, token) = GetReceiver(browser);

            // Act — the whole text refused for its length, then, the reader having edited it, lost on its way
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await ReplaceAsync(browser, 1, "Ada Lovelace");
            await EditAsync(browser, 2, 0, 12, "Al");
            await receiver.ReplaceAsync(token, 2, CreateBrokenTransfer("Al"));

            // Assert
            Assert.Multiple(
                () => Assert.Equal([(true, true), (true, false)], changes.Select(change => (change.IsFaulted, change.IsRefused))),
                () => Assert.True(edits.IsFaulted),
                () => Assert.False(edits.IsRefused));
        }

        [Fact]
        public async Task Should_keep_a_refused_text_faulted_while_the_reader_s_edit_asks_for_it_again()
        {
            // Arrange — the field's whole text refused
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 3 }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await ReplaceAsync(browser, 1, "Ada Lovelace");
            browser.Engine.Recorder.Hold("invoke");

            // Act — the reader's edit asks for the whole text again, which arrives shortened
            var typing = EditAsync(browser, 2, 0, 12, "Al");
            var resend = await browser.Engine.Recorder.WaitForCallAsync("invoke", call => (string?)call.Arguments[3] == "resend" && call.IsHeld);
            var isFaultedWhileAsked = edits.IsFaulted;
            var reportsWhileAsked = changes.Count;
            await ReplaceAsync(browser, 2, "Al");
            resend.Complete(true);
            await typing;

            // Assert
            Assert.Multiple(
                () => Assert.True(isFaultedWhileAsked),
                () => Assert.Equal(1, reportsWhileAsked),
                () => Assert.False(edits.IsFaulted),
                () => Assert.Equal("Al", changes[^1].Text),
                () => Assert.False(changes[^1].IsFaulted));
        }

        [Fact]
        public async Task Should_have_the_field_send_its_whole_text_in_place_of_an_edit_further_ahead_than_its_edits_reach()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await using var stream = new FakeJSStreamReference("!"u8.ToArray());
            var (receiver, token) = GetReceiver(browser);

            // Act
            await receiver.EditAsync(token, int.MaxValue, 3, 0, new JSTransfer { Stream = stream, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Assert — the edit is released unread
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.Null(stream.OpenedWith),
                () => Assert.True(stream.IsDisposed),
                () => Assert.Equal("Ada", edits.Text),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Level == LogLevel.Debug && entry.Message.Contains("further ahead", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_have_the_field_send_its_whole_text_in_place_of_an_inserted_text_that_can_t_be_read()
        {
            // Arrange — an inserted text escaping half a surrogate pair, which no .NET string can be read from
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            var (receiver, token) = GetReceiver(browser);
            using var inserted = JsonDocument.Parse("\"\\ud800\"");

            // Act
            await receiver.EditAsync(token, 1, 3, 0, new JSTransfer { Value = inserted.RootElement.Clone() }, isCommit: false, selection: null, previousSelection: null);
            await ReplaceAsync(browser, 1, "Ada\uFFFD");

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.Equal("Ada\uFFFD", edits.Text),
                () => Assert.False(edits.IsFaulted));
        }

        [Fact]
        public async Task Should_have_the_field_send_its_whole_text_in_place_of_an_edit_outside_its_text()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 9, 2, "x");
            await EditAsync(browser, 2, 0, 0, "y");
            await ReplaceAsync(browser, 2, "yAda");

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.Equal("yAda", edits.Text),
                () => Assert.Contains(loggerFactory.Entries, entry => entry.Message.Contains("falls outside the text", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task Should_carry_a_commit_lost_with_its_edit_into_the_text_that_replaces_it()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { SendsOnInput = false, MaxLength = 2 }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });

            // Act
            await EditAsync(browser, 1, 3, 0, " Lovelace", isCommit: true);
            await ReplaceAsync(browser, 1, "Ada");

            // Assert
            var change = Assert.Single(changes);
            Assert.True(change.IsCommit);
        }

        [Fact]
        public async Task Should_ask_for_nothing_in_place_of_a_whole_text_lost_at_a_revision_it_holds()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, "!");
            var (receiver, token) = GetReceiver(browser);
            var broken = new JSTransfer { Stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes("Ada!"), new IOException("The stream broke on its way.")), IsText = true };

            // Act
            await receiver.ReplaceAsync(token, 1, broken);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(GetCommands(browser, "resend")),
                () => Assert.False(edits.IsFaulted),
                () => Assert.Equal("Ada!", edits.Text));
        }

        [Fact]
        public async Task Should_take_the_whole_text_of_a_field_holding_a_text_of_net_s_own_longer_than_it_accepts()
        {
            // Arrange — a field holding a text past its maximum length, which the reader shortened in an edit lost on its way
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada Lovelace", Live with { MaxLength = 2 }, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 40, 1, string.Empty);
            await ReplaceAsync(browser, 1, "Ada Lovelac");

            // Assert
            Assert.Multiple(
                () => Assert.False(edits.IsFaulted),
                () => Assert.Equal("Ada Lovelac", edits.Text));
        }

        [Fact]
        public async Task Should_ask_again_with_the_next_edit_while_the_field_cannot_be_reached_rather_than_in_a_loop()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend" ? false : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            var askedFirst = GetCommands(browser, "resend").Count;
            await EditAsync(browser, 2, 12, 0, "!");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(1, askedFirst),
                () => Assert.Equal(2, GetCommands(browser, "resend").Count),
                () => Assert.Equal("Ada", edits.Text));
        }

        [Fact]
        public async Task Should_ask_for_nothing_as_a_field_whose_whole_text_was_refused_is_synced_again()
        {
            // Arrange — the field's whole text refused
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var options = Live with { MaxLength = 3 };
            await using var edits = await FollowAsync(engine, "Ada", options, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await ReplaceAsync(browser, 1, "Ada Lovelace");

            // Act — the field rendered again, as showing its fault renders it
            await edits.SyncAsync(Field, "Ada", options);

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.True(edits.IsFaulted));
        }
    }

    public sealed class Writing
    {
        [Fact]
        public async Task Should_write_a_text_of_its_own_through_the_field_and_stand_at_the_revision_the_field_answers()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "write" ? 3 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<string> texts = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                texts.Add(change.Text);
                return Task.CompletedTask;
            });

            // Act
            await edits.SyncAsync(Field, "ADA", Live);
            await EditAsync(browser, 4, 3, 0, "!");

            // Assert
            var write = Assert.Single(GetCommands(browser, "write"));
            Assert.Multiple(
                () => Assert.Equal("ADA", write.Arguments[4]),
                () => Assert.Equal(["ADA!"], texts));
        }

        [Fact]
        public async Task Should_drop_the_edits_a_write_supersedes_that_arrive_while_it_is_under_way()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<string> texts = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                texts.Add(change.Text);
                return Task.CompletedTask;
            });
            browser.Engine.Recorder.Hold("invoke");
            var writing = edits.SyncAsync(Field, "Grace", Live);

            // Act
            await EditAsync(browser, 1, 3, 0, " L");
            await EditAsync(browser, 2, 5, 0, "o");
            GetCommands(browser, "write")[0].Complete(3);
            await writing;

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Grace", edits.Text),
                () => Assert.Empty(texts));
        }

        [Fact]
        public async Task Should_keep_a_write_the_field_did_not_take_and_make_it_at_the_next_sync()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var isReachable = false;
            var browser = CreateBrowser((command, _) => command == "write" && isReachable ? 1 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await edits.SyncAsync(Field, "Grace", Live);
            var untaken = edits.Text;

            // Act
            isReachable = true;
            await edits.SyncAsync(Field, "Grace", Live);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Ada", untaken),
                () => Assert.Equal(2, GetCommands(browser, "write").Count),
                () => Assert.Equal("Grace", edits.Text));
        }

        [Fact]
        public async Task Should_make_a_write_a_dropped_connection_cut_short_again_under_the_number_it_was_first_made_with()
        {
            // Arrange — a write whose answer the drop lost, and a later write of another text
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "write" ? 1 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            browser.Engine.Recorder.Hold("invoke");
            var writing = edits.SyncAsync(Field, "Grace", Live);
            browser.Engine.Recorder.Release("invoke");

            // Act
            JSConnection.Get(browser.Runtime).Renew();
            await writing;
            await edits.SyncAsync(Field, "Alan", Live);

            // Assert
            var writes = GetCommands(browser, "write");
            Assert.Multiple(
                () => Assert.Equal(["Grace", "Grace", "Alan"], writes.Select(write => (string?)write.Arguments[4])),
                () => Assert.Equal(writes[0].Arguments[5], writes[1].Arguments[5]),
                () => Assert.NotEqual(writes[1].Arguments[5], writes[2].Arguments[5]));
        }

        [Fact]
        public async Task Should_make_no_write_again_that_a_closed_circuit_cut_short()
        {
            // Arrange — a write whose answer the circuit's closing lost
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "write" ? 1 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            browser.Engine.Recorder.Hold("invoke");
            var writing = edits.SyncAsync(Field, "Grace", Live);
            browser.Engine.Recorder.Release("invoke");

            // Act
            JSConnection.Get(browser.Runtime).End();
            await writing;

            // Assert
            Assert.Single(GetCommands(browser, "write"));
        }

        [Fact]
        public async Task Should_ask_no_whole_text_again_that_a_closed_circuit_cut_short()
        {
            // Arrange — a request for the field's whole text whose answer the circuit's closing lost
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, _ => Task.CompletedTask);
            browser.Engine.Recorder.Hold("invoke");
            var editing = EditAsync(browser, 1, 3, 0, " Lovelace");
            browser.Engine.Recorder.Release("invoke");

            // Act
            JSConnection.Get(browser.Runtime).End();
            await editing;

            // Assert
            Assert.Single(GetCommands(browser, "resend"));
        }

        [Fact]
        public async Task Should_make_no_write_of_the_text_it_already_holds()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, "!");

            // Act
            await edits.SyncAsync(Field, "Ada!", Live);

            // Assert
            Assert.Empty(GetCommands(browser, "write"));
        }

        [Fact]
        public async Task Should_follow_the_field_once_a_write_of_its_own_takes_the_place_of_an_edit_lost()
        {
            // Arrange — an edit the text refused, and a write of .NET's own made while the field's whole text is asked for
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            browser.Engine.Recorder.Hold("invoke");
            var editing = EditAsync(browser, 1, 3, 0, " Lovelace");
            var resend = await WaitForCommandAsync(browser, "resend");
            var writing = edits.SyncAsync(Field, "Grace", Live with { MaxLength = 2 });
            var write = await WaitForCommandAsync(browser, "write");
            await ReplaceAsync(browser, 1, "Ada!");

            // Act
            resend.Complete(true);
            await editing;
            write.Complete(2);
            await writing;
            var isSettled = await edits.SettleAsync();

            // Assert
            Assert.Multiple(
                () => Assert.True(isSettled),
                () => Assert.False(edits.IsFaulted),
                () => Assert.Equal("Grace", edits.Text),
                () => Assert.DoesNotContain(changes, change => change.IsFaulted || change.IsCommit));
        }

        [Fact]
        public async Task Should_drop_an_edit_a_write_of_its_own_took_the_place_of_while_the_edit_was_read()
        {
            // Arrange — an edit whose streamed text is still on its way as a write of .NET's own lands
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "write" ? 2 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<string> texts = [];
            await using var edits = await FollowAsync(engine, "Ada", Live, change =>
            {
                texts.Add(change.Text);
                return Task.CompletedTask;
            });
            var inserted = new HeldJSStreamReference(Encoding.UTF8.GetBytes(" Lovelace"));
            var (receiver, token) = GetReceiver(browser);
            var editing = receiver.EditAsync(token, 1, 3, 0, new JSTransfer { Stream = inserted, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Act
            await edits.SyncAsync(Field, "Grace", Live);
            inserted.Release();
            await editing;
            var isSettled = await edits.SettleAsync();

            // Assert
            Assert.Multiple(
                () => Assert.True(isSettled),
                () => Assert.Equal("Grace", edits.Text),
                () => Assert.Empty(texts));
        }

        [Fact]
        public async Task Should_ask_for_the_field_s_whole_text_again_once_a_write_of_its_own_passed_the_one_asked_for()
        {
            // Arrange — the whole text asked for in place of a lost edit, arriving after a write of .NET's own took its place, and a field
            // that can't be reached once asked again
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend" ? false : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, _ => Task.CompletedTask);
            browser.Engine.Recorder.Hold("invoke");
            var editing = EditAsync(browser, 1, 3, 0, " Lovelace");
            (await WaitForCommandAsync(browser, "resend")).Complete(true);
            await editing;
            var writing = edits.SyncAsync(Field, "Al", Live with { MaxLength = 2 });
            (await WaitForCommandAsync(browser, "write")).Complete(2);
            await writing;
            await ReplaceAsync(browser, 1, "Ada Lovelace");
            browser.Engine.Recorder.Release("invoke");

            // Act
            await EditAsync(browser, 3, 2, 0, " Turing");

            // Assert
            var resends = GetCommands(browser, "resend");
            Assert.Multiple(
                () => Assert.Equal(2, resends.Count),
                () => Assert.Equal(2, resends[^1].Arguments[4]));
        }

        [Fact]
        public async Task Should_go_on_from_its_revision_on_an_element_drawn_in_place_of_the_last()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, "!");

            // Act
            await edits.SyncAsync(Redrawn, "Ada!", Live);
            await EditAsync(browser, 2, 4, 0, "?");

            // Assert
            var attach = browser.Engine.Recorder.GetCalls("attach")[^1];
            Assert.Multiple(
                () => Assert.Equal(1, FakeDomBrowser.GetOption(attach, "revision")),
                () => Assert.Equal("Ada!", FakeDomBrowser.GetOption(attach, "text")),
                () => Assert.Equal("Ada!?", edits.Text));
        }
    }

    public sealed class Showing
    {
        [Fact]
        public async Task Should_keep_the_text_it_was_rendered_with_while_the_text_shown_is_the_one_it_holds()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);

            // Act
            await EditAsync(browser, 1, 3, 0, " Lovelace");

            // Assert
            Assert.Equal("Ada", edits.GetShownText("Ada Lovelace"));
        }

        [Fact]
        public async Task Should_render_a_text_of_net_s_own_as_it_is_written()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "write" ? 1 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);

            // Act
            var beforeWrite = edits.GetShownText("Grace");
            await edits.SyncAsync(Field, "Grace", Live);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Grace", beforeWrite),
                () => Assert.Equal("Grace", edits.GetShownText("Grace")));
        }

        [Fact]
        public async Task Should_hold_the_component_s_own_string_in_place_of_an_equal_one_the_field_sent()
        {
            // Arrange — the field's whole text arriving as it stands, the component keeping the string it already shows
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var shownText = string.Concat("Ada", " Lovelace");
            await using var edits = await FollowAsync(engine, shownText, Live, _ => Task.CompletedTask);
            await ReplaceAsync(browser, 1, "Ada Lovelace");
            var sentText = edits.Text;

            // Act
            await edits.SyncAsync(Field, shownText, Live);

            // Assert
            Assert.Multiple(
                () => Assert.NotSame(shownText, sentText),
                () => Assert.Same(shownText, edits.Text));
        }
    }

    public sealed class Settling
    {
        [Fact]
        public async Task Should_settle_at_once_where_every_edit_received_is_applied()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, "!");

            // Act
            var settling = edits.SettleAsync();

            // Assert
            Assert.Multiple(
                () => Assert.True(settling.IsCompletedSuccessfully),
                () => Assert.True(settling.Result),
                () => Assert.Empty(GetCommands(browser, "flush")));
        }

        [Fact]
        public async Task Should_settle_once_its_handler_has_finished_with_the_edit_under_way()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var working = new TaskCompletionSource();
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => working.Task);
            var editing = EditAsync(browser, 1, 3, 0, "!");

            // Act
            var settling = edits.SettleAsync();
            var isSettledWhileWorking = settling.IsCompleted;
            working.SetResult();
            await editing;

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettledWhileWorking),
                () => Assert.True(isSettled));
        }

        [Fact]
        public async Task Should_have_a_field_attaching_as_the_action_began_commit_what_it_holds_and_wait_for_it()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "flush" ? 1 : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = new DomTextEdits(engine, "Ada", change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            browser.Engine.Recorder.Hold("attach");
            var syncing = edits.SyncAsync(Field, "Ada", Live with { SendsOnInput = false });
            var settling = edits.SettleAsync();
            browser.Engine.Recorder.Hold("invoke");

            // Act — the attach lands, and the field's commit reaches .NET ahead of the flush's answer
            browser.Engine.Recorder.GetCalls("attach")[0].Complete(true);
            await syncing;
            var flush = await WaitForCommandAsync(browser, "flush");
            await EditAsync(browser, 1, 3, 0, " L", isCommit: true);
            var isSettledBeforeTheAnswer = settling.IsCompleted;
            flush.Complete(1);

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettledBeforeTheAnswer),
                () => Assert.True(isSettled),
                () => Assert.Equal("Ada L", Assert.Single(changes).Text));
        }

        [Fact]
        public async Task Should_have_the_field_send_its_whole_text_where_an_edit_sent_before_the_action_never_arrived()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = new DomTextEdits(engine, "Ada", _ => Task.CompletedTask);
            browser.Engine.Recorder.Hold("attach");
            var syncing = edits.SyncAsync(Field, "Ada", Live);
            var settling = edits.SettleAsync();
            browser.Engine.Recorder.Hold("invoke");
            browser.Engine.Recorder.GetCalls("attach")[0].Complete(true);
            await syncing;

            // Act — the flush answers revision 2, though the edit before it never arrived
            await EditAsync(browser, 2, 4, 0, "!");
            (await WaitForCommandAsync(browser, "flush")).Complete(2);
            (await WaitForCommandAsync(browser, "resend")).Complete(true);
            await ReplaceAsync(browser, 2, "Ada?!");

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.Single(GetCommands(browser, "resend")),
                () => Assert.True(isSettled),
                () => Assert.Equal("Ada?!", edits.Text));
        }

        [Fact]
        public async Task Should_fail_to_settle_where_the_text_can_t_follow_the_field_and_tell_its_handler()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend" ? false : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            await EditAsync(browser, 1, 3, 0, " Lovelace");

            // Act
            var isSettled = await edits.SettleAsync();

            // Assert — the action asked for the whole text once more, and failed once the field still couldn't be reached
            Assert.Multiple(
                () => Assert.False(isSettled),
                () => Assert.True(edits.IsFaulted),
                () => Assert.Equal(2, GetCommands(browser, "resend").Count),
                () => Assert.Equal("Ada", Assert.Single(changes, change => change.IsFaulted).Text));
        }

        [Fact]
        public async Task Should_ask_once_more_for_a_whole_text_lost_on_its_way_and_settle_with_the_one_that_arrives()
        {
            // Arrange — the field's whole text lost on its way, the reader having left it as it stands
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, _ => Task.CompletedTask);
            var (receiver, token) = GetReceiver(browser);
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await receiver.ReplaceAsync(token, 1, CreateBrokenTransfer("Ad"));

            // Act — the action asks again, and the field sends the same text
            var settling = edits.SettleAsync();
            await ReplaceAsync(browser, 1, "Ad");

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.True(isSettled),
                () => Assert.False(edits.IsFaulted),
                () => Assert.Equal("Ad", edits.Text),
                () => Assert.Equal(2, GetCommands(browser, "resend").Count));
        }

        [Fact]
        public async Task Should_end_an_action_whose_whole_text_asked_for_again_carries_an_edit_made_after_it()
        {
            // Arrange — the field's whole text lost on its way
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, _ => Task.CompletedTask);
            var (receiver, token) = GetReceiver(browser);
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await receiver.ReplaceAsync(token, 1, CreateBrokenTransfer("Ad"));

            // Act — the action asks again, and the reader types before the field answers with its whole text
            var settling = edits.SettleAsync();
            await EditAsync(browser, 2, 0, 2, "Al");
            await ReplaceAsync(browser, 2, "Al");

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettled),
                () => Assert.False(edits.IsFaulted),
                () => Assert.Equal("Al", edits.Text));
        }

        [Fact]
        public async Task Should_not_ask_again_for_a_whole_text_refused()
        {
            // Arrange — the field's whole text refused for its length
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 3 }, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await ReplaceAsync(browser, 1, "Ada Lovelace");

            // Act
            var isSettled = await edits.SettleAsync();

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettled),
                () => Assert.True(edits.IsRefused),
                () => Assert.Single(GetCommands(browser, "resend")));
        }

        [Fact]
        public async Task Should_end_an_action_waiting_for_an_edit_where_the_reader_edits_the_field_after_it()
        {
            // Arrange — the handler still working on the edit made before the action
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var working = new TaskCompletionSource();
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => working.Task);
            var editing = EditAsync(browser, 1, 3, 0, "!");

            // Act — the action, then a letter the reader types after it
            var settling = edits.SettleAsync();
            var typing = EditAsync(browser, 2, 4, 0, "?");
            working.SetResult();
            await editing;
            await typing;

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettled),
                () => Assert.Equal("Ada!?", edits.Text));
        }

        [Fact]
        public async Task Should_end_a_form_s_action_where_the_reader_edits_a_field_that_settled_while_another_waited()
        {
            // Arrange — two fields of a form, the handler of one still working on the edit made before the action
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var working = new TaskCompletionSource();
            await using var notes = await FollowAsync(engine, "Notes", Live, _ => working.Task);
            await using var name = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            var form = new TextEditScope();
            form.Add(notes.SettleAsync);
            form.Add(name.SettleAsync);
            var editing = EditAsync(browser, 1, 5, 0, "!", attachIndex: 0);

            // Act — the action, then a letter the reader types after it in the field that had nothing to wait for
            var settling = form.SettleAsync();
            await EditAsync(browser, 1, 3, 0, "?", attachIndex: 1);
            working.SetResult();
            await editing;

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettled),
                () => Assert.Equal("Ada?", name.Text));
        }

        [Fact]
        public async Task Should_settle_a_form_whose_fields_the_reader_left_as_they_stood()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var working = new TaskCompletionSource();
            await using var notes = await FollowAsync(engine, "Notes", Live, _ => working.Task);
            await using var name = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);
            var form = new TextEditScope();
            form.Add(notes.SettleAsync);
            form.Add(name.SettleAsync);
            var editing = EditAsync(browser, 1, 5, 0, "!", attachIndex: 0);

            // Act
            var settling = form.SettleAsync();
            working.SetResult();
            await editing;

            var isSettled = await settling;

            // Assert
            Assert.True(isSettled);
        }

        [Fact]
        public async Task Should_fail_to_settle_a_field_rendered_again_since_its_whole_text_was_refused_whatever_the_reader_types_after()
        {
            // Arrange — the field's whole text refused, and the field rendered again as its fault is shown
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser((command, _) => command == "resend");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var options = Live with { MaxLength = 3 };
            await using var edits = await FollowAsync(engine, "Ada", options, _ => Task.CompletedTask);
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            await ReplaceAsync(browser, 1, "Ada Lovelace");
            browser.Engine.Recorder.Hold("invoke");
            var syncing = edits.SyncAsync(Field, "Ada", options);

            // Act — the action, then the reader's text typed after it, which the field sends whole where its whole text is asked for
            var settling = edits.SettleAsync();
            var typing = EditAsync(browser, 2, 0, 12, "Al");
            var resend = await browser.Engine.Recorder.WaitForCallAsync("invoke", call => (string?)call.Arguments[3] == "resend" && call.IsHeld);
            await ReplaceAsync(browser, 2, "Al");
            resend.Complete(true);
            await typing;
            await syncing;

            var isSettled = await settling;

            // Assert
            Assert.Multiple(
                () => Assert.False(isSettled),
                () => Assert.Equal("Al", edits.Text));
        }

        [Fact]
        public async Task Should_tell_its_handler_the_text_follows_the_field_again_once_its_whole_text_arrives()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var isReachable = false;
            var browser = CreateBrowser((command, _) => command == "resend" ? isReachable : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            List<TextChange> changes = [];
            await using var edits = await FollowAsync(engine, "Ada", Live with { MaxLength = 2 }, change =>
            {
                changes.Add(change);
                return Task.CompletedTask;
            });
            await EditAsync(browser, 1, 3, 0, " Lovelace");
            isReachable = true;

            // Act
            await EditAsync(browser, 2, 0, 12, "Al");
            await ReplaceAsync(browser, 2, "Al");

            var isSettled = await edits.SettleAsync();

            // Assert
            Assert.Multiple(
                () => Assert.False(edits.IsFaulted),
                () => Assert.True(isSettled),
                () => Assert.True(changes[0].IsFaulted),
                () => Assert.False(changes[^1].IsFaulted),
                () => Assert.Equal("Al", changes[^1].Text));
        }

        [Fact]
        public async Task Should_settle_at_once_where_the_field_never_attached()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = new FakeDomBrowser((_, identifier, _) => identifier == "attach" ? false : null);
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, "Ada", Live, _ => Task.CompletedTask);

            // Act
            var isSettled = await edits.SettleAsync();

            // Assert
            Assert.True(isSettled);
        }
    }

    public sealed class Counting
    {
        [Fact]
        public async Task Should_ask_the_browser_to_count_into_the_output_with_the_most_the_field_accepts()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);

            // Act
            await using var edits = await FollowAsync(engine, string.Empty, Live with { MaxLength = 280, CountOutputId = "field-count" }, _ => Task.CompletedTask);

            // Assert
            var count = FakeDomBrowser.GetOption(Assert.Single(browser.Engine.Recorder.GetCalls("attach")), "count")!;
            Assert.Multiple(
                () => Assert.Equal("field-count", InteropPayload.GetValue(count, "output")),
                () => Assert.Equal(280, InteropPayload.GetValue(count, "maxLength")));
        }

        [Fact]
        public async Task Should_ask_for_no_count_where_the_options_name_no_output()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);

            // Act
            await using var edits = await FollowAsync(engine, string.Empty, Live, _ => Task.CompletedTask);

            // Assert
            Assert.Null(FakeDomBrowser.GetOption(Assert.Single(browser.Engine.Recorder.GetCalls("attach")), "count"));
        }

        [Fact]
        public async Task Should_refuse_an_empty_output()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);

            // Act
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => FollowAsync(engine, string.Empty, Live with { CountOutputId = " " }, _ => Task.CompletedTask));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("options", exception.ParamName),
                () => Assert.Empty(browser.Runtime.Recorder.Calls));
        }
    }

    public sealed class Releasing
    {
        [Fact]
        public async Task Should_be_released_at_once_while_its_entry_is_still_importing_and_attach_nothing_once_the_import_lands()
        {
            // Arrange — the engine's entry still importing as the edits attach, as a web view being torn down leaves an import unanswered
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            browser.Runtime.Recorder.Hold("import");
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var edits = new DomTextEdits(engine, string.Empty, _ => Task.CompletedTask);
            var importing = browser.Runtime.Recorder.WaitForCallAsync("import", _ => true);
            var syncing = edits.SyncAsync(Field, string.Empty, Live);
            var import = await importing;

            // Act — the edits released, then the import answered
            var releasing = edits.DisposeAsync();
            var isReleasedAtOnce = releasing.IsCompleted;
            import.Complete(browser.Engine);
            await syncing;
            await releasing;

            // Assert
            Assert.Multiple(
                () => Assert.True(isReleasedAtOnce),
                () => Assert.Empty(browser.Engine.Recorder.GetCalls("attach")),
                () => Assert.Empty(browser.Engine.Recorder.GetCalls("detach")));
        }

        [Fact]
        public async Task Should_release_unread_an_edit_still_waiting_as_its_edits_are_released()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            var edits = await FollowAsync(engine, string.Empty, Live, _ => Task.CompletedTask);
            await using var waiting = new FakeJSStreamReference("b"u8.ToArray());
            var (receiver, token) = GetReceiver(browser);
            await receiver.EditAsync(token, 2, 1, 0, new JSTransfer { Stream = waiting, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Act
            await edits.DisposeAsync();

            // Assert
            Assert.Multiple(
                () => Assert.Null(waiting.OpenedWith),
                () => Assert.True(waiting.IsDisposed));
        }

        [Fact]
        public async Task Should_release_unread_an_edit_for_a_registration_it_does_not_hold()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);
            await using var edits = await FollowAsync(engine, string.Empty, Live, _ => Task.CompletedTask);
            await using var stream = new FakeJSStreamReference("x"u8.ToArray());
            var (receiver, _) = GetReceiver(browser);

            // Act
            await receiver.EditAsync("99", 1, 0, 0, new JSTransfer { Stream = stream, IsText = true }, isCommit: false, selection: null, previousSelection: null);

            // Assert
            Assert.Multiple(
                () => Assert.Null(stream.OpenedWith),
                () => Assert.True(stream.IsDisposed),
                () => Assert.Equal(string.Empty, edits.Text));
        }

        [Fact]
        public async Task Should_refuse_a_maximum_length_below_one()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var browser = CreateBrowser();
            await using var watcher = new DomWatcher(browser.CreateEnvironment(loggerFactory));
            await using var engine = new DomEngine(watcher);

            // Act
            var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => FollowAsync(engine, string.Empty, Live with { MaxLength = 0 }, _ => Task.CompletedTask));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("options", exception.ParamName),
                () => Assert.Empty(browser.Runtime.Recorder.Calls));
        }
    }
}
