namespace Forma.Blazor.Browser.Tests.Probes;

/// <summary>Probes P4 and P5 of the static rendering plan, in Chrome: a posting component's form rendered through a section into an outlet at the page's end, inside a mapping scope its id names, posted by submit buttons that name it through their <c>form</c> attribute, plainly and through Blazor's enhanced form handling, alone and inside a host's form.</summary>
public sealed class CommandFormProbeTests(BrowserHost host)
{
    private const string OutletPage = "static/probes/command-form-outlet";
    private const string HostFormPage = "static/probes/command-form-in-host-form";

    // Each outlet's forms, by id, with the handler name each posts, and each command button's form owner, which a button naming no
    // form in the document lacks.
    private const string ReadForms = """
        () => [
            ...[...document.querySelectorAll('[id^="outlet-"]')].map(outlet => `${outlet.id}: ${[...outlet.querySelectorAll('form')].map(form => `${form.id} ${form.querySelector('input[name="_handler"]')?.value ?? 'unnamed'}`).join(', ')}`),
            ...[...document.querySelectorAll('button[form]')].map(button => `${button.id} posts ${button.form?.id ?? 'nothing'}`),
        ].join('\n')
        """;

    private const string ReadLog = "() => [...document.querySelectorAll('#log li')].map(entry => entry.textContent).join('\\n')";

    /// <summary>The components whose forms stand alone in an outlet, by the arrangement of their scope, each plainly and enhanced.</summary>
    public static TheoryData<string, bool> OutletPosts { get; } = new()
    {
        { "scope-at-component", false },
        { "scope-at-component", true },
        { "scope-in-outlet", false },
        { "scope-in-outlet", true },
    };

    [Fact]
    public async Task Should_render_each_component_s_form_in_its_outlet_and_only_the_last_of_two_sharing_one()
    {
        // Arrange
        var (context, page) = await OpenAsync(OutletPage);
        await using var _ = context;

        // Act
        var forms = await page.EvaluateAsync<string>(ReadForms);

        // Assert
        Assert.Equal(
            """
            outlet-at-component: scope-at-component-form [scope-at-component]commands
            outlet-in-outlet: scope-in-outlet-form [scope-in-outlet]commands
            outlet-shared: shared-second-form [shared-second]commands
            scope-at-component-bold posts scope-at-component-form
            scope-at-component-italic posts scope-at-component-form
            scope-in-outlet-bold posts scope-in-outlet-form
            scope-in-outlet-italic posts scope-in-outlet-form
            shared-first-bold posts nothing
            shared-first-italic posts nothing
            shared-second-bold posts shared-second-form
            shared-second-italic posts shared-second-form
            """.ReplaceLineEndings("\n"),
            forms);
    }

    [Theory]
    [MemberData(nameof(OutletPosts))]
    public async Task Should_post_a_command_form_in_an_outlet_from_a_button_naming_it(string component, bool enhanced)
    {
        // Arrange
        var (context, page) = await OpenAsync(enhanced ? $"{OutletPage}?enhanced=true" : OutletPage);
        await using var _ = context;
        await page.EvaluateAsync("() => window.probeRealm = 'kept'");

        // Act
        await page.Locator($"#{component}-italic").ClickAsync();

        // Assert — the page handled the command its form posted, the binder bound it, and the page kept its scripts where enhanced; the
        // first of the two components sharing an outlet never had its section's content rendered, so its binder never ran
        await Assertions.Expect(page.Locator("#handled")).ToHaveTextAsync($"{component} italic");
        var bound = await page.Locator($"#{component}-form-bound").TextContentAsync();
        var origin = await page.Locator($"#{component}-form-origin").TextContentAsync();
        var realm = await page.EvaluateAsync<string>("() => window.probeRealm ?? 'none'");
        var atComponent = component == "scope-at-component" ? "italic" : "none";
        var inOutlet = component == "scope-in-outlet" ? "italic" : "none";
        var log = await page.EvaluateAsync<string>(ReadLog);
        Assert.Multiple(
            () => Assert.Equal("italic|italic", bound),
            () => Assert.Equal("component", origin),
            () => Assert.Equal(enhanced ? "kept" : "none", realm),
            () => AssertLog(
                log,
                "page initialized",
                [
                    $"scope-at-component-form bound {atComponent}, unnamed {atComponent}",
                    $"scope-in-outlet-form bound {inOutlet}, unnamed {inOutlet}",
                    "shared-second-form bound none, unnamed none",
                ],
                [$"{component}-form submitted italic", $"page handled {component} italic"]));
    }

