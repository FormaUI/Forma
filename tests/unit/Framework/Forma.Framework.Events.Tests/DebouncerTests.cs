namespace Forma.Framework.Events.Tests;

using Microsoft.Extensions.Time.Testing;

using Xunit;

public sealed class DebouncerTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(100);

    private static (Debouncer Debouncer, FakeTimeProvider Clock) Create()
    {
        var clock = new FakeTimeProvider();

        return (new Debouncer(clock), clock);
    }

    [Fact]
    public async Task Should_run_the_action_once_the_delay_has_passed()
    {
        // Arrange
        var (debouncer, clock) = Create();
        var runs = 0;

        // Act
        var request = debouncer.DebounceAsync(_ => { runs++; return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken);
        var beforeTheDelay = runs;
        clock.Advance(Delay);
        await request;

        // Assert
        Assert.Multiple(
            () => Assert.Equal(0, beforeTheDelay),
            () => Assert.Equal(1, runs));
    }

    [Fact]
    public async Task Should_run_only_the_latest_request_when_another_arrives_in_time()
    {
        // Arrange
        var (debouncer, clock) = Create();
        var ran = new List<string>();

        // Act
        var first = debouncer.DebounceAsync(_ => { ran.Add("first"); return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay / 2);
        var second = debouncer.DebounceAsync(_ => { ran.Add("second"); return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken);
        await first;
        clock.Advance(Delay);
        await second;

        // Assert
        Assert.Equal(["second"], ran);
    }

    [Fact]
    public async Task Should_run_a_request_made_as_an_earlier_one_hears_its_cancellation()
    {
        // Arrange — the first request's action asks for a second as it hears its cancellation, between the reads of a cancel
        var (debouncer, clock) = Create();
        var listening = new TaskCompletionSource();
        var held = new TaskCompletionSource();
        var ran = new List<string>();
        var second = ValueTask.CompletedTask;
        async Task HoldAsync(CancellationToken token)
        {
            using var registration = token.Register(() => second = debouncer.DebounceAsync(_ => { ran.Add("second"); return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken));
            listening.SetResult();
            await held.Task;
        }

        var first = debouncer.DebounceAsync(HoldAsync, Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay);
        await listening.Task;

        // Act
        debouncer.Cancel();
        clock.Advance(Delay);
        await second;
        held.SetResult();
        await first;

        // Assert
        Assert.Equal(["second"], ran);
    }

    [Fact]
    public async Task Should_run_nothing_after_cancel()
    {
        // Arrange
        var (debouncer, clock) = Create();
        var runs = 0;

        // Act
        var request = debouncer.DebounceAsync(_ => { runs++; return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken);
        debouncer.Cancel();
        clock.Advance(Delay);
        await request;

        // Assert
        Assert.Equal(0, runs);
    }

    [Fact]
    public async Task Should_run_a_request_with_no_delay_at_once()
    {
        // Arrange
        var (debouncer, _) = Create();
        var runs = 0;

        // Act
        await debouncer.DebounceAsync(_ => { runs++; return Task.CompletedTask; }, TimeSpan.Zero, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task Should_accept_a_new_request_after_one_has_run()
    {
        // Arrange
        var (debouncer, clock) = Create();
        var runs = 0;
        var first = debouncer.DebounceAsync(_ => { runs++; return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay);
        await first;

        // Act
        var second = debouncer.DebounceAsync(_ => { runs++; return Task.CompletedTask; }, Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay);
        await second;

        // Assert
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task Should_cancel_a_running_action_when_a_new_request_arrives()
    {
        // Arrange
        var (debouncer, clock) = Create();
        var firstStarted = new TaskCompletionSource();
        var firstToken = CancellationToken.None;

        // Act
        var first = debouncer.DebounceAsync(async token =>
        {
            firstToken = token;
            firstStarted.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }, Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay);
        await firstStarted.Task;
        var second = debouncer.DebounceAsync(_ => Task.CompletedTask, Delay, TestContext.Current.CancellationToken);
        await first;
        clock.Advance(Delay);
        await second;

        // Assert
        Assert.True(firstToken.IsCancellationRequested);
    }

    [Fact]
    public async Task Should_cancel_a_running_action_when_cancelled()
    {
        // Arrange
        var (debouncer, clock) = Create();
        var started = new TaskCompletionSource();
        var actionToken = CancellationToken.None;

        // Act
        var request = debouncer.DebounceAsync(async token =>
        {
            actionToken = token;
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }, Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay);
        await started.Task;
        debouncer.Cancel();
        await request;

        // Assert
        Assert.True(actionToken.IsCancellationRequested);
    }

    [Fact]
    public async Task Should_abandon_a_waiting_request_when_the_caller_cancels()
    {
        // Arrange
        var (debouncer, clock) = Create();
        using var caller = new CancellationTokenSource();
        var runs = 0;

        // Act
        var request = debouncer.DebounceAsync(_ => { runs++; return Task.CompletedTask; }, Delay, caller.Token);
        await caller.CancelAsync();
        clock.Advance(Delay);
        await request;

        // Assert
        Assert.Equal(0, runs);
    }

    [Fact]
    public async Task Should_reject_a_null_action_or_a_negative_delay()
    {
        // Arrange
        var (debouncer, _) = Create();

        // Act & Assert
        await Assert.ThrowsAsync<ArgumentNullException>(async () => await debouncer.DebounceAsync(null!, Delay, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await debouncer.DebounceAsync(_ => Task.CompletedTask, TimeSpan.FromMilliseconds(-1), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Should_reject_a_null_clock()
        => Assert.Throws<ArgumentNullException>(() => new Debouncer(null!));

    [Fact]
    public async Task Should_throw_a_cancellation_the_action_throws_that_its_token_did_not_cause()
    {
        // Arrange — an action that times out, as a request over HTTP does
        var (debouncer, clock) = Create();

        // Act
        var request = debouncer.DebounceAsync(_ => throw new TaskCanceledException("The request timed out."), Delay, TestContext.Current.CancellationToken);
        clock.Advance(Delay);

        // Assert
        await Assert.ThrowsAsync<TaskCanceledException>(async () => await request);
    }
}
