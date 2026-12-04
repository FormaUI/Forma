namespace Forma.Tests.Hosts;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

using Microsoft.Playwright;

/// <summary>The Android device or emulator adb reaches: the build a run is asked to check, installing it, starting an application afresh, forwarding its web view's DevTools socket to a port of this machine and connecting to the web view there, and reading what the device shows and logs.</summary>
/// <remarks>
/// Android's WebView opens a socket named for the application's process once the application's first web view initializes, which adb
/// forwards to a port of this machine, where Chrome's DevTools protocol reaches the web view as it reaches WebView2's. adb is the one in
/// the Android SDK <c>ANDROID_HOME</c> names, or the one on the path, and the device the one it reaches by default or
/// <c>ANDROID_SERIAL</c> names.
/// </remarks>
public static partial class AndroidDevice
{
    private const string ShareSheetPackage = "com.android.intentresolver";
    private const int LaunchAttemptCount = 3;
    private const int ShareSheetDismissalCount = 10;

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan ShareSheetPoll = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);
    private static readonly SemaphoreSlim InstallLock = new(1, 1);
    private static readonly HashSet<string> InstalledBuilds = new(StringComparer.Ordinal);
    private static readonly Lazy<Task<bool>> IsAttached = new(async () => (await RunAdbCoreAsync(["get-state"], CancellationToken.None).ConfigureAwait(false)).Trim() == "device");

    /// <summary>The build of an application the environment variable <paramref name="variable"/> names for the run to check.</summary>
    /// <param name="variable">The variable's name.</param>
    /// <returns>The build's signed package, or <see langword="null"/> where the variable names none, which leaves the checks on Android to be skipped.</returns>
    /// <exception cref="InvalidOperationException">The variable names a file that doesn't exist, which fails the run rather than skipping what it was asked to check.</exception>
    public static string? GetBuild(string variable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(variable);

        var build = Environment.GetEnvironmentVariable(variable);

        if (string.IsNullOrEmpty(build))
        {
            return null;
        }

        return File.Exists(build)
            ? build
            : throw new InvalidOperationException($"{variable} names {build}, which doesn't exist; the run checks the build it names, so a build named and missing fails the run.");
    }

    /// <summary>Connects to the web view whose DevTools socket is forwarded to <paramref name="port"/>, once it shows the application's page.</summary>
    /// <param name="playwright">The driver the connection is made through.</param>
    /// <param name="port">The port of this machine the web view's socket is forwarded to.</param>
    /// <param name="timeout">How long the web view may take to show the page.</param>
    /// <param name="cancellationToken">The token that ends the wait, which closes the connection.</param>
    /// <returns>The connection, whose closing ends what a check added to the page, and the application's page.</returns>
    /// <exception cref="TimeoutException">The web view showed no page within <paramref name="timeout"/>.</exception>
    public static async Task<(IBrowser Browser, IPage Page)> ConnectAsync(IPlaywright playwright, int port, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playwright);

        var browser = await playwright.Chromium.ConnectOverCDPAsync($"http://127.0.0.1:{port}/").ConfigureAwait(false);
        PageTracker pageTracker;

        try
        {
            pageTracker = await PageTracker.StartAsync(browser).ConfigureAwait(false);
        }
        catch
        {
            await browser.CloseAsync().ConfigureAwait(false);
            throw;
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            while (stopwatch.Elapsed < timeout)
            {
                if (pageTracker.Pages.FirstOrDefault(page => page.Url.StartsWith("https://0.0.0.", StringComparison.Ordinal)) is { } page)
                {
                    return (browser, page);
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            await browser.CloseAsync().ConfigureAwait(false);
            throw;
        }

        await browser.CloseAsync().ConfigureAwait(false);

        throw new TimeoutException($"The application's web view showed no page within {timeout.TotalMinutes} minutes.");
    }

    /// <summary>Whether adb reached a device or emulator as the run first asked.</summary>
    /// <param name="cancellationToken">The token that ends the wait for the answer.</param>
    /// <returns><see langword="true"/> where one was attached.</returns>
    /// <remarks>The first answer stands for the run, so a device that drops off adb for a moment later fails the check that reaches for it.</remarks>
    public static Task<bool> IsAttachedAsync(CancellationToken cancellationToken = default)
        => IsAttached.Value.WaitAsync(cancellationToken);

    /// <summary>Installs the build once for the run, quieting the error dialogs an emulator under load shows for its own apps.</summary>
    /// <param name="build">The application's signed package.</param>
    /// <param name="cancellationToken">The token that ends the install.</param>
    /// <returns>A task that completes once the build is installed.</returns>
    public static async Task InstallAsync(string build, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(build);

        await InstallLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (InstalledBuilds.Contains(build))
            {
                return;
            }

            await RunAdbAsync(["shell", "settings", "put", "global", "hide_error_dialogs", "1"], cancellationToken).ConfigureAwait(false);
            var output = await RunAdbAsync(["install", "-r", build], cancellationToken).ConfigureAwait(false);

            if (!output.Contains("Success", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"adb didn't install {build}:{Environment.NewLine}{output}");
            }

            InstalledBuilds.Add(build);
        }
        finally
        {
            InstallLock.Release();
        }
    }

    /// <summary>Whether <paramref name="window"/>, as <see cref="GetFocusedWindowAsync"/> names it, is the share sheet, as Android's own resolver of intents or the system's names it.</summary>
    /// <param name="window">The window that holds the focus.</param>
    public static bool IsShareSheet(string window)
    {
        ArgumentNullException.ThrowIfNull(window);

        return window.Contains("Chooser", StringComparison.Ordinal) || window.Contains("intentresolver", StringComparison.Ordinal);
    }

    /// <summary>Starts the application afresh, its data cleared and any share sheet an earlier check opened closed, and forwards its web view's DevTools socket.</summary>
    /// <param name="package">The application's package name.</param>
    /// <param name="cancellationToken">The token that ends the start.</param>
    /// <returns>The port of this machine the web view's socket is forwarded to.</returns>
    /// <exception cref="InvalidOperationException">adb didn't start the application.</exception>
    public static async Task<int> StartAsync(string package, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(package);

        await CloseShareSheetAsync(cancellationToken).ConfigureAwait(false);
        await RunAdbAsync(["shell", "pm", "clear", package], cancellationToken).ConfigureAwait(false);
        await LaunchAsync(package, cancellationToken).ConfigureAwait(false);

        var socket = await WaitForSocketAsync(package, cancellationToken).ConfigureAwait(false);

        return await ForwardAsync(socket, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Stops the application and the forwarding of its web view's socket.</summary>
    /// <param name="package">The application's package name.</param>
    /// <param name="port">The port the web view's socket is forwarded to.</param>
    /// <returns>A task that completes once both stopped.</returns>
    public static async Task StopAsync(string package, int port)
    {
        await RunAdbAsync(["forward", "--remove", $"tcp:{port}"]).ConfigureAwait(false);
        await RunAdbAsync(["shell", "am", "force-stop", package]).ConfigureAwait(false);
    }

    /// <summary>The process the application runs in.</summary>
    /// <param name="package">The application's package name.</param>
    /// <param name="cancellationToken">The token that ends the wait for adb.</param>
    /// <returns>The process's identity, or an empty string where the application isn't running.</returns>
    public static async Task<string> GetProcessIdAsync(string package, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(package);

        return (await RunAdbAsync(["shell", "pidof", package], cancellationToken).ConfigureAwait(false)).Trim();
    }

    /// <summary>The window Android shows in front, which names the share sheet while it is open.</summary>
    /// <param name="cancellationToken">The token that ends the wait for adb.</param>
    /// <returns>The window that holds the focus, as the window manager names it.</returns>
    public static async Task<string> GetFocusedWindowAsync(CancellationToken cancellationToken = default)
        => (await RunAdbAsync(["shell", "dumpsys", "window", "displays"], cancellationToken).ConfigureAwait(false))
            .Split('\n')
            .FirstOrDefault(line => line.Contains("mCurrentFocus", StringComparison.Ordinal))?.Trim() ?? string.Empty;

    /// <summary>What the application, its web view's console among it, last wrote to the device's log.</summary>
    /// <param name="package">The application's package name.</param>
    /// <param name="cancellationToken">The token that ends the wait for adb.</param>
    /// <returns>The log's last lines from the application's process.</returns>
    public static async Task<string> GetLogAsync(string package, CancellationToken cancellationToken = default)
    {
        var process = (await RunAdbAsync(["shell", "pidof", package], cancellationToken).ConfigureAwait(false)).Trim();

        return process.Length > 0
            ? await RunAdbAsync(["logcat", "-d", "-t", "60", $"--pid={process}"], cancellationToken).ConfigureAwait(false)
            : "nothing, the application isn't running";
    }

    /// <summary>Runs adb with the arguments given.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellationToken">The token that ends the command, which stops it.</param>
    /// <returns>What adb wrote, its output followed by its errors.</returns>
    /// <remarks>A command still running after <see cref="CommandTimeout"/>, or once the token ends it, is stopped with every process it started, and throws.</remarks>
    /// <exception cref="AndroidDeviceUnreachableException">adb couldn't reach the device, which the exception says with the devices adb lists.</exception>
    public static async Task<string> RunAdbAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        var output = await RunAdbCoreAsync(arguments, cancellationToken).ConfigureAwait(false);

        if (UnreachableDevice().Match(output) is { Success: true } unreachableMatch)
        {
            var devices = await RunAdbCoreAsync(["devices", "-l"], cancellationToken).ConfigureAwait(false);

            throw new AndroidDeviceUnreachableException($"adb {string.Join(' ', arguments)} couldn't reach the device: {unreachableMatch.Groups["reason"].Value}. adb lists:{Environment.NewLine}{devices.Trim()}");
        }

        return output;
    }

    // Runs adb and returns what it wrote, whatever it says about the device; its output is read until it ends, as adb does.
    private static async Task<string> RunAdbCoreAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var tools = Environment.GetEnvironmentVariable("ANDROID_HOME") is { Length: > 0 } home ? Path.Combine(home, "platform-tools") : null;
        var name = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var adb = tools is not null && File.Exists(Path.Combine(tools, name)) ? Path.Combine(tools, name) : "adb";
        var start = new ProcessStartInfo(adb, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        using var process = StartAdb(start);
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeout = new CancellationTokenSource(CommandTimeout);
        using var command = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);

        try
        {
            await process.WaitForExitAsync(command.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            throw new TimeoutException($"adb {string.Join(' ', arguments)} didn't finish within {CommandTimeout.TotalMinutes} minutes; adb wrote:{Environment.NewLine}{await output.ConfigureAwait(false)}{await error.ConfigureAwait(false)}");
        }

        return $"{await output.ConfigureAwait(false)}{await error.ConfigureAwait(false)}";
    }

    // A share sheet still showing is dismissed with Back, as a reader dismisses it, before its package is stopped, since an
    // emulator whose share sheet is stopped while it shows can crash.
    private static async Task CloseShareSheetAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < ShareSheetDismissalCount && IsShareSheet(await GetFocusedWindowAsync(cancellationToken).ConfigureAwait(false)); attempt++)
        {
            await RunAdbAsync(["shell", "input", "keyevent", "KEYCODE_BACK"], cancellationToken).ConfigureAwait(false);
            await Task.Delay(ShareSheetPoll, cancellationToken).ConfigureAwait(false);
        }

        await RunAdbAsync(["shell", "am", "force-stop", ShareSheetPackage], cancellationToken).ConfigureAwait(false);
    }

    // adb chooses the port and prints it first, so no other process takes it between its choice and adb's listening on it.
    private static async Task<int> ForwardAsync(string socket, CancellationToken cancellationToken)
    {
        var output = await RunAdbAsync(["forward", "tcp:0", $"localabstract:{socket}"], cancellationToken).ConfigureAwait(false);
        var answer = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();

        return int.TryParse(answer, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            ? port
            : throw new InvalidOperationException($"adb didn't forward the web view's DevTools socket {socket}; it wrote:{Environment.NewLine}{output}");
    }

    // Starts the application's launcher activity, asking again where adb dropped the request before the device ran it.
    private static async Task LaunchAsync(string package, CancellationToken cancellationToken)
    {
        var outputs = new List<string>();

        for (var attempt = 0; attempt < LaunchAttemptCount; attempt++)
        {
            var output = await RunAdbAsync(["shell", "monkey", "-p", package, "-c", "android.intent.category.LAUNCHER", "1"], cancellationToken).ConfigureAwait(false);

            if (output.Contains("Events injected: 1", StringComparison.Ordinal))
            {
                return;
            }

            outputs.Add(output);
        }

        throw new InvalidOperationException($"adb didn't start {package} in {LaunchAttemptCount} attempts; it wrote:{Environment.NewLine}{string.Join(Environment.NewLine, outputs)}");
    }

    // The web view opens its socket once the application's first web view initializes, which an emulator's first start takes a while for.
    private static async Task<string> WaitForSocketAsync(string package, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        while (stopwatch.Elapsed < StartTimeout)
        {
            var process = (await RunAdbAsync(["shell", "pidof", package], cancellationToken).ConfigureAwait(false)).Trim();

            if (process.Length > 0)
            {
                var socket = $"webview_devtools_remote_{process}";

                if ((await RunAdbAsync(["shell", "cat", "/proc/net/unix"], cancellationToken).ConfigureAwait(false)).Contains($"@{socket}", StringComparison.Ordinal))
                {
                    return socket;
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException($"{package}'s web view opened no DevTools socket within {StartTimeout.TotalMinutes} minutes.");
    }

    // What adb says where the device it addresses can't be reached, as each of its versions words it.
    [GeneratedRegex(@"^(?:adb(?:\.exe)?|error): (?<reason>device offline|no devices/emulators found|device '[^']*' not found|device unauthorized|device still authorizing)", RegexOptions.Multiline)]
    private static partial Regex UnreachableDevice();

    // adb is the one in the Android SDK ANDROID_HOME names, or the one on the path; where neither has one, the run fails saying so.
    private static Process StartAdb(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start) ?? throw new InvalidOperationException("adb didn't start.");
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException($"adb isn't in the platform-tools folder of the Android SDK ANDROID_HOME names, nor on the PATH: {exception.Message}", exception);
        }
    }
}
