namespace Forma.Framework.JavaScript.Interop.Tests;

using Forma.Framework.JavaScript.Interop;
using Forma.Tests.Interop;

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
}
