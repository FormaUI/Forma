namespace Forma.Blazor.Tests.Components;

using System.Globalization;

using Forma.Blazor.Components;
using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Culture;
using Forma.Tests.Interop;
using Forma.Tests.Shared;

using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

public sealed class ComponentContextExtensionsTests
{
    public sealed class TryFocusAsync
    {
        // The identifier Blazor's ElementReference.FocusAsync calls, which the fake runtime takes in the page's place.
        private const string Focus = "Blazor._internal.domWrapper.focus";

        [Fact]
        public async Task Should_answer_false_once_the_connection_comes_back_and_ask_the_focus_once()
        {
            // Arrange — a focus whose answer the dropped connection never brings
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((_, _) => null);
            runtime.Recorder.Hold(Focus);
            await using var context = CreateContext(runtime, loggerFactory);
            var focusing = context.TryFocusAsync(CreateElement(runtime)).AsTask();
            await runtime.Recorder.WaitForCallAsync(Focus, _ => true);

            // Act
            JSConnection.Get(runtime).Renew();
            var isFocused = await focusing.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            // Assert
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.False(isFocused),
                () => Assert.Single(runtime.Recorder.GetCalls(Focus)),
                () => Assert.Equal(LogLevel.Debug, entry.Level),
                () => Assert.Contains("cut short by a dropped connection", entry.Message, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Should_ask_the_browser_to_focus_the_element_and_answer_true_once_it_has(bool preventScroll)
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((_, _) => null);
            await using var context = CreateContext(runtime, loggerFactory);
            var element = CreateElement(runtime);

            // Act
            var isFocused = await context.TryFocusAsync(element, preventScroll);

            // Assert
            var call = Assert.Single(runtime.Recorder.GetCalls(Focus));
            Assert.Multiple(
                () => Assert.True(isFocused),
                () => Assert.Equal(element.Id, Assert.IsType<ElementReference>(call.Arguments[0]).Id),
                () => Assert.Equal(preventScroll, call.Arguments[1]),
                () => Assert.Empty(loggerFactory.Entries));
        }

        [Fact]
        public async Task Should_answer_false_where_the_circuit_is_gone_and_log_it_at_debug()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((_, _) => throw new JSDisconnectedException("The circuit is gone."));
            await using var context = CreateContext(runtime, loggerFactory);

            // Act
            var isFocused = await context.TryFocusAsync(CreateElement(runtime));

            // Assert
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.False(isFocused),
                () => Assert.Equal(LogLevel.Debug, entry.Level),
                () => Assert.Contains("circuit dropped", entry.Message, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_answer_false_for_an_element_not_yet_drawn_and_ask_nothing()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((_, _) => null);
            await using var context = CreateContext(runtime, loggerFactory);

            // Act
            var isFocused = await context.TryFocusAsync(default);

            // Assert
            Assert.Multiple(
                () => Assert.False(isFocused),
                () => Assert.Empty(runtime.Recorder.Calls),
                () => Assert.Empty(loggerFactory.Entries));
        }

        [Fact]
        public async Task Should_let_a_script_that_refuses_the_element_reach_the_caller()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((_, _) => throw new JSException("Unable to focus an invalid element."));
            await using var context = CreateContext(runtime, loggerFactory);

            // Act
            var exception = await Assert.ThrowsAsync<JSException>(async () => await context.TryFocusAsync(CreateElement(runtime)));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Unable to focus an invalid element.", exception.Message),
                () => Assert.Empty(loggerFactory.Entries));
        }

        [Fact]
        public async Task Should_let_the_runtime_s_own_timeout_reach_the_caller_while_the_connection_lasts()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();
            var runtime = new RecordingJSRuntime((_, _) => throw new TaskCanceledException("The runtime's timeout elapsed."));
            await using var context = CreateContext(runtime, loggerFactory);

            // Act
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await context.TryFocusAsync(CreateElement(runtime)));

            // Assert
            Assert.Empty(loggerFactory.Entries);
        }

        [Fact]
        public async Task Should_refuse_a_missing_context()
        {
            // Act
            var exception = await Assert.ThrowsAsync<ArgumentNullException>(async () => await ComponentContextExtensions.TryFocusAsync(null!, default));

            // Assert
            Assert.Equal("context", exception.ParamName);
        }

        private static ComponentContext CreateContext(RecordingJSRuntime runtime, FakeLoggerFactory loggerFactory)
            => new(new FakeCultureState(CultureInfo.GetCultureInfo("en")), () => runtime, () => NullStringLocaleFactory.Instance.Create(typeof(ComponentContextExtensionsTests)), () => loggerFactory.CreateLogger("Owner"));

        // An element the renderer drew, its reference carrying the runtime Blazor's focus calls.
        private static ElementReference CreateElement(RecordingJSRuntime runtime)
            => new("element", new WebElementReferenceContext(runtime));
    }
}
