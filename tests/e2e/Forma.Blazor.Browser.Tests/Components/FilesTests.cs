namespace Forma.Blazor.Browser.Tests.Components;

using System.Text.RegularExpressions;

using static Forma.Blazor.Browser.Tests.ComponentChecks;

/// <summary>The file components' interactions, in every runtime.</summary>
public sealed partial class FilesTests
{
    public sealed class FilePicker(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_hand_the_file_picked_to_the_host(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "file-picker");
            await using var _ = context;
            var input = page.Locator("#check input[type=file]");
            await WaitForFileInputAsync(page, "#check input[type=file]");

            // Act
            await input.SetInputFilesAsync(CreateTextFile());

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("notes.txt (5 bytes)");
            await Assertions.Expect(page.Locator("#check [role=alert] li")).ToHaveCountAsync(0);
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_mark_a_drag_over_it_and_hand_the_file_dropped_to_the_host(string runtime)
        {
            // Arrange — a file held over the drop zone once its script routes the drop
            var (context, page) = await OpenAsync(host, runtime, "file-picker");
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var zone = page.Locator("#check .forma-file-picker-drop-zone");
            await WaitForInputRouteAsync(page, "#check .forma-file-picker-drop-zone", "file-picker.drop");
            var transfer = await page.EvaluateHandleAsync("() => { const transfer = new DataTransfer(); transfer.items.add(new File(['Hello'], 'notes.txt', { type: 'text/plain' })); return transfer; }");
            await zone.DispatchEventAsync("dragenter", new { dataTransfer = transfer });
            await zone.DispatchEventAsync("dragover", new { dataTransfer = transfer });
            await Assertions.Expect(zone).ToContainClassAsync("forma-file-picker-dragging");

            // Act
            await zone.DispatchEventAsync("drop", new { dataTransfer = transfer });

            // Assert
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("notes.txt (5 bytes)");
            await Assertions.Expect(zone).Not.ToContainClassAsync("forma-file-picker-dragging");
        }

        [Theory]
        [MemberData(nameof(DroppableRuntimes), MemberType = typeof(FilesTests))]
        public async Task Should_take_a_file_browsed_and_one_dropped_once_the_connection_that_cut_its_input_s_set_up_short_is_back(string runtime)
        {
            // Arrange — the input's set-up lost on its way as the connection drops
            var (context, page, server) = await OpenCuttingSetUpShortAsync(host, runtime, "file-picker");
            await using var _ = context;
            var input = page.Locator("#check input[type=file]");
            await input.EvaluateAsync("input => { input.formaLost = true; }");

            // Act
            await DropAndReconnectAsync(page, server);

            // Assert — an input in the lost one's place, which Blazor sets up, taking a file browsed
            await WaitForFileInputAsync(page, "#check input[type=file]");
            Assert.False(await input.EvaluateAsync<bool>("input => input.formaLost === true"));
            await input.SetInputFilesAsync(CreateTextFile());
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("notes.txt (5 bytes)");

            // Act — the connection dropped again once the input was set up
            await input.EvaluateAsync("input => { input.formaSetUp = true; }");
            await DropAndReconnectAsync(page, server);

            // Assert — the same input, taking a file dropped on its zone
            await WaitForInputRouteAsync(page, "#check .forma-file-picker-drop-zone", "file-picker.drop");
            await DropFileAsync(page.Locator("#check .forma-file-picker-drop-zone"), "later.txt", "Later");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("later.txt (5 bytes)");
            Assert.True(await input.EvaluateAsync<bool>("input => input.formaSetUp === true"));
            await Assertions.Expect(page.Locator("#check input[type=file]")).ToHaveCountAsync(1);
        }

        [Theory]
        [MemberData(nameof(DroppableRuntimes), MemberType = typeof(FilesTests))]
        public async Task Should_hand_the_focus_its_input_held_to_the_input_made_anew_once_the_connection_is_back(string runtime)
        {
            // Arrange — the input holding the focus while its set-up is lost
            var (context, page, server) = await OpenCuttingSetUpShortAsync(host, runtime, "file-picker");
            await using var _ = context;
            var input = page.Locator("#check input[type=file]");
            await FocusWhenEnabledAsync(input);
            await input.EvaluateAsync("input => { input.formaLost = true; }");

            // Act
            await DropAndReconnectAsync(page, server);

            // Assert
            await WaitForFileInputAsync(page, "#check input[type=file]");
            Assert.False(await input.EvaluateAsync<bool>("input => input.formaLost === true"));
            await ExpectFocusedAsync(page, input);
        }
    }

