namespace Forma.Blazor.Browser.Tests;

using Forma.Tests.Shared;

using static Forma.Blazor.Browser.Tests.CulturePages;

/// <summary>The Blazor Hybrid example hosts, built from Forma's packages as the library's README sets an application up: each starting from its publish, switching every web view and every native window's title, running on and switching what is left once one native window closes, and keeping its culture from one run to the next.</summary>
/// <remarks>The WPF and MAUI examples register the platform's web view first and Forma second, the Windows Forms one Forma first, so the examples hold both orders. Each check gives the examples it starts a settings folder of its own, so a culture another check or another run saved never reaches it.</remarks>
[Collection(WebViewChecks.Name)]
public sealed class WebViewExampleTests(BrowserHost host) : IDisposable
{
    private const string Runtime = ".runtime";
    private const string Title = "Forma Example";
    private const string Welcome = "ברוכים הבאים";
    private const string PaginationLabel = "ניווט עמודים";
    private const string HebrewTitle = "דוגמת Forma";

    // The folder the check's examples keep their settings in, the culture among them.
    private readonly TempDirectory _settings = new("forma-example-settings-");

    /// <summary>The example hosts, by name.</summary>
    public static TheoryData<string> Examples { get; } = ["Wpf", "WinForms", "Maui"];

