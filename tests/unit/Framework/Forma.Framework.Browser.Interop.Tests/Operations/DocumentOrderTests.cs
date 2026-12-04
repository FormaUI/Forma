namespace Forma.Framework.Browser.Interop.Tests.Operations;

using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

using Xunit;

public sealed class DocumentOrderTests
{
    private static readonly ElementReference Menu = new("menu");

    private static readonly string[] Keys = ["third", "first", "second"];

    // A browser importing the module, under an owner logging through the factory.
    private static JSEnvironment CreateEnvironment(RecordingJSObjectReference module, FakeLoggerFactory loggerFactory)
        => new(new RecordingJSRuntime((identifier, _) => identifier == "import" ? module : null), loggerFactory.CreateLogger("Owner"), Guid.CreateVersion7());

    public sealed class Reading
    {
        [Fact]
        public async Task Should_read_the_keys_the_browser_answers()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var module = new RecordingJSObjectReference((_, _) => InlineTransfer.Of(Keys));
            await using var order = new DocumentOrder(CreateEnvironment(module, loggerFactory));

            // Act
            var keys = await order.ReadAsync(Menu, "[role=menuitem]", "data-rid");

            // Assert
            Assert.NotNull(keys);
            Assert.Equal(Keys, keys);
            Assert.Empty(loggerFactory.Entries);
        }

        [Fact]
        public async Task Should_ask_the_browser_once_with_the_container_the_selector_and_the_key_attribute()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var module = new RecordingJSObjectReference((_, _) => InlineTransfer.Of(Keys));
            await using var order = new DocumentOrder(CreateEnvironment(module, loggerFactory));

            // Act
            await order.ReadAsync(Menu, "[role=menuitem]", "data-rid");

            // Assert
            var call = Assert.Single(module.Recorder.Calls);
            Assert.Multiple(
                () => Assert.Equal("read", call.Identifier),
                () => Assert.Equal([Menu, "[role=menuitem]", "data-rid"], call.Arguments));
        }

        [Theory]
        [InlineData("[\"first\", null]")]
        [InlineData("[\"first\", 2]")]
        [InlineData("{ \"keys\": [\"first\"] }")]
        public async Task Should_refuse_an_order_holding_something_other_than_a_key_and_log_it_at_debug(string json)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var module = new RecordingJSObjectReference((_, _) => new JSTransfer { Value = InteropAnswer.Parse(json) });
            await using var order = new DocumentOrder(CreateEnvironment(module, loggerFactory));

            // Act
            var keys = await order.ReadAsync(Menu, "[role=menuitem]", "data-rid");

            // Assert
            Assert.Null(keys);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.Equal(LogLevel.Debug, entry.Level),
                () => Assert.Contains("refused", entry.Message, StringComparison.Ordinal));
        }
    }
}