    public sealed class FileUploader(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_store_the_file_picked_and_report_it_stored(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "file-uploader");
            await using var _ = context;
            var input = page.Locator("#picker input[type=file]");
            await WaitForFileInputAsync(page, "#picker input[type=file]");

            // Act
            await input.SetInputFilesAsync(CreateTextFile());

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-file-uploader-state")).ToHaveTextAsync("Stored");
            await Assertions.Expect(page.GetByRole(AriaRole.Progressbar, new() { Name = "notes.txt", Exact = true })).ToHaveAttributeAsync("value", "100");
            await Assertions.Expect(page.Locator("#check [role=status]")).ToHaveTextAsync("Stored 1 of 1.");
            await Assertions.Expect(page.Locator("#check")).ToHaveAttributeAsync("aria-busy", "false");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("notes.txt (5 bytes)");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_say_why_the_store_refused_the_file_picked(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "file-uploader");
            await using var _ = context;
            var input = page.Locator("#refusing-picker input[type=file]");
            await WaitForFileInputAsync(page, "#refusing-picker input[type=file]");

            // Act
            await input.SetInputFilesAsync(CreateTextFile());

            // Assert
            await Assertions.Expect(page.Locator("#refusing .forma-file-uploader-state")).ToHaveTextAsync("Refused");
            await Assertions.Expect(page.Locator("#refusing .forma-file-uploader-reason")).ToHaveTextAsync("\"notes.txt\" is larger than 4 B.");
            await Assertions.Expect(page.Locator("#refusing [role=status]")).ToHaveTextAsync("Stored 0 of 1.");
            await Assertions.Expect(page.Locator("#refusal")).ToHaveTextAsync("\"notes.txt\" is larger than 4 B.");
        }
    }

    public sealed class FileViewer(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_show_the_document_given_and_step_to_the_next_one(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "file-viewer");
            await using var _ = context;
            var document = page.Locator("#check .forma-file-viewer-html");
            var next = page.GetByRole(AriaRole.Button, new() { Name = "Next", Exact = true });
            await Assertions.Expect(document.GetByRole(AriaRole.Heading, new() { Name = "Notes", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(document).ToHaveAttributeAsync("aria-label", "notes.md");

            // Act
            await next.ClickAsync();

            // Assert
            await Assertions.Expect(document.GetByRole(AriaRole.Heading, new() { Name = "To Do", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(document).ToHaveAttributeAsync("aria-label", "todo.md");
            await Assertions.Expect(next).ToBeDisabledAsync();
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new() { Name = "Previous", Exact = true })).ToBeEnabledAsync();
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check:todo.md");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_draw_an_element_a_document_pins_to_the_page_inside_the_document_s_own_box(string runtime)
        {
            // Arrange
            var (context, page) = await OpenAsync(host, runtime, "file-viewer");
            await using var _ = context;
            var document = page.Locator("#check .forma-file-viewer-html");

            // Act
            await page.GetByRole(AriaRole.Button, new() { Name = "Next", Exact = true }).ClickAsync();

            // Assert
            var pinned = document.Locator("#pinned");
            await Assertions.Expect(pinned).ToBeVisibleAsync();
            var documentBox = (await document.BoundingBoxAsync())!;
            var pinnedBox = (await pinned.BoundingBoxAsync())!;
            Assert.True(
                pinnedBox.X >= documentBox.X && pinnedBox.Y >= documentBox.Y
                    && pinnedBox.X + pinnedBox.Width <= documentBox.X + documentBox.Width
                    && pinnedBox.Y + pinnedBox.Height <= documentBox.Y + documentBox.Height,
                $"The pinned element at {pinnedBox.X},{pinnedBox.Y} lies outside the document at {documentBox.X},{documentBox.Y}.");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_zoom_its_image_by_the_wheel_held_with_control_and_centre_the_view_on_it(string runtime)
        {
            // Arrange — the pointer over the image once its wheel script routes the turn
            var (context, page) = await OpenImageAsync(host, runtime);
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var frame = page.Locator("#image .forma-file-viewer-image-frame");
            await WaitForInputRouteAsync(page, "#image .forma-file-viewer-image-frame", "file-viewer.zoom");
            await frame.HoverAsync();

            // Act
            await page.Keyboard.DownAsync("Control");
            await page.Mouse.WheelAsync(0, -100);
            await page.Keyboard.UpAsync("Control");

            // Assert
            await Assertions.Expect(page.Locator("#image .forma-file-viewer-zoom-level")).Not.ToHaveTextAsync("100%");
            await Assertions.Expect(frame).ToContainClassAsync("zoomed");
            await WaitInPageAsync(page, IsCentred, DescribeScroll, await frame.ElementHandleAsync(), "The zoomed image didn't stand centred in its frame");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_pan_its_zoomed_image_by_a_drag(string runtime)
        {
            // Arrange — the image zoomed in and centred, and its pan routed, which in an early run it is once the press has released the scripts
            var (context, page) = await OpenImageAsync(host, runtime);
            await using var _ = context;
            var frame = page.Locator("#image .forma-file-viewer-image-frame");
            await page.Locator("#image").GetByRole(AriaRole.Button, new() { Name = "Zoom In", Exact = true }).ClickAsync();
            await WaitInPageAsync(page, IsCentred, DescribeScroll, await frame.ElementHandleAsync(), "The zoomed image didn't stand centred in its frame");
            await ReleaseScriptsAsync(page);
            await WaitForInputRouteAsync(page, "#image .forma-file-viewer-image-frame", "file-viewer.pan");
            var start = await frame.EvaluateAsync<double>("frame => frame.scrollLeft");
            var box = (await frame.BoundingBoxAsync())!;
            var x = box.X + (box.Width / 2);
            var y = box.Y + (box.Height / 2);

            // Act
            await page.Mouse.MoveAsync(x, y);
            await page.Mouse.DownAsync();
            await page.Mouse.MoveAsync(x - 40, y, new() { Steps = 4 });
            await page.Mouse.UpAsync();

            // Assert
            await WaitInPageAsync(page, "([frame, start]) => Math.abs(frame.scrollLeft - start - 40) <= 1", "([frame, start]) => `the frame scrolled ${frame.scrollLeft - start}px from where the drag began`", new object[] { await frame.ElementHandleAsync(), start }, "The drag didn't pan the image 40px");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_leave_the_wheel_alone_once_its_host_turns_wheel_zoom_off(string runtime)
        {
            // Arrange — wheel zoom turned off once its script routes the turn, which takes the route away
            var (context, page) = await OpenImageAsync(host, runtime);
            await using var _ = context;
            SkipGestureInEarlyRun(page);
            var frame = page.Locator("#image .forma-file-viewer-image-frame");
            await WaitForInputRouteAsync(page, "#image .forma-file-viewer-image-frame", "file-viewer.zoom");
            await page.Locator("#wheel-off").ClickAsync();
            await WaitForNoInputRouteAsync(page, "#image .forma-file-viewer-image-frame", "file-viewer.zoom");
            await frame.HoverAsync();

            // Act
            await page.Keyboard.DownAsync("Control");
            await page.Mouse.WheelAsync(0, -100);
            await page.Keyboard.UpAsync("Control");
            await SettleAsync(page);

            // Assert
            await Assertions.Expect(page.Locator("#image .forma-file-viewer-zoom-level")).ToHaveTextAsync("100%");
            await Assertions.Expect(frame).Not.ToContainClassAsync("zoomed");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stay_unavailable_until_its_arrows_are_registered_and_step_by_them_once_they_are(string runtime)
        {
            // Arrange — the input router's registrations held in the page, as a busy page answers them late
            var (context, page) = await OpenAsync(host, runtime, "file-viewer", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var viewer = page.Locator("#check");
            await Assertions.Expect(viewer.GetByRole(AriaRole.Heading, new() { Name = "Notes", Exact = true })).ToBeVisibleAsync();
            await Assertions.Expect(viewer).ToHaveAttributeAsync("aria-disabled", "true");
            await Assertions.Expect(viewer).ToHaveAttributeAsync("tabindex", "0");

            // Act
            await InteropHold.ReleaseAsync(page);
            await Assertions.Expect(viewer).Not.ToHaveAttributeAsync("aria-disabled", "true");
            await PressWhenEnabledAsync(viewer, "ArrowRight");

            // Assert — the next document shown
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check:todo.md");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_focus_its_page_gives_it_before_its_arrows_are_registered_and_step_by_them_once_they_are(string runtime)
        {
            // Arrange — the page focusing the viewer in its first render, the input router's registrations held in the page, as a busy page
            // answers them late
            var (context, page) = await OpenAsync(host, runtime, "file-viewer-focus", page => InteropHold.InstallAsync(page, InteropHold.ScopeRegistration));
            await using var _ = context;
            var viewer = page.Locator("#check");
            await Assertions.Expect(page.Locator("#asked")).ToHaveTextAsync("viewer");
            await Assertions.Expect(viewer).ToHaveAttributeAsync("aria-disabled", "true");
            await Assertions.Expect(viewer).ToBeFocusedAsync();

            // Act — the registrations answered, and an early run's scripts released, the focus still on the viewer as it becomes ready
            await InteropHold.ReleaseAsync(page);
            await ReleaseScriptsAsync(page);
            await Assertions.Expect(viewer).Not.ToHaveAttributeAsync("aria-disabled", "true");
            await Assertions.Expect(viewer).ToBeFocusedAsync();
            await PressWhenEnabledAsync(viewer, "ArrowRight");

            // Assert — the next document shown
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("check:todo.md");
        }

        // Whether the frame's view sits at the middle of what it can scroll across.
        private const string IsCentred = "frame => frame.scrollWidth > frame.clientWidth && Math.abs(frame.scrollLeft - (frame.scrollWidth - frame.clientWidth) / 2) <= 1";

        // How far the frame's view stands across what it can scroll.
        private const string DescribeScroll = "frame => `the frame stands scrolled ${frame.scrollLeft}px of ${frame.scrollWidth - frame.clientWidth}px`";

        // The image the viewer shows, wider than it is tall, is a file the check pages' library serves in every host, and the check acts
        // once it has loaded, so an image the host can't serve fails the check rather than leaving the viewer an empty frame to zoom; a
        // check that fails there ends, giving its runtime's turn to the next.
        private static async Task<(IBrowserContext Context, IPage Page)> OpenImageAsync(BrowserHost host, string runtime)
        {
            var (context, page) = await OpenAsync(host, runtime, "file-viewer");

            try
            {
                await Assertions.Expect(page.Locator("#image .forma-file-viewer-image")).Not.ToHaveJSPropertyAsync("naturalWidth", 0);
            }
            catch (Exception exception)
            {
                await CheckLifetime.EndAfterFailureAsync(() => context.DisposeAsync().AsTask(), exception);

                throw;
            }

            return (context, page);
        }
    }

    public sealed class FileViewerDocuments(BrowserHost host)
    {
        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_run_nothing_of_a_page_its_provider_declares_another_type(string runtime)
        {
            // Arrange — a page that runs script, served as HTML, declared as text, as an SVG drawing and as a PDF
            var (context, page) = await OpenAsync(host, runtime, "file-viewer-documents");
            await using var _ = context;

            // Act — the framed declarations load what the server answers
            var asText = page.FrameLocator("#as-text iframe");
            var asDrawing = page.FrameLocator("#as-svg iframe");
            await Assertions.Expect(asText.Locator("#loaded")).ToBeVisibleAsync();
            await Assertions.Expect(asDrawing.Locator("#loaded")).ToBeVisibleAsync();

            // Assert — the frames withhold its script and its origin, and the PDF it can't trust offers a download alone
            await Assertions.Expect(page.Locator("#as-text iframe")).ToHaveAttributeAsync("sandbox", string.Empty);
            await Assertions.Expect(page.Locator("#as-svg iframe")).ToHaveAttributeAsync("sandbox", string.Empty);
            await Assertions.Expect(asText.Locator("#ran")).ToHaveCountAsync(0);
            await Assertions.Expect(asDrawing.Locator("#ran")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("#as-pdf .forma-file-viewer-unsupported-download")).ToHaveAttributeAsync("download", "brief.pdf");
            await Assertions.Expect(page.Locator("#as-pdf iframe, #as-pdf object, #as-pdf embed")).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator("body")).Not.ToHaveAttributeAsync("data-hostile-ran", string.Empty);
        }

        [Theory]
        [MemberData(nameof(TouchRuntimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_stand_the_download_it_offers_a_touch_target_tall_under_a_touch_screen(string runtime)
        {
            // Arrange — the PDF the viewer can't trust, which it offers as a download
            var (context, page) = await OpenAsync(host, runtime, "file-viewer-documents");
            await using var _ = context;
            var download = page.Locator("#as-pdf .forma-file-viewer-unsupported-download");
            await Assertions.Expect(download).ToBeVisibleAsync();

            // Act
            await TouchScreen.OpenAsync(page);
            var link = await download.EvaluateAllAsync<double[]>(ReadSmallestTarget);

            // Assert — a touch target's 44 pixels
            Assert.True(link[2] >= 44 - 0.5, $"The download stands {link[2]}px tall.");
        }
    }

    public sealed class ImagePicker(BrowserHost host)
    {
        // A PNG of one grey pixel.
        private static readonly byte[] PixelImage = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_take_the_image_picked_and_show_its_thumbnail(string runtime)
        {
            // Arrange — the picker's file input ready, its thumbnails' script left to attach in its own time
            var (context, page) = await OpenAsync(host, runtime, "image-picker");
            await using var _ = context;
            var input = page.Locator("#check input[type=file]");
            await WaitForFileInputAsync(page, "#check input[type=file]");

            // Act
            await input.SetInputFilesAsync(new FilePayload { Name = "pixel.png", MimeType = "image/png", Buffer = PixelImage });

            // Assert
            await Assertions.Expect(page.Locator("#check .forma-image-picker-name")).ToHaveTextAsync("pixel.png");
            await Assertions.Expect(page.Locator("#check img[data-forma-preview]")).ToHaveAttributeAsync("src", ObjectAddressPattern());
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("pixel.png (68 bytes)");
        }

        [Theory]
        [MemberData(nameof(Runtimes), MemberType = typeof(ComponentChecks))]
        public async Task Should_let_go_of_the_image_and_its_thumbnail_once_cleared_so_it_can_be_chosen_again(string runtime)
        {
            // Arrange — an image chosen and shown
            var (context, page) = await OpenAsync(host, runtime, "image-picker");
            await using var _ = context;
            var input = page.Locator("#check input[type=file]");
            await WaitForFileInputAsync(page, "#check input[type=file]");
            await input.SetInputFilesAsync(new FilePayload { Name = "pixel.png", MimeType = "image/png", Buffer = PixelImage });
            await Assertions.Expect(page.Locator("#check .forma-image-picker-name")).ToHaveTextAsync("pixel.png");

            // Act
            await page.Locator("#clear").ClickAsync();

            // Assert — the input empty again, which a file dialog choosing the same image reads as a change
            await Assertions.Expect(page.Locator("#check .forma-image-picker-preview")).ToHaveCountAsync(0);
            await Assertions.Expect(input).ToHaveValueAsync(string.Empty);
            await input.SetInputFilesAsync(new FilePayload { Name = "pixel.png", MimeType = "image/png", Buffer = PixelImage });
            await Assertions.Expect(page.Locator("#check .forma-image-picker-name")).ToHaveTextAsync("pixel.png");
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("pixel.png (68 bytes)");
        }

        [Theory]
        [MemberData(nameof(DroppableRuntimes), MemberType = typeof(FilesTests))]
        public async Task Should_take_the_image_picked_once_the_connection_that_cut_its_input_s_set_up_short_is_back_leaving_a_focus_moved_away_where_it_went(string runtime)
        {
            // Arrange — the input's set-up lost, and the focus the input held moved on to the page's clear before the connection is back
            var (context, page, server) = await OpenCuttingSetUpShortAsync(host, runtime, "image-picker");
            await using var _ = context;
            var input = page.Locator("#check input[type=file]");
            await FocusWhenEnabledAsync(input);
            await FocusWhenEnabledAsync(page.Locator("#clear"));

            // Act
            await DropAndReconnectAsync(page, server);

            // Assert — the focus where the reader moved it, and the input made anew taking the image
            await WaitForFileInputAsync(page, "#check input[type=file]");
            await ExpectFocusedAsync(page, page.Locator("#clear"));
            await input.SetInputFilesAsync(new FilePayload { Name = "pixel.png", MimeType = "image/png", Buffer = PixelImage });
            await Assertions.Expect(page.Locator("#check .forma-image-picker-name")).ToHaveTextAsync("pixel.png");
            await Assertions.Expect(page.Locator("#check img[data-forma-preview]")).ToHaveAttributeAsync("src", ObjectAddressPattern());
            await Assertions.Expect(page.Locator("#result")).ToHaveTextAsync("pixel.png (68 bytes)");
        }
    }

    /// <summary>The runtimes whose circuit's connection a check drops: the Server's, in Chromium and in WebKit.</summary>
    public static TheoryData<string> DroppableRuntimes { get; } = [.. ((string[])["server", "webkit"]).Select(runtime => new TheoryDataRow<string>(runtime).WithTrait("Runtime", runtime))];

    // Opens the check page at the path with the circuit's connection carried through a route the check drops, Blazor's waits between its
    // attempts to reconnect held, and the first set-up of Blazor's file input lost on its way, as a connection that drops loses it.
    private static async Task<(IBrowserContext Context, IPage Page, DroppableServer Server)> OpenCuttingSetUpShortAsync(BrowserHost host, string runtime, string path)
    {
        var server = new DroppableServer();
        var (context, page) = await OpenAsync(host, runtime, path, async page =>
        {
            await TimerHold.InstallAsync(page, "blazor.web");
            await InteropHold.InstallLossAsync(page, InteropHold.FileInputSetUp);
            await server.CarryAsync(page);
        });
        await WaitForPageStateAsync(page, "() => ({ isReached: globalThis.formaCountLostScriptCalls() > 0, description: 'the page lost no set-up' })", null, "The file input's set-up wasn't lost");

        return (context, page, server);
    }

    // Drops the circuit's connection, and brings it back once Blazor shows the page reconnecting.
    private static async Task DropAndReconnectAsync(IPage page, DroppableServer server)
    {
        await server.DropAsync();
        await Assertions.Expect(page.Locator("#components-reconnect-modal")).ToContainClassAsync("components-reconnect-show");
        server.Restore();
        Assert.True(await page.EvaluateAsync<bool>("() => Blazor.reconnect()"));
    }

    private static async Task DropFileAsync(ILocator zone, string name, string text)
    {
        var transfer = await zone.Page.EvaluateHandleAsync("([name, text]) => { const transfer = new DataTransfer(); transfer.items.add(new File([text], name, { type: 'text/plain' })); return transfer; }", new[] { name, text });
        await zone.DispatchEventAsync("dragenter", new { dataTransfer = transfer });
        await zone.DispatchEventAsync("dragover", new { dataTransfer = transfer });
        await zone.DispatchEventAsync("drop", new { dataTransfer = transfer });
    }

    private static FilePayload CreateTextFile()
        => new() { Name = "notes.txt", MimeType = "text/plain", Buffer = "Hello"u8.ToArray() };

    [GeneratedRegex("^blob:")]
    private static partial Regex ObjectAddressPattern();
}
