namespace Forma.Blazor.Browser.Tests;

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.ExceptionServices;

using Xunit.Sdk;
using Xunit.v3;

/// <summary>How each check ends what it opened, however it ends: within a time limit from the moment it opens the first of it, with what failed in ending it reported beside the check's own failure, so nothing it opened runs on into the checks after it.</summary>
/// <remarks>
/// A check ends what it opens, a page's context, a web view or an application, as it disposes it; each is also added here with how it
/// ends, so a check still running <see cref="Limit"/> after it opened the first is ended from outside. What it opened ends, which fails
/// whichever of the check's calls was waiting on it, its turn in a shared web view passes on, and its cancellation token is cancelled,
/// which ends each wait of the check's outside Playwright: a turn, a shared start, a process starting or exiting, a host readying, and
/// every task, semaphore and polling loop; the check then fails with its limit named beside what it was waiting on. A failure in ending
/// what a check opened is recorded rather than thrown, and fails the check beside the failure it ended with, never in its place. A
/// Playwright wait of the check that times out, an action's or an expectation's, or a wait of the checks' own on a page that stopped,
/// starts reading the pages the check opened as it is thrown, with the element the wait last resolved, as <see cref="PageAnswers"/>
/// reads them, and what the check opened ends only once the reading is done; a check that fails then says how each page answered as it
/// timed out. A check that fails also tells what each description added for it says, as what a host it ran on logged while it ran.
/// </remarks>
public static class CheckLifetime
{
    /// <summary>How long a check may run from the moment it opens its first page or application, ten times what the slowest takes.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

    // How long ending one thing a check opened may take, once the check passed its limit.
    private static readonly TimeSpan EndTimeout = TimeSpan.FromMinutes(1);

    // How long what a check opened waits for the reading of its pages before it ends, past the reading's own timeouts: a Chromium page
    // whose every reading times out takes about 80 seconds, and a second one's trace waits for the first's.
    private static readonly TimeSpan ReadingTimeout = TimeSpan.FromMinutes(2);

    private static readonly ConcurrentDictionary<string, RunningCheck> RunningChecks = new(StringComparer.Ordinal);

    private static int _isWatchingTimeouts;

