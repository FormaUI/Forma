namespace Forma.Blazor.Browser.Tests.Probes;

using System.Globalization;
using System.IO.Compression;

/// <summary>Probe P7 of the static rendering plan, in Chrome: what a static page weighs, and how long it takes to its first paint, with a menu of 10, 100 and 1,000 items drawn while closed, against the same menu drawing its items only while open, as the library draws it today.</summary>
public sealed class ClosedMenuWeightProbeTests(BrowserHost host)
{
    // The runs each arrangement is measured in, after the ones that warm the browser's and the host's caches.
    private const int WarmingRuns = 3;
    private const int MeasuredRuns = 15;

    // The server's answer, the document's transfer and the browser's progress through it, from the navigation's and the paints' timings.
    private const string ReadTimings = """
        () => {
            const navigation = performance.getEntriesByType('navigation')[0];
            const paints = Object.fromEntries(performance.getEntriesByType('paint').map(paint => [paint.name, paint.startTime]));
            return [navigation.responseStart - navigation.requestStart, navigation.responseEnd - navigation.responseStart, navigation.domInteractive, paints['first-contentful-paint'] ?? -1];
        }
        """;

    private static readonly int[] Counts = [10, 100, 1000];

    // How many times slower than its own the browser runs the page: at its own speed, and at a quarter of it, as a phone might.
    private static readonly int[] Slowdowns = [1, 4];

    // Whether the menu draws its items while closed.
    private static readonly bool[] DrawnStates = [false, true];

    /// <summary>The menus' sizes.</summary>
    public static TheoryData<int> MenuSizes { get; } = [.. Counts];

    [Theory]
    [MemberData(nameof(MenuSizes))]
    public async Task Should_draw_a_closed_menu_s_items_hidden_and_show_them_as_its_opener_opens_it_with_no_script(int count)
    {
        // Arrange
        var (context, page) = await OpenAsync($"static/probes/closed-menu-weight?count={count}&drawn=true");
        await using var _ = context;
        var drawnItems = page.Locator("#probe-menu-drawn [role='menuitem']");
        await Assertions.Expect(drawnItems).ToHaveCountAsync(count);
        await Assertions.Expect(drawnItems.First).ToBeHiddenAsync();

        // Act
        await page.Locator("#probe-menu-opener").ClickAsync();

        // Assert — the drawn items show, and the menu the library draws holds none of them while closed
        await Assertions.Expect(drawnItems.First).ToBeVisibleAsync();
        await Assertions.Expect(drawnItems.First).ToHaveTextAsync("Command 1");
        await Assertions.Expect(page.Locator(".forma-popover:not(#probe-menu-drawn) [role='menuitem']")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Should_weigh_each_drawn_item_in_the_document_and_measure_the_first_paint()
    {
        // Arrange
        var (context, page) = await OpenAsync("static/probes/closed-menu-weight?count=10");
        await using var _ = context;
        var cdp = await context.NewCDPSessionAsync(page);
        var arrangements = (from slowdown in Slowdowns from count in Counts from isDrawn in DrawnStates select (Slowdown: slowdown, Count: count, IsDrawn: isDrawn)).ToList();
        var samples = arrangements.ToDictionary(arrangement => arrangement, arrangement => new List<double[]>());

        // Act — the arrangements in turn, run after run, so a change in the machine's load reaches each alike
        foreach (var slowdown in Slowdowns)
        {
            await cdp.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = slowdown });

            for (var run = 0; run < WarmingRuns + MeasuredRuns; run++)
            {
                foreach (var arrangement in arrangements.Where(arrangement => arrangement.Slowdown == slowdown))
                {
                    await PageNavigations.GotoAsync(page, AddressOf(arrangement.Count, arrangement.IsDrawn));
                    await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");
                    await ComponentChecks.WaitInPageAsync(page, "() => performance.getEntriesByType('paint').some(paint => paint.name === 'first-contentful-paint')", "() => performance.getEntriesByType('paint').map(paint => paint.name).join(', ') || 'no paint'", null, "The page didn't record its first contentful paint");

                    if (run >= WarmingRuns)
                    {
                        samples[arrangement].Add(await page.EvaluateAsync<double[]>(ReadTimings));
                    }
                }
            }
        }

        await cdp.SendAsync("Emulation.setCPUThrottlingRate", new Dictionary<string, object> { ["rate"] = 1 });
        var weights = new Dictionary<(int Count, bool IsDrawn), (long Bytes, long Gzip, long Brotli)>();

        foreach (var count in Counts)
        {
            foreach (var isDrawn in DrawnStates)
            {
                weights[(count, isDrawn)] = await WeighAsync(context, AddressOf(count, isDrawn));
            }
        }

        // Assert — each drawn item adds what its markup weighs, about the same at every size; the timings are reported rather than
        // held, since the machine's load moves them more than the items do
        var report = new List<string>
        {
            $"Chrome {context.Browser?.Version}, {MeasuredRuns} runs after {WarmingRuns} warming ones; each time a median, with its least and greatest in brackets, in ms",
            "slowdown items drawn    bytes    gzip  brotli  server answer          transfer         dom interactive        first contentful paint",
        };

        foreach (var arrangement in arrangements)
        {
            var (bytes, gzip, brotli) = weights[(arrangement.Count, arrangement.IsDrawn)];
            var measured = samples[arrangement];
            report.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{arrangement.Slowdown,8}x {arrangement.Count,5} {(arrangement.IsDrawn ? "yes" : "no"),5} {bytes,8} {gzip,7} {brotli,7}  {Summarize(measured, 0),-22} {Summarize(measured, 1),-16} {Summarize(measured, 2),-22} {Summarize(measured, 3)}"));
        }

        TestContext.Current.TestOutputHelper?.WriteLine(string.Join(Environment.NewLine, report));
        var bytesPerItem = Counts.Select(count => (weights[(count, true)].Bytes - weights[(count, false)].Bytes) / (double)count).ToList();
        Assert.All(bytesPerItem, perItem => Assert.InRange(perItem, 150, 200));
    }

    private static string AddressOf(int count, bool isDrawn)
        => $"static/probes/closed-menu-weight?count={count}{(isDrawn ? "&drawn=true" : string.Empty)}";

    private static string Summarize(List<double[]> samples, int index)
    {
        var values = samples.Select(sample => sample[index]).Order().ToList();

        return string.Create(CultureInfo.InvariantCulture, $"{values[values.Count / 2],6:F1} [{values[0]:F1}, {values[^1]:F1}]");
    }

    // The document's bytes as the host sends it, and as gzip and Brotli at their best would send it, since the host compresses only
    // its static files.
    private static async Task<(long Bytes, long Gzip, long Brotli)> WeighAsync(IBrowserContext context, string address)
    {
        var response = await context.APIRequest.GetAsync(address);
        var body = await response.BodyAsync();

        return (body.Length, Compress(body, stream => new GZipStream(stream, CompressionLevel.SmallestSize, leaveOpen: true)), Compress(body, stream => new BrotliStream(stream, CompressionLevel.SmallestSize, leaveOpen: true)));
    }

    private static long Compress(byte[] body, Func<Stream, Stream> compressing)
    {
        using var compressed = new MemoryStream();

        using (var stream = compressing(compressed))
        {
            stream.Write(body);
        }

        return compressed.Length;
    }

    private async Task<(IBrowserContext Context, IPage Page)> OpenAsync(string address)
    {
        var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
        await PageNavigations.GotoAsync(page, address);
        await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");

        return (context, page);
    }
}
