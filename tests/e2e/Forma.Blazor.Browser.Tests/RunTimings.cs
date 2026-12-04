namespace Forma.Blazor.Browser.Tests;

using System.Diagnostics;
using System.Text.Json;

/// <summary>What the checks' process spends its time on beside the checks themselves, written among the runner's messages, where the browser step reads each into the run's progress feed.</summary>
/// <remarks>Each timing is a line of its own on the process's output, <c>forma-timing</c> and a JSON object naming what took the time and how many seconds it took, written once it ends.</remarks>
public static class RunTimings
{
    // The marker a timing's line opens with, which the browser step reads it by.
    private const string Marker = "forma-timing ";

    /// <summary>Writes how long the checks' process took to start and find its checks, from its start to now.</summary>
    public static void WriteProcessStart()
        => Write("starting the checks' process and finding its checks", DateTime.Now - Process.GetCurrentProcess().StartTime);

    /// <summary>Runs <paramref name="action"/> and writes how long it took once it ends, whether it succeeded or failed.</summary>
    /// <typeparam name="T">What the action gives.</typeparam>
    /// <param name="name">What the action does, in words.</param>
    /// <param name="action">The action.</param>
    /// <returns>What the action gave.</returns>
    public static async Task<T> TimeAsync<T>(string name, Func<Task<T>> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        var started = Stopwatch.GetTimestamp();

        try
        {
            return await action().ConfigureAwait(false);
        }
        finally
        {
            Write(name, Stopwatch.GetElapsedTime(started));
        }
    }

    /// <summary>Runs <paramref name="action"/> and writes how long it took once it ends, whether it succeeded or failed.</summary>
    /// <param name="name">What the action does, in words.</param>
    /// <param name="action">The action.</param>
    /// <returns>A task that completes once the action has.</returns>
    public static async ValueTask TimeAsync(string name, Func<ValueTask> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        var started = Stopwatch.GetTimestamp();

        try
        {
            await action().ConfigureAwait(false);
        }
        finally
        {
            Write(name, Stopwatch.GetElapsedTime(started));
        }
    }

    // One line, written whole, so the runner's messages around it stay lines of their own.
    private static void Write(string name, TimeSpan elapsed)
        => Console.Out.WriteLine(Marker + JsonSerializer.Serialize(new Dictionary<string, object> { ["name"] = name, ["seconds"] = Math.Round(elapsed.TotalSeconds, 2) }));
}
