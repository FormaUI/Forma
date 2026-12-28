namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The composer's interactions, in every runtime.</summary>
public sealed class ComposerTests
{
    // The picture the checks insert, which the check pages' library serves in every host.
    private const string ImageSource = "_content/Forma.Blazor.Browser.Components.Checks/images/check.svg";

    public sealed class Composer(BrowserHost host)
    {
        // The print a document's frame makes, recorded with what it was given to print.
        private const string RecordingFramePrint = "const contentWindow = Object.getOwnPropertyDescriptor(HTMLIFrameElement.prototype, 'contentWindow'); Object.defineProperty(HTMLIFrameElement.prototype, 'contentWindow', { configurable: true, get() { const framed = contentWindow.get.call(this); if (framed) { const frame = this; framed.print = () => { window.formaPrinted = { title: frame.contentDocument.title, html: frame.contentDocument.body.innerHTML }; }; } return framed; } });";

        // An element fixed to the whole window and above everything, as markup can position one.
        private const string Cover = "<span class=\"cover\" style=\"position: fixed; inset: 0; z-index: 2147483647; background-color: red\">cover</span>";

        // Where the cover a surface holds draws: "inside" where it is still fixed, its box stays within the surface's and the page's
        // corner, outside the composer, doesn't show it, and otherwise how it is positioned, both boxes and what the corner shows.
        private const string ReadCover = """
            surface => {
                const cover = surface.querySelector('.cover');
                const position = getComputedStyle(cover).position;
                const drawn = cover.getBoundingClientRect();
                const box = surface.getBoundingClientRect();
                const corner = document.elementFromPoint(1, 1);
                const isInside = drawn.left >= box.left && drawn.top >= box.top && drawn.right <= box.right && drawn.bottom <= box.bottom;
                const describe = rect => `${rect.left},${rect.top} ${rect.width}x${rect.height}`;
                return position === 'fixed' && isInside && corner !== cover
                    ? 'inside'
                    : `the cover, positioned ${position}, draws at ${describe(drawn)} over the surface at ${describe(box)}, the page's corner showing ${corner === cover ? 'the cover' : corner?.localName}`;
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_its_bars_in_one_row_a_finger_swipes_under_a_coarse_pointer(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "composer");
            await using var _ = context;
            await Assertions.Expect(page.Locator("#check .forma-composer-toolbar [role=toolbar]").First).ToBeVisibleAsync();

            // Act — where each shown bar stands, measured in the page
            var drawn = await page.Locator("#check .forma-composer-toolbar").EvaluateAsync<string>("""
                toolbar => {
                    const pointer = matchMedia('(pointer: coarse)').matches ? 'coarse' : 'fine';
                    const tops = [...toolbar.children].filter(bar => bar.offsetParent !== null).map(bar => Math.round(bar.getBoundingClientRect().top));
                    return `${pointer} ${new Set(tops).size === 1 ? 'one row' : `${new Set(tops).size} rows`}`;
                }
                """);

            // Assert — a phone's toolbar is one strip, where a pointer's bars may stand a row each
            Assert.True(drawn is "coarse one row" || drawn.StartsWith("fine", StringComparison.Ordinal), drawn);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_the_text_typed_and_made_bold_into_the_bound_document(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            var bold = GetCommand(page, "Bold");

            // Act — the whole text selected before Bold is pressed
            await SelectTypedAsync(page, canvas, "Hello");
            await bold.ClickAsync();

            // Assert
            await Assertions.Expect(canvas.Locator("b")).ToHaveTextAsync("Hello");
            await Assertions.Expect(bold).ToHaveAttributeAsync("aria-pressed", "true");
            await Assertions.Expect(page.Locator("#check .forma-composer-rich-text-announcer")).ToHaveTextAsync("Bold on");
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<b>Hello</b>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_link_the_text_selected_through_the_link_dialog(string runtime)
        {
            // Arrange — the whole text selected and the link dialog opened on it
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await SelectTypedAsync(page, canvas, "Docs");
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });

            // Act
            await dialog.GetByLabel("URL").FillAsync("https://example.com/docs");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(canvas.Locator("a[href='https://example.com/docs']")).ToHaveTextAsync("Docs");
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("href=\"https://example.com/docs\"");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_reopen_a_link_on_a_double_click_with_its_address_text_and_tab(string runtime)
        {
            // Arrange — the text linked to open in a new tab
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await SelectTypedAsync(page, canvas, "Docs");
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });
            await dialog.GetByLabel("URL").FillAsync("https://example.com/docs");
            await dialog.GetByText("Open in New Tab").ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("a[target=_blank]")).ToHaveTextAsync("Docs");

            // Act
            await canvas.Locator("a").DblClickAsync();

            // Assert
            await Assertions.Expect(dialog.GetByLabel("URL")).ToHaveValueAsync("https://example.com/docs");
            await Assertions.Expect(dialog.GetByLabel("Name", new() { Exact = true })).ToHaveValueAsync("Docs");
            await Assertions.Expect(dialog.GetByRole(AriaRole.Checkbox, new() { Name = "Open in New Tab" })).ToBeCheckedAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("a")).ToHaveCountAsync(1);
            await Assertions.Expect(canvas.Locator("a[target=_blank]")).ToHaveTextAsync("Docs");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_reopen_an_anchor_on_a_double_click_under_its_own_name(string runtime)
        {
            // Arrange — the text made an anchor named apart from it
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await SelectTypedAsync(page, canvas, "Introduction");
            await GetCommand(page, "Insert Anchor").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Anchor" });
            await dialog.GetByLabel("Anchor Name").FillAsync("intro");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("a[name=intro]")).ToHaveTextAsync("Introduction");

            // Act
            await canvas.Locator("a[name=intro]").DblClickAsync();

            // Assert
            await Assertions.Expect(dialog.GetByLabel("Anchor Name")).ToHaveValueAsync("intro");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("a")).ToHaveCountAsync(1);
            await Assertions.Expect(canvas.Locator("a[name=intro]")).ToHaveTextAsync("Introduction");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_report_text_typed_and_take_back_a_command_on_undo(string runtime)
        {
            // Arrange — the text typed reaches the document with no command, then made bold
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            var result = page.Locator("#result");
            await canvas.PressSequentiallyAsync("Hello");
            await Assertions.Expect(result).ToContainTextAsync("Hello");
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+A");
            await WaitInPageAsync(page, "() => getSelection().toString() === 'Hello'", DescribeSelection, null, "The canvas's text wasn't all selected");
            await GetCommand(page, "Bold").ClickAsync();
            await Assertions.Expect(canvas.Locator("b")).ToHaveTextAsync("Hello");

            // Act
            await GetCommand(page, "Undo").ClickAsync();

            // Assert
            await Assertions.Expect(canvas.Locator("b")).ToHaveCountAsync(0);
            await Assertions.Expect(canvas).ToHaveTextAsync("Hello");
            await Assertions.Expect(result).Not.ToContainTextAsync("<b>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_set_the_block_style_chosen_from_its_menu(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await canvas.PressSequentiallyAsync("Title");

            // Act
            await GetCommand(page, "Block Style").ClickAsync();
            await GetOption(page, "Heading 1").ClickAsync();

            // Assert
            await Assertions.Expect(canvas.Locator("h1")).ToHaveTextAsync("Title");
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<h1>Title</h1>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_a_table_with_the_caption_given(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await canvas.ClickAsync();
            await GetCommand(page, "Table").ClickAsync();
            await GetOption(page, "Insert Table...").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Table" });
            await dialog.GetByLabel("Caption").FillAsync("Results");

            // Act
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(canvas.Locator("table caption")).ToHaveTextAsync("Results");
            await Assertions.Expect(canvas.Locator("table thead th").First).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<caption>Results</caption>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_an_image_and_reopen_it_whole_on_a_double_click(string runtime)
        {
            // Arrange — an image inserted with its text and caption
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await canvas.ClickAsync();
            await GetCommand(page, "Insert Image").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Image" });
            await dialog.GetByLabel("Source").FillAsync(ImageSource);
            await dialog.GetByLabel("Alt Text").FillAsync("A square");
            await dialog.GetByLabel("Caption").FillAsync("The check's square");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("figure.forma-composer-image figcaption")).ToHaveTextAsync("The check's square");
            await Assertions.Expect(canvas.Locator("figure.forma-composer-image img")).Not.ToHaveJSPropertyAsync("naturalWidth", 0);

            // Act
            await canvas.Locator("figure.forma-composer-image img").DblClickAsync();

            // Assert
            var edit = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit Image" });
            await Assertions.Expect(edit.GetByLabel("Source")).ToHaveValueAsync(ImageSource);
            await Assertions.Expect(edit.GetByLabel("Alt Text")).ToHaveValueAsync("A square");
            await edit.GetByLabel("Alt Text").FillAsync("A blue square");
            await edit.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("figure.forma-composer-image")).ToHaveCountAsync(1);
            await Assertions.Expect(canvas.Locator("figure.forma-composer-image img")).ToHaveAttributeAsync("alt", "A blue square");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_a_video_and_reopen_it_on_a_double_click(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await canvas.ClickAsync();
            await GetCommand(page, "Insert Video").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Video" });
            await dialog.GetByLabel("Video URL").FillAsync("https://example.com/clip.mp4");
            await dialog.GetByLabel("Title").FillAsync("Clip");
            await dialog.GetByText("Autoplay").ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            var video = canvas.Locator(".forma-composer-video");
            await Assertions.Expect(video).ToHaveAttributeAsync("data-video-url", "https://example.com/clip.mp4");
            await Assertions.Expect(video).ToHaveAttributeAsync("data-autoplay", "true");

            // Act
            await video.DblClickAsync();

            // Assert
            var edit = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit Video" });
            await Assertions.Expect(edit.GetByLabel("Video URL")).ToHaveValueAsync("https://example.com/clip.mp4");
            await Assertions.Expect(edit.GetByLabel("Title")).ToHaveValueAsync("Clip");
            await Assertions.Expect(edit.GetByRole(AriaRole.Checkbox, new() { Name = "Autoplay" })).ToBeCheckedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_an_embed_from_its_plugin_commands_and_reopen_it_on_a_double_click(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await canvas.ClickAsync();
            await GetCommand(page, "Plugin Commands").ClickAsync();
            await GetCommand(page, "Insert Embed").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Embed" });
            await dialog.GetByLabel("Embed Type").FillAsync("poll");
            await dialog.GetByLabel("Identifier").FillAsync("42");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            var embed = canvas.Locator(".forma-composer-embed");
            await Assertions.Expect(embed).ToHaveAttributeAsync("data-embed-id", "42");

            // Act
            await embed.DblClickAsync();

            // Assert
            var edit = page.GetByRole(AriaRole.Dialog, new() { Name = "Edit Embed" });
            await Assertions.Expect(edit.GetByLabel("Embed Type")).ToHaveValueAsync("poll");
            await Assertions.Expect(edit.GetByLabel("Identifier")).ToHaveValueAsync("42");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_its_selection_bar_by_a_selection_and_run_its_commands_there(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            var bar = page.Locator("#check .forma-composer-selection-bar");

            // Act
            await SelectTypedAsync(page, canvas, "Hello");

            // Assert
            await Assertions.Expect(bar).ToBeVisibleAsync();
            await bar.GetByRole(AriaRole.Button, new() { Name = "Italic", Exact = true }).ClickAsync();
            await Assertions.Expect(canvas.Locator("i")).ToHaveTextAsync("Hello");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_what_its_document_positions_inside_the_canvas(string runtime)
        {
            // Arrange
            var (context, _, canvas) = await OpenComposerAsync(host, runtime);
            await using var __ = context;

            // Act — the cover put in the canvas, as a document a host's markup policy keeps it in is drawn there
            await canvas.EvaluateAsync("(canvas, cover) => canvas.insertAdjacentHTML('beforeend', cover)", Cover);

            // Assert
            Assert.Equal("inside", await canvas.EvaluateAsync<string>(ReadCover));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_and_keep_only_what_its_sanitizer_keeps_of_a_paste(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await SelectTypedAsync(page, canvas, "Hello");

            // Act — a paste over "Hello" of a page's text, spaced as the page draws it and weighted as the canvas draws its own text
            await canvas.EvaluateAsync("canvas => { const transfer = new DataTransfer(); transfer.setData('text/html', '<p><span style=\"letter-spacing: 4px; font-weight: 400\">Pasted</span> <b>text</b></p>'); transfer.setData('text/plain', 'Pasted text'); canvas.dispatchEvent(new ClipboardEvent('paste', { clipboardData: transfer, bubbles: true, cancelable: true })); }");
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<b>text</b>");

            // Assert — neither declaration is in the canvas, so it shows neither, nor in the document it committed
            var shown = await canvas.InnerHTMLAsync();
            var committed = await page.Locator("#result").TextContentAsync() ?? string.Empty;
            Assert.Multiple(
                () => Assert.Contains("Pasted", shown, StringComparison.Ordinal),
                () => Assert.DoesNotContain("letter-spacing", shown, StringComparison.Ordinal),
                () => Assert.DoesNotContain("font-weight", shown, StringComparison.Ordinal),
                () => Assert.DoesNotContain("letter-spacing", committed, StringComparison.Ordinal),
                () => Assert.DoesNotContain("font-weight", committed, StringComparison.Ordinal));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_the_blocks_of_a_paste_outside_the_bold_run_the_caret_stands_in(string runtime)
        {
            // Arrange — "Draft" typed, then Bold armed and "bold" typed into it, and the browser's own Enter at its end, which carries the
            // bold into the line it opens
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await WaitForInputRouteAsync(page, "#check .forma-composer-rich-text-canvas", "format.bold");
            await canvas.PressSequentiallyAsync("Draft ");
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+b");
            await WaitInPageAsync(page, "() => document.querySelector('#check .forma-composer-rich-text-canvas').textContent.includes('\\uFEFF')", DescribeSelection, null, "Bold wasn't armed at the canvas's caret");
            await page.Keyboard.TypeAsync("bold");
            await page.Keyboard.PressAsync("Enter");
            await WaitInPageAsync(page, "() => getSelection().anchorNode?.textContent.includes('bold') === false", DescribeSelection, null, "Enter didn't open a line past 'bold'");

            // Act — a paste of a heading and a paragraph
            await canvas.EvaluateAsync("canvas => { const transfer = new DataTransfer(); transfer.setData('text/html', '<h2>Stage</h2><p>An <i>attack</i></p>'); transfer.setData('text/plain', 'Stage An attack'); canvas.dispatchEvent(new ClipboardEvent('paste', { clipboardData: transfer, bubbles: true, cancelable: true })); }");
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<h2>Stage</h2>");

            // Assert — neither block stands in a bold run, in the canvas or in the document it committed
            const string BlockInBold = ":is(b, strong) :is(h2, p, div)";
            var shown = await canvas.InnerHTMLAsync();
            var committed = await page.Locator("#result").TextContentAsync() ?? string.Empty;
            var isShownInBold = await canvas.EvaluateAsync<bool>("(canvas, selector) => canvas.querySelector(selector) !== null", BlockInBold);
            var isCommittedInBold = await page.EvaluateAsync<bool>("([markup, selector]) => new DOMParser().parseFromString(markup, 'text/html').querySelector(selector) !== null", new[] { committed, BlockInBold });
            Assert.Multiple(
                () => Assert.False(isShownInBold, shown),
                () => Assert.False(isCommittedInBold, committed));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_what_its_document_positions_inside_the_preview(string runtime)
        {
            // Arrange
            var (context, page, _) = await OpenComposerAsync(host, runtime);
            await using var __ = context;
            await page.Locator("#check").GetByRole(AriaRole.Tab, new() { Name = "Preview", Exact = true }).ClickAsync();
            var preview = page.Locator("#check .forma-composer-preview");
            await Assertions.Expect(preview).ToBeVisibleAsync();

            // Act — the cover put in the preview's page, as a document a host's markup policy keeps it in is drawn there
            await preview.EvaluateAsync("(preview, cover) => preview.querySelector('article').insertAdjacentHTML('beforeend', cover)", Cover);

            // Assert
            Assert.Equal("inside", await preview.EvaluateAsync<string>(ReadCover));
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_print_and_export_the_document_from_its_preview(string runtime)
        {
            // Arrange — the document's printed frame recorded rather than shown to a headless printer
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, prepare: page => page.AddInitScriptAsync(RecordingFramePrint));
            await using var _ = context;
            await SelectTypedAsync(page, canvas, "Hello");
            await GetCommand(page, "Bold").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<b>Hello</b>");
            await page.Locator("#check").GetByRole(AriaRole.Tab, new() { Name = "Preview", Exact = true }).ClickAsync();

            // Act
            await GetCommand(page, "Print").ClickAsync();
            await KeepOfferedFilesAsync(page);
            var download = await page.RunAndWaitForDownloadAsync(() => GetCommand(page, "Export HTML").ClickAsync());

            // Assert
            await WaitInPageAsync(page, "() => window.formaPrinted?.html.includes('<b>Hello</b>') === true && window.formaPrinted.title === 'Document Preview'", "() => window.formaPrinted ? `the page printed '${window.formaPrinted.title}', ${window.formaPrinted.html.length} characters ${window.formaPrinted.html.includes('<b>Hello</b>') ? 'holding' : 'without'} the bold text` : 'the page printed nothing'", null, "The document wasn't printed");
            Assert.Equal("document.html", download.SuggestedFilename);
            Assert.Contains("<b>Hello</b>", await ReadOfferedTextAsync(page, download), StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_copy_and_download_the_document_s_source(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, prepare: page => page.AddInitScriptAsync(RecordingClipboard));
            await using var _ = context;
            await AllowClipboardWriteAsync(context, runtime);
            await SelectTypedAsync(page, canvas, "Hello");
            await GetCommand(page, "Bold").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("<b>Hello</b>");
            await page.Locator("#check").GetByRole(AriaRole.Tab, new() { Name = "Source", Exact = true }).ClickAsync();

            // Act
            await GetCommand(page, "Copy Source").ClickAsync();
            await KeepOfferedFilesAsync(page);
            var download = await page.RunAndWaitForDownloadAsync(() => GetCommand(page, "Download Source").ClickAsync());

            // Assert
            await WaitInPageAsync(page, "() => (window.formaCopied ?? []).some(text => text.includes('<b>Hello</b>'))", DescribeCopies, null, "The document's source wasn't copied");
            Assert.Equal("document.html", download.SuggestedFilename);
            Assert.Contains("<b>Hello</b>", await ReadOfferedTextAsync(page, download), StringComparison.Ordinal);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_answer_its_own_shortcut_from_its_toolbar_and_move_tab_from_the_canvas_to_its_commands(string runtime)
        {
            // Arrange — the focus in the canvas
            var (context, page, canvas) = await OpenComposerAsync(host, runtime);
            await using var _ = context;
            await WaitForInputRouteAsync(page, "#check", "view.shortcuts");
            await WaitForInputRouteAsync(page, "#check", "focus.next");
            await FocusWhenEnabledAsync(canvas);

            // Act
            await page.Keyboard.PressAsync("Tab");
            await WaitInPageAsync(page, "() => document.getElementById('check').contains(document.activeElement) && !document.activeElement.closest('.forma-composer-canvas')", DescribeFocus, null, "Tab didn't take the focus from the canvas to the composer's commands");
            await page.Keyboard.PressAsync("ControlOrMeta+/");

            // Assert
            await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Keyboard Shortcuts" })).ToBeVisibleAsync();
        }
    }

    public sealed class ComposerPlugins(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_load_the_module_and_the_stylesheet_a_host_s_plugin_declares(string runtime)
        {
            // Arrange
            var (context, page, _) = await OpenComposerAsync(host, runtime, "composer-plugins");
            await using var __ = context;

            // Act
            var stylesheets = page.Locator("link[rel=stylesheet][href$='composer-plugin.css']");

            // Assert
            await WaitInPageAsync(page, "() => window.formaCheckModule === 1", "() => `the plugin's module loaded ${window.formaCheckModule ?? 0} times`", null, "The plugin's module didn't load once");
            await Assertions.Expect(stylesheets).ToHaveCountAsync(1);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_a_plugin_s_marker_beside_its_block_and_bring_the_caret_there_when_pressed(string runtime)
        {
            // Arrange — the host's plugin marks the second paragraph
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-plugins");
            await using var _ = context;
            await GetCommand(page, "Plugin Commands").ClickAsync();
            await GetCommand(page, "Mark Second").ClickAsync();
            var marker = page.Locator("#check .forma-composer-rich-text-gutter [data-block='1']");

            // A row shows once the gutter's script has placed it beside its block.
            await Assertions.Expect(marker).ToBeVisibleAsync();

            // Act
            await marker.GetByRole(AriaRole.Button).ClickAsync();
            await WaitInPageAsync(page, "() => { const selection = getSelection(); const second = document.querySelector('#check .forma-composer-rich-text-canvas').children[1]; return selection.isCollapsed && second.contains(selection.anchorNode); }", DescribeSelection, null, "The caret didn't come to the second paragraph");
            await page.Keyboard.TypeAsync("X");

            // Assert
            await Assertions.Expect(canvas.Locator("p").Nth(1)).ToHaveTextAsync(new Regex("X"));
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("Second");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_what_a_host_s_plugin_hands_it(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-plugins");
            await using var _ = context;
            await canvas.ClickAsync();
            await GetCommand(page, "Plugin Commands").ClickAsync();

            // Act
            await GetCommand(page, "Insert Picture").ClickAsync();

            // Assert
            var picture = canvas.Locator($"img.forma-composer-image[src='{ImageSource}']");
            await Assertions.Expect(picture).ToHaveAttributeAsync("alt", "check.svg");
            await Assertions.Expect(picture).Not.ToHaveJSPropertyAsync("naturalWidth", 0);
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync(ImageSource);
        }
    }

    public sealed class ComposerPicker(BrowserHost host)
    {
        // The names the dialog lists at the top level: the top-level folders, then every picture across every folder, the document left out.
        private static readonly string[] TopLevelNames = ["Ceremonies", "Stages", "first.svg", "locked.svg", "podium.svg", "second.svg", "sprint.svg", "start.svg"];

        // Presses Enter on the box holding the focus and Insert in the same turn, so Insert arrives while the confirmation Enter asked for
        // is under way.
        private const string ActivateAndInsert = """
            () => {
                const dialog = document.querySelector('dialog[open]');
                document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
                [...dialog.querySelectorAll('button')].find(button => button.textContent.trim() === 'Insert').click();
            }
            """;

        // Opens the stored-files dialog on the composer, the caret in its canvas, once its folders are read and its items take presses.
        private static async Task<(IBrowserContext Context, IPage Page, ILocator Dialog)> OpenPickerAsync(BrowserHost host, string runtime)
        {
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-picker");

            try
            {
                await canvas.ClickAsync();
                await GetCommand(page, "Browse Files").ClickAsync();
                var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Browse Files" });
                await Assertions.Expect(dialog.Locator(".forma-data-card-name")).ToHaveTextAsync(TopLevelNames);
                await WaitForDataViewAsync(page, "dialog[open]");

                return (context, page, dialog);
            }
            catch (Exception exception)
            {
                await CheckLifetime.EndAfterFailureAsync(() => context.DisposeAsync().AsTask(), exception);

                throw;
            }
        }

        private static ILocator GetName(ILocator dialog, string name)
            => dialog.Locator(".forma-data-card-name").GetByText(name, new() { Exact = true });

        // The box on the card showing the name, the card found by a name looked for within it.
        private static ILocator GetBox(ILocator dialog, string name)
            => dialog.Locator(".forma-data-card")
                .Filter(new() { Has = dialog.Page.Locator(".forma-data-card-name").GetByText(name, new() { Exact = true }) })
                .Locator("input[type=checkbox]");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_choose_a_file_in_place_of_another_and_enter_a_folder_to_reach_the_one_it_inserts(string runtime)
        {
            // Arrange
            var (context, page, dialog) = await OpenPickerAsync(host, runtime);
            await using var _ = context;

            // Act — first.svg chosen, second.svg in its place, and the disabled locked.svg pressed, the pointer resting on it
            // showing why it is disabled
            await GetName(dialog, "first.svg").ClickAsync();
            await Assertions.Expect(GetBox(dialog, "first.svg")).ToBeCheckedAsync();
            await GetName(dialog, "second.svg").ClickAsync();
            await Assertions.Expect(GetBox(dialog, "second.svg")).ToBeCheckedAsync();
            await Assertions.Expect(GetBox(dialog, "first.svg")).Not.ToBeCheckedAsync();
            await GetName(dialog, "locked.svg").ClickAsync();
            await Assertions.Expect(GetBox(dialog, "locked.svg")).Not.ToBeCheckedAsync();
            await Assertions.Expect(GetBox(dialog, "second.svg")).ToBeCheckedAsync();
            var reason = dialog.Page.GetByRole(AriaRole.Tooltip).Filter(new() { HasText = "Kept for the archive" });
            await Assertions.Expect(reason).ToBeVisibleAsync();
            await Assertions.Expect(GetBox(dialog, "locked.svg")).ToHaveAccessibleDescriptionAsync("Kept for the archive");

            // Act — Escape hides the reason, which hangs over the item above, ahead of the dialog around it
            await dialog.Page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(dialog.Page.Locator("[role=tooltip]:popover-open")).ToHaveCountAsync(0);
            await Assertions.Expect(dialog).ToBeVisibleAsync();

            // Act — a press on Ceremonies, whose box can't be checked, enters it, and its picture is chosen and inserted
            await Assertions.Expect(GetBox(dialog, "Ceremonies")).ToHaveAttributeAsync("aria-disabled", "true");
            await GetName(dialog, "Ceremonies").ClickAsync();
            await Assertions.Expect(dialog.Locator(".forma-data-card-name")).ToHaveTextAsync(["podium.svg"]);
            await GetName(dialog, "podium.svg").ClickAsync();
            await Assertions.Expect(GetBox(dialog, "podium.svg")).ToBeCheckedAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("?name=podium.svg");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_the_file_activated_once_while_insert_is_pressed_and_give_the_canvas_the_focus(string runtime)
        {
            // Arrange — first.svg chosen, the focus on second.svg's box
            var (context, page, dialog) = await OpenPickerAsync(host, runtime);
            await using var _ = context;
            await GetName(dialog, "first.svg").ClickAsync();
            await Assertions.Expect(GetBox(dialog, "first.svg")).ToBeCheckedAsync();
            await FocusWhenEnabledAsync(GetBox(dialog, "second.svg"));

            // Act — Enter on second.svg, and Insert pressed while that confirmation is under way
            await page.EvaluateAsync(ActivateAndInsert);

            // Assert — second.svg inserted once, first.svg not at all, and the focus in the canvas that took it
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("?name=second.svg");
            Assert.Equal(1, await page.EvaluateAsync<int>("() => document.querySelector('#result').textContent.split('?name=second.svg').length - 1"));
            await Assertions.Expect(page.Locator("#result")).Not.ToContainTextAsync("?name=first.svg");
            await Assertions.Expect(page.Locator("#check .forma-composer-rich-text-canvas")).ToBeFocusedAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_open_and_usable_after_refusing_to_insert_nothing(string runtime)
        {
            // Arrange
            var (context, page, dialog) = await OpenPickerAsync(host, runtime);
            await using var _ = context;
            var insert = dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true });

            // Act — Insert with nothing chosen, then a file chosen and Insert again
            await insert.ClickAsync();
            await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Choose a file before inserting.");
            await GetName(dialog, "start.svg").ClickAsync();
            await Assertions.Expect(GetBox(dialog, "start.svg")).ToBeCheckedAsync();
            await insert.ClickAsync();

            // Assert
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#result")).ToContainTextAsync("?name=start.svg");
        }
    }

    public sealed class ComposerPresets(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_the_text_each_preset_makes_bold_and_offer_its_own_plugins(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "composer-presets");
            await using var _ = context;

            foreach (var preset in new[] { "standard", "compact" })
            {
                var canvas = page.Locator($"#{preset} .forma-composer-rich-text-canvas");
                await WaitForCanvasAsync(page, $"#{preset}");

                // Act — the whole text selected before Bold is pressed
                await SelectTypedAsync(page, canvas, "Hello");
                await GetCommand(page, "Bold", preset).ClickAsync();

                // Assert
                await Assertions.Expect(page.Locator($"#{preset}-result")).ToContainTextAsync("<b>Hello</b>");
            }

            await Assertions.Expect(GetCommand(page, "Table", "standard")).ToBeVisibleAsync();
            await Assertions.Expect(GetCommand(page, "Table", "compact")).ToHaveCountAsync(0);
        }
    }

    public sealed class SanitizedMarkup(BrowserHost host)
    {
        // Each host's elements in order, then what its container holds as the parser built it, without the comments an interactive render
        // marks its own content with.
        private const string ReadHosts = """
            () => [...document.querySelectorAll('#sanitized-markup .sanitized-markup-host')].map(host => {
                const contained = host.querySelector('.sanitized-markup-container').cloneNode(true);
                const comments = document.createNodeIterator(contained, NodeFilter.SHOW_COMMENT);
                const found = [];
                for (let comment = comments.nextNode(); comment !== null; comment = comments.nextNode()) {
                    found.push(comment);
                }
                found.forEach(comment => comment.remove());
                return `${[...host.children].map(child => `${child.localName}.${child.className} "${child.textContent}"`).join(' ')} holding ${contained.innerHTML}`;
            })
            """;

        // Whether a sample's handler ran, which marks the page's body.
        private const string HostileRan = "() => document.body.hasAttribute('data-hostile-ran')";

        // A host's elements in order around its container, holding what the sanitizer kept.
        private const string Contained = """^p\.sanitized-markup-before "Before" div\.sanitized-markup-container ".*" p\.sanitized-markup-after "After" holding """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_sanitized_markup_inside_its_container(string runtime)
        {
            // Arrange — the page rendered interactively, which inserts each sample's markup on its own, in hosts an escape would close,
            // hostile drawings and formulas among it
            var (context, page) = await OpenAsync(host, runtime, "sanitized-markup");
            await using var _ = context;

            // Act
            var rendered = await page.EvaluateAsync<string[]>(ReadHosts);
            var hostileRan = await page.EvaluateAsync<bool>(HostileRan);

            // Assert — each sample stays between the host's elements and runs nothing
            Assert.Multiple(
                () => Assert.Equal(34, rendered.Length),
                () => Assert.All(rendered, sample => Assert.Matches(Contained, sample)),
                () => Assert.False(hostileRan));
        }

        [Theory]
        [MemberData(nameof(PublishedRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_build_sanitized_markup_as_a_static_render_does(string runtime)
        {
            // Arrange — the page as a static render writes it, which the parser reads within the host's own markup
            var (staticContext, staticPage) = await host.OpenPageAsync(await host.GetComponentsAddressAsync());
            await using var __ = staticContext;
            await PageNavigations.GotoAsync(staticPage, "static/sanitized-markup");
            var written = await staticPage.EvaluateAsync<string[]>(ReadHosts);

            // Act — the same page rendered interactively
            var (context, page) = await OpenAsync(host, runtime, "sanitized-markup");
            await using var _ = context;
            var rendered = await page.EvaluateAsync<string[]>(ReadHosts);
            var hostileRan = await staticPage.EvaluateAsync<bool>(HostileRan);

            // Assert — each sample stays between the host's elements in the static render, builds the same in both and runs nothing
            Assert.Multiple(
                () => Assert.Equal(34, written.Length),
                () => Assert.All(written, sample => Assert.Matches(Contained, sample)),
                () => Assert.Equal(written, rendered),
                () => Assert.False(hostileRan));
        }
    }

    public sealed class ComposerPlain(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_bind_text_typed_and_take_it_back_on_undo(string runtime)
        {
            // Arrange — the text entered in one input, which commits as one history state
            var (context, page) = await OpenAsync(host, runtime, "composer-plain");
            await using var _ = context;
            var editor = page.Locator("#check textarea");
            await WaitForInputRouteAsync(page, "#check textarea", "composer.undo");
            await editor.FillAsync("abc");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("abc");

            // Act
            await PressWhenEnabledAsync(editor, "ControlOrMeta+Z");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(string.Empty);
            await Assertions.Expect(editor).ToHaveValueAsync(string.Empty);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_plain_text_only_as_its_edit_commits_when_it_updates_on_change(string runtime)
        {
            // Arrange — text typed and not yet taken
            var (context, page) = await OpenAsync(host, runtime, "composer-plain");
            await using var _ = context;
            var editor = page.Locator("#committed textarea");
            await WaitForInteractionAsync(page, "#committed textarea", "edits");
            await editor.PressSequentiallyAsync("abc");
            await SettleAsync(page);
            await Assertions.Expect(page.Locator("#committed-result")).ToHaveTextAsync(string.Empty);

            // Act
            await PressWhenEnabledAsync(editor, "Tab");

            // Assert
            await Assertions.Expect(page.Locator("#committed-result")).ToHaveTextAsync("abc");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_commit_the_plain_text_typed_before_a_shortcut_runs_when_it_updates_on_change(string runtime)
        {
            // Arrange — one edit committed, then more typed and not yet taken
            var (context, page) = await OpenAsync(host, runtime, "composer-plain");
            await using var _ = context;
            var editor = page.Locator("#committed textarea");
            await WaitForInputRouteAsync(page, "#committed textarea", "composer.undo");
            await editor.PressSequentiallyAsync("abc");
            await PressWhenEnabledAsync(editor, "Tab");
            await Assertions.Expect(page.Locator("#committed-result")).ToHaveTextAsync("abc");
            await FocusWhenEnabledAsync(editor);
            await PressWhenEnabledAsync(editor, "End");
            await editor.PressSequentiallyAsync("xyz");

            // Act — the undo commits what was typed and then undoes it
            await PressWhenEnabledAsync(editor, "ControlOrMeta+Z");

            // Assert
            await Assertions.Expect(page.Locator("#committed-result")).ToHaveTextAsync("abc");
            await Assertions.Expect(editor).ToHaveValueAsync("abc");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_report_the_selection_made_in_its_text(string runtime)
        {
            // Arrange — the first word selected by the keys
            var (context, page) = await OpenAsync(host, runtime, "composer-plain");
            await using var _ = context;
            var editor = page.Locator("#check textarea");
            await editor.FillAsync("Hello world");
            await PressWhenEnabledAsync(editor, "Home");
            for (var step = 0; step < 5; step++)
            {
                await PressWhenEnabledAsync(editor, "Shift+ArrowRight");
            }

            await GetCommand(page, "Plugin Commands").ClickAsync();

            // Act — the composer settles the editor before it runs a command, which reads the selection as the textarea holds it
            await GetCommand(page, "Show Selection").ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-toolbar-readout")).ToHaveTextAsync("0-5");
        }
    }

    public sealed class ComposerAnswer(BrowserHost host)
    {
        // Whether the canvas's caret stands collapsed at the offset given into its text.
        private const string CaretAt = """
            offset => {
                const selection = getSelection();
                const canvas = document.querySelector('#check .forma-composer-rich-text-canvas');
                if (!selection.isCollapsed || !selection.anchorNode || !canvas.contains(selection.anchorNode)) {
                    return false;
                }
                const before = document.createRange();
                before.selectNodeContents(canvas);
                before.setEnd(selection.anchorNode, selection.anchorOffset);
                return before.toString().length === offset;
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_its_typing_its_undo_and_its_redo_on_the_canvas_while_the_host_s_handler_runs(string runtime)
        {
            // Arrange — the host's answers held, which its handler awaits after a render that binds the document it holds, and the canvas's
            // pause held, so its typing commits once, as one state
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-answer", page => TimerHold.InstallAsync(page, "RichTextEditor"));
            await using var _ = context;
            var result = page.Locator("#result");
            var received = page.Locator("#received");
            await page.Locator("#hold").DispatchEventAsync("click");
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("held");

            // Act — " more" typed, then, its answer given, the caret moved to the start and the typing undone and redone, then the text made
            // bold and the answer held again, then undone and redone
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            await WaitInPageAsync(page, "() => document.querySelector('#check .forma-composer-rich-text-canvas') === document.activeElement", DescribeFocus, null, "The canvas didn't take the focus");
            await page.Keyboard.TypeAsync(" more");
            await TimerHold.RunAsync(page);
            await Assertions.Expect(received).ToHaveTextAsync("<p>Draft text more</p>");
            await SettleAsync(page);
            var typed = (await canvas.TextContentAsync(), await result.TextContentAsync());
            await page.Locator("#release").DispatchEventAsync("click");
            await Assertions.Expect(result).ToHaveTextAsync("<p>Draft text more</p>");
            await PressWhenEnabledAsync(canvas, "Home");
            await WaitInPageAsync(page, CaretAt, DescribeSelection, 0, "The caret didn't go to the paragraph's start");
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("<p>Draft text</p>");
            await WaitInPageAsync(page, CaretAt, DescribeSelection, 10, "The undo didn't put the caret back where the typing began");
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("<p>Draft text more</p>");
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+A");
            await WaitInPageAsync(page, "() => getSelection().rangeCount > 0 && getSelection().getRangeAt(0).toString() === 'Draft text more'", DescribeSelection, null, "The canvas's text wasn't all selected");
            await GetCommand(page, "Bold").ClickAsync();
            await Assertions.Expect(result).ToHaveTextAsync("<p><b>Draft text more</b></p>");
            await page.Locator("#hold").DispatchEventAsync("click");
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("held");
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(received).ToHaveTextAsync("<p>Draft text more</p>");
            await SettleAsync(page);
            var undone = (await canvas.Locator("b").CountAsync(), await GetCommand(page, "Redo").IsEnabledAsync());
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(received).ToHaveTextAsync("<p><b>Draft text more</b></p>");
            await SettleAsync(page);
            var redone = await canvas.Locator("b").CountAsync();
            await page.Locator("#release").DispatchEventAsync("click");

            // Assert — the canvas held the typing, the undo with its redo offered, and the redo while the handler ran, and the host took
            // the redone document; the undo of the answered typing put the caret back where the typing began, as its state records
            Assert.Equal((("Draft text more", "<p>Draft text</p>"), (0, true), 1), (typed, undone, redone));
            await Assertions.Expect(result).ToHaveTextAsync("<p><b>Draft text more</b></p>");
            await Assertions.Expect(canvas.Locator("b")).ToHaveTextAsync("Draft text more");
        }
    }

