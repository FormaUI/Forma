namespace Forma.Framework.Browser.Interop.Tests.Operations;

using Forma.Framework.Browser.Interop.Operations;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

using Xunit;

public sealed class ElementLabelsTests
{
    private static readonly ElementReference Menu = new("menu");

    // A browser importing the module, under an owner logging through the factory.
    private static JSEnvironment CreateEnvironment(RecordingJSObjectReference module, FakeLoggerFactory loggerFactory)
        => new(new RecordingJSRuntime((identifier, _) => identifier == "import" ? module : null), loggerFactory.CreateLogger("Owner"), Guid.CreateVersion7());

    public sealed class Reading
    {
        [Fact]
        public async Task Should_read_the_labels_the_browser_answers_beside_their_keys()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var module = new RecordingJSObjectReference((_, _) => new JSTransfer { Value = InteropAnswer.Parse("[{ \"key\": \"open\", \"label\": \"Open\" }, { \"key\": \"close\", \"label\": \"Close\" }]") });
            await using var labels = new ElementLabels(CreateEnvironment(module, loggerFactory));

            // Act
            var read = await labels.ReadAsync(Menu, "[role=menuitem]", "data-rid");

            // Assert
            Assert.NotNull(read);
            Assert.Equal([new ElementLabel { Key = "open", Label = "Open" }, new ElementLabel { Key = "close", Label = "Close" }], read);
            Assert.Empty(loggerFactory.Entries);
        }

        [Fact]
        public async Task Should_ask_the_browser_once_with_the_container_the_selector_and_the_key_attribute()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var module = new RecordingJSObjectReference((_, _) => new JSTransfer { Value = InteropAnswer.Parse("[]") });
            await using var labels = new ElementLabels(CreateEnvironment(module, loggerFactory));

            // Act
            await labels.ReadAsync(Menu, "[role=menuitem]", "data-rid");

            // Assert
            var call = Assert.Single(module.Recorder.Calls);
            Assert.Multiple(
                () => Assert.Equal("read", call.Identifier),
                () => Assert.Equal([Menu, "[role=menuitem]", "data-rid"], call.Arguments));
        }

        [Theory]
        [InlineData("[{ \"key\": \"open\", \"label\": null }]")]
        [InlineData("[{ \"key\": null, \"label\": \"Open\" }]")]
        [InlineData("[null]")]
        [InlineData("[\"Open\"]")]
        [InlineData("\"Open\"")]
        public async Task Should_refuse_labels_that_do_not_give_each_element_a_key_and_a_label_and_log_it_at_debug(string json)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            await using var module = new RecordingJSObjectReference((_, _) => new JSTransfer { Value = InteropAnswer.Parse(json) });
            await using var labels = new ElementLabels(CreateEnvironment(module, loggerFactory));

            // Act
            var read = await labels.ReadAsync(Menu, "[role=menuitem]", "data-rid");

            // Assert
            Assert.Null(read);
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.Equal(LogLevel.Debug, entry.Level),
                () => Assert.Contains("refused", entry.Message, StringComparison.Ordinal));
        }
    }
}
