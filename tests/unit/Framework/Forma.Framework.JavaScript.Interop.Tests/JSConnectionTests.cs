namespace Forma.Framework.JavaScript.Interop.Tests;

using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;

using Microsoft.JSInterop;

using Xunit;

public sealed class JSConnectionTests
{
    public sealed class Get
    {
        [Fact]
        public void Should_answer_one_connection_for_each_runtime()
        {
            // Arrange
            var runtime = new FakeJSRuntime((_, _) => null);
            var otherRuntime = new FakeJSRuntime((_, _) => null);

            // Act
            var connection = JSConnection.Get(runtime);

            // Assert
            Assert.Same(connection, JSConnection.Get(runtime));
            Assert.NotSame(connection, JSConnection.Get(otherRuntime));
        }
    }

    public sealed class Renew
    {
        [Fact]
        public void Should_end_the_token_of_the_connection_it_replaces()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var ended = connection.Token;

            // Act
            connection.Renew();

            // Assert
            Assert.True(ended.IsCancellationRequested);
            Assert.False(connection.Token.IsCancellationRequested);
        }

        [Fact]
        public void Should_hand_what_resumes_as_the_token_ends_the_token_of_the_connection_that_came_up()
        {
            // Arrange — a waiter that crosses again as soon as its connection ends
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var resumedWith = CancellationToken.None;
            using var registration = connection.Token.Register(() => resumedWith = connection.Token);

            // Act
            connection.Renew();

            // Assert
            Assert.True(resumedWith.CanBeCanceled);
            Assert.False(resumedWith.IsCancellationRequested);
            Assert.Equal(connection.Token, resumedWith);
        }
    }

    public sealed class WaitAsync
    {
        [Fact(Timeout = 10_000)]
        public async Task Should_end_a_call_the_runtime_stopped_waiting_for_while_its_connection_was_down_cut_short_as_the_next_connection_comes_up()
        {
            // Arrange — the runtime's own timeout ending a call the connection's drop left unanswered
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;
            connection.MarkDown();

            // Act
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), crossed);
            var isWaitingUntilTheConnectionComesUp = !waiting.IsCompleted;
            connection.Renew();

            // Assert
            Assert.True(isWaitingUntilTheConnectionComesUp);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(waiting.IsCanceled);
            Assert.True(crossed.IsCancellationRequested);
        }

        [Fact]
        public async Task Should_end_a_call_the_runtime_stopped_waiting_for_while_its_connection_is_up_at_once()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;

            // Act
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), crossed);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            Assert.False(crossed.IsCancellationRequested);
        }

        [Fact]
        public async Task Should_end_a_call_the_runtime_stopped_waiting_for_after_its_connection_came_back_at_once()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            connection.MarkDown();
            connection.Renew();
            var crossed = connection.Token;

            // Act
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), crossed);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
            Assert.False(crossed.IsCancellationRequested);
        }

        [Fact]
        public async Task Should_answer_what_the_call_answers()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));

            // Act
            var answer = await connection.WaitAsync(Task.FromResult(120));

            // Assert
            Assert.Equal(120, answer);
        }
    }

    public sealed class IsCutShort
    {
        [Fact]
        public void Should_answer_false_while_the_connection_lasts()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));

            // Act
            var isCutShort = connection.IsCutShort(connection.Token);

            // Assert
            Assert.False(isCutShort);
        }

        [Fact]
        public void Should_answer_true_once_the_connection_after_it_came_up()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;

            // Act
            connection.Renew();

            // Assert
            Assert.True(connection.IsCutShort(crossed));
        }

        [Fact]
        public void Should_answer_false_once_its_circuit_closed()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;

            // Act
            connection.End();

            // Assert
            Assert.False(connection.IsCutShort(crossed));
        }
    }

    public sealed class End
    {
        [Fact(Timeout = 10_000)]
        public async Task Should_end_what_waits_on_the_connection_as_a_disconnection()
        {
            // Arrange — a call the browser never answers
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;
            var waiting = connection.WaitAsync(new TaskCompletionSource<int>().Task, crossed);

            // Act
            connection.End();

            // Assert
            await Assert.ThrowsAsync<JSDisconnectedException>(() => waiting.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(crossed.IsCancellationRequested);
        }

        [Fact]
        public async Task Should_end_a_canceled_call_whose_token_never_ends_as_canceled_while_no_circuit_closed()
        {
            // Arrange
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));

            // Act
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), CancellationToken.None);

            // Assert
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }

        [Fact]
        public async Task Should_end_a_call_canceled_as_its_circuit_closed_as_a_disconnection()
        {
            // Arrange — a call canceled as its circuit closed
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;
            connection.End();

            // Act
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), crossed);

            // Assert
            await Assert.ThrowsAsync<JSDisconnectedException>(() => waiting);
        }

        [Fact(Timeout = 10_000)]
        public async Task Should_end_a_call_the_runtime_stopped_waiting_for_while_its_connection_was_down_as_a_disconnection()
        {
            // Arrange — a drop the circuit never comes back from
            var connection = JSConnection.Get(new FakeJSRuntime((_, _) => null));
            var crossed = connection.Token;
            connection.MarkDown();
            var waiting = connection.WaitAsync(Task.FromCanceled<int>(new CancellationToken(canceled: true)), crossed);

            // Act
            connection.End();

            // Assert
            await Assert.ThrowsAsync<JSDisconnectedException>(() => waiting.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(crossed.IsCancellationRequested);
        }
    }
}
