namespace Forma.Framework.Themes.WebView.Tests;

using Xunit;

public sealed class WebViewThemesTests
{
    private static readonly ThemeChoice HarborDark = new("harbor", ColorSchemePreference.Dark);

    private static string Describe(ThemeChoice choice)
        => $"{choice.Theme}/{ThemeAttributes.GetSchemeValue(choice.Scheme)}";

    public sealed class FirstPaint
    {
        [Fact]
        public void Should_start_a_web_view_s_documents_in_the_choice_the_application_holds()
        {
            // Arrange
            using var application = new ThemeApplication();

            // Act
            var webView = application.OpenWebView();

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["forma/system"], webView.DocumentStartChoices),
                () => Assert.Empty(webView.OpenDocumentChoices));
        }

        [Fact]
        public async Task Should_start_a_web_view_opened_after_a_switch_in_the_choice_the_switch_accepted()
        {
            // Arrange
            using var application = new ThemeApplication();
            await application.Switch.SwitchAsync(HarborDark);

            // Act
            var webView = application.OpenWebView();

            // Assert
            Assert.Equal(["harbor/dark"], webView.DocumentStartChoices);
        }

        [Fact]
        public void Should_start_in_the_store_s_choice_where_the_store_answers_as_it_is_asked()
        {
            // Arrange
            var store = new FakeThemeStore { Preference = new ThemePreference(HarborDark, 4) };
            using var application = new ThemeApplication(store);

            // Act
            var webView = application.OpenWebView();

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["harbor/dark"], webView.DocumentStartChoices),
                () => Assert.Equal("harbor/dark", Describe(application.State.Choice)));
        }

        [Fact]
        public void Should_start_in_the_default_where_the_store_fails_to_read()
        {
            // Arrange
            using var application = new ThemeApplication(new FakeThemeStore { FailsToRead = true });

            // Act
            var webView = application.OpenWebView();

            // Assert
            Assert.Equal(["forma/system"], webView.DocumentStartChoices);
        }

        [Fact]
        public void Should_draw_the_open_document_alone_in_a_web_view_without_document_start_scripts()
        {
            // Arrange
            using var application = new ThemeApplication();

            // Act
            var webView = application.OpenWebView(hasDocumentStartScripts: false);
            var startChoices = webView.DocumentStartChoices.ToArray();
            _ = application.Switch.SwitchAsync(HarborDark);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(startChoices),
                () => Assert.Empty(webView.DocumentStartChoices),
                () => Assert.Equal(["harbor/dark"], webView.OpenDocumentChoices));
        }
    }

    public sealed class Switching
    {
        [Fact]
        public async Task Should_apply_a_switch_to_the_state_and_have_every_web_view_replace_its_script_and_draw_its_open_document()
        {
            // Arrange
            using var application = new ThemeApplication();
            var first = application.OpenWebView();
            var second = application.OpenWebView();

            // Act
            await application.Switch.SwitchAsync(HarborDark);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("harbor/dark", Describe(application.State.Choice)),
                () => Assert.Equal(["harbor/dark"], first.DocumentStartChoices),
                () => Assert.Equal(["harbor/dark"], first.OpenDocumentChoices),
                () => Assert.Equal(["harbor/dark"], second.DocumentStartChoices),
                () => Assert.Equal(["harbor/dark"], second.OpenDocumentChoices));
        }

        [Fact]
        public async Task Should_add_a_later_switch_s_script_where_a_web_view_failed_to_add_its_first()
        {
            // Arrange — the web view refuses the script it's opened with
            using var application = new ThemeApplication();
            var webView = application.OpenWebView(failsFirstAdd: true);

            // Act
            await application.Switch.SwitchAsync(HarborDark);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["harbor/dark"], webView.DocumentStartChoices),
                () => Assert.Equal(["harbor/dark"], webView.OpenDocumentChoices));
        }

        [Fact]
        public async Task Should_have_a_web_view_follow_switches_in_the_order_the_application_accepted_them()
        {
            // Arrange
            using var application = new ThemeApplication();
            var webView = application.OpenWebView();

            // Act
            await application.Switch.SwitchAsync(HarborDark);
            await application.Switch.SwitchAsync(new ThemeChoice("forma", ColorSchemePreference.Light));

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["forma/light"], webView.DocumentStartChoices),
                () => Assert.Equal(["harbor/dark", "forma/light"], webView.OpenDocumentChoices));
        }

        [Fact]
        public async Task Should_draw_a_theme_without_a_dark_scheme_in_its_light_one()
        {
            // Arrange
            using var application = new ThemeApplication();
            var webView = application.OpenWebView();

            // Act
            await application.Switch.SwitchAsync(new ThemeChoice("paper", ColorSchemePreference.Dark));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("paper/dark", Describe(application.State.Choice)),
                () => Assert.Equal(["paper/light"], webView.DocumentStartChoices));
        }

        [Fact]
        public void Should_refuse_a_theme_that_is_not_registered_before_anything_changes()
        {
            // Arrange
            using var application = new ThemeApplication();
            var webView = application.OpenWebView();

            // Act
            var refusal = Record.Exception(() => { _ = application.Switch.SwitchAsync(new ThemeChoice("dusk", ColorSchemePreference.Dark)); });

            // Assert
            Assert.Multiple(
                () => Assert.IsType<InvalidOperationException>(refusal),
                () => Assert.Equal("forma/system", Describe(application.State.Choice)),
                () => Assert.Empty(webView.OpenDocumentChoices));
        }

        [Fact]
        public async Task Should_leave_out_a_web_view_that_is_gone()
        {
            // Arrange
            using var application = new ThemeApplication();
            var gone = application.OpenWebView();
            var open = application.OpenWebView();
            gone.IsGone = true;

            // Act
            await application.Switch.SwitchAsync(HarborDark);
            var callsAfterFirst = gone.Calls;
            await application.Switch.SwitchAsync(new ThemeChoice("forma", ColorSchemePreference.Light));

            // Assert
            Assert.Multiple(
                () => Assert.Equal(callsAfterFirst, gone.Calls),
                () => Assert.Equal(["harbor/dark", "forma/light"], open.OpenDocumentChoices));
        }
    }

    public sealed class Store
    {
        [Fact]
        public async Task Should_keep_a_switch_made_before_the_store_answered()
        {
            // Arrange
            var read = new TaskCompletionSource<ThemePreference?>();
            using var application = new ThemeApplication(new FakeThemeStore { HeldRead = read });
            var webView = application.OpenWebView();
            await application.Switch.SwitchAsync(new ThemeChoice("forma", ColorSchemePreference.Light));

            // Act — the store answers on another thread, where the application takes the answer before the release returns
            await Task.Run(() => read.SetResult(new ThemePreference(HarborDark, 3)), TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("forma/light", Describe(application.State.Choice)),
                () => Assert.Equal(["forma/light"], webView.DocumentStartChoices));
        }

        [Fact]
        public async Task Should_switch_every_web_view_to_the_store_s_choice_where_the_store_answers_later()
        {
            // Arrange
            var read = new TaskCompletionSource<ThemePreference?>();
            using var application = new ThemeApplication(new FakeThemeStore { HeldRead = read });
            var webView = application.OpenWebView();

            // Act — the store answers on another thread, where the application applies its choice and the web view follows it before the release returns
            await Task.Run(() => read.SetResult(new ThemePreference(HarborDark, 3)), TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Equal("harbor/dark", Describe(application.State.Choice)),
                () => Assert.Equal(["harbor/dark"], webView.DocumentStartChoices),
                () => Assert.Equal(["harbor/dark"], webView.OpenDocumentChoices));
        }

        [Fact]
        public async Task Should_keep_each_switch_one_revision_past_the_latest_the_application_knows_of()
        {
            // Arrange
            var store = new FakeThemeStore { Preference = new ThemePreference(new ThemeChoice("forma", ColorSchemePreference.System), 4) };
            using var application = new ThemeApplication(store);

            // Act
            await application.Switch.SwitchAsync(HarborDark);
            await application.Switch.SwitchAsync(new ThemeChoice("forma", ColorSchemePreference.Light));

            // Assert
            Assert.Equal(["harbor/dark @5", "forma/light @6"], store.Writes.Select(write => $"{Describe(write.Choice)} @{write.Revision}"));
        }

        [Fact]
        public async Task Should_keep_a_switch_at_the_highest_revision_where_the_store_holds_that_revision()
        {
            // Arrange
            var store = new FakeThemeStore { Preference = new ThemePreference(new ThemeChoice("forma", ColorSchemePreference.System), 9_007_199_254_740_991) };
            using var application = new ThemeApplication(store);

            // Act
            await application.Switch.SwitchAsync(HarborDark);

            // Assert
            Assert.Equal(["harbor/dark @9007199254740991"], store.Writes.Select(write => $"{Describe(write.Choice)} @{write.Revision}"));
        }

        [Fact]
        public async Task Should_write_only_the_latest_of_the_switches_waiting_for_a_write_and_complete_each_once_it_has()
        {
            // Arrange — the application's writes start on a scheduler the test runs, and the store holds the first of them
            var store = new FakeThemeStore { HoldsWrites = true };
            var writes = new QueuedTaskScheduler();
            using var application = new ThemeApplication(store, writes);
            var first = application.Switch.SwitchAsync(HarborDark);
            writes.RunPending();

            // Act — the store lets the first write go on another thread, which starts the write waiting
            var second = application.Switch.SwitchAsync(new ThemeChoice("paper", ColorSchemePreference.Light));
            var third = application.Switch.SwitchAsync(new ThemeChoice("forma", ColorSchemePreference.Light));
            var isSecondDoneBeforeWrites = second.IsCompleted;
            await Task.Run(store.ReleaseWrites, TestContext.Current.CancellationToken);
            writes.RunPending();
            await Task.WhenAll(first, second, third);

            // Assert
            Assert.Multiple(
                () => Assert.False(isSecondDoneBeforeWrites),
                () => Assert.Equal(["harbor/dark @1", "forma/light @2"], store.Writes.Select(write => $"{Describe(write.Choice)} @{write.Revision}")));
        }

        [Fact]
        public async Task Should_fail_a_switch_whose_write_failed_keeping_the_choice_accepted()
        {
            // Arrange
            using var application = new ThemeApplication(new FakeThemeStore { FailsToWrite = true });

            // Act
            var failure = await Record.ExceptionAsync(() => application.Switch.SwitchAsync(HarborDark));

            // Assert
            Assert.Multiple(
                () => Assert.IsType<InvalidOperationException>(failure),
                () => Assert.Equal("harbor/dark", Describe(application.State.Choice)));
        }
    }

    public sealed class Script
    {
        [Fact]
        public void Should_name_a_theme_whose_name_breaks_out_of_a_string_as_text()
        {
            // Arrange
            var options = new ThemeOptions { Default = new ThemeChoice("o'brien</script>", ColorSchemePreference.Dark) };
            options.Add(ThemeApplication.Define("o'brien</script>", ColorSchemes.Light | ColorSchemes.Dark));
            var registry = new ThemeRegistry(options);

            // Act
            var script = ThemeDocumentScript.Create(registry, new ThemeChoice("o'brien</script>", ColorSchemePreference.Dark));

            // Assert
            Assert.Multiple(
                () => Assert.DoesNotContain("o'brien", script, StringComparison.Ordinal),
                () => Assert.DoesNotContain("</script>", script, StringComparison.Ordinal),
                () => Assert.Contains("'data-forma-scheme', 'dark'", script, StringComparison.Ordinal));
        }
    }
}
