namespace Forma.Tests.Hosts;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;

/// <summary>A host a check started in a process of its own, in the job of the check's process, with what it writes recorded a line apiece as it writes it.</summary>
internal sealed class HostProcess : IAsyncDisposable
{
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(1);

    private readonly Process _process;
    private readonly ConcurrentQueue<string> _output = new();
    private readonly Lock _outputLock = new();
    private readonly List<(Regex Pattern, TaskCompletionSource<Match> Written)> _lineWaits = [];
    private readonly List<Action> _lineWatches = [];
    private int _isDisposed;

    private HostProcess(Process process, string name)
    {
        _process = process;
        Name = name;
    }

    /// <summary>The host's name, which a failure names it by.</summary>
    public string Name { get; }

    /// <summary>The host's process.</summary>
    public int Id
        => _process.Id;

    /// <summary>Whether the host's process has exited.</summary>
    public bool HasExited
        => _process.HasExited;

    /// <summary>Starts the host <paramref name="start"/> describes, reading what it writes, its output and its errors.</summary>
    /// <param name="start">How the host starts; its output and its errors are redirected here.</param>
    /// <param name="name">The host's name, which a failure names it by.</param>
    /// <returns>The host, started.</returns>
    /// <exception cref="InvalidOperationException">The host didn't start.</exception>
    public static HostProcess Start(ProcessStartInfo start, string name)
    {
        start.UseShellExecute = false;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        var host = new HostProcess(new Process { StartInfo = start }, name);
        host._process.OutputDataReceived += (_, args) => host.Record(args.Data);
        host._process.ErrorDataReceived += (_, args) => host.Record(args.Data);

        if (!host._process.Start())
        {
            host._process.Dispose();

            throw new InvalidOperationException($"{name} did not start.");
        }

        HostJob.Add(host._process);
        host._process.BeginOutputReadLine();
        host._process.BeginErrorReadLine();

        return host;
    }

    /// <summary>The last of what the host wrote, a line apiece.</summary>
    /// <param name="count">How many lines to give at most.</param>
    /// <returns>The lines, the newest last.</returns>
    public string GetOutput(int count)
        => string.Join(Environment.NewLine, _output.TakeLast(count));

    /// <summary>How many lines the host has written.</summary>
    public int LineCount
        => _output.Count;

    /// <summary>The lines the host wrote after its first <paramref name="lineCount"/>.</summary>
    /// <param name="lineCount">How many of the first lines to pass over, a <see cref="LineCount"/> read before.</param>
    /// <returns>The lines, the newest last.</returns>
    public IReadOnlyList<string> GetLinesAfter(int lineCount)
        => [.. _output.Skip(lineCount)];

    /// <summary>What the host wrote, all of it, as a sentence a failure ends with.</summary>
    /// <returns>The sentence, with a space ahead of it.</returns>
    public string DescribeOutput()
        => _output.IsEmpty ? " It wrote nothing." : $" It wrote:{Environment.NewLine}{string.Join(Environment.NewLine, _output)}";

    /// <summary>Waits a minute at most for the host to write a line <paramref name="pattern"/> matches, as the address it listens on.</summary>
    /// <param name="pattern">The line's pattern.</param>
    /// <param name="description">What the line says, which a failure names it by, as <c>the address it listens on</c>.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>The match, the first line written that matched.</returns>
    /// <exception cref="InvalidOperationException">The host exited before it wrote the line.</exception>
    /// <exception cref="TimeoutException">The host didn't write the line within a minute.</exception>
    public async Task<Match> WaitForLineAsync(Regex pattern, string description, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        var written = new TaskCompletionSource<Match>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_outputLock)
        {
            if (_output.Select(line => pattern.Match(line)).FirstOrDefault(match => match.Success) is { } writtenBefore)
            {
                return writtenBefore;
            }

            _lineWaits.Add((pattern, written));
        }

        var finished = await Task.WhenAny(written.Task, _process.WaitForExitAsync(cancellationToken), Task.Delay(AnswerTimeout, cancellationToken)).ConfigureAwait(false);

