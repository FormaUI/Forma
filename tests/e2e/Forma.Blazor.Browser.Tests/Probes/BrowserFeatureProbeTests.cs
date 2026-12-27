namespace Forma.Blazor.Browser.Tests.Probes;

/// <summary>The native features a static render rests on, and the newer ones that may only add to a script's path, in each engine the checks run.</summary>
public sealed class BrowserFeatureProbeTests(BrowserHost host)
{
    // A page holding a manual popover its button opens through popovertarget, standing apart from the buttons, and a modal dialog its
    // button opens through an invoker command, each with no script of the page's own.
    private const string Content = """
        <!DOCTYPE html>
        <html lang="en">
        <head><style>#menu { inset: auto 0 0 auto; margin: 0; }</style></head>
        <body>
            <button id="opener" popovertarget="menu">Open</button>
            <div id="menu" popover="manual">Menu</div>
            <button id="command" commandfor="dialog" command="show-modal">Show</button>
            <dialog id="dialog">Dialog</dialog>
        </body>
        </html>
        """;

    // Which of the features a static render rests on, and of the newer ones, the engine offers, by what each adds to the platform.
    private const string ReadFeatures = """
        () => ({
            'popover': 'popover' in HTMLElement.prototype,
            'popovertarget': 'popoverTargetElement' in HTMLButtonElement.prototype,
            'dialog': 'showModal' in HTMLDialogElement.prototype,
            ':has()': CSS.supports('selector(:has(*))'),
            'container queries': 'container' in document.documentElement.style || CSS.supports('container-type: inline-size'),
            'form attribute': 'form' in HTMLButtonElement.prototype,
            'invoker commands': 'commandForElement' in HTMLButtonElement.prototype,
            'anchor positioning': CSS.supports('anchor-name: --probe'),
            'closedby': 'closedBy' in HTMLDialogElement.prototype,
            'hidden="until-found"': 'onbeforematch' in document.documentElement,
            'content-visibility': CSS.supports('content-visibility: auto'),
            '::details-content': CSS.supports('selector(::details-content)'),
        })
        """;

    // Whether the manual popover the page holds is open.
    private const string IsMenuOpen = "() => { try { return document.getElementById('menu').matches(':popover-open'); } catch { return false; } }";

    // The features a capability may rest on in a static render, since Baseline lists each as widely available or, for the popover,
    // the static rendering design counts on it.
    private static readonly string[] RestedOn = ["popover", "popovertarget", "dialog", ":has()", "container queries", "form attribute"];

    /// <summary>The engines the checks run in.</summary>
    public static TheoryData<string> Engines { get; } = [.. ((string[])["chrome", "webkit", "firefox"]).Select(engine => new TheoryDataRow<string>(engine).WithTrait("Runtime", engine))];

    [Theory]
    [MemberData(nameof(Engines))]
    public async Task Should_offer_the_features_a_static_render_rests_on_and_open_a_manual_popover_from_its_target(string engine)
    {
        // Arrange
        var address = await host.GetComponentsAddressAsync();
        var (context, page) = engine switch
        {
            "chrome" => await host.OpenPageAsync(address),
            "webkit" => await host.OpenWebKitPageAsync(address),
            "firefox" => await host.OpenFirefoxPageAsync(address),
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, "The engine isn't one the checks run in."),
        };
        await using var _ = context;
        await page.SetContentAsync(Content);
        var output = TestContext.Current.TestOutputHelper!;
        output.WriteLine($"{engine} {context.Browser!.Version}");

        // Act
        var features = await page.EvaluateAsync<Dictionary<string, bool>>(ReadFeatures);
        await page.ClickAsync("#opener");
        var isMenuOpen = await page.EvaluateAsync<bool>(IsMenuOpen);
        await page.ClickAsync("#command");
        var isDialogOpen = await page.EvaluateAsync<bool>("() => document.getElementById('dialog').open");

        foreach (var (feature, offered) in features)
        {
            output.WriteLine($"   {feature}: {(offered ? "offered" : "absent")}");
        }

        output.WriteLine($"   the manual popover {(isMenuOpen ? "opened" : "stayed closed")} from its popovertarget");
        output.WriteLine($"   the dialog {(isDialogOpen ? "opened" : "stayed closed")} from its invoker command");

        // Assert
        Assert.Multiple(
            () => Assert.True(RestedOn.All(feature => features[feature]), $"{engine} lacks {string.Join(", ", RestedOn.Where(feature => !features[feature]))}"),
            () => Assert.True(isMenuOpen, $"{engine} left the manual popover closed when its popovertarget was pressed"));
    }
}
