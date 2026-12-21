namespace Forma.Tests.Hosts;

using System.ComponentModel;
using System.Diagnostics;

/// <summary>Ends a process with every process it started.</summary>
internal static class ProcessTree
{
    // The error Windows answers a request to terminate a process that is already ending with.
    private const int AccessDenied = 5;

    /// <summary>Ends <paramref name="process"/> and every process it started, still running or already ending.</summary>
    /// <param name="process">The process to end, started.</param>
    /// <remarks>
    /// A process of the tree that is already ending refuses its termination with <c>ERROR_ACCESS_DENIED</c>, as a WebView2 browser's
    /// processes do once the application hosting them is ended, so a kill whose every refusal is that one has ended the tree. Any other
    /// refusal is thrown.
    /// </remarks>
    public static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (AggregateException exception) when (OperatingSystem.IsWindows() && exception.InnerExceptions.All(inner => inner is Win32Exception { NativeErrorCode: AccessDenied }))
        {
            // Every process the kill couldn't end was already ending.
        }
    }
}
