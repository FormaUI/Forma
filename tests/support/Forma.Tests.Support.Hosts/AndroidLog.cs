namespace Forma.Tests.Hosts;

using System.Diagnostics;

/// <summary>A log of the Android device adb reads as the device writes it, a line apiece, from the moment it started reading.</summary>
public sealed class AndroidLog : IDisposable
{
    // How long a wait for a line goes before it counts the device stopped, the line never written.
    private static readonly TimeSpan LineTimeout = TimeSpan.FromMinutes(1);

    private readonly Process _process;
    private readonly Lock _gate = new();
    private readonly List<string> _lines = [];
    private readonly List<(Func<string, bool> IsAwaited, TaskCompletionSource<string> Written)> _waits = [];

    private AndroidLog(Process process)
    {
        _process = process;
    }

    /// <summary>Starts reading what <paramref name="process"/>, adb reading the device's log, writes, in the job of the check's process, so the reading stops with it.</summary>
    /// <param name="process">adb, started reading the log.</param>
    /// <returns>The log.</returns>
    internal static AndroidLog Start(Process process)
    {
        var log = new AndroidLog(process);
        HostJob.Add(process);
        process.OutputDataReceived += (_, args) => log.Record(args.Data);
        process.ErrorDataReceived += (_, args) => log.Record(args.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        return log;
    }

    /// <summary>Waits until the device writes a line <paramref name="isAwaited"/> accepts, one written since the log started reading among them.</summary>
    /// <param name="isAwaited">Whether a line is the one awaited.</param>
    /// <param name="description">What the line says, which a failure names it by.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>The line.</returns>
    /// <exception cref="TimeoutException">The device wrote no such line within a minute; the exception says the last lines it wrote.</exception>
    public async Task<string> WaitForLineAsync(Func<string, bool> isAwaited, string description, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isAwaited);

        var written = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (_gate)
        {
            if (_lines.Find(line => isAwaited(line)) is { } writtenBefore)
            {
                return writtenBefore;
            }

            _waits.Add((isAwaited, written));
        }

        try
        {
            return await written.Task.WaitAsync(LineTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            string lines;

            string windows;

            lock (_gate)
            {
                _waits.RemoveAll(wait => wait.Written == written);
                lines = string.Join(Environment.NewLine, _lines.TakeLast(20));
                windows = string.Join(Environment.NewLine, _lines.Where(IsWindowLine).Take(40));
            }

            throw new TimeoutException($"The device didn't log {description} within {LineTimeout.TotalMinutes} minute; the activities and windows it logged meanwhile:{Environment.NewLine}{(windows.Length == 0 ? "none" : windows)}{Environment.NewLine}and it last logged:{Environment.NewLine}{lines}", exception);
        }
    }

    // Whether a line of the device's events tells of an activity or a window: one started, resumed or not responding, a window drawn or
    // dimmed, or the input focus moving, which name the step a request to open one went as far as.
    private static bool IsWindowLine(string line)
        => line.Contains("/wm_", StringComparison.Ordinal) || line.Contains("/am_create_activity", StringComparison.Ordinal) || line.Contains("/am_restart_activity", StringComparison.Ordinal)
            || line.Contains("/am_resume_activity", StringComparison.Ordinal) || line.Contains("/am_anr", StringComparison.Ordinal) || line.Contains("/am_crash", StringComparison.Ordinal)
            || line.Contains("/input_focus", StringComparison.Ordinal);

    /// <summary>Stops reading the log.</summary>
    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
        }

        _process.Dispose();
    }

    private void Record(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_gate)
        {
            _lines.Add(line);

            for (var index = _waits.Count - 1; index >= 0; index--)
            {
                if (_waits[index].IsAwaited(line))
                {
                    _waits[index].Written.TrySetResult(line);
                    _waits.RemoveAt(index);
                }
            }
        }
    }
}
