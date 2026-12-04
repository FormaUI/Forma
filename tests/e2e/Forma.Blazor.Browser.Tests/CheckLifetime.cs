namespace Forma.Blazor.Browser.Tests;

using System.Collections.Concurrent;
using System.Reflection;

using Xunit.Sdk;
using Xunit.v3;

/// <summary>How each check ends what it opened, however it ends: within a time limit from the moment it opens the first of it, with what failed in ending it reported beside the check's own failure, so nothing it opened runs on into the checks after it.</summary>
/// <remarks>
/// A check ends what it opens, a page's context, a web view or an application, as it disposes it; each is also added here with how it
/// ends, so a check still running <see cref="Limit"/> after it opened the first is ended from outside. What it opened ends, which fails
/// whichever of the check's calls was waiting on it, its turn in a shared web view passes on, and its cancellation token is cancelled,
/// which ends each wait of the check's outside Playwright: a turn, a shared start, a process starting or exiting, a host readying, and
/// every task, semaphore and polling loop; the check then fails with its limit named beside what it was waiting on. A failure in ending
/// what a check opened is recorded rather than thrown, and fails the check beside the failure it ended with, never in its place.
/// </remarks>
public static class CheckLifetime
{
    /// <summary>How long a check may run from the moment it opens its first page or application, ten times what the slowest takes.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

    // How long ending one thing a check opened may take, once the check passed its limit.
    private static readonly TimeSpan EndTimeout = TimeSpan.FromMinutes(1);

    private static readonly ConcurrentDictionary<string, RunningCheck> RunningChecks = new(StringComparer.Ordinal);

    /// <summary>Adds <paramref name="end"/> to what ends the check running now should it pass its <see cref="Limit"/>, which starts as the check adds the first.</summary>
    /// <param name="description">What <paramref name="end"/> ends, as the check's output names it, such as <c>its browser context</c>.</param>
    /// <param name="end">Ends what the check opened, as its own disposal does; it may run beside that disposal, or after it.</param>
    public static void AddEnd(string description, Func<Task> end)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(end);

