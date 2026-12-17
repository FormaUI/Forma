namespace Forma.Framework.Feedback.Tests;

using Forma.Framework.Feedback;

using Xunit;

public sealed class ToastServiceTests
{
    public sealed class ShowAsync
    {
        [Fact]
        public async Task Should_add_toast_with_defaults()
        {
            var sut = new ToastService();

            await sut.ShowAsync("Saved!", cancellationToken: TestContext.Current.CancellationToken);

            var toast = Assert.Single(sut.Toasts);
            Assert.Equal("Saved!", toast.Message);
            Assert.Equal(ToastType.Success, toast.Type);
            Assert.Equal(TimeSpan.FromSeconds(3), toast.Duration);
        }

        [Fact]
        public async Task Should_add_toast_with_custom_type_and_duration()
        {
            var sut = new ToastService();

            await sut.ShowAsync("Error!", ToastType.Error, TimeSpan.FromSeconds(5), cancellationToken: TestContext.Current.CancellationToken);

            var toast = Assert.Single(sut.Toasts);
            Assert.Equal(ToastType.Error, toast.Type);
            Assert.Equal(TimeSpan.FromSeconds(5), toast.Duration);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Should_reject_invalid_message(string? message)
        {
            var sut = new ToastService();

            await Assert.ThrowsAnyAsync<ArgumentException>(() => sut.ShowAsync(message!, cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Should_reject_negative_duration()
        {
            var sut = new ToastService();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => sut.ShowAsync("Msg", duration: TimeSpan.FromMilliseconds(-1), cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Should_reject_a_duration_longer_than_a_timer_waits()
        {
            var sut = new ToastService();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
                () => sut.ShowAsync("Msg", duration: TimeSpan.FromMilliseconds(uint.MaxValue), cancellationToken: TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task Should_add_a_toast_staying_the_longest_a_timer_waits()
        {
            var sut = new ToastService();

            await sut.ShowAsync("Msg", duration: TimeSpan.FromMilliseconds(uint.MaxValue - 1), cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(TimeSpan.FromMilliseconds(uint.MaxValue - 1), Assert.Single(sut.Toasts).Duration);
        }

        [Fact]
        public async Task Should_leave_the_toasts_a_reader_holds_as_they_were_when_the_toasts_change()
        {
            // Arrange
            var sut = new ToastService();
            await sut.ShowAsync("First", cancellationToken: TestContext.Current.CancellationToken);
            var held = sut.Toasts;

            // Act
            await sut.ShowAsync("Second", cancellationToken: TestContext.Current.CancellationToken);
            await sut.RemoveAsync(held[0].Id, TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["First"], held.Select(toast => toast.Message)),
                () => Assert.Equal(["Second"], sut.Toasts.Select(toast => toast.Message)));
        }

        [Fact]
        public async Task Should_add_a_toast_with_its_action_which_stays_without_a_duration()
        {
            // Arrange
            var sut = new ToastService();
            var action = new ToastAction("View Request") { Url = new Uri("/requests/42", UriKind.Relative) };

            // Act
            await sut.ShowAsync("Request sent.", ToastType.Info, action: action, cancellationToken: TestContext.Current.CancellationToken);

            // Assert
            var toast = Assert.Single(sut.Toasts);
            Assert.Multiple(
                () => Assert.Same(action, toast.Action),
                () => Assert.Null(toast.Duration));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Should_reject_an_action_without_a_label(string label)
        {
            // Arrange
            var sut = new ToastService();
            var action = new ToastAction(label) { Url = new Uri("/requests", UriKind.Relative) };

            // Act
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => sut.ShowAsync("Request sent.", action: action, cancellationToken: TestContext.Current.CancellationToken));

            // Assert
            Assert.Equal("action", exception.ParamName);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, true)]
        public async Task Should_reject_an_action_without_exactly_one_of_an_address_and_a_callback(bool hasUrl, bool hasRun)
        {
            // Arrange
            var sut = new ToastService();
            var action = new ToastAction("View Request")
            {
                Url = hasUrl ? new Uri("/requests", UriKind.Relative) : null,
                Run = hasRun ? () => Task.CompletedTask : null,
            };

            // Act
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => sut.ShowAsync("Request sent.", action: action, cancellationToken: TestContext.Current.CancellationToken));

            // Assert
            Assert.Equal("action", exception.ParamName);
        }

        [Fact]
        public async Task Should_reject_a_duration_beside_an_action()
        {
            // Arrange
            var sut = new ToastService();
            var action = new ToastAction("View Request") { Url = new Uri("/requests", UriKind.Relative) };

            // Act
            var exception = await Assert.ThrowsAsync<ArgumentException>(() => sut.ShowAsync("Request sent.", duration: TimeSpan.FromSeconds(5), action: action, cancellationToken: TestContext.Current.CancellationToken));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("duration", exception.ParamName),
                () => Assert.Empty(sut.Toasts));
        }
    }

    public sealed class RemoveAsync
    {
        [Fact]
        public async Task Should_remove_toast_by_id()
        {
            var sut = new ToastService();
            await sut.ShowAsync("Toast 1", cancellationToken: TestContext.Current.CancellationToken);
            var id = sut.Toasts[0].Id;

            await sut.RemoveAsync(id, TestContext.Current.CancellationToken);

            Assert.Empty(sut.Toasts);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task Should_reject_invalid_id(string? id)
        {
            var sut = new ToastService();

            await Assert.ThrowsAnyAsync<ArgumentException>(() => sut.RemoveAsync(id!, TestContext.Current.CancellationToken));
        }
    }
}