        if (finished == written.Task)
        {
            return await written.Task.ConfigureAwait(false);
        }

        lock (_outputLock)
        {
            _lineWaits.RemoveAll(lineWait => lineWait.Written == written);
        }

        cancellationToken.ThrowIfCancellationRequested();

        throw _process.HasExited
            ? new InvalidOperationException($"{Name} exited with code {_process.ExitCode} before it wrote {description}.{DescribeOutput()}")
            : new TimeoutException($"{Name} didn't write {description} within a minute.{DescribeOutput()}");
    }

    /// <summary>Has <paramref name="written"/> called for each line the host writes from now on.</summary>
    /// <param name="written">Called with the line kept, under the lock the host keeps its lines under.</param>
    /// <returns>What stops the calls.</returns>
    public IDisposable WatchLines(Action written)
    {
        ArgumentNullException.ThrowIfNull(written);

        lock (_outputLock)
        {
            _lineWatches.Add(written);
        }

        return new LineWatch(this, written);
    }

    /// <summary>Asks <paramref name="address"/>, which the host answers with success once it is ready, as it is once it has said so.</summary>
    /// <param name="address">The address the host answers once it is ready.</param>
    /// <param name="cancellationToken">The token that ends the request.</param>
    /// <returns>A task that completes once the address answered with success.</returns>
    /// <exception cref="InvalidOperationException">The address answered with a failure, or not at all within a minute; the exception says what the host wrote.</exception>
    public async Task EnsureAnswersAsync(Uri address, CancellationToken cancellationToken)
    {
        using var client = new HttpClient { Timeout = AnswerTimeout };

        try
        {
            using var response = await client.GetAsync(address, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new InvalidOperationException($"{Name} answered {(int)response.StatusCode} at {address}, which it answers with success once it is ready.{DescribeOutput()}");
            }
        }
        catch (Exception exception) when (exception is HttpRequestException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new InvalidOperationException($"{Name} didn't answer at {address} once it was ready: {exception.Message}.{DescribeOutput()}", exception);
        }
    }

    /// <summary>Waits for the host's process to exit, as it does once it is done.</summary>
    /// <param name="timeout">How long to wait at most.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once the process exited.</returns>
    public Task WaitForExitAsync(TimeSpan timeout, CancellationToken cancellationToken)
        => _process.WaitForExitAsync(cancellationToken).WaitAsync(timeout, cancellationToken);

    /// <summary>Waits for the host to write a line <paramref name="pattern"/> matches, after the wait began.</summary>
    /// <param name="pattern">The line's pattern.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once the host has written such a line.</returns>
    public async Task WaitForNextLineAsync(Regex pattern, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pattern);

        var written = new TaskCompletionSource<Match>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_outputLock)
        {
            _lineWaits.Add((pattern, written));
        }

        try
        {
            await written.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lock (_outputLock)
            {
                _lineWaits.RemoveAll(lineWait => lineWait.Written == written);
            }
        }
    }

    /// <summary>Stops the host, with every process it started, where it still runs.</summary>
    /// <returns>A task that completes once the host's process exited.</returns>
    /// <remarks>The host stops once, however many times it is disposed, as a host the checks restarted is, and the run's end after it.</remarks>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1)
        {
            return;
        }

        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync().ConfigureAwait(false);
        }

        _process.Dispose();
    }

    // Each line is kept, and answers every wait for a line it matches, under the lock a wait looks at the lines written before it under.
    private void Record(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_outputLock)
        {
            _output.Enqueue(line);

            foreach (var written in _lineWatches)
            {
                written();
            }

            for (var index = _lineWaits.Count - 1; index >= 0; index--)
            {
                if (_lineWaits[index].Pattern.Match(line) is { Success: true } match)
                {
                    _lineWaits[index].Written.TrySetResult(match);
                    _lineWaits.RemoveAt(index);
                }
            }
        }
    }

    // A watch of the host's lines, which disposing stops.
    private sealed class LineWatch(HostProcess host, Action written) : IDisposable
    {
        public void Dispose()
        {
            lock (host._outputLock)
            {
                host._lineWatches.Remove(written);
            }
        }
    }
}