        if (TestContext.Current is { Test.UniqueID: { } checkId } testContext)
        {
            RunningChecks.GetOrAdd(checkId, _ => new RunningCheck(testContext)).AddEnd(description, end);
        }
    }

    /// <summary>Runs <paramref name="completed"/> once the check running now has ended, as it finishes or once its limit has ended what it opened, whichever comes first.</summary>
    /// <param name="completed">What to do once the check has ended, such as letting go of a host it ran on, which may record a failure for the check by <see cref="RecordFailure"/> as it runs.</param>
    /// <returns>The check's unique identity, by which <see cref="RecordFailure"/> names it, or <see langword="null"/> where no check is running, in which case <paramref name="completed"/> runs at once.</returns>
    public static string? OnCompleted(Action completed)
    {
        ArgumentNullException.ThrowIfNull(completed);

        if (TestContext.Current is { Test.UniqueID: { } checkId } testContext)
        {
            RunningChecks.GetOrAdd(checkId, _ => new RunningCheck(testContext)).OnCompleted(completed);

            return checkId;
        }

        completed();

        return null;
    }

    /// <summary>Records <paramref name="message"/> for the running check <paramref name="checkId"/> names, which fails it beside the failure it ends with, as what another check found of what they share.</summary>
    /// <param name="checkId">The check's unique identity.</param>
    /// <param name="message">What failed, as a sentence.</param>
    public static void RecordFailure(string checkId, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(checkId);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (RunningChecks.TryGetValue(checkId, out var check))
        {
            check.RecordFailure(message);
        }
    }

    /// <summary>Records a failure in ending what the check running now opened, which fails the check beside the failure it ends with.</summary>
    /// <param name="failure">The failure.</param>
    public static void RecordEndFailure(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);

        if (TestContext.Current is { Test.UniqueID: { } checkId } testContext)
        {
            RunningChecks.GetOrAdd(checkId, _ => new RunningCheck(testContext)).RecordEndFailure(failure);
        }
    }

    /// <summary>Runs <paramref name="end"/>, which ends what a check opened, after <paramref name="failure"/> stopped the check, reporting both where ending fails too.</summary>
    /// <param name="end">Ends what the check opened, such as closing its context.</param>
    /// <param name="failure">The failure that stopped the check.</param>
    /// <returns>A task that completes once what the check opened has ended.</returns>
    /// <exception cref="AggregateException">Ending failed too; it holds <paramref name="failure"/> first and the ending's own failure after it.</exception>
    public static async Task EndAfterFailureAsync(Func<Task> end, Exception failure)
    {
        ArgumentNullException.ThrowIfNull(end);
        ArgumentNullException.ThrowIfNull(failure);

        try
        {
            await end().ConfigureAwait(false);
        }
        catch (Exception endFailure)
        {
            throw new AggregateException(failure, endFailure);
        }
    }

    /// <summary>Stops the limit of the check <paramref name="checkId"/> names, which has ended, runs what was to run once it ended, and takes what failed.</summary>
    /// <param name="checkId">The check's unique identity.</param>
    /// <returns>Each failure, as a sentence: the limit the check passed, each failure in ending what it opened, and each failure recorded for it, as while what was to run once it ended ran.</returns>
    public static IReadOnlyList<string> Complete(string checkId)
    {
        if (!RunningChecks.TryGetValue(checkId, out var check))
        {
            return [];
        }

        var failures = check.Complete();
        RunningChecks.TryRemove(checkId, out _);

        return failures;
    }

    // A check that has opened something: its limit, what ends what it opened, and what failed in ending it.
    private sealed class RunningCheck(ITestContext testContext)
    {
        private readonly CancellationTokenSource _limit = new();
        private readonly ConcurrentQueue<(string Description, Func<Task> End)> _ends = new();
        private readonly ConcurrentQueue<string> _failures = new();
        private readonly ConcurrentQueue<Action> _completions = new();
        private int _isWatching;

        public void AddEnd(string description, Func<Task> end)
        {
            _ends.Enqueue((description, end));

            if (Interlocked.Exchange(ref _isWatching, 1) == 0)
            {
                _ = WatchAsync();
            }
        }

        public void RecordEndFailure(Exception failure)
            => _failures.Enqueue($"Ending what the check opened failed: {failure}");

        public void RecordFailure(string message)
            => _failures.Enqueue(message);

        public void OnCompleted(Action completed)
            => _completions.Enqueue(completed);

        public IReadOnlyList<string> Complete()
        {
            _limit.Cancel();
            _limit.Dispose();
            RunCompletions();

            return [.. _failures];
        }

        // Each completion runs once, as the check finishes or once its limit has ended what it opened.
        private void RunCompletions()
        {
            while (_completions.TryDequeue(out var completed))
            {
                completed();
            }
        }

        // Once the limit passes, everything the check opened ends, the latest first, as its own disposals would end them, and the check's
        // cancellation token is cancelled, for a wait of its own that takes it.
        private async Task WatchAsync()
        {
            try
            {
                await Task.Delay(Limit, _limit.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            var ends = _ends.Reverse().ToList();
            var description = string.Join(", ", ends.Select(end => end.Description));
            _failures.Enqueue($"The check was still running {Limit.TotalMinutes} minutes after it opened its first page or application, so what it opened was ended: {description}. The failure it ended with is what it was waiting on.");
            WriteOutput($"The check passed its limit of {Limit.TotalMinutes} minutes, so what it opened ends: {description}.");

            foreach (var (endDescription, end) in ends)
            {
                var ending = end().WaitAsync(EndTimeout);
                await ending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

                if (ending.Exception is { } exception)
                {
                    _failures.Enqueue($"Ending {endDescription} once the check passed its limit failed: {exception}");
                }
            }

            RunCompletions();
            testContext.CancelCurrentTest();
        }

        private void WriteOutput(string message)
        {
            try
            {
                testContext.TestOutputHelper?.WriteLine(message);
            }
            catch (InvalidOperationException)
            {
                // The check has ended, and its output with it.
            }
        }
    }
}

/// <summary>Ends each check as it finishes: stops its limit, and fails it with what failed in ending what it opened, beside the failure it ended with.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class EndCheckAttribute : BeforeAfterTestAttribute
{
    /// <inheritdoc />
    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        ArgumentNullException.ThrowIfNull(test);

        if (CheckLifetime.Complete(test.UniqueID) is { Count: > 0 } failures)
        {
            throw new XunitException(string.Join(Environment.NewLine, failures));
        }
    }
}
