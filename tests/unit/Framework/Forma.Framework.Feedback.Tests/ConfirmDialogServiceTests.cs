namespace Forma.Framework.Feedback.Tests;

using Forma.Framework.Feedback;

using Xunit;

public sealed class ConfirmDialogServiceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Should_reject_invalid_message(string? message)
    {
        var sut = new ConfirmDialogService();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => sut.ConfirmAsync(message!, "OK", "Cancel", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Should_reject_invalid_confirm_text(string? confirmText)
    {
        var sut = new ConfirmDialogService();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => sut.ConfirmAsync("Delete?", confirmText!, "Cancel", TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Should_reject_invalid_cancel_text(string? cancelText)
    {
        var sut = new ConfirmDialogService();

        await Assert.ThrowsAnyAsync<ArgumentException>(
            () => sut.ConfirmAsync("Delete?", "OK", cancelText!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Should_cancel_a_request_its_caller_gave_up_and_tell_its_subscribers()
    {
        // Arrange
        var sut = new ConfirmDialogService();
        var requestsSeen = new List<ConfirmDialogRequest?>();
        sut.Subscribe(() =>
        {
            requestsSeen.Add(sut.CurrentRequest);

            return Task.CompletedTask;
        });
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var confirming = sut.ConfirmAsync("Delete?", "OK", "Cancel", cancellation.Token);
        var request = sut.CurrentRequest!;

        // Act
        await cancellation.CancelAsync();

        // Assert
        Assert.True(request.Result.Task.IsCanceled);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => confirming);
        Assert.Multiple(
            () => Assert.Null(sut.CurrentRequest),
            () => Assert.Equal([request, null], requestsSeen));
    }

    [Fact]
    public async Task Should_hold_no_request_where_telling_its_subscribers_failed()
    {
        // Arrange
        var sut = new ConfirmDialogService();
        sut.Subscribe(() => throw new InvalidOperationException("The subscriber failed."));

        // Act
        await Assert.ThrowsAsync<AggregateException>(
            () => sut.ConfirmAsync("Delete?", "OK", "Cancel", TestContext.Current.CancellationToken));

        // Assert
        Assert.Null(sut.CurrentRequest);
    }
}