    /// <summary>Adds <paramref name="end"/> to what ends the check running now should it pass its <see cref="Limit"/>, which starts as the check adds the first, and <paramref name="pages"/> to what a Playwright wait of the check that times out reads.</summary>
    /// <param name="description">What <paramref name="end"/> ends, as the check's output names it, such as <c>its browser context</c>.</param>
    /// <param name="end">Ends what the check opened, as its own disposal does; it may run beside that disposal, or after it.</param>
    /// <param name="pages">The pages of what <paramref name="end"/> ends, as they stand when read, such as a browser context's.</param>
    /// <returns>The end the check runs in place of <paramref name="end"/>, which lets a reading of the check's pages finish first.</returns>
    public static Func<Task> AddEnd(string description, Func<Task> end, Func<IEnumerable<IPage>>? pages = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        ArgumentNullException.ThrowIfNull(end);

        if (TestContext.Current is not { Test.UniqueID: { } checkId } testContext)
        {
            return end;
        }

        var check = RunningChecks.GetOrAdd(checkId, _ => new RunningCheck(testContext));
        check.AddEnd(description, end);

        if (pages is not null)
        {
            check.AddPages(pages);
            WatchTimeouts();
        }

        return async () =>
        {
            await check.WaitForReadingAsync().ConfigureAwait(false);
            await end().ConfigureAwait(false);
        };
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

    /// <summary>Adds <paramref name="describe"/> to what the check running now says should it fail, beside the failure it ends with, as what a host it ran on logged meanwhile.</summary>
    /// <param name="describe">Describes what the check ran on, as a sentence, or answers <see langword="null"/> where there is nothing to say.</param>
    public static void AddFailureDescription(Func<string?> describe)
    {
        ArgumentNullException.ThrowIfNull(describe);

        if (TestContext.Current is { Test.UniqueID: { } checkId } testContext)
        {
            RunningChecks.GetOrAdd(checkId, _ => new RunningCheck(testContext)).AddFailureDescription(describe);
        }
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
    /// <param name="hasFailed">Whether the check failed, which is when how its pages answered as a Playwright wait of it timed out, and what its descriptions say, are told.</param>
    /// <returns>Each failure, as a sentence: the limit the check passed, each failure in ending what it opened, each failure recorded for it, as while what was to run once it ended ran, and, where the check failed, how each page it held open answered as a Playwright wait of it timed out, and what each of its descriptions says.</returns>
    public static IReadOnlyList<string> Complete(string checkId, bool hasFailed)
    {
        if (!RunningChecks.TryGetValue(checkId, out var check))
        {
            return [];
        }

        var failures = check.Complete(hasFailed);
        RunningChecks.TryRemove(checkId, out _);

        return failures;
    }

    // Reads the pages of a running check whose Playwright wait times out, from the first check that adds pages to read.
    private static void WatchTimeouts()
    {
        if (Interlocked.Exchange(ref _isWatchingTimeouts, 1) == 0)
        {
            AppDomain.CurrentDomain.FirstChanceException += ReadPagesOnTimeout;
        }
    }

    // A timeout is first thrown within the check's own flow, before the check's disposal ends what it opened, so its pages are read
    // while they are open.
    private static void ReadPagesOnTimeout(object? sender, FirstChanceExceptionEventArgs args)
    {
        if (IsPageTimeout(args.Exception) && TestContext.Current is { Test.UniqueID: { } checkId } && RunningChecks.TryGetValue(checkId, out var check))
        {
            check.StartReading(args.Exception);
        }
    }

    // A Playwright action or wait that ran out of time, or an expectation that never came true, each failing with Playwright's call log,
    // or a wait of the checks' own on a page that stopped.
    private static bool IsPageTimeout(Exception exception)
        => exception is PageStallException
            || (exception is TimeoutException or PlaywrightException
                && exception.Message.Contains("Call log:", StringComparison.Ordinal)
                && (exception is TimeoutException || exception.Message.Contains("- Expect \"", StringComparison.Ordinal)));

    // A check that has opened something: its limit, what ends what it opened, and what failed in ending it.
    private sealed class RunningCheck(ITestContext testContext)
    {
        private readonly CancellationTokenSource _limit = new();
        private readonly ConcurrentQueue<(string Description, Func<Task> End)> _ends = new();
        private readonly ConcurrentQueue<string> _failures = new();
        private readonly ConcurrentQueue<Action> _completions = new();
        private readonly ConcurrentQueue<Func<IEnumerable<IPage>>> _pages = new();
        private readonly ConcurrentQueue<Func<string?>> _failureDescriptions = new();
        private Task<IReadOnlyList<string>>? _reading;
        private int _isReading;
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

        public void AddPages(Func<IEnumerable<IPage>> pages)
            => _pages.Enqueue(pages);

        public void AddFailureDescription(Func<string?> describe)
            => _failureDescriptions.Enqueue(describe);

        // Reads the pages the check holds open, with the element the first timed-out wait last resolved, once, however many timeouts the
        // check meets.
        public void StartReading(Exception timeout)
        {
            if (Interlocked.Exchange(ref _isReading, 1) == 0)
            {
                Volatile.Write(ref _reading, Task.Run(() => PageAnswers.ReadAsync([.. _pages.SelectMany(pages => pages())], timeout)));
            }
        }

        public async Task WaitForReadingAsync()
        {
            if (Volatile.Read(ref _reading) is { } reading)
            {
                await ((Task)reading).WaitAsync(ReadingTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        public IReadOnlyList<string> Complete(bool hasFailed)
        {
            _limit.Cancel();
            _limit.Dispose();
            RunCompletions();

            if (hasFailed && Volatile.Read(ref _reading) is { } reading)
            {
                ((Task)reading).WaitAsync(ReadingTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing).GetAwaiter().GetResult();

                if (reading.IsCompletedSuccessfully)
                {
                    foreach (var answer in reading.Result)
                    {
                        _failures.Enqueue(answer);
                    }
                }
                else
                {
                    _failures.Enqueue($"As the check's wait timed out, its pages couldn't be read: {reading.Exception?.InnerException?.Message ?? $"the reading took longer than {ReadingTimeout.TotalMinutes} minutes"}.");
                }
            }

            if (hasFailed)
            {
                foreach (var describe in _failureDescriptions)
                {
                    if (describe() is { } description)
                    {
                        _failures.Enqueue(description);
                    }
                }
            }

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

            await WaitForReadingAsync().ConfigureAwait(false);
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

/// <summary>Ends each check as it finishes: stops its limit, and fails it with what failed in ending what it opened, beside the failure it ended with, and, where it failed, with how each of its pages answered as a Playwright wait of it timed out and what each description added for it says.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class EndCheckAttribute : BeforeAfterTestAttribute
{
    /// <inheritdoc />
    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        ArgumentNullException.ThrowIfNull(test);

        if (CheckLifetime.Complete(test.UniqueID, TestContext.Current.TestState?.Result == TestResult.Failed) is { Count: > 0 } failures)
        {
            throw new XunitException(string.Join(Environment.NewLine, failures));
        }
    }
}
