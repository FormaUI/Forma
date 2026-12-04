namespace Forma.Blazor.Browser.Tests;

using System.ComponentModel;
using System.Runtime.InteropServices;

/// <summary>What one process's native windows do, as Windows reports it: each window created or destroyed, shown or hidden, or given a new title, after which a wait reads the windows again.</summary>
/// <remarks>The events reach a thread of the watch's own, whose messages it dispatches until it is disposed. A wait reads the windows, and reads them again after each event, failing once the windows went its stall guard without an event.</remarks>
internal sealed class NativeWindowEvents : IDisposable
{
    // The events reported, from a window created to a window given a new title, the hook taking every event between.
    private const uint ObjectCreate = 0x8000;
    private const uint ObjectNameChange = 0x800C;

    // The message that ends the watch's thread.
    private const uint QuitMessage = 0x0012;

    // How long the windows can go without an event before a wait counts them stopped: the deadline the run keeps for a page that
    // has stopped.
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);

    private readonly Lock _gate = new();
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly NativeMethods.WinEventProcedure _procedure;
    private readonly Thread _thread;
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint _threadId;

    private NativeWindowEvents(int processId)
    {
        _procedure = OnEvent;
        _thread = new Thread(() => Run(processId)) { IsBackground = true, Name = $"Native window events of {processId}" };
    }

    /// <summary>Starts watching the native windows of the process <paramref name="processId"/> names.</summary>
    /// <param name="processId">The process.</param>
    /// <returns>The watch, its events reported from now on.</returns>
    public static async Task<NativeWindowEvents> WatchAsync(int processId)
    {
        var events = new NativeWindowEvents(processId);
        events._thread.Start();
        await events._started.Task.ConfigureAwait(false);

        return events;
    }

    /// <summary>Waits until <paramref name="isReached"/> holds of the windows, reading them now and again after each event.</summary>
    /// <param name="isReached">Whether the windows stand as awaited, read as the wait starts and after each event.</param>
    /// <param name="describe">What the windows show, which a failure ends with.</param>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once <paramref name="isReached"/> holds.</returns>
    /// <exception cref="TimeoutException">The windows went the stall guard without an event before it held.</exception>
    public async Task WaitAsync(Func<bool> isReached, Func<string> describe, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isReached);
        ArgumentNullException.ThrowIfNull(describe);

        while (true)
        {
            Task changed;

            lock (_gate)
            {
                changed = _changed.Task;
            }

            if (isReached())
            {
                return;
            }

            try
            {
                await changed.WaitAsync(StallTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException($"{describe()}, and the windows went {StallTimeout.TotalSeconds} seconds without an event.", exception);
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!NativeMethods.PostThreadMessage(_threadId, QuitMessage, 0, 0))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        _thread.Join();
    }

    // The thread sets the hook, has a queue for its messages before the watch starts, and dispatches them until it is told to quit,
    // then takes the hook away.
    private void Run(int processId)
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        _ = NativeMethods.PeekMessage(out _, 0, 0, 0, 0);
        var hook = NativeMethods.SetWinEventHook(ObjectCreate, ObjectNameChange, 0, Marshal.GetFunctionPointerForDelegate(_procedure), (uint)processId, 0, 0);

        if (hook == 0)
        {
            _started.SetException(new InvalidOperationException($"Windows reports no event of the native windows of process {processId}."));

            return;
        }

        _started.SetResult();

        try
        {
            while (NativeMethods.GetMessage(out var message, 0, 0, 0) > 0)
            {
                _ = NativeMethods.DispatchMessage(in message);
            }
        }
        finally
        {
            _ = NativeMethods.UnhookWinEvent(hook);
        }
    }

    // An event of a window itself, rather than of a part inside it, is a change the waits read the windows again on.
    private void OnEvent(nint hook, uint eventType, nint window, int objectId, int childId, uint eventThread, uint eventTime)
    {
        if (objectId != 0 || childId != 0)
        {
            return;
        }

        TaskCompletionSource changed;

        lock (_gate)
        {
            changed = _changed;
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        changed.SetResult();
    }
}
