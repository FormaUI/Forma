namespace Forma.Blazor.Browser.Tests.Probes;

using Forma.Blazor.Browser.Tests.Components;

/// <summary>Every check page under static server rendering in Firefox, Playwright's own build of it, held to what the static check holds it to in Chrome.</summary>
public sealed class FirefoxStaticRenderingProbeTests(BrowserHost host)
{
    /// <summary>Every check page's address after its runtime segment, each in Firefox.</summary>
    public static TheoryData<string, string> Pages { get; } = [.. ComponentChecks.ReadPagePaths().Select(path => new TheoryDataRow<string, string>("firefox", path).WithTrait("Runtime", "firefox"))];

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Should_render_its_state_with_no_error_no_wait_on_a_script_and_no_enabled_control_that_needs_interactivity(string engine, string path)
    {
        // Arrange
        Assert.Equal("firefox", engine);
        var (context, page) = await host.OpenFirefoxPageAsync(await host.GetComponentsAddressAsync());
        await using var _ = context;

        // Act and assert
        await StaticRenderingTests.AssertRendersStaticallyAsync(page, path);
    }
}
