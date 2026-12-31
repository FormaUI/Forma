namespace Forma.Framework.JavaScript.Interop.Tests;

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Xunit;

public sealed class JSTransferTests
{
    private const long Accepted = 1024;

    private static readonly JsonTypeInfo<Extent> ExtentType = (JsonTypeInfo<Extent>)JsonSerializerOptions.Web.GetTypeInfo(typeof(Extent));

    private static JSTransfer CreateInline(string json)
        => JsonSerializer.Deserialize<JSTransfer>($$"""{ "value": {{json}} }""")!;

    private static JSTransfer CreateStreamed(FakeJSStreamReference stream, bool isText)
        => new() { Stream = stream, IsText = isText };

    /// <summary>A value a receiver reads as a type of its own.</summary>
    public sealed record Extent(string Name, double Width);

    public sealed class Text
    {
        [Fact]
        public async Task Should_read_a_text_carried_inline()
        {
            // Arrange
            var transfer = CreateInline("\"Héllo\"");

            // Act
            var text = await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal("Héllo", text);
        }

        [Fact]
        public async Task Should_read_nothing_sent_as_null()
        {
            // Arrange
            var transfer = CreateInline("null");

            // Act
            var text = await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(text);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_read_a_value_other_than_a_text_as_null(bool isStreamed)
        {
            // Arrange
            const string Json = """{ "tokens": [4, 5] }""";
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(Json));
            var transfer = isStreamed ? CreateStreamed(stream, isText: false) : CreateInline(Json);

            // Act
            var text = await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(text);
        }

