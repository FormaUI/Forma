namespace Forma.Tests.Hosts;

using System.Diagnostics;
using System.Text.RegularExpressions;

/// <summary>A published web host running in a process of its own, on a port of this machine it chose as it started listening.</summary>
public sealed partial class WebHostProcess : IAsyncDisposable
{
    private readonly HostProcess _process;

    private WebHostProcess(HostProcess process, Uri address)
    {
        _process = process;
        Address = address;
    }

    /// <summary>The address the host listens on.</summary>
    public Uri Address { get; }

    /// <summary>Whether the host's process has exited, as one that crashed has.</summary>
    public bool HasExited
        => _process.HasExited;

    /// <summary>The last of what the host wrote, a line apiece.</summary>
    /// <param name="count">How many lines to give at most.</param>
    /// <returns>The lines, the newest last.</returns>
    public string GetOutput(int count)
        => _process.GetOutput(count);

    /// <summary>How many lines the host has written.</summary>
    public int LineCount
        => _process.LineCount;

    /// <summary>The lines the host wrote after its first <paramref name="lineCount"/>.</summary>
    /// <param name="lineCount">How many of the first lines to pass over, a <see cref="LineCount"/> read before.</param>
    /// <returns>The lines, the newest last.</returns>
    public IReadOnlyList<string> GetLinesAfter(int lineCount)
        => _process.GetLinesAfter(lineCount);

    /// <summary>Waits for the host to write that it finished answering a request, as ASP.NET Core's hosting log does once a request's answer is sent.</summary>
    /// <param name="cancellationToken">The token that ends the wait.</param>
    /// <returns>A task that completes once the host has written that it finished answering a request after the wait began.</returns>
    public Task WaitForFinishedRequestAsync(CancellationToken cancellationToken)
        => _process.WaitForNextLineAsync(FinishedRequestLine(), cancellationToken);

    /// <summary>Starts the host <paramref name="assembly"/> names from its publish in <paramref name="folder"/>, in production, once it says it has started and the address <paramref name="readyPath"/> names answers.</summary>
    /// <param name="folder">The folder the host was published to.</param>
    /// <param name="assembly">The host's assembly, its file name.</param>
    /// <param name="readyPath">The path, relative to the host's address, that answers once the host is ready.</param>
    /// <param name="environment">The environment variables the host starts with beside its own, by name.</param>
    /// <param name="cancellationToken">The token that ends the start, which stops the host.</param>
    /// <returns>The host, answering.</returns>
    /// <remarks>
    /// The host binds a port the system chooses as it starts listening and writes the address it listens on, which is read from what it
    /// writes, so no other process can take the port between its choice and the host's listening; it writes that it has started once
    /// everything it starts with is running, and is asked its ready address once then. A host that exits first, or doesn't answer, fails
    /// with what it wrote, and is stopped.
    /// </remarks>
    public static async Task<WebHostProcess> StartAsync(string folder, string assembly, string readyPath, IReadOnlyDictionary<string, string?>? environment = null, CancellationToken cancellationToken = default)
    {
        var start = new ProcessStartInfo("dotnet", assembly) { WorkingDirectory = folder };
        start.Environment["ASPNETCORE_URLS"] = "http://127.0.0.1:0";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";

        foreach (var (name, value) in environment ?? new Dictionary<string, string?>())
        {
            start.Environment[name] = value;
        }

        var process = HostProcess.Start(start, assembly);

        try
        {
            var listening = await process.WaitForLineAsync(ListeningLine(), "the address it listens on", cancellationToken).ConfigureAwait(false);
            var address = new Uri($"{listening.Groups["address"].Value.TrimEnd('/')}/");
            await process.WaitForLineAsync(StartedLine(), "that it has started", cancellationToken).ConfigureAwait(false);
            await process.EnsureAnswersAsync(new Uri(address, readyPath), cancellationToken).ConfigureAwait(false);

            return new WebHostProcess(process, address);
        }
        catch
        {
            await process.DisposeAsync().ConfigureAwait(false);

            throw;
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => _process.DisposeAsync();

    // The line a host's lifetime writes once it listens, naming the address with the port the system chose.
    [GeneratedRegex(@"Now listening on: (?<address>http://\S+)")]
    private static partial Regex ListeningLine();

    // The line a host's lifetime writes once the host and everything it starts with are running.
    [GeneratedRegex(@"Application started\.")]
    private static partial Regex StartedLine();

    // The line ASP.NET Core's hosting log writes once it has sent a request's answer, apart from the one it writes as the request starts
    // and the ones a client ends whether the host works or not: a WebSocket the request opened closing, with the status 101, and a
    // request the client gave up on, with 499.
    [GeneratedRegex(@"\bRequest finished \S+ \S+ \S+ - (?!101 |499 )\d{3}\b")]
    private static partial Regex FinishedRequestLine();
}
