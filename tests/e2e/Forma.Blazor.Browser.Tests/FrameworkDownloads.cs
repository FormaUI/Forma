namespace Forma.Blazor.Browser.Tests;

/// <summary>The _framework requests a page makes, each tracked as itself, two for one address apart, and the end Blazor records for the WebAssembly download an Auto page starts.</summary>
/// <remarks>
/// A request is pending until it finishes with a successful response or fails, and a failure is kept apart until the page requests the
/// same address again, as the runtime's loader does with a download that failed. An Auto page whose resources aren't cached yet has the
/// runtime download them one at a time, which leaves a moment with nothing pending between one resource and the next, and between a
/// failed download and the loader's next attempt, so the download ends where Blazor says it does: once every resource is in, it records
/// their hash under <c>blazor-resource-hash</c>, which Auto reads on the next visit to render in WebAssembly. It ends too where the
/// loader gives up on a download, which it reports to the console. A request that starts after that is recorded as late rather than
/// reopening the wait, until tracking stops.
/// </remarks>
public sealed class FrameworkDownloads
{
    // How long the downloads can go with no request starting or settling before the wait counts them stopped.
    private static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(1);

    // How the runtime's loader begins the console error it reports a download it gave up on with.
    private const string LoaderFailure = "Error in mono_download_assets";

    // Answers once Blazor has recorded the hash of the resources it downloaded, read on a timer; a page whose storage can't be read yet
    // hasn't.
    private const string HashRecorded = """
        () => new Promise(resolve => {
            const read = () => {
                try {
                    if (localStorage.getItem('blazor-resource-hash') !== null) {
                        resolve();

                        return;
                    }
                } catch {
                    // The page's storage can't be read yet.
                }

                setTimeout(read, 100);
            };

            read();
        })
        """;

    private readonly IPage _page;
    private readonly Lock _gate = new();
    private readonly HashSet<IRequest> _pending = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string, string> _failures = new(StringComparer.Ordinal);
    private readonly List<string> _late = [];
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? _hashWatch;
    private string? _loaderReport;
    private bool _isHashRecorded;
    private bool _isReady;
    private bool _isStopped;

    /// <summary>Starts tracking the page's _framework requests.</summary>
    /// <param name="page">The page whose requests are tracked.</param>
    public FrameworkDownloads(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        _page = page;
        page.Request += (_, request) => Start(request);
        page.RequestFinished += async (_, request) =>
        {
            if (IsFramework(request))
            {
                var response = await request.ResponseAsync().ConfigureAwait(false);
                Settle(request, response is { Ok: true } ? null : $"status {response?.Status}");
            }
        };
        page.RequestFailed += (_, request) =>
        {
            if (IsFramework(request))
            {
                Settle(request, request.Failure ?? "failed");
            }
        };
        page.Console += (_, message) =>
        {
            if (message.Type == "error" && message.Text.StartsWith(LoaderFailure, StringComparison.Ordinal))
            {
                Report(message.Text);
            }
        };
    }

    /// <summary>The requests that failed and weren't made again, each with why.</summary>
    public IReadOnlyList<string> Failed
    {
        get
        {
            lock (_gate)
            {
                return [.. _failures.Values];
            }
        }
    }

    /// <summary>The requests that started once Blazor recorded the download's end.</summary>
    public IReadOnlyList<string> Late
    {
        get
        {
            lock (_gate)
            {
                return [.. _late];
            }
        }
    }

    /// <summary>Waits until Blazor has recorded the hash of the resources it downloaded, or the runtime's loader has given up on a download, failing once a minute passes with no request starting or settling.</summary>
    /// <returns>A task that completes once the download has ended.</returns>
    /// <remarks>How long the framework takes to download grows with the pages downloading it beside this one on a busy machine, so the wait bounds how long the downloads go without moving rather than how long they take.</remarks>
    public async Task WaitAsync()
    {
        StartWatchingHash();

        while (true)
        {
            Task changed;
            string pending;

            lock (_gate)
            {
                if (_isHashRecorded || _loaderReport is not null)
                {
                    _isReady = true;

                    return;
                }

                changed = _changed.Task;
                pending = _pending.Count == 0 ? "nothing pending and the resources' hash not recorded" : $"{string.Join(", ", _pending.Select(GetName))} pending";
                pending += _failures.Count == 0 ? string.Empty : $", and failed: {string.Join(", ", _failures.Values)}";
            }

            try
            {
                await changed.WaitAsync(StallTimeout, TestContext.Current.CancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                Assert.Fail($"The page's framework stopped downloading: no request started or settled for a minute, with {pending}.");
            }
        }
    }

    /// <summary>Waits until the page has downloaded the framework and recorded the resources it loaded, as <see cref="WaitAsync"/> does, then stops tracking.</summary>
    /// <returns>A task that completes once tracking stopped.</returns>
    /// <remarks>A request that failed and wasn't made again, or a download the loader gave up on, fails the check there, naming it, since Auto stays on the Server without what it failed to download.</remarks>
    public async Task StopOnceDownloadedAsync()
    {
        await WaitAsync().ConfigureAwait(false);

        string? report;
        lock (_gate)
        {
            report = _loaderReport;
        }

        var failed = Failed;
        Assert.True(failed.Count == 0 && report is null, $"The page's framework didn't download: {string.Join(", ", failed)}. {report}");
        Stop();
    }

    /// <summary>Stops tracking, so what the page requests next, a reload's requests among it, is no late start.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            _isStopped = true;
        }
    }

    // Watches, once, in the page the wait was asked of, for Blazor's record of the download's end.
    private void StartWatchingHash()
    {
        lock (_gate)
        {
            if (_hashWatch is not null)
            {
                return;
            }

            _hashWatch = WatchHashAsync();
        }
    }

    private async Task WatchHashAsync()
    {
        try
        {
            await _page.EvaluateAsync(HashRecorded).ConfigureAwait(false);
        }
        catch (PlaywrightException)
        {
            // The page closed before Blazor recorded the hash, which the wait's stall guard reports.
            return;
        }

        lock (_gate)
        {
            _isHashRecorded = true;
            Change();
        }
    }

    private void Start(IRequest request)
    {
        if (!IsFramework(request))
        {
            return;
        }

        lock (_gate)
        {
            if (_isStopped)
            {
                return;
            }

            _failures.Remove(request.Url);

            if (_isReady)
            {
                _late.Add(GetName(request));
            }
            else
            {
                _pending.Add(request);
            }

            Change();
        }
    }

    private void Settle(IRequest request, string? failure)
    {
        lock (_gate)
        {
            if (!_pending.Remove(request))
            {
                return;
            }

            if (failure is not null)
            {
                _failures[request.Url] = $"{GetName(request)} ({failure})";
            }

            Change();
        }
    }

    private void Report(string report)
    {
        lock (_gate)
        {
            _loaderReport ??= report;
            Change();
        }
    }

    // Under the gate: the wait reads the downloads again.
    private void Change()
    {
        _changed.TrySetResult();
        _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private static bool IsFramework(IRequest request)
        => request.Url.Contains("/_framework/", StringComparison.Ordinal);

    private static string GetName(IRequest request)
        => request.Url[(request.Url.LastIndexOf('/', StringComparison.Ordinal) + 1)..];
}
