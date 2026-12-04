namespace Forma.Blazor.Browser.Components;

using System.Diagnostics;
using System.Globalization;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

/// <summary>Stops the host once it has had no request open, and finished none, for the time <c>FORMA_BROWSER_IDLE_TIMEOUT</c> names: the components host the check loop keeps between its runs, so a host the loop never stopped doesn't outlive its use.</summary>
/// <remarks>A host the checks start themselves names no such time and ends with their process.</remarks>
internal sealed class IdleStop(TimeSpan timeout)
{
    private int _openRequests;
    private long _lastActivity = Stopwatch.GetTimestamp();

    /// <summary>Has <paramref name="app"/> stop once it has been idle for the time <c>FORMA_BROWSER_IDLE_TIMEOUT</c> names, where it names one.</summary>
    /// <param name="app">The host.</param>
    public static void Use(WebApplication app)
    {
        if (!TimeSpan.TryParse(Environment.GetEnvironmentVariable("FORMA_BROWSER_IDLE_TIMEOUT"), CultureInfo.InvariantCulture, out var idleTimeout))
        {
            return;
        }

        var idleStop = new IdleStop(idleTimeout);
        app.Use(idleStop.TrackAsync);
        _ = idleStop.WatchAsync(app.Lifetime);
    }

    // Counts the request open while it runs, and marks the host active as it finishes.
    private async Task TrackAsync(HttpContext context, RequestDelegate next)
    {
        Interlocked.Increment(ref _openRequests);

        try
        {
            await next(context).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Exchange(ref _lastActivity, Stopwatch.GetTimestamp());
            Interlocked.Decrement(ref _openRequests);
        }
    }

    // Looks once a minute, or once a timeout where it is shorter, and stops the host once it has been idle for the timeout.
    private async Task WatchAsync(IHostApplicationLifetime lifetime)
    {
        using var timer = new PeriodicTimer(timeout < TimeSpan.FromMinutes(1) ? timeout : TimeSpan.FromMinutes(1));

        try
        {
            while (await timer.WaitForNextTickAsync(lifetime.ApplicationStopping).ConfigureAwait(false))
            {
                if (Volatile.Read(ref _openRequests) == 0 && Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastActivity)) >= timeout)
                {
                    lifetime.StopApplication();

                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The host is stopping on its own.
        }
    }
}