    public sealed class ComposerText(BrowserHost host)
    {
        // Writes words into the composer of that id through its plugin's dialog, typed into the dialog's own field, the plugin row open.
        private static async Task AddWordsAsync(IPage page, string composer, string words)
        {
            var dialog = await OpenWordsAsync(page, composer, words);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_a_dialog_s_text_over_the_canvas_s_selection_and_undo_and_redo_it_with_the_selection(string runtime)
        {
            // Arrange — "text" selected in the canvas
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            for (var step = 0; step < 4; step++)
            {
                await PressWhenEnabledAsync(canvas, "Shift+ArrowLeft");
            }

            await WaitInPageAsync(page, "() => getSelection().toString() === 'text'", DescribeSelection, null, "The canvas's 'text' wasn't selected");
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();

            // Act — words written as text through the dialog, then undone and redone
            await AddWordsAsync(page, "check", "<b>words</b>");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft &lt;b&gt;words&lt;/b&gt;</p>");
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text", 6, 10);
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft &lt;b&gt;words&lt;/b&gt;</p>");
            await WaitForCanvasSelectionAsync(page, "Draft <b>words</b>", 18, 18);
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text", 6, 10);

            // Assert — the undo put the selection back over "text", where the next words go
            await AddWordsAsync(page, "check", "again");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft again</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_fill_a_phone_s_screen_with_its_own_dialog_and_a_plugin_s(string runtime)
        {
            // Arrange — the caret in the canvas
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            var viewport = page.ViewportSize!;
            await PlaceCanvasCaretAsync(page, canvas);

            // Act — the link dialog opened by its shortcut, then the viewport a phone's
            await PressWhenEnabledAsync(canvas, "Control+k");
            var link = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });
            await Assertions.Expect(link).ToBeVisibleAsync();
            await page.SetViewportSizeAsync(390, 844);

            // Assert
            await WaitInPageAsync(page, OpenDialogFillsTheViewport, DescribeOpenDialog, null, "The composer's link dialog didn't fill a phone's screen");

            // Act — the link dialog cancelled at the page's own size, a plugin's dialog opened, then the viewport a phone's
            await page.SetViewportSizeAsync(viewport.Width, viewport.Height);
            await PressWhenEnabledAsync(link.GetByLabel("URL"), "Escape");
            await Assertions.Expect(link).ToHaveCountAsync(0);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            await GetCommand(page, "Add Words", "check").ClickAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Dialog, new() { Name = "Words" })).ToBeVisibleAsync();
            await page.SetViewportSizeAsync(390, 844);