    [Fact]
    public async Task Should_post_only_the_command_form_from_inside_a_host_s_form_leaving_the_host_s_model_unbound()
    {
        // Arrange
        var (context, page) = await OpenAsync(HostFormPage);
        await using var _ = context;
        await page.Locator("#host-name").FillAsync("Ada");

        // Act
        await page.Locator("#strip-bold").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("#handled")).ToHaveTextAsync("strip bold");
        var name = await page.Locator("#host-name").InputValueAsync();
        var log = await page.EvaluateAsync<string>(ReadLog);
        Assert.Multiple(
            () => Assert.Equal(string.Empty, name),
            () => AssertLog(
                log,
                "page initialized, host model unbound",
                ["strip-form bound bold, unnamed bold", "host field bound none"],
                ["strip-form submitted bold", "page handled strip bold, host model none"]));
    }

    [Fact]
    public async Task Should_post_a_command_inside_a_host_s_form_through_the_host_s_form_to_every_binder_under_no_form_s_name()
    {
        // Arrange
        var (context, page) = await OpenAsync(HostFormPage);
        await using var _ = context;
        await page.Locator("#host-name").FillAsync("Ada");

        // Act
        await page.Locator("#through-host").ClickAsync();

        // Assert — the host's handler runs, and every binder under no form's name takes the command, the one in the strip's scope too
        await Assertions.Expect(page.Locator("#handled")).ToHaveTextAsync("host Ada");
        var bound = await page.Locator("#through-host-bound").TextContentAsync();
        var log = await page.EvaluateAsync<string>(ReadLog);
        Assert.Multiple(
            () => Assert.Equal("archive", bound),
            () => AssertLog(log, "page initialized, host model bound Ada", ["strip-form bound none, unnamed archive", "host field bound archive"], ["host submitted Ada"]));
    }

    [Fact]
    public async Task Should_post_the_host_s_form_alone_from_its_own_submit()
    {
        // Arrange
        var (context, page) = await OpenAsync(HostFormPage);
        await using var _ = context;
        await page.Locator("#host-name").FillAsync("Ada");

        // Act
        await page.Locator("#host-save").ClickAsync();

        // Assert
        await Assertions.Expect(page.Locator("#handled")).ToHaveTextAsync("host Ada");
        AssertLog(await page.EvaluateAsync<string>(ReadLog), "page initialized, host model bound Ada", ["strip-form bound none, unnamed none", "host field bound none"], ["host submitted Ada"]);
    }

    // Holds the log to the order a static post's render guarantees: the page initialized first and the handler's work after every
    // binding, the bindings among themselves in whichever order the renderer reached their components, which differs from one post
    // to the next as other components on the page finish their own work.
    private static void AssertLog(string log, string first, string[] bindings, string[] handling)
    {
        var entries = log.Split('\n');
        Assert.Multiple(
            () => Assert.Equal(first, entries[0]),
            () => Assert.Equal(bindings.Order(StringComparer.Ordinal), entries[1..^handling.Length].Order(StringComparer.Ordinal)),
            () => Assert.Equal(handling, entries[^handling.Length..]));
    }

    private async Task<(IBrowserContext Context, IPage Page)> OpenAsync(string address)
    {
        var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
        await PageNavigations.GotoAsync(page, address);
        await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");

        return (context, page);
    }
}