    /// <inheritdoc />
    public void Dispose()
        => _settings.Dispose();

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Should_switch_every_web_view_and_native_window_title_with_strings_from_the_files_its_application_embeds(string example)
    {
        // Arrange
        await using var application = await StartAsync(example);
        var first = await OpenInEnglishAsync(application);
        await first.Locator(".open").ClickAsync();
        var second = await application.GetOtherWebViewAsync([first], Runtime, TestContext.Current.CancellationToken);
        var windows = await WaitForWindowsAsync(application, 2);

        // Act
        await first.Locator(".hebrew").ClickAsync();

        // Assert
        await ExpectHebrewAsync(application, first);
        await ExpectHebrewAsync(application, second);
        await WaitForTitlesAsync(windows, HebrewTitle);
        Assert.False(Directory.Exists(Path.Combine(application.Folder, ".locales")), "The publish carries no folder of locale files, so the host's strings come from its assembly.");
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Should_keep_switching_the_native_window_left_and_its_web_view_once_another_closes(string example)
    {
        // Arrange
        await using var application = await StartAsync(example);
        var first = await OpenInEnglishAsync(application);
        var opened = await WaitForWindowsAsync(application, 1);
        await first.Locator(".open").ClickAsync();
        var second = await application.GetOtherWebViewAsync([first], Runtime, TestContext.Current.CancellationToken);
        var other = (await WaitForWindowsAsync(application, 2)).Except(opened).Single();
        var closed = new TaskCompletionSource();
        second.Close += (_, _) => closed.TrySetResult();

        // Act
        NativeWindows.Close(other);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        await first.Locator(".hebrew").ClickAsync();

        // Assert
        await ExpectHebrewAsync(application, first);
        await WaitForTitlesAsync(opened, HebrewTitle);
        Assert.False(application.HasExited, $"The application exited as its other native window closed. It wrote:{Environment.NewLine}{application.GetOutput(40)}");
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Should_start_in_the_culture_its_last_run_saved(string example)
    {
        // Arrange
        await using (var previous = await StartAsync(example))
        {
            var page = await OpenInEnglishAsync(previous);
            await page.Locator(".hebrew").ClickAsync();
            await ExpectHebrewAsync(previous, page);
            NativeWindows.Close((await WaitForWindowsAsync(previous, 1)).Single());
            await previous.WaitForExitAsync(TestContext.Current.CancellationToken);
        }

        // Act
        await using var application = await StartAsync(example);
        var restarted = await application.GetOtherWebViewAsync([], Runtime, TestContext.Current.CancellationToken);

        // Assert
        await ExpectHebrewAsync(application, restarted);
        await WaitForTitlesAsync(await WaitForWindowsAsync(application, 1), HebrewTitle);
        await restarted.Locator(".english").ClickAsync();
        await Assertions.Expect(restarted.Locator(".welcome")).ToHaveTextAsync("Welcome");
    }

    // The example, keeping its settings in the check's own folder, which stops should the check pass its limit.
    private async Task<WebViewApplication> StartAsync(string example)
    {
        var application = await WebViewApplication.StartAsync(Path.Combine(host.ExamplesFolder, example), $"Forma.Examples.{example}", new Dictionary<string, string> { ["FORMA_EXAMPLE_SETTINGS"] = _settings.Root }, TestContext.Current.CancellationToken);
        CheckLifetime.AddEnd($"the {example} example", () => application.DisposeAsync().AsTask());

        return application;
    }

    // The application's first web view, switched to English, whatever culture the machine starts it in.
    private static async Task<IPage> OpenInEnglishAsync(WebViewApplication application)
    {
        var page = await application.GetOtherWebViewAsync([], Runtime, TestContext.Current.CancellationToken);
        await page.Locator(".english").ClickAsync();
        await Assertions.Expect(page.Locator(".welcome")).ToHaveTextAsync("Welcome");
        await WaitForDocumentAsync(page, "en-US/ltr");
        await WaitForTitlesAsync(await WaitForWindowsAsync(application, 1), Title);

        return page;
    }

    // The host's own string, from the files its application embeds, the library's from the Hebrew pack, and the document's language and direction.
    private static async Task ExpectHebrewAsync(WebViewApplication application, IPage page)
    {
        await Assertions.Expect(page.Locator(".welcome")).ToHaveTextAsync(Welcome);
        await Assertions.Expect(page.Locator("nav")).ToHaveAttributeAsync("aria-label", PaginationLabel);

        try
        {
            await WaitForDocumentAsync(page, "he/rtl");
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"{exception.Message}; {await DescribeFollowingAsync(application, page)}", exception);
        }
    }

    // What tells a web view its application's coordinator let go of from one whose document missed a single switch: the native
    // windows' titles, which follow the application's culture, and whether the document follows a switch to English and back to
    // Hebrew after it, which moves the application's culture twice whatever the document reads.
    private static async Task<string> DescribeFollowingAsync(WebViewApplication application, IPage page)
    {
        var titles = string.Join(", ", NativeWindows.Find(application.ProcessId).Select(NativeWindows.GetTitle));

        try
        {
            await page.Locator(".english").ClickAsync(new() { Timeout = 5000 });
            await Assertions.Expect(page.Locator(".welcome")).ToHaveTextAsync("Welcome", new() { Timeout = 5000 });
            await page.Locator(".hebrew").ClickAsync(new() { Timeout = 5000 });
            await Assertions.Expect(page.Locator(".welcome")).ToHaveTextAsync(Welcome, new() { Timeout = 5000 });
            await WaitForDocumentAsync(page, "he/rtl", 5000);

            return $"the native windows' titles read {titles}, and a switch to English and back to Hebrew after it moved the document to he/rtl, so the document missed that one switch";
        }
        catch (TimeoutException exception)
        {
            return $"the native windows' titles read {titles}, and a switch to English and back to Hebrew after it didn't move the document, so it follows no switch: {exception.Message}";
        }
        catch (PlaywrightException exception)
        {
            return $"the native windows' titles read {titles}, and a switch to English and back to Hebrew after it couldn't be made: {exception.Message}";
        }
    }

    // The application's native windows, once it shows as many as it is asked for.
    private static async Task<IReadOnlyList<nint>> WaitForWindowsAsync(WebViewApplication application, int count)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            if (NativeWindows.Find(application.ProcessId) is { } windows && windows.Count == count)
            {
                return windows;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"The application didn't show {count} native windows within 30 seconds; it shows {NativeWindows.Find(application.ProcessId).Count}.");
    }

    // A title follows a switch as the native window's thread gets to it; MAUI's native window keeps its caption in the system's ANSI
    // code page, while the title bar it draws shows the title whole.
    private static async Task WaitForTitlesAsync(IReadOnlyList<nint> windows, string title)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);

        while (windows.Any(window => NativeWindows.GetTitle(window) != NativeWindows.AsKept(window, title)))
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"The native windows' titles read {string.Join(", ", windows.Select(NativeWindows.GetTitle))} rather than {title} after 15 seconds.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }
}