            // Assert
            await WaitInPageAsync(page, OpenDialogFillsTheViewport, DescribeOpenDialog, null, "A plugin's dialog didn't fill a phone's screen");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_a_dialog_s_text_over_the_plain_text_s_selection_and_undo_and_redo_it_with_the_selection(string runtime)
        {
            // Arrange — "text" selected in the textarea
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = page.Locator("#plain textarea");
            await WaitForInteractionAsync(page, "#plain textarea", "edits");
            await FocusWhenEnabledAsync(editor);
            await PressWhenEnabledAsync(editor, "End");
            for (var step = 0; step < 4; step++)
            {
                await PressWhenEnabledAsync(editor, "Shift+ArrowLeft");
            }

            await WaitInPageAsync(page, "() => { const textarea = document.querySelector('#plain textarea'); return textarea.selectionStart === 6 && textarea.selectionEnd === 10; }", "() => { const textarea = document.querySelector('#plain textarea'); return `${textarea.selectionStart} to ${textarea.selectionEnd} of ${textarea.value}`; }", null, "The textarea's 'text' wasn't selected");
            await GetCommand(page, "Plugin Commands", "plain").ClickAsync();

            // Act — words written through the dialog, then undone and redone
            await AddWordsAsync(page, "plain", "words");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Draft words");
            await Assertions.Expect(editor).ToHaveValueAsync("Draft words");
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text");
            await WaitForPlainSelectionAsync(page, 6, 10);
            await GetCommand(page, "Redo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft words");
            await WaitForPlainSelectionAsync(page, 11, 11);
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Draft text");
            await WaitForPlainSelectionAsync(page, 6, 10);

            // Assert — the undo put the selection back over "text", where the next words go
            await AddWordsAsync(page, "plain", "again");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Draft again");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_insert_nothing_for_a_dialog_cancelled_while_its_body_answers(string runtime)
        {
            // Arrange — the caret in the canvas, and words confirmed in a dialog whose body answers only as it closes
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            var dialog = await OpenWordsAsync(page, "check", " late");
            await dialog.GetByRole(AriaRole.Checkbox, new() { Name = "Answer as It Closes" }).CheckAsync();
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await MakeRoundTripAsync(page);
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("0");

            // Act — the dialog cancelled while its body is still answering
            await PressWhenEnabledAsync(dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }), "Escape");

