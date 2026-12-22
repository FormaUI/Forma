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
    private const int ShareSheetDismissalCount = 10;

    // How many of the input focus's last moves a description of where it went names.
    private const int FocusMoveCount = 12;

    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);
    private static readonly SemaphoreSlim InstallLock = new(1, 1);
    private static readonly HashSet<string> InstalledBuilds = new(StringComparer.Ordinal);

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
    /// <param name="cancellationToken">The token that ends the wait, which closes the connection.</param>
    /// <returns>The connection, whose closing ends what a check added to the page, and the application's page.</returns>
    /// <exception cref="TimeoutException">The web view showed no page at the application's address, and its pages went <see cref="PageTracker.StallTimeout"/> without opening or changing.</exception>
    /// <remarks>Each of the web view's pages is read in the page, as the browser reports it open, until one stands at the application's address.</remarks>
    public static async Task<(IBrowser Browser, IPage Page)> ConnectAsync(IPlaywright playwright, int port, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(playwright);

        var browser = await playwright.Chromium.ConnectOverCDPAsync($"http://127.0.0.1:{port}/").ConfigureAwait(false);

        try
        {
            var pageTracker = await PageTracker.StartAsync(browser).ConfigureAwait(false);
            var page = await pageTracker.FindAsync("() => location.href.startsWith('https://0.0.0.')", null, "() => document.title", cancellationToken: cancellationToken).ConfigureAwait(false);

            return (browser, page);
        }
        catch (TimeoutException exception)
        {
            await browser.CloseAsync().ConfigureAwait(false);

            throw new TimeoutException($"The application's web view showed no page at its address: {exception.Message}", exception);
        }
        catch
        {
            await browser.CloseAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Whether adb reaches a device or emulator now.</summary>
    /// <param name="cancellationToken">The token that ends the wait for the answer.</param>
    /// <returns><see langword="true"/> where one is attached.</returns>
    public static async Task<bool> IsAttachedAsync(CancellationToken cancellationToken = default)
        => (await RunAdbCoreAsync(["get-state"], cancellationToken).ConfigureAwait(false)).Trim() == "device";

    /// <summary>Starts reading the device's log from now on: the lines of the events log the device writes from this second on, as it writes them, the input focus moving among them.</summary>
    /// <param name="cancellationToken">The token that ends the start.</param>
    /// <returns>The log, read until it is disposed.</returns>
    public static async Task<AndroidLog> WatchEventsAsync(CancellationToken cancellationToken = default)
    {
        var now = (await RunAdbAsync(["shell", "date", "+%s"], cancellationToken).ConfigureAwait(false)).Trim();

        return AndroidLog.Start(StartAdb(CreateAdbStart(["logcat", "-b", "events", "-v", "brief", "-T", $"{now}.000"])));
    }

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
    /// <exception cref="InvalidOperationException">adb didn't start the application, or its web view opened no DevTools socket.</exception>
    public static async Task<int> StartAsync(string package, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(package);

        await CloseShareSheetAsync(cancellationToken).ConfigureAwait(false);
        await RunAdbAsync(["shell", "pm", "clear", package], cancellationToken).ConfigureAwait(false);
        await LaunchAsync(package, cancellationToken).ConfigureAwait(false);

        var socket = await FindSocketAsync(package, cancellationToken).ConfigureAwait(false);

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

    /// <summary>The device's last moves of its input focus, as its event log records them: each window the focus entered or left and why, and each window's taking or losing it.</summary>
    /// <param name="cancellationToken">The token that ends the wait for adb.</param>
    /// <returns>The moves, the last one last, or an empty string where the log holds none.</returns>
    public static async Task<string> GetFocusMovesAsync(CancellationToken cancellationToken = default)
        => string.Join(
            Environment.NewLine,
            (await RunAdbAsync(["logcat", "-d", "-b", "events", "-t", "500"], cancellationToken).ConfigureAwait(false))
                .Split('\n')
                .Where(line => line.Contains("input_focus", StringComparison.Ordinal))
                .TakeLast(FocusMoveCount)
                .Select(line => line.Trim()));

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
        using var process = StartAdb(CreateAdbStart(arguments));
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
            ProcessTree.Kill(process);
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            throw new TimeoutException($"adb {string.Join(' ', arguments)} didn't finish within {CommandTimeout.TotalMinutes} minutes; adb wrote:{Environment.NewLine}{await output.ConfigureAwait(false)}{await error.ConfigureAwait(false)}");
        }

        return $"{await output.ConfigureAwait(false)}{await error.ConfigureAwait(false)}";
    }

    // A share sheet still showing is dismissed with Back, as a reader dismisses it, before its package is stopped, since an
    // emulator whose share sheet is stopped while it shows can crash; each Back is followed by the input focus leaving the sheet,
    // which the device logs.
    private static async Task CloseShareSheetAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < ShareSheetDismissalCount && IsShareSheet(await GetFocusedWindowAsync(cancellationToken).ConfigureAwait(false)); attempt++)
        {
            using var log = await WatchEventsAsync(cancellationToken).ConfigureAwait(false);
            await RunAdbAsync(["shell", "input", "keyevent", "KEYCODE_BACK"], cancellationToken).ConfigureAwait(false);
            await log.WaitForLineAsync(line => line.Contains("input_focus", StringComparison.Ordinal) && line.Contains("Focus leaving", StringComparison.Ordinal) && IsShareSheet(line), "the input focus leaving the share sheet", cancellationToken).ConfigureAwait(false);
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

    // Starts the application's launcher activity, as the package names it, and waits, as the activity manager does, until the
    // activity has drawn its first frame.
    private static async Task LaunchAsync(string package, CancellationToken cancellationToken)
    {
        var resolved = await RunAdbAsync(["shell", "cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER", package], cancellationToken).ConfigureAwait(false);
        var activity = resolved.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault(line => line.StartsWith($"{package}/", StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"{package} names no launcher activity; the package manager wrote:{Environment.NewLine}{resolved}");
        var output = await RunAdbAsync(["shell", "am", "start", "-W", "-n", activity], cancellationToken).ConfigureAwait(false);

        if (!output.Contains("Status: ok", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"adb didn't start {activity}; it wrote:{Environment.NewLine}{output}");
        }
    }

    // The web view opens its socket as the application's first web view initializes, which its activity does before it draws its first
    // frame, so the socket is there once the activity has started.
    private static async Task<string> FindSocketAsync(string package, CancellationToken cancellationToken)
    {
        var process = (await RunAdbAsync(["shell", "pidof", package], cancellationToken).ConfigureAwait(false)).Trim();

        if (process.Length == 0)
        {
            throw new InvalidOperationException($"{package} isn't running once its activity started; the device's focus is on {await GetFocusedWindowAsync(cancellationToken).ConfigureAwait(false)}.");
        }

        var socket = $"webview_devtools_remote_{process}";
        var sockets = await RunAdbAsync(["shell", "cat", "/proc/net/unix"], cancellationToken).ConfigureAwait(false);

        return sockets.Contains($"@{socket}", StringComparison.Ordinal)
            ? socket
            : throw new InvalidOperationException($"{package}'s web view opened no DevTools socket by the time its activity drew its first frame; it last wrote:{Environment.NewLine}{await GetLogAsync(package, cancellationToken).ConfigureAwait(false)}");
    }

    // What adb says where the device it addresses can't be reached, as each of its versions words it.
    [GeneratedRegex(@"^(?:adb(?:\.exe)?|error): (?<reason>device offline|no devices/emulators found|device '[^']*' not found|device unauthorized|device still authorizing)", RegexOptions.Multiline)]
    private static partial Regex UnreachableDevice();

    // adb is the one in the Android SDK ANDROID_HOME names, or the one on the path, with the arguments given, what it writes read.
    private static ProcessStartInfo CreateAdbStart(IReadOnlyList<string> arguments)
    {
        var tools = Environment.GetEnvironmentVariable("ANDROID_HOME") is { Length: > 0 } home ? Path.Combine(home, "platform-tools") : null;
        var name = OperatingSystem.IsWindows() ? "adb.exe" : "adb";
        var adb = tools is not null && File.Exists(Path.Combine(tools, name)) ? Path.Combine(tools, name) : "adb";

        return new ProcessStartInfo(adb, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
    }

    // Where neither the Android SDK nor the path has adb, the run fails saying so.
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
