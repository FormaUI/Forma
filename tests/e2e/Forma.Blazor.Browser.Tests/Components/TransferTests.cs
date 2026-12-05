namespace Forma.Blazor.Browser.Tests.Components;

using System.Globalization;
using System.Text.RegularExpressions;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>Values a reader can make larger than a circuit message, through each channel they take to .NET, and the actions that read them, in every runtime under Blazor's default hub limit.</summary>
public sealed class TransferTests
{
    // A document of two megabytes in words and paragraphs, as a reader's document runs, since WebKit takes half a minute to lay out
    // as much on one unbroken line, and Chromium lays out a paragraph that takes its direction from its own text, as the composer's
    // do, in time growing with the square of the paragraph's length.
    private const int ParagraphWords = 100;
    private const int Paragraphs = 2_000;

    // A value as the check page writes it: its length and the 64-bit FNV-1a hash of its UTF-16 code units.
    private static string Describe(string value)
    {
        var hash = 14695981039346656037UL;

        foreach (var character in value)
        {
            hash = (hash ^ character) * 1099511628211UL;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{value.Length}:{hash:X16}");
    }

    // Where a save stands: the element the selector names holding the text, the whole of it or a part, and otherwise whether a save ran
    // and what the element holds.
    private const string SavedState = """
        ([selector, text, isPart]) => {
            const saved = (document.querySelector(selector)?.textContent ?? '').replace(/\s+/g, ' ').trim();

            if (isPart ? saved.includes(text) : saved === text) {
                return { isReached: true };
            }

            const saves = document.getElementById('saves')?.textContent ?? '0';

            return { isReached: false, description: saves === '0' ? 'no save ran' : `${saves} saves ran, the last leaving '${saved}'` };
        }
        """;

    // Each field of the page's two forms, how many characters the browser holds in it and whether its edits listen, and how many saves ran.
    private const string DescribeFields = """
        async () => {
            window.formaDomEngine ??= await import(new URL('_content/forma/browser/scripts/DomEngine.js', document.baseURI).href);
            const fields = ['#forma-notes', '#forma-code', '#forma-body .forma-composer-rich-text-canvas', '#host-name', '#host-notes'].map(selector => {
                const field = document.querySelector(selector);
                if (!field) {
                    return `${selector} isn't drawn`;
                }

                const length = 'value' in field ? field.value.length : field.innerHTML.length;
                const listens = window.formaDomEngine.describe(field).capabilities.includes('edits');
                return `${selector} holds ${length} characters, its edits ${listens ? 'listening' : 'not listening'}`;
            });
            return [...fields, `${document.getElementById('saves')?.textContent} saves ran`].join('; ');
        }
        """;

    // The document of two megabytes, every word of it the one given.
    private static string CreateDocument(string word)
        => string.Concat(Enumerable.Repeat($"<p>{string.Join(' ', Enumerable.Repeat(word, ParagraphWords))}</p>", Paragraphs));

    // Waits in the page for the text a save leaves in the element selector names, the whole of it or a part, for as long as the page goes on
    // changing, since megabytes reach .NET and are saved only as fast as the machine's load lets them, then asserts it, failing with whether
    // a save ran, what each field holds in the browser and whether its edits listen. A main thread that doesn't answer for a minute has
    // stalled however busy the machine, and fails the wait saying so. An assertion that finds its text not yet there describes the page on
    // every poll, the megabytes its fields hold among it, which holds the page from drawing the save it waits for.
    private static async Task ExpectSavedAsync(IPage page, string selector, string text, bool isPart = false)
    {
        try
        {
            await WaitForPageStateAsync(page, SavedState, new object[] { selector, text, isPart }, $"{selector} didn't come to hold {(isPart ? "a text containing" : "the text")} '{text}'");
        }
        catch (TimeoutException exception)
        {
            string fields;

            try
            {
                fields = await page.EvaluateAsync<string>(DescribeFields).WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (TimeoutException)
            {
                fields = "the page didn't answer a script within five seconds, its main thread held";
            }

            Assert.Fail($"{exception.Message}{Environment.NewLine}The forms' fields: {fields}");
        }

        var saved = Assertions.Expect(page.Locator(selector));
        await (isPart ? saved.ToContainTextAsync(text) : saved.ToHaveTextAsync(text));
    }

    public sealed class Forms(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_save_a_text_of_megabytes_through_a_form_of_forma_own(string runtime)
        {
            // Arrange — two megabytes typed into the text area as the page turns interactive, the debugger attached to the check's own
            // Chromium page as it opens, so a main thread held as the megabytes reach .NET fails naming the stack that holds it; the
            // web views, which other checks share, are left without it
            var (context, page) = await OpenAsync(host, runtime, "transfer", runtime is "webview" or "android" ? null : HeldThreads.WatchAsync);
            await using var _ = context;
            // Two megabytes as words, as a reader's text runs, since WebKit takes half a minute to lay out as much on one unbroken line.
            var notes = string.Join(' ', Enumerable.Repeat("nnnnnnnnn", 200_000));
            await WaitForInteractionAsync(page, "#forma-notes", "edits");
            await page.Locator("#forma-notes").FillAsync(notes);

            // Act
            await page.Locator("#forma-save").ClickAsync();

            // Assert
            await ExpectSavedAsync(page, "#forma-notes-saved", Describe(notes));
            await Assertions.Expect(page.Locator("#saves")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_save_the_last_word_typed_into_the_rich_text_editor_inside_its_pause(string runtime)
        {
            // Arrange — the canvas's pause held, so it never ends on its own
            var (context, page) = await OpenAsync(host, runtime, "transfer", page => TimerHold.InstallAsync(page, "RichTextEditor"));
            await using var _ = context;
            var canvas = page.Locator("#forma-body .forma-composer-rich-text-canvas");
            await WaitForCanvasAsync(page, "#forma-body");
            await canvas.PressSequentiallyAsync("Hello world");

            // Act — Save pressed inside the canvas's pause
            await page.Locator("#forma-save").ClickAsync();

            // Assert
            await ExpectSavedAsync(page, "#forma-body-end", "Hello world", isPart: true);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_save_a_document_of_megabytes_pasted_into_the_rich_text_editor(string runtime)
        {
            // Arrange — two megabytes pasted into the canvas, its pause not yet over
            var (context, page) = await OpenAsync(host, runtime, "transfer");
            await using var _ = context;
            var canvas = page.Locator("#forma-body .forma-composer-rich-text-canvas");
            await WaitForCanvasAsync(page, "#forma-body");
            var document = CreateDocument("xxxxxxxxx");
            await canvas.EvaluateAsync("(canvas, html) => { canvas.focus(); canvas.innerHTML = html; canvas.dispatchEvent(new Event('input', { bubbles: true })); }", document);

            // Act
            await page.Locator("#forma-save").ClickAsync();

            // Assert
            await ExpectSavedAsync(page, "#forma-body-saved", Describe(document));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_submit_a_text_of_megabytes_with_enter_through_a_form_of_the_host_own(string runtime)
        {
            // Arrange — three megabytes in the notes, their transfer to .NET held in the page, as a slow connection delivers it late
            var (context, page) = await OpenAsync(host, runtime, "transfer", InteropHold.InstallOnTransfersAsync);
            await using var _ = context;
            // Three megabytes as words, as a reader's text runs, since WebKit takes half a minute to lay out as much on one unbroken line.
            var notes = string.Join(' ', Enumerable.Repeat("hhhhhhhhh", 300_000));
            await WaitForInteractionAsync(page, "#host-notes", "edits");
            await page.Locator("#host-notes").FillAsync(notes);
            await WaitForInteractionAsync(page, "#host-name", "edits");
            await page.Locator("#host-name").FillAsync("Ada");

            // Act — the name submitted with Enter while the notes are still on their way, which reach .NET once Enter has been pressed
            await PressWhenEnabledAsync(page.Locator("#host-name"), "Enter");
            await InteropHold.ReleaseAsync(page);

            // Assert
            await ExpectSavedAsync(page, "#host-saved", $"Ada {Describe(notes)}");
            await Assertions.Expect(page.Locator("#saves")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_submit_a_text_of_megabytes_with_enter_through_a_host_form_that_reads_it_as_it_stands(string runtime)
        {
            // Arrange — three megabytes in the notes, their transfer to .NET held in the page, in a form whose submit reads the form as it
            // stands, so the browser holding the submission until the notes arrive is all that keeps them
            var (context, page) = await OpenAsync(host, runtime, "transfer", InteropHold.InstallOnTransfersAsync);
            await using var _ = context;
            var notes = string.Join(' ', Enumerable.Repeat("sssssssss", 300_000));
            await WaitForInteractionAsync(page, "#standing-notes", "edits");
            await page.Locator("#standing-notes").FillAsync(notes);
            await WaitForInteractionAsync(page, "#standing-name", "edits");
            await page.Locator("#standing-name").FillAsync("Ada");

            // Act — the name submitted with Enter while the notes are still on their way, which reach .NET once Enter has been pressed
            await PressWhenEnabledAsync(page.Locator("#standing-name"), "Enter");
            await InteropHold.ReleaseAsync(page);

            // Assert
            await ExpectSavedAsync(page, "#standing-saved", $"Ada {Describe(notes)}");
            await Assertions.Expect(page.Locator("#saves")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_save_a_text_of_megabytes_by_a_host_button_that_validates_its_form_first(string runtime)
        {
            // Arrange — three megabytes in the notes, their transfer to .NET held in the page, in a form a button of the host's saves
            // once it has validated the form, with no submission for the browser to hold, so the validation waiting for the notes
            // is all that keeps them
            var (context, page) = await OpenAsync(host, runtime, "transfer", InteropHold.InstallOnTransfersAsync);
            await using var _ = context;
            var notes = string.Join(' ', Enumerable.Repeat("vvvvvvvvv", 300_000));
            await WaitForInteractionAsync(page, "#validated-notes", "edits");
            await page.Locator("#validated-notes").FillAsync(notes);
            await WaitForInteractionAsync(page, "#validated-name", "edits");
            await page.Locator("#validated-name").FillAsync("Ada");

            // Act — the button pressed while the notes are still on their way, which reach .NET once it has been pressed
            await page.Locator("#validated-save").ClickAsync();
            await InteropHold.ReleaseAsync(page);

            // Assert
            await ExpectSavedAsync(page, "#validated-saved", $"Ada {Describe(notes)}");
            await Assertions.Expect(page.Locator("#saves")).ToHaveTextAsync("1");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_run_no_save_while_a_text_did_not_arrive_and_save_once_it_does(string runtime)
        {
            // Arrange — the box accepting eight characters handed a hundred past its own limit, which .NET refuses
            var (context, page) = await OpenAsync(host, runtime, "transfer");
            await using var _ = context;
            var code = page.Locator("#forma-code");
            var message = page.Locator("#forma-form .forma-field-message");
            await WaitForCanvasAsync(page, "#forma-body");
            await WaitForInteractionAsync(page, "#forma-code", "edits");
            await code.EvaluateAsync("code => { code.focus(); code.value = 'x'.repeat(100); code.dispatchEvent(new Event('input', { bubbles: true })); code.dispatchEvent(new Event('change', { bubbles: true })); }");
            await Assertions.Expect(message).ToHaveTextAsync("Your text is longer than this field accepts. Shorten it to try again.");

            // Act — Save pressed while the text can't follow, and again once the box holds a text it accepts; the message leaves as the
            // text arrives, which the page sent after the first press, and the page settles after it, so nothing the first press set
            // going is still on its way to .NET as the saves are read
            await page.Locator("#forma-save").ClickAsync();
            await code.FillAsync("abc");
            await Assertions.Expect(message).ToHaveCountAsync(0);
            await SettleAsync(page);
            await Assertions.Expect(page.Locator("#saves")).ToHaveTextAsync("0");
            await page.Locator("#forma-save").ClickAsync();

            // Assert
            await ExpectSavedAsync(page, "#saves", "1");
        }
    }

    public sealed class Channels(BrowserHost host)
    {
        private const int Count = 4000;

        // Where the page stands on its way to a text: the element the selector names holding it, and otherwise what it holds. A page of
        // thousands of items, or of a document of megabytes, draws them, orders them or draws them again only as fast as the machine's
        // load lets its main thread get through them, so each step is waited for as long as the page goes on changing.
        private const string TextState = """
            ([selector, text]) => {
                const shown = document.querySelector(selector)?.textContent ?? null;

                return shown === text ? { isReached: true } : { isReached: false, description: shown === null ? 'nothing matches it' : `it holds '${shown}'` };
            }
            """;

        // Where the menu stands on its way to the focus on an item: the item holding it, and otherwise how many items are drawn and what
        // holds the focus.
        private const string MenuFocusState = """
            selector => {
                if (document.activeElement?.matches(selector)) {
                    return { isReached: true };
                }

                const drawn = document.querySelectorAll('[role=menuitem]').length;
                const focused = document.activeElement?.id || document.activeElement?.tagName.toLowerCase() || 'nothing';

                return { isReached: false, description: `${drawn} items are drawn and the focus is on ${focused}` };
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_select_a_range_across_thousands_of_items(string runtime)
        {
            // Arrange — the first item pressed
            var (context, page) = await OpenAsync(host, runtime, "transfer-range");
            await using var _ = context;
            await WaitForDataViewAsync(page, "#list");
            await GetName(page, "Item 1").ClickAsync(new() { Timeout = 0 });
            await WaitForPageStateAsync(page, TextState, new object[] { "#selected", "1" }, "The first item wasn't counted selected");

            // Act — each press sets off a render over the thousands of items the page holds, which lands only as fast as the machine's load
            // lets it, so neither takes an action's deadline: the check's own limit ends a press that never lands, and the wait after each
            // reads the page for as long as it goes on changing
            await GetName(page, $"Item {Count}").ClickAsync(new() { Modifiers = [KeyboardModifier.Shift], Timeout = 0 });

            // Assert
            await WaitForPageStateAsync(page, TextState, new object[] { "#selected", $"{Count}" }, $"The range across {Count} items wasn't counted selected");
            await Assertions.Expect(page.Locator("#selected")).ToHaveTextAsync($"{Count}");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_reach_the_last_of_thousands_of_menu_items_by_their_order_on_the_page(string runtime)
        {
            // Arrange — the menu opened on its first item, the press drawing its thousands of items as fast as the machine's load lets it, so
            // it takes no action's deadline: the check's own limit ends a press that never lands, and the wait after it reads the page
            var (context, page) = await OpenAsync(host, runtime, "transfer-menu");
            await using var _ = context;
            await page.Locator("#menu").ClickAsync(new() { Timeout = 0 });
            await WaitForPageStateAsync(page, MenuFocusState, "#menu-1", "The menu's first item didn't take the focus as the menu opened");
            await WaitForLayerAsync(page.Locator("[popover]").Filter(new() { Has = page.GetByRole(AriaRole.Menu) }));

            // Act — End moves by the items' order the browser answers
            await page.Keyboard.PressAsync("End");
            await WaitForPageStateAsync(page, MenuFocusState, $"#menu-{Count}", "End didn't move the focus to the menu's last item");
            await page.Keyboard.PressAsync("Enter");

            // Assert
            await WaitForPageStateAsync(page, TextState, new object[] { "#ran", $"Item {Count}" }, "Enter didn't run the menu's last item");
            await Assertions.Expect(page.Locator("#ran")).ToHaveTextAsync($"Item {Count}");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_reopen_an_image_held_as_a_data_address_past_a_message(string runtime)
        {
            // Arrange — an image of a hundred kilobytes in the document, sized by its markup, since its data decodes to no picture and
            // WebKit can leave a broken image at no size at all
            var (context, page) = await OpenAsync(host, runtime, "transfer");
            await using var _ = context;
            var canvas = page.Locator("#forma-body .forma-composer-rich-text-canvas");
            await WaitForCanvasAsync(page, "#forma-body");
            var source = "data:image/png;base64," + new string('A', 100_000);
            await canvas.EvaluateAsync("(canvas, source) => { canvas.innerHTML = '<figure class=\"forma-composer-image\"><img src=\"' + source + '\" alt=\"Large\" width=\"64\" height=\"64\" /></figure>'; canvas.dispatchEvent(new Event('input', { bubbles: true })); }", source);

            // Act
            await canvas.Locator("img").DblClickAsync();

            // Assert
            var dialog = page.GetByRole(AriaRole.Dialog);
            await Assertions.Expect(dialog.GetByLabel("Source")).ToHaveValueAsync(source);
            await Assertions.Expect(dialog.GetByLabel("Alt Text")).ToHaveValueAsync("Large");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_the_link_dialog_on_a_selection_past_a_message(string runtime)
        {
            // Arrange — a hundred kilobytes of text, all of it selected
            var (context, page) = await OpenAsync(host, runtime, "transfer");
            await using var _ = context;
            var canvas = page.Locator("#forma-body .forma-composer-rich-text-canvas");
            await WaitForCanvasAsync(page, "#forma-body");
            var text = string.Join(' ', Enumerable.Repeat("yyyyyyyyy", 10_000));
            await canvas.EvaluateAsync("(canvas, text) => { canvas.focus(); canvas.innerHTML = '<p>' + text + '</p>'; canvas.dispatchEvent(new Event('input', { bubbles: true })); }", text);
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+A");
            await PageStates.WaitUntilAsync(page, "length => getSelection().rangeCount === 1 && getSelection().getRangeAt(0).toString().length === length", "() => `the selection holds ${getSelection().rangeCount} ranges, ${getSelection().rangeCount === 0 ? 0 : getSelection().getRangeAt(0).toString().length} characters`", text.Length, "The press didn't select the canvas's text");

            // Act
            await page.Locator("#forma-body .forma-composer-toolbar").GetByRole(AriaRole.Button, new() { Name = "Insert Link", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" }).GetByLabel("Name")).ToHaveValueAsync(text);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_export_a_document_of_megabytes_from_its_preview(string runtime)
        {
            // Arrange — two megabytes in the document, shown in the preview
            var (context, page) = await OpenAsync(host, runtime, "transfer");
            await using var _ = context;
            var canvas = page.Locator("#forma-body .forma-composer-rich-text-canvas");
            await WaitForCanvasAsync(page, "#forma-body");
            var document = CreateDocument("zzzzzzzzz");
            await canvas.EvaluateAsync("(canvas, html) => { canvas.focus(); canvas.innerHTML = html; canvas.dispatchEvent(new Event('input', { bubbles: true })); }", document);
            await WaitForPageStateAsync(page, TextState, new object[] { "#forma-body-length", document.Length.ToString(CultureInfo.InvariantCulture) }, "The composer didn't hand the page the document");
            await page.Locator("#forma-body").GetByRole(AriaRole.Tab, new() { Name = "Preview", Exact = true }).ClickAsync();
            var export = page.Locator("#forma-body .forma-composer-toolbar").GetByRole(AriaRole.Button, new() { Name = "Export HTML", Exact = true });

            await KeepOfferedFilesAsync(page);

            // Act
            var download = await page.RunAndWaitForDownloadAsync(() => export.ClickAsync());

            // Assert — the page the browser composed, the document whole within it
            var exported = (await ReadOfferedTextAsync(page, download)).Split("zzzzzzzzz").Length - 1;
            Assert.Equal(Paragraphs * ParagraphWords, exported);
        }

        // The name as an item of the list holds it.
        private static ILocator GetName(IPage page, string name)
            => page.Locator("#list").Locator(".forma-data-list-item-name", new() { HasTextRegex = new Regex($"^{name}$") });
    }
}
