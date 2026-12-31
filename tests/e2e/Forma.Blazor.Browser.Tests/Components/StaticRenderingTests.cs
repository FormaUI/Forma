namespace Forma.Blazor.Browser.Tests.Components;

/// <summary>Every check page under static server rendering, which runs no event and no script.</summary>
public sealed class StaticRenderingTests(BrowserHost host)
{
    // The controls a component offers in a static render that need interactivity to act: an enabled button other than a form's
    // submit, a popover's opener or one marked disabled, as a button disabled with a reason is, an element of a widget's role a
    // reader can reach that isn't marked disabled, an editable element, whose typing reaches no script, and an enabled native form
    // control with no name, which posts nothing. A link, a named native form control and a popover's opener keep what the browser
    // gives them, what the page doesn't show is offered to no one, and what the check page marks as its own scaffolding is no
    // component's.
    private const string FindControlsNeedingInteractivity = """
        () => {
            const roles = ['button', 'tab', 'menuitem', 'menuitemcheckbox', 'menuitemradio', 'option', 'switch', 'checkbox', 'radio', 'slider', 'spinbutton', 'combobox', 'textbox', 'treeitem', 'gridcell'];
            const describe = element => `${element.localName}${element.id ? `#${element.id}` : ''}${element.classList.length > 0 ? `.${[...element.classList].join('.')}` : ''} "${element.textContent.trim().slice(0, 40)}"`;
            const found = [];

            for (const element of document.querySelectorAll('button, [role], [contenteditable]')) {
                if (!element.checkVisibility() || element.closest('[data-check-scaffold]') !== null || ['input', 'select', 'textarea'].includes(element.localName)) {
                    continue;
                }

                if (element.localName === 'button') {
                    if (!element.disabled && element.getAttribute('aria-disabled') !== 'true' && !(element.type === 'submit' && element.form !== null) && element.popoverTargetElement === null) {
                        found.push(describe(element));
                    }

                    continue;
                }

                if (element.isContentEditable || (roles.includes(element.getAttribute('role')) && element.tabIndex >= 0 && element.getAttribute('aria-disabled') !== 'true')) {
                    found.push(describe(element));
                }
            }

            for (const control of document.querySelectorAll('input, select, textarea')) {
                if (!control.checkVisibility() || control.closest('[data-check-scaffold]') !== null || control.matches(':disabled') || control.readOnly || ['hidden', 'submit', 'button', 'reset', 'image'].includes(control.type) || control.name !== '') {
                    continue;
                }

                found.push(`${describe(control)}, which posts nothing`);
            }

            return found;
        }
        """;

    // What a static render shows waiting on a script that never runs: a symbol reference nothing in the document resolves, and a spinner.
    private const string FindWaits = """
        () => {
            const found = [];

            for (const use of document.querySelectorAll('use')) {
                const href = use.getAttribute('href') ?? '';

                if (href.startsWith('#') && document.getElementById(href.slice(1)) === null) {
                    found.push(`use "${href}", which nothing in the document resolves`);
                }
            }

            for (const spinner of document.querySelectorAll('.forma-spinner')) {
                if (spinner.checkVisibility() && spinner.closest('[data-check-scaffold]') === null) {
                    found.push(`spinner "${spinner.textContent.trim()}"`);
                }
            }

            return found;
        }
        """;

    /// <summary>Every check page's address after its runtime segment, read from the pages' own routes.</summary>
    public static TheoryData<string> Pages { get; } = [.. ComponentChecks.ReadPagePaths()];

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Should_render_its_state_with_no_error_no_wait_on_a_script_and_no_enabled_control_that_needs_interactivity(string path)
    {
        // Arrange
        var (context, page) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
        await using var _ = context;

        // Act and assert
        await AssertRendersStaticallyAsync(page, path);
    }

    /// <summary>Opens the check page at <paramref name="path"/>, after its runtime segment, statically in <paramref name="page"/>, and asserts it shows its state with no error, no wait on a script and no enabled control that needs interactivity.</summary>
    /// <param name="page">A page of the components host, in the engine the check runs in.</param>
    /// <param name="path">The check page's address after its runtime segment.</param>
    /// <returns>A task that completes once the page has been checked.</returns>
    internal static async Task AssertRendersStaticallyAsync(IPage page, string path)
    {
        // Arrange
        var errors = new List<string>();
        page.PageError += (_, error) => errors.Add(error);
        page.Console += (_, message) =>
        {
            if (message.Type == "error")
            {
                errors.Add(message.Text);
            }
        };
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                errors.Add($"{response.Status} {response.Url}");
            }
        };

        // A page whose scripts never say they are installed tells what it raised meanwhile, which the check's own assertion never reaches.
        var isInstalled = false;
        CheckLifetime.AddFailureDescription(() => isInstalled ? null : errors.Count == 0
            ? "Before its scripts said they were installed, the page raised no error, logged none to its console and had no response of 400 or more."
            : $"Before its scripts said they were installed, the page raised:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}");

        // Act
        var response = await PageNavigations.GotoAsync(page, $"static/{path}");

        // Assert
        Assert.Equal(200, response!.Status);
        await Assertions.Expect(page.Locator("#runtime")).ToHaveTextAsync("Static False");

        // What the page's scripts raise as they install is raised by the time the page says they are installed.
        await Assertions.Expect(page.Locator("html")).ToHaveAttributeAsync("data-forma-installed", string.Empty);
        isInstalled = true;
        var controls = await page.EvaluateAsync<string[]>(FindControlsNeedingInteractivity);
        var waits = await page.EvaluateAsync<string[]>(FindWaits);
        Assert.Multiple(
            () => Assert.True(errors.Count == 0, $"The page raised:{Environment.NewLine}{string.Join(Environment.NewLine, errors)}"),
            () => Assert.True(controls.Length == 0, $"The page offers controls that need interactivity:{Environment.NewLine}{string.Join(Environment.NewLine, controls)}"),
            () => Assert.True(waits.Length == 0, $"The page shows what waits on a script that never runs:{Environment.NewLine}{string.Join(Environment.NewLine, waits)}"));
    }
}