            // Assert — the dialog closed, its body answered as it closed, and the answer put nothing in
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("1");
            await SettleAsync(page);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_refuse_a_dialog_s_text_in_each_editor_once_the_host_replaced_the_document_while_the_dialog_was_open(string runtime)
        {
            // Arrange — the caret in the canvas, and words typed in its plugin's dialog
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            var dialog = await OpenWordsAsync(page, "check", " words");

            // Act — the document replaced while the dialog is open, then the words confirmed
            await ReplaceDocumentAsync(page, "#replace", "#result", "<p>Replaced text</p>");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

            // Assert — the replacement stands, and the dialog stays open saying the words couldn't go in
            await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToHaveTextAsync("This could not be inserted into the document.");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Replaced text</p>");

            // Arrange — the dialog cancelled, and words typed in the plain text editor's
            await PressWhenEnabledAsync(dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }), "Escape");
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            var editor = page.Locator("#plain textarea");
            await WaitForInteractionAsync(page, "#plain textarea", "edits");
            await FocusWhenEnabledAsync(editor);
            await GetCommand(page, "Plugin Commands", "plain").ClickAsync();
            dialog = await OpenWordsAsync(page, "plain", " words");

            // Act
            await ReplaceDocumentAsync(page, "#replace-plain", "#plain-result", "Replaced text");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(dialog.GetByRole(AriaRole.Alert)).ToHaveTextAsync("This could not be inserted into the document.");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Replaced text");
            await Assertions.Expect(editor).ToHaveValueAsync("Replaced text");
        }

        // Opens the plugin's dialog in the composer of that id, the plugin row open, and types the words in the dialog's own field.
        private static async Task<ILocator> OpenWordsAsync(IPage page, string composer, string words)
        {
            await GetCommand(page, "Add Words", composer).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Words" });
            await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }).FillAsync(words);

            return dialog;
        }

        // The host replacing a document while a dialog holds the page, as one its server pushed would: a click dispatched to the page's
        // button of that id, which the modal dialog leaves no reader able to press.
        private static async Task ReplaceDocumentAsync(IPage page, string button, string result, string replacement)
        {
            await page.Locator(button).DispatchEventAsync("click");
            await Assertions.Expect(page.Locator(result)).ToHaveTextAsync(replacement);
        }

        // The canvas's caret placed after "Draft" of "Draft text".
        private static async Task PlaceCanvasCaretAsync(IPage page, ILocator canvas)
        {
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            for (var step = 0; step < 5; step++)
            {
                await PressWhenEnabledAsync(canvas, "ArrowLeft");
            }

            await WaitInPageAsync(page, "() => { const selection = getSelection(); return selection.isCollapsed && selection.anchorNode?.textContent === 'Draft text' && selection.anchorOffset === 5; }", DescribeSelection, null, "The canvas's caret didn't come after 'Draft'");
        }

        // Types where the focus is once the canvas holds it, as a writer typing on does.
        private static async Task TypeInCanvasAsync(IPage page, string text)
        {
            await WaitInPageAsync(page, "() => document.querySelector('#check .forma-composer-rich-text-canvas') === document.activeElement", DescribeFocus, null, "The canvas didn't take the focus");
            await page.Keyboard.TypeAsync(text);
        }

        // Waits until the canvas holds the focus with its selection from start to end of that text, as a restore leaves it, since the
        // restore lands after the render that shows its document.
        private static Task WaitForCanvasSelectionAsync(IPage page, string text, int start, int end)
            => WaitInPageAsync(page, "range => { const selection = getSelection(); const anchor = selection.anchorNode; return document.querySelector('#check .forma-composer-rich-text-canvas') === document.activeElement && anchor?.nodeType === Node.TEXT_NODE && anchor === selection.focusNode && anchor.data === range.text && selection.anchorOffset === range.start && selection.focusOffset === range.end; }", DescribeSelection, new { text, start, end }, $"The canvas didn't take the focus with its selection from {start} to {end} of '{text}'");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_after_a_dialog_s_text_so_typing_goes_on_after_it(string runtime)
        {
            // Arrange — the caret after "Draft"
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();

            // Act — words written through the dialog, then typed on at once
            await AddWordsAsync(page, "check", " new");
            await TypeInCanvasAsync(page, "er");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft newer text</p>");
        }

        // Notes the accessible name of each element outside a dialog that takes the focus from now on.
        private const string RecordFocusOutsideDialogs = """
            () => {
                window.formaFocusedOutsideDialogs = [];
                document.addEventListener('focusin', event => {
                    if (!event.target.closest('dialog')) {
                        window.formaFocusedOutsideDialogs.push(event.target.getAttribute('aria-label') ?? event.target.tagName);
                    }
                }, true);
            }
            """;

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_focus_from_a_dialog_s_insertion_to_the_canvas_while_the_canvas_s_own_call_is_late(string runtime)
        {
            // Arrange — the caret after "Draft", the plugin's dialog open with words in it, and the canvas's own call for the focus held, as
            // a slow connection carries it late
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text", page => InteropHold.InstallAsync(page, InteropHold.CanvasFocus));
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            await GetCommand(page, "Add Words", "check").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Words" });
            await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }).FillAsync(" new");
            await page.EvaluateAsync(RecordFocusOutsideDialogs);

            // Act — Insert pressed, until an element outside the dialog holds the focus
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await WaitInPageAsync(page, "() => document.querySelector('dialog[open]') === null && document.activeElement !== document.body", DescribeFocus, null, "No element took the focus from the closed dialog");
            var focusedOutsideDialogs = await page.EvaluateAsync<string[]>("() => window.formaFocusedOutsideDialogs");

            // Assert — the canvas took the focus first, with the caret after the words, before its own call arrived
            Assert.Equal(["Rich Text Document"], focusedOutsideDialogs);
            await TypeInCanvasAsync(page, "er");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft newer text</p>");
            await InteropHold.ReleaseAsync(page);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_type_where_the_caret_moved_once_the_canvas_holds_the_focus_its_own_late_call_asks_for(string runtime)
        {
            // Arrange — the caret after "Draft", words inserted through the plugin's dialog, which hands the canvas the focus, and the canvas's
            // own call for the focus held until it is on its way
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text", page => InteropHold.InstallAsync(page, InteropHold.CanvasFocus));
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            await GetCommand(page, "Add Words", "check").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Words" });
            await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }).FillAsync(" new");
            var heldBefore = await InteropHold.CountHeldScriptCallsAsync(page);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft new text</p>");
            await WaitInPageAsync(page, "since => document.querySelector('dialog[open]') === null && globalThis.formaCountHeldScriptCalls() > since", DescribeFocus, heldBefore, "The canvas's own call for the focus wasn't made");

            // Act — the caret moved back a character, as an arrow key moves it, in the task the canvas's own call arrives in, before the
            // browser tells of the move
            await page.EvaluateAsync("() => { getSelection().modify('move', 'backward', 'character'); globalThis.formaReleaseInterop(); }");
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the caret moved to
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft neXw text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_at_the_selection_the_toolbar_s_undo_restores(string runtime)
        {
            // Arrange — words written through the dialog after "Draft"
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            await AddWordsAsync(page, "check", " new");

            // Act — the toolbar's undo pressed, then typed on at once
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text", 5, 5);
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the caret stood before the words went in
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftX text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_at_the_selection_the_toolbar_s_redo_restores(string runtime)
        {
            // Arrange — words written through the dialog after "Draft", then undone
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            await AddWordsAsync(page, "check", " new");
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text", 5, 5);

            // Act — the toolbar's redo pressed, then typed on at once
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft new text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft new text", 9, 9);
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the words left the caret
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft newX text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_where_the_typing_the_toolbar_s_undo_undid_began(string runtime)
        {
            // Arrange — two keys typed after "Draft", each committed as a state of its own with the caret it left
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await page.Keyboard.TypeAsync("Y");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await page.Keyboard.TypeAsync("Z");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftYZ text</p>");

            // Act — the toolbar's undo pressed from the keyboard, so the focus leaves the canvas in every engine, as a press focuses a button
            // in some engines and not in WebKit, then typed on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Undo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the undone "Z" began
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftYX text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_where_the_typing_the_toolbar_s_redo_redid_ended(string runtime)
        {
            // Arrange — two keys typed after "Draft", each committed as a state of its own with the caret it left, and the second undone
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await page.Keyboard.TypeAsync("Y");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await page.Keyboard.TypeAsync("Z");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftYZ text</p>");
            await FocusWhenEnabledAsync(GetCommand(page, "Undo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await WaitForCanvasSelectionAsync(page, "DraftY text", 6, 6);

            // Act — the toolbar's redo pressed from the keyboard, so the focus leaves the canvas in every engine, then typed on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Redo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftYZ text</p>");
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the redone "Z" left the caret
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftYZX text</p>");
        }

        // "Y" typed after "Draft" and committed, then "Z" typed at the start of the text and committed, as a writer typing on elsewhere does.
        private static async Task TypeElsewhereInCanvasAsync(IPage page, ILocator canvas)
        {
            await PlaceCanvasCaretAsync(page, canvas);
            await page.Keyboard.TypeAsync("Y");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await PressWhenEnabledAsync(canvas, "Home");
            await WaitInPageAsync(page, "() => { const selection = getSelection(); return selection.isCollapsed && selection.anchorNode?.textContent === 'DraftY text' && selection.anchorOffset === 0; }", DescribeSelection, null, "The canvas's caret didn't come to the start of its text");
            await page.Keyboard.TypeAsync("Z");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>ZDraftY text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_where_the_typing_an_undo_undid_began_once_the_writer_typed_elsewhere(string runtime)
        {
            // Arrange
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await TypeElsewhereInCanvasAsync(page, canvas);

            // Act — the toolbar's undo pressed from the keyboard, so the focus leaves the canvas and comes back with the caret, then typed
            // on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Undo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the undone "Z" was, rather than where "Y" left the caret
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>XDraftY text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_where_the_typing_a_redo_redid_ended_once_the_writer_typed_elsewhere(string runtime)
        {
            // Arrange — the typing elsewhere undone
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await WaitForInputRouteAsync(page, "#check .forma-composer-rich-text-canvas", "composer.undo");
            await TypeElsewhereInCanvasAsync(page, canvas);
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+Z");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await WaitForCanvasSelectionAsync(page, "DraftY text", 0, 0);

            // Act — the toolbar's redo pressed from the keyboard, so the focus leaves the canvas in every engine, then typed on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Redo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>ZDraftY text</p>");
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the redone "Z" left the caret
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>ZXDraftY text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_where_a_paste_an_undo_undid_began_once_the_writer_pasted_elsewhere(string runtime)
        {
            // Arrange — "Y" typed after "Draft" and committed, then "Z" pasted at the start of the text, which the canvas puts in itself
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await page.Keyboard.TypeAsync("Y");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await PressWhenEnabledAsync(canvas, "Home");
            await WaitInPageAsync(page, "() => { const selection = getSelection(); return selection.isCollapsed && selection.anchorNode?.textContent === 'DraftY text' && selection.anchorOffset === 0; }", DescribeSelection, null, "The canvas's caret didn't come to the start of its text");
            await canvas.EvaluateAsync("canvas => { const transfer = new DataTransfer(); transfer.setData('text/plain', 'Z'); canvas.dispatchEvent(new ClipboardEvent('paste', { clipboardData: transfer, bubbles: true, cancelable: true })); }");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>ZDraftY text</p>");

            // Act — the toolbar's undo pressed from the keyboard, so the focus leaves the canvas and comes back with the caret, then typed
            // on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Undo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftY text</p>");
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the paste went, rather than where "Y" left the caret
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>XDraftY text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_caret_where_the_writer_moved_it_while_a_paste_s_markup_was_on_its_way(string runtime)
        {
            // Arrange — the markup a paste sends .NET held in the page, as a slow connection carries it late
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text", page => InteropHold.InstallDeliveryAsync(page, "SanitizeMarkupAsync"));
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await canvas.EvaluateAsync("canvas => { const transfer = new DataTransfer(); transfer.setData('text/html', '<b>X</b>'); transfer.setData('text/plain', 'X'); canvas.dispatchEvent(new ClipboardEvent('paste', { clipboardData: transfer, bubbles: true, cancelable: true })); }");
            await PressWhenEnabledAsync(canvas, "End");
            await TypeInCanvasAsync(page, "!");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text!</p>");

            // Act — the paste's markup let through once the writer typed at the end, then typed on at once
            await InteropHold.ReleaseAsync(page);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft<b>X</b> text!</p>");
            await page.Keyboard.TypeAsync("?");

            // Assert — typed where the writer left the caret, rather than past the pasted markup
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft<b>X</b> text!?</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_put_a_paste_s_text_where_its_refused_markup_was_to_go_and_type_and_paste_on_past_it(string runtime)
        {
            // Arrange — the caret after "Draft" in a composer that takes 32 characters
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text?max-length=32");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);

            // Act — a paste whose kept markup is longer than the composer takes, then a key typed and a paste the composer takes
            await canvas.EvaluateAsync("canvas => { const transfer = new DataTransfer(); transfer.setData('text/html', '<b>A run of bold words past the length</b>'); transfer.setData('text/plain', 'X'); canvas.dispatchEvent(new ClipboardEvent('paste', { clipboardData: transfer, bubbles: true, cancelable: true })); }");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftX text</p>");
            await TypeInCanvasAsync(page, "!");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftX! text</p>");
            await canvas.EvaluateAsync("canvas => { const transfer = new DataTransfer(); transfer.setData('text/html', '<i>Y</i>'); transfer.setData('text/plain', 'Y'); canvas.dispatchEvent(new ClipboardEvent('paste', { clipboardData: transfer, bubbles: true, cancelable: true })); }");

            // Assert — the refused paste's text where its markup was to go, the key past it, and the next paste past the key
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftX!<i>Y</i> text</p>");
        }

        // Adds a box the check drags "Z" from, from outside any editor, as a drop from another page hands it.
        private static async Task AddDragSourceAsync(IPage page)
            => await page.EvaluateAsync("() => { const source = document.createElement('div'); source.id = 'drag-source'; source.draggable = true; source.textContent = 'Z'; source.style.cssText = 'position: fixed; inset-inline-end: 1rem; inset-block-end: 1rem; padding: 1rem; z-index: 1'; source.addEventListener('dragstart', event => event.dataTransfer.setData('text/plain', 'Z')); document.body.append(source); }");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_where_a_drop_an_undo_undid_landed(string runtime)
        {
            // Arrange — the caret after "Draft", then "Z" dragged from outside the canvas and dropped at the start of its text
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await AddDragSourceAsync(page);
            await PlaceCanvasCaretAsync(page, canvas);
            await page.Locator("#drag-source").DragToAsync(canvas.Locator("p"), new() { TargetPosition = new() { X = 1, Y = 6 } });
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>ZDraft text</p>");

            // Act
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");

            // Assert — the caret where the drop landed, rather than where it stood as the drop began
            await WaitForCanvasSelectionAsync(page, "Draft text", 0, 0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_over_the_text_a_drag_within_it_moved_once_an_undo_undid_the_move(string runtime)
        {
            // Arrange — "raf" of "Draft text" selected, then dragged past the end of its line, which the canvas leaves to the browser
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await PressWhenEnabledAsync(canvas, "ArrowLeft");
            for (var step = 0; step < 3; step++)
            {
                await PressWhenEnabledAsync(canvas, "Shift+ArrowLeft");
            }

            await DragWithinAsync(page, "() => { const text = document.querySelector('#check .forma-composer-rich-text-canvas p').firstChild; const rectOf = (start, end) => { const range = document.createRange(); range.setStart(text, start); range.setEnd(text, end); return range.getBoundingClientRect(); }; const from = rectOf(2, 3); const last = rectOf(text.length - 1, text.length); return [from.left + from.width / 2, from.top + from.height / 2, last.right + 12, from.top + from.height / 2]; }");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Dt textraf</p>");

            // Act
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");

            // Assert — the text the drag moved selected again, where the drag began
            await WaitForCanvasSelectionAsync(page, "Draft text", 1, 4);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_put_a_drop_from_outside_the_canvas_through_its_sanitizer_after_a_drag_within_it_moved_a_whole_word(string runtime)
        {
            // Arrange — "text" of "Draft text" made bold and dragged whole to the start of its line, so the move takes the node it
            // left from out of the canvas
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await PressWhenEnabledAsync(canvas, "ArrowRight");
            for (var step = 0; step < 4; step++)
            {
                await PressWhenEnabledAsync(canvas, "Shift+ArrowRight");
            }

            await GetCommand(page, "Bold").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft <b>text</b></p>");
            await DragWithinAsync(page, "() => { const bold = document.querySelector('#check .forma-composer-rich-text-canvas b'); const word = bold.getBoundingClientRect(); const range = document.createRange(); range.setStart(bold.parentElement.firstChild, 0); range.setEnd(bold.parentElement.firstChild, 1); const first = range.getBoundingClientRect(); return [word.left + word.width / 2, word.top + word.height / 2, first.left + 1, first.top + first.height / 2]; }");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p><b>text</b>.*Draft"));

            // Act — markup dropped at the end of the line from outside the page, as a drop from another window arrives, with no drag
            // started in the page
            var isTaken = await canvas.Locator("p").EvaluateAsync<bool>("paragraph => { const transfer = new DataTransfer(); transfer.setData('text/html', '<a href=\"javascript:void 0\">link</a><script>void 0</script>'); transfer.setData('text/plain', 'link'); const box = paragraph.getBoundingClientRect(); return !paragraph.dispatchEvent(new DragEvent('drop', { bubbles: true, cancelable: true, composed: true, clientX: box.right - 1, clientY: box.top + box.height / 2, dataTransfer: transfer })); }");

            // Assert — the canvas took the drop as its own, rather than leaving it to the browser, and holds what its sanitizer keeps of it
            Assert.True(isTaken, "The canvas left the drop to the browser.");
            await Assertions.Expect(canvas).ToContainTextAsync("link");
            var markup = await canvas.InnerHTMLAsync();
            Assert.DoesNotContain("javascript:", markup, StringComparison.Ordinal);
            Assert.DoesNotContain("<script", markup, StringComparison.Ordinal);
        }

        // Drags with the mouse from one point of the page to another, the points the script answers as [fromX, fromY, toX, toY].
        private static async Task DragWithinAsync(IPage page, string points)
        {
            var (fromX, fromY, toX, toY) = await page.EvaluateAsync<double[]>(points) switch
            {
                [var x1, var y1, var x2, var y2] => (x1, y1, x2, y2),
                var answered => throw new InvalidOperationException($"The page answered {answered.Length} coordinates for a drag, where it takes four."),
            };
            await page.Mouse.MoveAsync((float)fromX, (float)fromY);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync((float)toX, (float)toY, new() { Steps = 8 });
            await page.Mouse.UpAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_after_text_typed_into_a_format_armed_at_the_caret_once_an_undo_restores_it(string runtime)
        {
            // Arrange — Bold armed after "Draft", "Y" typed into it and committed while its marker stands before the "Y", then "Z" typed
            // after it and committed
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await WaitForInputRouteAsync(page, "#check .forma-composer-rich-text-canvas", "format.bold");
            await PlaceCanvasCaretAsync(page, canvas);
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+b");
            await WaitInPageAsync(page, "() => document.querySelector('#check .forma-composer-rich-text-canvas').textContent.includes('\\uFEFF')", DescribeSelection, null, "Bold wasn't armed at the canvas's caret");
            await page.Keyboard.TypeAsync("Y");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p>Draft<(b|strong)>Y</(b|strong)> text</p>$"));
            await page.Keyboard.TypeAsync("Z");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p>Draft<(b|strong)>YZ</(b|strong)> text</p>$"));

            // Act — the toolbar's undo pressed from the keyboard, so the focus leaves the canvas and comes back with the caret, then typed
            // on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Undo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p>Draft<(b|strong)>Y</(b|strong)> text</p>$"));
            await TypeInCanvasAsync(page, "X");

            // Assert — typed after the "Y", where the undone "Z" was, since the caret's offsets leave the marker out
            await Assertions.Expect(canvas.Locator("p")).ToHaveTextAsync("DraftYX text");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_after_text_typed_into_a_format_armed_at_the_caret_once_a_redo_restores_its_commit_on_leaving(string runtime)
        {
            // Arrange — Bold armed after "Draft", "big" typed into it and the canvas left in the input of its last key, the canvas's pause
            // held so it never commits between the keys, and the leaving drops the marker and commits
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text", page => TimerHold.InstallAsync(page, "RichTextEditor"));
            await using var _ = context;
            await WaitForInputRouteAsync(page, "#check .forma-composer-rich-text-canvas", "format.bold");
            await PlaceCanvasCaretAsync(page, canvas);
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+b");
            await WaitInPageAsync(page, "() => document.querySelector('#check .forma-composer-rich-text-canvas').textContent.includes('\\uFEFF')", DescribeSelection, null, "Bold wasn't armed at the canvas's caret");
            await canvas.EvaluateAsync("canvas => { const leave = () => { if (canvas.textContent.replaceAll('\\uFEFF', '').startsWith('Draftbig')) { canvas.removeEventListener('input', leave); document.querySelector('#plain textarea').focus(); } }; canvas.addEventListener('input', leave); }");
            await page.Keyboard.TypeAsync("big");
            await WaitInPageAsync(page, "() => document.querySelector('#plain textarea') === document.activeElement", DescribeFocus, null, "The canvas wasn't left as its last key went in");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p>Draft<(b|strong)>big</(b|strong)> text</p>$"));
            await FocusWhenEnabledAsync(GetCommand(page, "Undo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text", 5, 5);

            // Act — the toolbar's redo pressed from the keyboard, then typed on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Redo"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p>Draft<(b|strong)>big</(b|strong)> text</p>$"));
            await TypeInCanvasAsync(page, "X");

            // Assert — typed after "big", where the commit as the canvas was left had the caret
            await Assertions.Expect(canvas.Locator("p")).ToHaveTextAsync("DraftbigX text");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_canvas_the_focus_after_the_link_dialog_s_link_so_typing_goes_on_after_it(string runtime)
        {
            // Arrange — "text" selected and the link dialog opened on it
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            for (var step = 0; step < 4; step++)
            {
                await PressWhenEnabledAsync(canvas, "Shift+ArrowLeft");
            }

            await WaitInPageAsync(page, "() => getSelection().toString() === 'text'", DescribeSelection, null, "The canvas's 'text' wasn't selected");
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });

            // Act — the link inserted, then typed on at once
            await dialog.GetByLabel("URL").FillAsync("https://example.com/docs");
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await TypeInCanvasAsync(page, " more");

            // Assert — the link holds "text", and what was typed follows it
            await Assertions.Expect(canvas.Locator("a[href='https://example.com/docs']")).ToHaveTextAsync(new Regex("^text"));
            await Assertions.Expect(canvas.Locator("p")).ToHaveTextAsync("Draft text more");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_type_where_the_caret_stood_once_the_link_dialog_its_shortcut_opened_is_cancelled(string runtime)
        {
            // Arrange — the caret after "Draft", and the link dialog opened over it by its shortcut
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await PressWhenEnabledAsync(canvas, "Control+k");
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });

            // Act — the dialog cancelled from the keyboard, which hands the focus back to the canvas, then typed on at once
            await PressWhenEnabledAsync(dialog.GetByLabel("URL"), "Escape");
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the caret stood as the dialog opened
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftX text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_type_where_the_caret_stood_once_shift_tab_brings_the_focus_back_from_a_cancelled_toolbar_dialog(string runtime)
        {
            // Arrange — the caret after "Draft", and the link dialog opened over it from the toolbar, then cancelled, which hands the focus
            // back to the toolbar's command
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });
            await PressWhenEnabledAsync(dialog.GetByLabel("URL"), "Escape");
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await WaitInPageAsync(page, "() => document.activeElement?.closest('[role=toolbar]') !== null", DescribeFocus, null, "The cancelled dialog didn't hand the focus back to the toolbar");

            // Act — the keyboard brings the focus back into the canvas, through the toolbar's controls before it, then typed on at once
            for (var step = 0; step < 40 && !await page.EvaluateAsync<bool>("() => document.querySelector('#check .forma-composer-rich-text-canvas') === document.activeElement"); step++)
            {
                await page.Keyboard.PressAsync("Shift+Tab");
            }

            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the caret stood as the dialog opened
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>DraftX text</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_type_where_the_canvas_is_pressed_once_a_cancelled_toolbar_dialog_left_its_caret_elsewhere(string runtime)
        {
            // Arrange — the caret after "Draft", and the link dialog opened over it from the toolbar, then cancelled
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });
            await PressWhenEnabledAsync(dialog.GetByLabel("URL"), "Escape");
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            var paragraph = canvas.Locator("p");
            var box = await paragraph.BoundingBoxAsync() ?? throw new InvalidOperationException("The canvas's paragraph has no box.");

            // Act — the canvas pressed past the paragraph's text, at its end, then typed on at once
            await paragraph.ClickAsync(new() { Position = new() { X = box.Width - 2, Y = box.Height / 2 } });
            await TypeInCanvasAsync(page, "X");

            // Assert — typed where the press placed the caret
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft textX</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_focus_from_the_link_dialog_s_link_to_the_canvas_while_the_canvas_s_own_call_is_late(string runtime)
        {
            // Arrange — "text" selected, the link dialog opened on it with its address filled in, and the canvas's own call for the focus
            // held, as a slow connection carries it late
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text", page => InteropHold.InstallAsync(page, InteropHold.CanvasFocus));
            await using var _ = context;
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            for (var step = 0; step < 4; step++)
            {
                await PressWhenEnabledAsync(canvas, "Shift+ArrowLeft");
            }

            await WaitInPageAsync(page, "() => getSelection().toString() === 'text'", DescribeSelection, null, "The canvas's 'text' wasn't selected");
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });
            await dialog.GetByLabel("URL").FillAsync("https://example.com/docs");
            await page.EvaluateAsync(RecordFocusOutsideDialogs);

            // Act — Insert pressed, until an element outside the dialog holds the focus
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await WaitInPageAsync(page, "() => document.querySelector('dialog[open]') === null && document.activeElement !== document.body", DescribeFocus, null, "No element took the focus from the closed dialog");
            var focusedOutsideDialogs = await page.EvaluateAsync<string[]>("() => window.formaFocusedOutsideDialogs");

            // Assert — the canvas took the focus first, with the caret after the link, before its own call arrived
            Assert.Equal(["Rich Text Document"], focusedOutsideDialogs);
            await TypeInCanvasAsync(page, " more");
            await Assertions.Expect(canvas.Locator("p")).ToHaveTextAsync("Draft text more");
            await InteropHold.ReleaseAsync(page);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_keep_the_link_dialog_open_on_escape_while_the_canvas_puts_its_link_in(string runtime)
        {
            // Arrange — "text" selected, the link dialog opened on it with its address filled in, and the canvas's command putting the link in
            // held, as a slow connection carries it late
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text", page => InteropHold.InstallAsync(page, InteropHold.CanvasLink));
            await using var _ = context;
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            for (var step = 0; step < 4; step++)
            {
                await PressWhenEnabledAsync(canvas, "Shift+ArrowLeft");
            }

            await WaitInPageAsync(page, "() => getSelection().toString() === 'text'", DescribeSelection, null, "The canvas's 'text' wasn't selected");
            await GetCommand(page, "Insert Link").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Insert Link" });
            await dialog.GetByLabel("URL").FillAsync("https://example.com/docs");

            // Act — Insert pressed and taken, Escape pressed while the canvas's command is held, then the command let through
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await SettleAsync(page);
            await page.Keyboard.PressAsync("Escape");
            await SettleAsync(page);
            var isOpenAfterEscape = await page.EvaluateAsync<bool>("() => document.querySelector('dialog[open]') !== null");
            await InteropHold.ReleaseAsync(page);
            await WaitInPageAsync(page, "() => document.querySelector('dialog[open]') === null && document.activeElement !== document.body", DescribeFocus, null, "No element took the focus from the closed dialog");

            // Assert — the dialog stayed open through Escape, and closed onto the canvas once the link went in, the caret after it
            Assert.True(isOpenAfterEscape);
            await Assertions.Expect(canvas.Locator("a")).ToHaveAttributeAsync("href", "https://example.com/docs");
            await TypeInCanvasAsync(page, " more");
            await Assertions.Expect(canvas.Locator("p")).ToHaveTextAsync("Draft text more");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_focus_back_to_what_opened_a_plugin_s_dialog_once_it_is_cancelled(string runtime)
        {
            // Arrange — the plugin's dialog opened from its command by the keyboard, as a press focuses a button in some engines and not in
            // WebKit, so the command holds the focus the dialog hands back
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-text");
            await using var _ = context;
            await PlaceCanvasCaretAsync(page, canvas);
            await GetCommand(page, "Plugin Commands", "check").ClickAsync();
            await FocusWhenEnabledAsync(GetCommand(page, "Add Words", "check"));
            await page.Keyboard.PressAsync("Enter");
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Words" });
            await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }).FillAsync("words");

            // Act
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();

            // Assert — nothing went in, and the focus is back on the command that opened the dialog
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await Assertions.Expect(GetCommand(page, "Add Words", "check")).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
        }

        // The textarea's caret placed after "Draft" of "Draft text".
        private static async Task<ILocator> PlacePlainCaretAsync(IPage page)
        {
            var editor = page.Locator("#plain textarea");
            await WaitForInteractionAsync(page, "#plain textarea", "edits");
            await FocusWhenEnabledAsync(editor);
            await PressWhenEnabledAsync(editor, "End");
            for (var step = 0; step < 5; step++)
            {
                await PressWhenEnabledAsync(editor, "ArrowLeft");
            }

            await WaitInPageAsync(page, "() => { const textarea = document.querySelector('#plain textarea'); return textarea.selectionStart === 5 && textarea.selectionEnd === 5; }", DescribePlainSelection, null, "The textarea's caret didn't come after 'Draft'");

            return editor;
        }

        // Types where the focus is once the textarea holds it, as a writer typing on does.
        private static async Task TypeInPlainTextAsync(IPage page, string text)
        {
            await WaitInPageAsync(page, "() => document.querySelector('#plain textarea') === document.activeElement", DescribeFocus, null, "The textarea didn't take the focus");
            await page.Keyboard.TypeAsync(text);
        }

        // Waits until the textarea holds the focus with its selection from start to end, as a restore leaves it, since the restore lands
        // after the render that shows its text.
        private static Task WaitForPlainSelectionAsync(IPage page, int start, int end)
            => WaitInPageAsync(page, "range => { const textarea = document.querySelector('#plain textarea'); return textarea === document.activeElement && textarea.selectionStart === range.start && textarea.selectionEnd === range.end; }", DescribePlainSelection, new { start, end }, $"The textarea didn't take the focus with its selection from {start} to {end}");

        // Where the textarea's selection stands, and what it holds.
        private const string DescribePlainSelection = "() => { const textarea = document.querySelector('#plain textarea'); return `${textarea.selectionStart} to ${textarea.selectionEnd} of ${textarea.value}`; }";

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_where_a_drop_an_undo_undid_landed(string runtime)
        {
            // Arrange — the caret after "Draft", then "Z" dragged from outside the textarea and dropped at the start of its text
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            await AddDragSourceAsync(page);
            var editor = await PlacePlainCaretAsync(page);
            await page.Locator("#drag-source").DragToAsync(editor, new() { TargetPosition = new() { X = 4, Y = 8 } });
            await Assertions.Expect(editor).ToHaveValueAsync("ZDraft text");

            // Act
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text");

            // Assert — the caret where the drop landed, rather than where it stood as the drop began
            await WaitForPlainSelectionAsync(page, 0, 0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_over_the_text_a_drag_within_it_moved_once_an_undo_undid_the_move(string runtime)
        {
            // Arrange — "raf" of "Draft text" selected, then dragged past the end of its line
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var editor = await PlacePlainCaretAsync(page);
            await PressWhenEnabledAsync(editor, "ArrowLeft");
            for (var step = 0; step < 3; step++)
            {
                await PressWhenEnabledAsync(editor, "Shift+ArrowLeft");
            }

            await DragWithinAsync(page, "() => { const textarea = document.querySelector('#plain textarea'); const style = getComputedStyle(textarea); const box = textarea.getBoundingClientRect(); const measure = document.createElement('span'); measure.style.cssText = 'position: absolute; visibility: hidden; white-space: pre'; for (const property of ['fontStyle', 'fontWeight', 'fontSize', 'fontFamily', 'letterSpacing']) { measure.style[property] = style[property]; } document.body.append(measure); const widthOf = text => { measure.textContent = text; return measure.getBoundingClientRect().width; }; const left = box.left + parseFloat(style.borderLeftWidth) + parseFloat(style.paddingLeft); const lineHeight = parseFloat(style.lineHeight) || parseFloat(style.fontSize) * 1.2; const y = box.top + parseFloat(style.borderTopWidth) + parseFloat(style.paddingTop) + lineHeight / 2; const points = [left + widthOf('Dr') + widthOf('a') / 2, y, left + widthOf(textarea.value) + 12, y]; measure.remove(); return points; }");
            await Assertions.Expect(editor).ToHaveValueAsync("Dt textraf");

            // Act
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text");

            // Assert — the text the drag moved selected again, where the drag began
            await WaitForPlainSelectionAsync(page, 1, 4);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_after_a_dialog_s_text_so_typing_goes_on_after_it(string runtime)
        {
            // Arrange — the caret after "Draft"
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = await PlacePlainCaretAsync(page);
            await GetCommand(page, "Plugin Commands", "plain").ClickAsync();

            // Act — words written through the dialog, then typed on at once
            await AddWordsAsync(page, "plain", " new");
            await TypeInPlainTextAsync(page, "er");

            // Assert
            await Assertions.Expect(editor).ToHaveValueAsync("Draft newer text");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_with_its_caret_after_a_dialog_s_text_already_there(string runtime)
        {
            // Arrange — the caret after "Draft", the dialog's words typed into its field, and the textarea's text and selection noted as the
            // step that next gives it the focus ends, before a key can reach it; WebKit answers the selection it held before during the focus
            // event itself
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = await PlacePlainCaretAsync(page);
            await GetCommand(page, "Plugin Commands", "plain").ClickAsync();
            await GetCommand(page, "Add Words", "plain").ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog, new() { Name = "Words" });
            await dialog.GetByRole(AriaRole.Textbox, new() { Name = "Words" }).FillAsync(" new");
            await page.EvaluateAsync($$"""
                () => {
                    const textarea = document.querySelector('#plain textarea');
                    const describe = {{DescribePlainSelection}};
                    window.formaPlainSelectionOnFocus = null;
                    textarea.addEventListener('focus', () => queueMicrotask(() => window.formaPlainSelectionOnFocus ??= describe()));
                }
                """);

            // Act — the page settled, so the dialog has opened whole, then the words inserted while the circuit's acknowledgements of the
            // renders after them are held, as a slow connection carries them late, so what the editor does once it has rendered waits until
            // the textarea takes the focus; then typed on at once
            await SettleAsync(page);
            await InteropHold.HoldRenderAcknowledgementsAsync(page);
            await dialog.GetByRole(AriaRole.Button, new() { Name = "Insert", Exact = true }).ClickAsync();
            await WaitInPageAsync(page, "() => window.formaPlainSelectionOnFocus !== null", DescribeFocus, null, "The textarea didn't take the focus");
            var selectionOnFocus = await page.EvaluateAsync<string>("() => window.formaPlainSelectionOnFocus");
            var heldAcknowledgements = await InteropHold.CountHeldRenderAcknowledgementsAsync(page);
            var hasCircuit = (await page.Locator("#runtime").TextContentAsync())?.StartsWith("Server", StringComparison.Ordinal) == true;
            await InteropHold.ReleaseAsync(page);
            await TypeInPlainTextAsync(page, "er");

            // Assert — a circuit's renders went unacknowledged until the focus arrived, and the textarea held the words and the caret after
            // them as it arrived, so what was typed at once follows them
            Assert.True(!hasCircuit || heldAcknowledgements > 0, $"The circuit acknowledged every render before the focus arrived; the hold held {heldAcknowledgements}.");
            Assert.Equal("9 to 9 of Draft new text", selectionOnFocus);
            await Assertions.Expect(dialog).ToHaveCountAsync(0);
            await Assertions.Expect(editor).ToHaveValueAsync("Draft newer text");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_at_the_selection_the_toolbar_s_undo_restores(string runtime)
        {
            // Arrange — words written through the dialog after "Draft"
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = await PlacePlainCaretAsync(page);
            await GetCommand(page, "Plugin Commands", "plain").ClickAsync();
            await AddWordsAsync(page, "plain", " new");

            // Act — the toolbar's undo pressed, then typed on at once
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text");
            await WaitForPlainSelectionAsync(page, 5, 5);
            await TypeInPlainTextAsync(page, "X");

            // Assert — typed where the caret stood before the words went in
            await Assertions.Expect(editor).ToHaveValueAsync("DraftX text");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_at_the_selection_the_toolbar_s_redo_restores(string runtime)
        {
            // Arrange — words written through the dialog after "Draft", then undone
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = await PlacePlainCaretAsync(page);
            await GetCommand(page, "Plugin Commands", "plain").ClickAsync();
            await AddWordsAsync(page, "plain", " new");
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text");
            await WaitForPlainSelectionAsync(page, 5, 5);

            // Act — the toolbar's redo pressed, then typed on at once
            await GetCommand(page, "Redo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft new text");
            await WaitForPlainSelectionAsync(page, 9, 9);
            await TypeInPlainTextAsync(page, "X");

            // Assert — typed where the words left the caret
            await Assertions.Expect(editor).ToHaveValueAsync("Draft newX text");
        }

        // "Y" typed after "Draft" and committed, then "Z" typed at the start of the text and committed, as a writer typing on elsewhere does.
        private static async Task<ILocator> TypeElsewhereInPlainTextAsync(IPage page)
        {
            var editor = await PlacePlainCaretAsync(page);
            await page.Keyboard.TypeAsync("Y");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("DraftY text");
            await PressWhenEnabledAsync(editor, "Home");
            await WaitInPageAsync(page, "() => { const textarea = document.querySelector('#plain textarea'); return textarea.selectionStart === 0 && textarea.selectionEnd === 0; }", DescribePlainSelection, null, "The textarea's caret didn't come to the start of its text");
            await page.Keyboard.TypeAsync("Z");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("ZDraftY text");

            return editor;
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_where_the_typing_an_undo_undid_began_once_the_writer_typed_elsewhere(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = await TypeElsewhereInPlainTextAsync(page);

            // Act — the toolbar's undo pressed from the keyboard, so the focus leaves the textarea and comes back with the caret, then typed
            // on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Undo", "plain"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(editor).ToHaveValueAsync("DraftY text");
            await TypeInPlainTextAsync(page, "X");

            // Assert — typed where the undone "Z" was, rather than where "Y" left the caret
            await Assertions.Expect(editor).ToHaveValueAsync("XDraftY text");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_give_the_plain_text_the_focus_where_the_typing_a_redo_redid_ended_once_the_writer_typed_elsewhere(string runtime)
        {
            // Arrange — the typing elsewhere undone through the toolbar from the keyboard, so the undo's last step is the textarea taking the
            // focus back, which the next step can wait for, where a shortcut would leave the focus in the textarea to be taken again unseen
            var (context, page) = await OpenAsync(host, runtime, "composer-text");
            await using var _ = context;
            var editor = await TypeElsewhereInPlainTextAsync(page);
            await FocusWhenEnabledAsync(GetCommand(page, "Undo", "plain"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(editor).ToHaveValueAsync("DraftY text");
            await WaitForPlainSelectionAsync(page, 0, 0);

            // Act — the toolbar's redo pressed from the keyboard, so the focus leaves the textarea, then typed on at once
            await FocusWhenEnabledAsync(GetCommand(page, "Redo", "plain"));
            await page.Keyboard.PressAsync("Enter");
            await Assertions.Expect(editor).ToHaveValueAsync("ZDraftY text");
            await TypeInPlainTextAsync(page, "X");

            // Assert — typed where the redone "Z" left the caret
            await Assertions.Expect(editor).ToHaveValueAsync("ZXDraftY text");
        }
    }

    public sealed class ComposerSuggestions(BrowserHost host)
    {
        // How far the list's start edge stands from the start edge of the last trigger in the composer's canvas: from its left edge in
        // left-to-right text, from its right edge in right-to-left text.
        private const string ReadStartOffset = """
            composer => {
                const canvas = document.querySelector(`#${composer} .forma-composer-rich-text-canvas`);
                const walker = document.createTreeWalker(canvas, NodeFilter.SHOW_TEXT);
                let trigger = null;

                for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
                    const offset = node.data.lastIndexOf('@');

                    if (offset >= 0) {
                        trigger = [node, offset];
                    }
                }

                const range = document.createRange();
                range.setStart(trigger[0], trigger[1]);
                range.setEnd(trigger[0], trigger[1] + 1);
                const box = range.getBoundingClientRect();
                const list = document.querySelector(`#${composer} .forma-suggestion-list`).getBoundingClientRect();

                return getComputedStyle(canvas).direction === 'rtl' ? list.right - box.right : list.left - box.left;
            }
            """;

        // Where the list stands from the last trigger in the composer's canvas: how far its left edge stands from the trigger's, how far its
        // top stands from the trigger's bottom, the trigger's height, and how far the trigger's top stands below its block's top.
        private const string ReadPlacement = """
            composer => {
                const canvas = document.querySelector(`#${composer} .forma-composer-rich-text-canvas`);
                const walker = document.createTreeWalker(canvas, NodeFilter.SHOW_TEXT);
                let trigger = null;

                for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
                    const offset = node.data.lastIndexOf('@');

                    if (offset >= 0) {
                        trigger = [node, offset];
                    }
                }

                const range = document.createRange();
                range.setStart(trigger[0], trigger[1]);
                range.setEnd(trigger[0], trigger[1] + 1);
                const box = range.getBoundingClientRect();
                const block = trigger[0].parentElement.closest('p').getBoundingClientRect();
                const list = document.querySelector(`#${composer} .forma-suggestion-list`).getBoundingClientRect();

                return [list.left - box.left, list.top - box.bottom, box.height, box.top - block.top];
            }
            """;

        // A text wider than the check's canvas, which wraps before what follows it.
        private const string WideText = "The quarterly figures are ready for review, with the regional breakdowns, the forecast for the coming year, "
            + "the notes from every team that contributed to them, and the questions still open for the planning meeting next week";

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_its_list_in_each_editor_as_a_trigger_is_typed_and_narrow_it_as_the_search_text_grows(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var canvas = GetEditable(page, "check");

            // Act
            await TypeAtEndAsync(page, "check", " @a");
            await RunSearchAsync(page, "check");

            // Assert — the members whose name or handle starts with the text, the list the canvas controls and names while no option
            // is active
            await Assertions.Expect(GetLabels(page, "check")).ToHaveTextAsync(["Ana Levi", "Ana Cohen", "Adam Berg"]);
            var listboxId = (await GetListbox(page, "check").GetAttributeAsync("id"))!;
            await Assertions.Expect(canvas).ToHaveAttributeAsync("aria-controls", listboxId);
            await Assertions.Expect(canvas).ToHaveAttributeAsync("aria-activedescendant", listboxId);

            // Act
            await canvas.PressSequentiallyAsync("n");
            await RunSearchAsync(page, "check");

            // Assert
            await Assertions.Expect(GetLabels(page, "check")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);

            // Act — the plain text editor
            await TypeAtEndAsync(page, "plain", " @ad");
            await RunSearchAsync(page, "plain");

            // Assert
            await Assertions.Expect(GetLabels(page, "plain")).ToHaveTextAsync(["Adam Berg"]);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_commit_the_canvas_s_typing_before_an_acceptance_and_undo_and_redo_each_to_the_caret_on_its_side(string runtime)
        {
            // Arrange — the canvas's pause before it commits held, so its typing stands uncommitted as the suggestion is accepted
            var (context, page) = await OpenSuggestionsAsync(host, runtime, "RichTextEditor");
            await using var _ = context;
            var canvas = GetEditable(page, "check");
            await TypeAtEndAsync(page, "check", " Hi @an");
            await WaitForListAsync(page, "check");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");

            // Act
            await PressWhenEnabledAsync(canvas, "ArrowDown");
            await PressWhenEnabledAsync(canvas, "Enter");

            // Assert — the stretch replaced, the caret after the text written, and the list closed
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text Hi @ana.levi</p>");
            await Assertions.Expect(GetList(page, "check")).ToBeHiddenAsync();
            await WaitForCanvasSelectionAsync(page, "Draft text Hi @ana.levi", 23);

            // Act and assert — the acceptance undone alone, then the typing, then both redone
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text Hi @an</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text Hi @an", 17);
            await GetCommand(page, "Undo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text", 10);
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text Hi @an</p>");
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text Hi @ana.levi</p>");
            await WaitForCanvasSelectionAsync(page, "Draft text Hi @ana.levi", 23);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_commit_the_plain_text_typed_before_an_acceptance_and_undo_and_redo_each_to_the_caret_on_its_side(string runtime)
        {
            // Arrange — the plain text composer takes its text as its edit commits, so its typing stands uncommitted as the suggestion is
            // accepted
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var editor = GetEditable(page, "plain");
            await TypeAtEndAsync(page, "plain", " Hi @an");
            await RunSearchAsync(page, "plain");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Draft text");

            // Act
            await PressWhenEnabledAsync(editor, "ArrowDown");
            await PressWhenEnabledAsync(editor, "Enter");

            // Assert
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Draft text Hi @ana.levi");
            await Assertions.Expect(GetList(page, "plain")).ToBeHiddenAsync();
            await WaitForPlainSelectionAsync(page, 23);

            // Act and assert — the acceptance undone alone, then the typing, then both redone
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text Hi @an");
            await WaitForPlainSelectionAsync(page, 17);
            await GetCommand(page, "Undo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text");
            await WaitForPlainSelectionAsync(page, 10);
            await GetCommand(page, "Redo", "plain").ClickAsync();
            await GetCommand(page, "Redo", "plain").ClickAsync();
            await Assertions.Expect(editor).ToHaveValueAsync("Draft text Hi @ana.levi");
            await Assertions.Expect(page.Locator("#plain-result")).ToHaveTextAsync("Draft text Hi @ana.levi");
            await WaitForPlainSelectionAsync(page, 23);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_an_option_clicked_and_keep_the_focus_in_its_canvas(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            await TypeAtEndAsync(page, "check", " @an");
            await RunSearchAsync(page, "check");

            // Act
            await GetOptions(page, "check").Nth(1).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.cohen</p>");
            await Assertions.Expect(GetList(page, "check")).ToBeHiddenAsync();
            await WaitForCanvasSelectionAsync(page, "Draft text @ana.cohen", 21);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_its_canvas_s_list_on_escape_and_as_the_caret_leaves_the_stretch(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var canvas = GetEditable(page, "check");
            await TypeAtEndAsync(page, "check", " @an");
            await RunSearchAsync(page, "check");

            // Act
            await PressWhenEnabledAsync(canvas, "Escape");
            await canvas.PressSequentiallyAsync("a");

            // Assert — the list closed, saying nothing more of what it held, and the stretch typed on in searches nothing
            await Assertions.Expect(GetList(page, "check")).ToBeHiddenAsync();
            await Assertions.Expect(GetStatus(page, "check")).ToHaveTextAsync(string.Empty);
            Assert.Equal(0, await RunHeldSearchesAsync(page));

            // Act
            await canvas.PressSequentiallyAsync(" @ad");
            await RunSearchAsync(page, "check");
            await PressWhenEnabledAsync(canvas, "ArrowLeft");

            // Assert — the caret moved alone, which closes the list, writing nothing
            await Assertions.Expect(GetList(page, "check")).ToBeHiddenAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana @ad</p>");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_list_each_plugin_s_suggestions_under_its_group_in_the_order_the_plugins_are_registered(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;

            // Act — every suggestion, under the trigger alone, in the canvas
            await TypeAtEndAsync(page, "check", " @");
            await RunSearchAsync(page, "check");

            // Assert — the tags' plugin, registered under the rich text editor, before the members', registered at the root after it
            await Assertions.Expect(GetListbox(page, "check").Locator("[role=group] > .forma-suggestion-heading")).ToHaveTextAsync(["Dynamic Tags", "Members"]);

            // Act — in the plain text editor
            await PressWhenEnabledAsync(GetEditable(page, "check"), "Escape");
            await TypeAtEndAsync(page, "plain", " @");
            await RunSearchAsync(page, "plain");

            // Assert — the members alone, since the tags' plugin is registered under the rich text editor
            await Assertions.Expect(GetListbox(page, "plain").Locator("[role=group] > .forma-suggestion-heading")).ToHaveTextAsync(["Members"]);
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hang_its_canvas_s_list_from_the_trigger_s_start_edge_in_either_direction(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            await WaitForCanvasAsync(page, "#rtl");

            // Act
            await TypeAtEndAsync(page, "check", " @");
            await RunSearchAsync(page, "check");
            var leftToRight = await page.EvaluateAsync<double>(ReadStartOffset, "check");
            await PressWhenEnabledAsync(GetEditable(page, "check"), "Escape");
            await TypeAtEndAsync(page, "rtl", " @");
            await RunSearchAsync(page, "rtl");
            var rightToLeft = await page.EvaluateAsync<double>(ReadStartOffset, "rtl");

            // Assert
            Assert.True(Math.Abs(leftToRight) <= 2, $"The list stands {leftToRight}px from the left edge of a trigger in left-to-right text.");
            Assert.True(Math.Abs(rightToLeft) <= 2, $"The list stands {rightToLeft}px from the right edge of a trigger in right-to-left text.");
        }

        [Theory]
        [MemberData(nameof(ComponentChecks.EngineRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hang_its_canvas_s_list_below_a_trigger_that_starts_a_block_or_follows_a_wrapped_line(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var canvas = GetEditable(page, "check");

            // Act — a trigger at the start of a new paragraph
            await TypeAtEndAsync(page, "check", string.Empty);
            await PressWhenEnabledAsync(canvas, "Enter");
            await canvas.PressSequentiallyAsync("@");
            await RunSearchAsync(page, "check");
            var atBlockStart = await page.EvaluateAsync<double[]>(ReadPlacement, "check");
            await PressWhenEnabledAsync(canvas, "Escape");

            // Act — a trigger after a text wider than the canvas, which wraps before it
            await page.Keyboard.InsertTextAsync($" {WideText}");
            await canvas.PressSequentiallyAsync(" @");
            await RunSearchAsync(page, "check");
            var afterWrap = await page.EvaluateAsync<double[]>(ReadPlacement, "check");

            // Assert — the list's start edge at the trigger's, its top at the trigger's line's bottom
            Assert.True(Math.Abs(atBlockStart[0]) <= 2, $"The list stands {atBlockStart[0]}px from the left edge of a trigger that starts a block.");
            Assert.True(Math.Abs(atBlockStart[1]) < atBlockStart[2] / 2, $"The list stands {atBlockStart[1]}px from the bottom of a trigger that starts a block, of {atBlockStart[2]}px.");
            Assert.True(afterWrap[3] >= afterWrap[2], $"The text didn't wrap before its trigger: the trigger stands {afterWrap[3]}px below its block's top.");
            Assert.True(Math.Abs(afterWrap[0]) <= 2, $"The list stands {afterWrap[0]}px from the left edge of a trigger on a wrapped line.");
            Assert.True(Math.Abs(afterWrap[1]) < afterWrap[2] / 2, $"The list stands {afterWrap[1]}px from the bottom of a trigger on a wrapped line, of {afterWrap[2]}px.");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_write_a_suggestion_typed_at_the_start_of_a_block_over_the_stretch_alone(string runtime)
        {
            // Arrange — a trigger typed at the start of a new paragraph
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var canvas = GetEditable(page, "check");
            await TypeAtEndAsync(page, "check", string.Empty);
            await PressWhenEnabledAsync(canvas, "Enter");
            await canvas.PressSequentiallyAsync("@an");
            await RunSearchAsync(page, "check");

            // Act
            await PressWhenEnabledAsync(canvas, "ArrowDown");
            await PressWhenEnabledAsync(canvas, "Enter");

            // Assert — the paragraph before it kept whole, and the suggestion in a paragraph of its own
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text</p><p>@ana.levi</p>");
            await WaitForCanvasSelectionAsync(page, "@ana.levi", 9);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_close_its_canvas_s_list_as_tab_moves_on_or_the_canvas_loses_the_focus(string runtime)
        {
            // Arrange
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var canvas = GetEditable(page, "check");
            await TypeAtEndAsync(page, "check", " @an");
            await RunSearchAsync(page, "check");

            // Act
            await PressWhenEnabledAsync(canvas, "Tab");

            // Assert — the focus gone on from the canvas, writing nothing
            await Assertions.Expect(GetList(page, "check")).ToBeHiddenAsync();
            await Assertions.Expect(GetStatus(page, "check")).ToHaveTextAsync(string.Empty);
            await Assertions.Expect(canvas).Not.ToBeFocusedAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @an</p>");

            // Act — a stretch typed anew, then a press outside the composer
            await TypeAtEndAsync(page, "check", " @ad");
            await RunSearchAsync(page, "check");
            await page.Locator("#result").ClickAsync();

            // Assert
            await Assertions.Expect(GetList(page, "check")).ToBeHiddenAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @an @ad</p>");
        }

        [Theory]
        [InlineData("server")]
        public async Task Should_search_the_text_an_input_method_commits_in_its_canvas_and_nothing_while_it_composes(string runtime)
        {
            // Arrange — every suggestion listed, and a composition under way after the trigger
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            await TypeAtEndAsync(page, "check", " @");
            await RunSearchAsync(page, "check");
            var session = await page.Context.NewCDPSessionAsync(page);
            await session.SendAsync("Input.imeSetComposition", new Dictionary<string, object> { ["text"] = "あな", ["selectionStart"] = 2, ["selectionEnd"] = 2 });
            await Assertions.Expect(GetEditable(page, "check")).ToHaveTextAsync("Draft text @あな");
            Assert.Equal(0, await RunHeldSearchesAsync(page));

            // Act
            await session.SendAsync("Input.insertText", new Dictionary<string, object> { ["text"] = "あな" });
            await RunSearchAsync(page, "check");

            // Assert
            await Assertions.Expect(GetLabels(page, "check")).ToHaveTextAsync(["あなた"]);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_open_no_list_in_a_read_only_composer_s_canvas(string runtime)
        {
            // Arrange — the same input typed in a canvas that takes edits, which searches once the pause passes
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            await WaitForCanvasAsync(page, "#locked");
            await TypeAtEndAsync(page, "check", " @an");
            Assert.Equal(1, await RunHeldSearchesAsync(page));

            // Act — the input a script writes in the read-only canvas, its caret after the stretch
            await WriteCanvasInputAsync(page, "locked", " @an");

            // Assert
            Assert.Equal(0, await RunHeldSearchesAsync(page));
            await Assertions.Expect(GetList(page, "locked")).ToBeHiddenAsync();
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_its_plugin_a_host_s_syntax_as_typed_in_each_editor_and_write_the_text_the_plugin_gives(string runtime)
        {
            // Arrange — a plugin that reads a search text after `@@` as a handle, and one after `@member:` as a member's
            var (context, page) = await OpenSuggestionsAsync(host, runtime);
            await using var _ = context;
            var canvas = GetEditable(page, "host");
            await TypeAtEndAsync(page, "host", " @@an");
            await RunSearchAsync(page, "host");
            await Assertions.Expect(GetLabels(page, "host")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await PressWhenEnabledAsync(canvas, "ArrowDown");
            await PressWhenEnabledAsync(canvas, "Enter");
            await Assertions.Expect(page.Locator("#host-result")).ToHaveTextAsync("<p>Draft text @@ana.levi</p>");

            // Act
            await canvas.PressSequentiallyAsync(" @member:an");
            await RunSearchAsync(page, "host");
            await Assertions.Expect(GetLabels(page, "host")).ToHaveTextAsync(["Ana Levi", "Ana Cohen"]);
            await PressWhenEnabledAsync(canvas, "ArrowDown");
            await PressWhenEnabledAsync(canvas, "ArrowDown");
            await PressWhenEnabledAsync(canvas, "Enter");

            // Assert — each stretch written in the syntax it was typed in
            await Assertions.Expect(page.Locator("#host-result")).ToHaveTextAsync("<p>Draft text @@ana.levi @member:ana.cohen</p>");

            // Act — the plain text editor
            var editor = GetEditable(page, "host-plain");
            await TypeAtEndAsync(page, "host-plain", " @@ad");
            await RunSearchAsync(page, "host-plain");
            await Assertions.Expect(GetLabels(page, "host-plain")).ToHaveTextAsync(["Adam Berg"]);
            await PressWhenEnabledAsync(editor, "ArrowDown");
            await PressWhenEnabledAsync(editor, "Enter");
            await editor.PressSequentiallyAsync(" @member:ad");
            await RunSearchAsync(page, "host-plain");
            await Assertions.Expect(GetLabels(page, "host-plain")).ToHaveTextAsync(["Adam Berg"]);
            await PressWhenEnabledAsync(editor, "ArrowDown");
            await PressWhenEnabledAsync(editor, "Enter");

            // Assert
            await Assertions.Expect(page.Locator("#host-plain-result")).ToHaveTextAsync("Draft text @@adam.berg @member:adam.berg");
        }

        // Opens the check page with the timers of the script named held, so each goes once the check runs it, once its canvas takes input.
        private static async Task<(IBrowserContext Context, IPage Page)> OpenSuggestionsAsync(BrowserHost host, string runtime, string held = "TextSuggestions")
        {
            var (context, page, _) = await OpenComposerAsync(host, runtime, "composer-suggestions", page => TimerHold.InstallAsync(page, held));

            return (context, page);
        }

        // Types the text at the end of the text of the composer of that id, once its suggestions listen.
        private static async Task TypeAtEndAsync(IPage page, string composer, string text)
        {
            var editable = GetEditable(page, composer);
            await WaitForInteractionAsync(page, EditableSelector(composer), "suggestions");
            await FocusWhenEnabledAsync(editable);
            await PressWhenEnabledAsync(editable, "End");
            await editable.PressSequentiallyAsync(text);
        }

        // Runs the pause the typing started, which sends the search, and waits until the list stands answered.
        private static async Task RunSearchAsync(IPage page, string composer)
        {
            await TimerHold.RunAsync(page);
            await WaitForListAsync(page, composer);
        }

        // Waits until the composer's list stands placed with its answer actionable.
        private static async Task WaitForListAsync(IPage page, string composer)
        {
            await Assertions.Expect(GetListbox(page, composer)).ToHaveAttributeAsync("aria-busy", "false");
            await Assertions.Expect(GetList(page, composer)).ToHaveAttributeAsync("data-forma-placed", string.Empty);
        }

        // Runs every pause the page holds, answering how many there were, each a search that was to go.
        private static Task<int> RunHeldSearchesAsync(IPage page)
            => page.EvaluateAsync<int>("() => globalThis.formaRunHeldTimers()");

        // Appends the text to the first paragraph of the canvas of the composer of that id, as a script writes it, with the caret after it.
        private static async Task WriteCanvasInputAsync(IPage page, string composer, string text)
            => await page.EvaluateAsync(
                """
                ([composer, text]) => {
                    const canvas = document.querySelector(`#${composer} .forma-composer-rich-text-canvas`);
                    const paragraph = canvas.querySelector('p');
                    paragraph.append(text);
                    paragraph.normalize();
                    const caret = document.createRange();
                    caret.setStart(paragraph.firstChild, paragraph.firstChild.data.length);
                    getSelection().removeAllRanges();
                    getSelection().addRange(caret);
                    canvas.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: text.at(-1) }));
                }
                """,
                new[] { composer, text });

        // Waits until the canvas holds the focus with its caret at that offset of that text, as an acceptance or a restore leaves it.
        private static Task WaitForCanvasSelectionAsync(IPage page, string text, int offset)
            => WaitInPageAsync(page, "range => { const selection = getSelection(); const anchor = selection.anchorNode; return document.querySelector('#check .forma-composer-rich-text-canvas') === document.activeElement && anchor?.nodeType === Node.TEXT_NODE && anchor.data === range.text && selection.isCollapsed && selection.anchorOffset === range.offset; }", DescribeSelection, new { text, offset }, $"The canvas didn't take the focus with its caret at {offset} of '{text}'");

        // Waits until the plain text composer's textarea holds the focus with its caret at that offset.
        private static Task WaitForPlainSelectionAsync(IPage page, int offset)
            => WaitInPageAsync(page, "offset => { const textarea = document.querySelector('#plain textarea'); return textarea === document.activeElement && textarea.selectionStart === offset && textarea.selectionEnd === offset; }", "() => { const textarea = document.querySelector('#plain textarea'); return `${textarea.selectionStart} to ${textarea.selectionEnd} of ${textarea.value}, the focus on ${document.activeElement?.outerHTML.slice(0, 80)}`; }", offset, $"The textarea didn't take the focus with its caret at {offset}");

        private static string EditableSelector(string composer)
            => $"#{composer} .forma-composer-rich-text-canvas, #{composer} textarea";

        // The canvas or the textarea of the composer of that id.
        private static ILocator GetEditable(IPage page, string composer)
            => page.Locator(EditableSelector(composer));

        private static ILocator GetList(IPage page, string composer)
            => page.Locator($"#{composer} .forma-suggestion-list");

        private static ILocator GetListbox(IPage page, string composer)
            => GetList(page, composer).Locator("[role=listbox]");

        private static ILocator GetOptions(IPage page, string composer)
            => GetListbox(page, composer).Locator("[role=option]");

        private static ILocator GetLabels(IPage page, string composer)
            => GetOptions(page, composer).Locator(".forma-suggestion-label");

        // The status that says what the composer's list holds.
        private static ILocator GetStatus(IPage page, string composer)
            => page.Locator($"#{composer} .forma-suggestion-status");
    }

    public sealed class ComposerLabels(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_a_label_its_plugin_gives_late_keeping_the_caret_where_the_writer_typed_on_meanwhile(string runtime)
        {
            // Arrange — the plugin's answers held, and a handle typed and committed, which the canvas asks the plugin to label
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await page.Locator("#hold").DispatchEventAsync("click");
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("held");
            await TypeAtEndAsync(page, canvas, " @ana.levi");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p>");

            // Act — typed on while the answer is held, then the answer given, the focus staying in the canvas
            await page.Keyboard.TypeAsync(" and");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi and</p>");
            await Assertions.Expect(GetLabels(canvas)).ToHaveCountAsync(0);
            await page.Locator("#release").DispatchEventAsync("click");
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);
            await page.Keyboard.TypeAsync("X");

            // Assert — typed where the caret stood as the label was drawn, the document keeping the handle
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi andX</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_a_label_its_plugin_gives_late_keeping_the_caret_at_the_start_of_the_paragraph_after_it(string runtime)
        {
            // Arrange — the plugin's answers held, a handle typed and committed, then a paragraph begun after it
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await page.Locator("#hold").DispatchEventAsync("click");
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("held");
            await TypeAtEndAsync(page, canvas, " @ana.levi");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p>");
            await PressWhenEnabledAsync(canvas, "Enter");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p><p><br /></p>");

            // Act — the answer given, the focus staying in the canvas, then typed on
            await page.Locator("#release").DispatchEventAsync("click");
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);
            await page.Keyboard.TypeAsync("X");

            // Assert — typed in the paragraph the caret stood in
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p><p>X</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_the_label_its_plugin_renames_keeping_the_caret_where_it_stood(string runtime)
        {
            // Arrange — a handle typed and labeled, the caret at the end of the text after it
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await TypeAtEndAsync(page, canvas, " @ana.levi is here");
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);

            // Act — the member renamed, the focus staying in the canvas, then typed on
            await page.Locator("#rename").DispatchEventAsync("click");
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi-Cohen"]);
            await page.Keyboard.TypeAsync("!");

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi is here!</p>");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_the_labels_of_the_text_an_undo_and_a_redo_restore(string runtime)
        {
            // Arrange — the canvas's pause held, so each typing commits once, as one state; a handle typed and labeled, then a word typed
            // at the start of the text
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels", page => TimerHold.InstallAsync(page, "RichTextEditor"));
            await using var _ = context;
            await WaitForInputRouteAsync(page, "#check .forma-composer-rich-text-canvas", "composer.undo");
            await TypeAtEndAsync(page, canvas, " @ana.levi");
            await TimerHold.RunAsync(page);
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);
            await PressWhenEnabledAsync(canvas, "Home");
            await page.Keyboard.TypeAsync("Hi ");
            await TimerHold.RunAsync(page);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Hi Draft text @ana.levi</p>");

            // Act
            await PressWhenEnabledAsync(canvas, "ControlOrMeta+Z");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p>");
            var labelsUndone = await GetLabels(canvas).AllTextContentsAsync();
            await GetCommand(page, "Redo").ClickAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Hi Draft text @ana.levi</p>");

            // Assert
            Assert.Equal(["Ana Levi"], labelsUndone);
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_step_over_a_labeled_text_and_delete_it_as_one_character(string runtime)
        {
            // Arrange — a handle typed and labeled, the caret stepped back to just after it
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await TypeAtEndAsync(page, canvas, " @ana.levi now");
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);
            for (var step = 0; step < " now".Length; step++)
            {
                await PressWhenEnabledAsync(canvas, "ArrowLeft");
            }

            // Act — one step back over the label and a letter typed before it, then one step on over it and one deletion back
            await PressWhenEnabledAsync(canvas, "ArrowLeft");
            await page.Keyboard.TypeAsync("X");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text X@ana.levi now</p>");
            await PressWhenEnabledAsync(canvas, "ArrowRight");
            await PressWhenEnabledAsync(canvas, "Backspace");

            // Assert — the label gone whole, the space before " now" kept as the engine keeps a space where two words meet
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync(new Regex("^<p>Draft text X( |&nbsp;)now</p>$"));
            await Assertions.Expect(GetLabels(canvas)).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_its_labels_in_the_preview_and_the_text_they_stand_for_in_the_source(string runtime)
        {
            // Arrange — a handle typed and labeled
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await TypeAtEndAsync(page, canvas, " @ana.levi");
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi"]);

            // Act
            await page.Locator("#check").GetByRole(AriaRole.Tab, new() { Name = "Preview", Exact = true }).ClickAsync();
            var previewLabels = page.Locator("#check .forma-composer-preview .forma-text-label");
            await Assertions.Expect(previewLabels).ToHaveTextAsync(["Ana Levi"]);
            await page.Locator("#check").GetByRole(AriaRole.Tab, new() { Name = "Source", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-composer-source-code")).ToContainTextAsync("@ana.levi");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_the_labels_of_a_document_whose_text_stands_in_no_block_in_the_preview(string runtime)
        {
            // Arrange — a document of one line of text, which stands in no paragraph
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await page.Locator("#loose").DispatchEventAsync("click");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("Hi @ana.levi");

            // Act
            await page.Locator("#check").GetByRole(AriaRole.Tab, new() { Name = "Preview", Exact = true }).ClickAsync();

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-composer-preview .forma-text-label")).ToHaveTextAsync(["Ana Levi"]);
            await Assertions.Expect(page.Locator("#check .forma-composer-preview-page")).ToHaveTextAsync("Hi Ana Levi");
        }

        [Theory]
        [InlineData("server")]
        public async Task Should_draw_no_label_in_the_paragraph_an_input_method_composes_in_until_it_commits(string runtime)
        {
            // Arrange — the plugin's answers held, a handle typed in two paragraphs, and a composition under way after the second
            var (context, page, canvas) = await OpenComposerAsync(host, runtime, "composer-labels");
            await using var _ = context;
            await page.Locator("#hold").DispatchEventAsync("click");
            await Assertions.Expect(page.Locator("#answers")).ToHaveTextAsync("held");
            await TypeAtEndAsync(page, canvas, " @ana.levi");
            await PressWhenEnabledAsync(canvas, "Enter");
            await page.Keyboard.TypeAsync("@ana.levi");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p><p>@ana.levi</p>");
            var session = await page.Context.NewCDPSessionAsync(page);
            await session.SendAsync("Input.imeSetComposition", new Dictionary<string, object> { ["text"] = "あな", ["selectionStart"] = 2, ["selectionEnd"] = 2 });
            await Assertions.Expect(canvas.Locator("p").Nth(1)).ToHaveTextAsync("@ana.leviあな");

            // Act — the answer given while the input method composes, then the composition committed
            await page.Locator("#release").DispatchEventAsync("click");
            await Assertions.Expect(canvas.Locator("p").Nth(0).Locator(".forma-text-label")).ToHaveTextAsync(["Ana Levi"]);
            var labelsWhileComposing = await canvas.Locator("p").Nth(1).Locator(".forma-text-label").CountAsync();
            await session.SendAsync("Input.insertText", new Dictionary<string, object> { ["text"] = "あな" });

            // Assert — the second paragraph labeled once the composition ended, its text whole
            Assert.Equal(0, labelsWhileComposing);
            await Assertions.Expect(GetLabels(canvas)).ToHaveTextAsync(["Ana Levi", "Ana Levi"]);
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("<p>Draft text @ana.levi</p><p>@ana.leviあな</p>");
        }

        // Types the text at the end of the canvas's text, once it holds the focus.
        private static async Task TypeAtEndAsync(IPage page, ILocator canvas, string text)
        {
            await canvas.ClickAsync();
            await PressWhenEnabledAsync(canvas, "End");
            await WaitInPageAsync(page, "() => document.querySelector('#check .forma-composer-rich-text-canvas') === document.activeElement", DescribeFocus, null, "The canvas didn't take the focus");
            await page.Keyboard.TypeAsync(text);
        }

        // The labels the canvas draws.
        private static ILocator GetLabels(ILocator canvas)
            => canvas.Locator(".forma-text-label");
    }

    // The page's composer, once its canvas answers input; a check that fails there ends, giving its runtime's turn to the next.
    private static async Task<(IBrowserContext Context, IPage Page, ILocator Canvas)> OpenComposerAsync(BrowserHost host, string runtime, string path = "composer", Func<IPage, Task>? prepare = null)
    {
        var (context, page) = await OpenAsync(host, runtime, path, prepare);
        var canvas = page.Locator("#check .forma-composer-rich-text-canvas");

        try
        {
            await WaitForCanvasAsync(page, "#check");
        }
        catch (Exception exception)
        {
            await CheckLifetime.EndAfterFailureAsync(() => context.DisposeAsync().AsTask(), exception);

            throw;
        }

        return (context, page, canvas);
    }

    // The text typed into the canvas, then all of it selected.
    private static async Task SelectTypedAsync(IPage page, ILocator canvas, string text)
    {
        await canvas.PressSequentiallyAsync(text);
        await PressWhenEnabledAsync(canvas, "ControlOrMeta+A");
        await WaitInPageAsync(page, "text => getSelection().toString() === text", DescribeSelection, text, $"The canvas's '{text}' wasn't all selected");
    }

    // What the page's selection holds and where it stands.
    private const string DescribeSelection = "() => { const selection = getSelection(); return `the selection ${selection.isCollapsed ? 'is collapsed' : `holds '${selection.toString()}'`} in ${selection.anchorNode?.parentElement?.outerHTML.slice(0, 120) ?? 'nothing'}`; }";

    // Whether the open dialog stands at the viewport's corner, as wide and as tall as the viewport.
    private const string OpenDialogFillsTheViewport = "() => { const box = document.querySelector('dialog.forma-dialog[open]')?.getBoundingClientRect(); return box !== undefined && Math.round(box.left) === 0 && Math.round(box.top) === 0 && Math.round(box.width) === innerWidth && Math.round(box.height) === innerHeight; }";

    // Where the open dialog stands, and how large it and the viewport are.
    private const string DescribeOpenDialog = "() => { const box = document.querySelector('dialog.forma-dialog[open]')?.getBoundingClientRect(); return box === undefined ? 'no dialog is open' : `the open dialog stands at ${box.left},${box.top}, ${box.width} by ${box.height}, in a viewport ${innerWidth} by ${innerHeight}`; }";

    // What the page copied.
    private const string DescribeCopies = "() => `the page copied ${JSON.stringify((window.formaCopied ?? []).map(text => text.slice(0, 120)))}`";


    // A command of the composer the page's element of that id holds in its toolbar.
    private static ILocator GetCommand(IPage page, string name, string composer = "check")
        => page.Locator($"#{composer} .forma-composer-toolbar").GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private static ILocator GetOption(IPage page, string name)
        => page.Locator("[role=menuitem], [role=menuitemradio], [role=menuitemcheckbox]").Filter(new() { HasText = name });
}