        [Fact]
        public async Task Should_read_a_text_streamed_as_its_own_bytes()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes("中文 \"quoted\" \\ text"));
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var text = await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("中文 \"quoted\" \\ text", text),
                () => Assert.Equal(Accepted, stream.OpenedWith),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact(Timeout = 10_000)]
        public async Task Should_answer_a_streamed_text_whose_release_the_browser_never_answers()
        {
            // Arrange — as a release sent over a connection that went is never answered
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes("Héllo")) { LosesDisposal = true };
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var text = await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken);
            stream.LosesDisposal = false;

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Héllo", text),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_read_a_streamed_text_of_megabytes_in_pieces_of_64_kilobytes()
        {
            // Arrange — two megabytes, which a web view pulls through its runtime one read at a time
            const int Length = 2 * 1024 * 1024;
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(new string('x', Length)));
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var text = await transfer.ReadTextAsync(Length, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(Length, text?.Length),
                () => Assert.All(stream.ReadLengths, length => Assert.Equal(64 * 1024, length)),
                () => Assert.Equal(Length / (64 * 1024), stream.ReadLengths.Count));
        }

        [Fact]
        public async Task Should_yield_after_each_piece_of_a_streamed_text_whose_pieces_answer_at_once()
        {
            // Arrange — three pieces answering at once, as WebAssembly's do on the page's main thread, read where what yields waits to be run
            const int Length = 3 * 64 * 1024;
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(new string('x', Length)));
            var transfer = CreateStreamed(stream, isText: true);
            var context = new QueuedSynchronizationContext();
            ValueTask<string?> reading;

            // Act
            using (context.MakeCurrent())
            {
                reading = transfer.ReadTextAsync(Length, TestContext.Current.CancellationToken);
            }

            var readsBeforeYielding = stream.ReadLengths.Count;
            context.RunPending();
            var text = await reading;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(1, readsBeforeYielding),
                () => Assert.Equal(Length, text?.Length));
        }

        [Fact]
        public async Task Should_refuse_an_inline_text_longer_than_its_receiver_accepts()
        {
            // Arrange
            var transfer = CreateInline($"\"{new string('x', (int)Accepted + 1)}\"");

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.True(failure.IsRefused);
        }

        [Fact]
        public async Task Should_refuse_a_stream_longer_than_its_receiver_accepts_before_reading_it()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(new byte[Accepted + 1]);
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.Multiple(
                () => Assert.True(failure.IsRefused),
                () => Assert.Null(stream.OpenedWith),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_report_a_stream_that_breaks_on_its_way()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(new byte[10], new EndOfStreamException("The stream ended short."));
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.Multiple(
                () => Assert.False(failure.IsRefused),
                () => Assert.IsType<EndOfStreamException>(failure.InnerException),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_hold_what_a_stream_has_sent_however_long_it_declares_itself()
        {
            // Arrange
            const long Declared = 16 * 1024 * 1024;
            await using var stream = new FakeJSStreamReference(new byte[10], length: Declared);
            var transfer = CreateStreamed(stream, isText: true);

            // Act: the fake's first read answers at once, so the read's buffer is allocated on this thread before the read first yields
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            var read = transfer.ReadTextAsync(Declared, TestContext.Current.CancellationToken);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await read);

            // Assert
            Assert.Multiple(
                () => Assert.InRange(allocated, 0, Declared / 16),
                () => Assert.IsType<EndOfStreamException>(failure.InnerException),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_read_a_stream_longer_than_one_piece_whole()
        {
            // Arrange
            var text = string.Concat(Enumerable.Range(0, 60_000).Select(number => (char)('a' + (number % 26))));
            var sent = string.Concat(Enumerable.Repeat(text, 5));
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(sent));
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var read = await transfer.ReadTextAsync(sent.Length, TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(sent, read);
        }

        [Fact]
        public async Task Should_refuse_a_stream_declaring_a_negative_length_before_reading_it()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(new byte[10], length: -1);
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.Multiple(
                () => Assert.True(failure.IsRefused),
                () => Assert.Null(stream.OpenedWith),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_reject_a_negative_accepted_size()
        {
            // Arrange
            var transfer = CreateInline("\"x\"");

            // Act & Assert
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await transfer.ReadTextAsync(-1, TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_refuse_a_text_escaping_half_a_surrogate_pair(bool isStreamed)
        {
            // Arrange — a browser's JSON escapes a lone surrogate, which no .NET string can be read from
            const string Json = "\"before \\ud800 after\"";
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(Json));
            var transfer = isStreamed ? CreateStreamed(stream, isText: false) : CreateInline(Json);

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.True(failure.IsRefused);
        }

        [Fact]
        public async Task Should_read_a_transfer_carrying_no_value_as_null()
        {
            // Arrange
            var transfer = JsonSerializer.Deserialize<JSTransfer>("{}")!;

            // Act
            var text = await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(text);
        }
    }

    public sealed class Discarding
    {
        [Fact]
        public async Task Should_release_a_streamed_value_unread()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference("Kept"u8.ToArray());
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            await transfer.DiscardAsync();

            // Assert
            Assert.Multiple(
                () => Assert.Null(stream.OpenedWith),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_leave_an_inline_value_with_nothing_to_release()
        {
            // Arrange
            var transfer = CreateInline("\"Kept\"");

            // Act
            await transfer.DiscardAsync();

            // Assert
            Assert.Equal("Kept", await transfer.ReadTextAsync(Accepted, TestContext.Current.CancellationToken));
        }
    }

    public sealed class Json
    {
        [Fact]
        public async Task Should_read_a_value_carried_inline()
        {
            // Arrange
            var transfer = CreateInline("""{ "tokens": [1, 2, 3] }""");

            // Act
            var value = await transfer.ReadJsonAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal([1, 2, 3], value.GetProperty("tokens").EnumerateArray().Select(token => token.GetInt32()));
        }

        [Fact]
        public async Task Should_read_a_value_streamed_as_its_json()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes("""{ "tokens": [4, 5] }"""));
            var transfer = CreateStreamed(stream, isText: false);

            // Act
            var value = await transfer.ReadJsonAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal([4, 5], value.GetProperty("tokens").EnumerateArray().Select(token => token.GetInt32())),
                () => Assert.True(stream.IsDisposed));
        }

        [Fact]
        public async Task Should_yield_after_each_piece_of_a_value_s_json_whose_pieces_answer_at_once_and_parse_it_whole()
        {
            // Arrange — the JSON of thousands of tokens in pieces answering at once, as WebAssembly's do on the page's main thread,
            // read where what yields waits to be run
            var tokens = Enumerable.Range(100_000, (3 * 64 * 1024 / 7) + 100).ToArray();
            var json = JsonSerializer.SerializeToUtf8Bytes(tokens);
            await using var stream = new FakeJSStreamReference(json);
            var transfer = CreateStreamed(stream, isText: false);
            var context = new QueuedSynchronizationContext();
            ValueTask<JsonElement> reading;

            // Act
            using (context.MakeCurrent())
            {
                reading = transfer.ReadJsonAsync(json.Length, TestContext.Current.CancellationToken);
            }

            var readsBeforeYielding = stream.ReadLengths.Count;
            context.RunPending();
            var value = await reading;

            // Assert
            Assert.Multiple(
                () => Assert.Equal(1, readsBeforeYielding),
                () => Assert.Equal([64 * 1024, 64 * 1024, 64 * 1024, json.Length - (3 * 64 * 1024)], stream.ReadLengths),
                () => Assert.Equal(tokens, value.EnumerateArray().Select(token => token.GetInt32())));
        }

        [Fact]
        public async Task Should_read_a_value_streamed_in_one_piece_without_yielding()
        {
            // Arrange — the JSON of a value past the budget that one piece carries, read where what yields waits to be run
            var json = JsonSerializer.SerializeToUtf8Bytes(Enumerable.Range(100_000, 4000).ToArray());
            await using var stream = new FakeJSStreamReference(json);
            var transfer = CreateStreamed(stream, isText: false);
            var context = new QueuedSynchronizationContext();
            ValueTask<JsonElement> reading;

            // Act
            using (context.MakeCurrent())
            {
                reading = transfer.ReadJsonAsync(json.Length, TestContext.Current.CancellationToken);
            }

            // Assert
            Assert.Multiple(
                () => Assert.True(reading.IsCompleted),
                () => Assert.Equal([json.Length], stream.ReadLengths));
            Assert.Equal(4000, (await reading).GetArrayLength());
        }

        [Fact]
        public async Task Should_read_a_streamed_text_as_a_json_string()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes("a \"quoted\" text"));
            var transfer = CreateStreamed(stream, isText: true);

            // Act
            var value = await transfer.ReadJsonAsync(Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal("a \"quoted\" text", value.GetString());
        }

        [Fact]
        public async Task Should_report_a_stream_whose_json_does_not_parse()
        {
            // Arrange
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes("{ \"tokens\": [4, "));
            var transfer = CreateStreamed(stream, isText: false);

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadJsonAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.False(failure.IsRefused);
        }

        [Fact]
        public async Task Should_refuse_an_inline_value_larger_than_its_receiver_accepts()
        {
            // Arrange
            var transfer = CreateInline($"[{string.Join(',', Enumerable.Repeat(1, (int)Accepted))}]");

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadJsonAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.True(failure.IsRefused);
        }

        [Fact]
        public async Task Should_refuse_a_transfer_carrying_no_value()
        {
            // Arrange
            var transfer = JsonSerializer.Deserialize<JSTransfer>("{}")!;

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadJsonAsync(Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.True(failure.IsRefused);
        }
    }

    public sealed class Typed
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_read_a_value_as_its_receiver_s_type(bool isStreamed)
        {
            // Arrange
            const string Json = """{ "name": "column", "width": 120.5 }""";
            await using var stream = new FakeJSStreamReference(Encoding.UTF8.GetBytes(Json));
            var transfer = isStreamed ? CreateStreamed(stream, isText: false) : CreateInline(Json);

            // Act
            var extent = await transfer.ReadJsonAsync(ExtentType, Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(new Extent("column", 120.5), extent);
        }

        [Fact]
        public async Task Should_read_null_sent_as_null()
        {
            // Arrange
            var transfer = CreateInline("null");

            // Act
            var extent = await transfer.ReadJsonAsync(ExtentType, Accepted, TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(extent);
        }

        [Theory]
        [InlineData("\"a text\"")]
        [InlineData("[1, 2]")]
        [InlineData("""{ "name": "column", "width": "wide" }""")]
        [InlineData("""{ "name": "column", "width": 1e309 }""")]
        [InlineData("""{ "name": "column", "width": -1e309 }""")]
        [InlineData("""{ "name": "column", "width": "Infinity" }""")]
        [InlineData("""{ "name": "column", "width": "-Infinity" }""")]
        [InlineData("""{ "name": "column", "width": "NaN" }""")]
        [InlineData("""{ "name": "column", "width": "120" }""")]
        [InlineData("""{ "name": "\ud800", "width": 1 }""")]
        public async Task Should_refuse_a_value_that_is_not_its_receiver_s_type(string json)
        {
            // Arrange
            var transfer = CreateInline(json);

            // Act
            var failure = await Assert.ThrowsAsync<JSTransferException>(async () => await transfer.ReadJsonAsync(ExtentType, Accepted, TestContext.Current.CancellationToken));

            // Assert
            Assert.True(failure.IsRefused);
        }

        [Fact]
        public void Should_refuse_json_sent_otherwise_holding_a_number_past_what_a_double_holds()
        {
            // Arrange
            using var document = JsonDocument.Parse("""{ "name": "column", "width": 1e400 }""");

            // Act
            var failure = Assert.Throws<JSTransferException>(() => JSTransfer.Deserialize(document.RootElement, ExtentType));

            // Assert
            Assert.True(failure.IsRefused);
        }
    }
}
