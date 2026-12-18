namespace Forma.AddOns.Resources.Markdown.Tests;

using Forma.Framework.Resources;
using Forma.Framework.Resources.Markdown;
using Forma.Tests.Resources;

public sealed class MarkdownResourceProviderTests
{
    [Theory]
    [InlineData("/media/report.docx")]
    [InlineData("/media/photo.png")]
    [InlineData("/media/notes.txt")]
    [InlineData("/media/notes")]
    public async Task Should_leave_an_address_it_does_not_claim_to_another_provider(string source)
    {
        // Arrange
        var provider = new MarkdownResourceProvider(new FakeResourceContentReader());

        // Act
        var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(resource);
    }

    [Theory]
    [InlineData("/media/notes.md")]
    [InlineData("/media/NOTES.MD")]
    [InlineData("/media/notes.markdown")]
    public async Task Should_convert_a_document_to_markup(string source)
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add(source, "# Release notes\n\nShipping **today**.");
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Multiple(() =>
        {
            Assert.IsAssignableFrom<DocumentResourceInfo>(markup);
            Assert.Contains("Release notes</h1>", markup.Html, StringComparison.Ordinal);
            Assert.Contains("<strong>today</strong>", markup.Html, StringComparison.Ordinal);
        });
    }

    [Fact]
    public async Task Should_convert_a_pipe_table()
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add(
            "/media/notes.md",
            "| Region | Change |\n|---|---|\n| South | +11.7% |");
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Multiple(() =>
        {
            Assert.Contains("<table>", markup.Html, StringComparison.Ordinal);
            Assert.Contains("<td>South</td>", markup.Html, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("<script>alert(1)</script>", "<script")]
    [InlineData("<img src=x onerror=alert(1)>", "<img")]
    [InlineData("<div onclick=\"alert(1)\">text</div>", "<div")]
    [InlineData("<iframe src=\"https://example.com\"></iframe>", "<iframe")]
    public async Task Should_drop_raw_html_a_document_embeds(string markdown, string forbidden)
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", markdown);
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Multiple(() =>
        {
            Assert.DoesNotContain(forbidden, markup.Html, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("&lt;", markup.Html, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("[Free prize](https://example.com/){style=\"position:fixed;top:0;left:0;width:100vw;height:100vh;opacity:0\"}", "<a href=\"https://example.com/\">Free prize</a>")]
    [InlineData("# Sign in {style=\"position:fixed;inset:0;background:white\"}", ">Sign in")]
    [InlineData("Text {onclick=\"alert(1)\" .overlay #forma-sprite-definitions}", "<p>Text")]
    public async Task Should_give_an_element_no_attribute_a_document_writes_for_it(string markdown, string expected)
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", markdown);
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Multiple(() =>
        {
            Assert.Contains(expected, markup.Html, StringComparison.Ordinal);
            Assert.DoesNotContain(" style=\"", markup.Html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(" onclick=\"", markup.Html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(" class=\"overlay", markup.Html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(" id=\"forma-sprite-definitions", markup.Html, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public async Task Should_keep_the_alignment_of_a_table_s_column()
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", "| Region | Change |\n|:---|---:|\n| South | +11.7% |");
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Contains("<td style=\"text-align: right\">+11.7%</td>", markup.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[Click](javascript:alert(1))", "javascript:")]
    [InlineData("[Click](vbscript:msgbox(1))", "vbscript:")]
    [InlineData("![Shot](data:text/html;base64,PHNjcmlwdD4=)", "data:text/html")]
    public async Task Should_strip_a_link_carrying_a_script_scheme(string markdown, string forbidden)
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", markdown);
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.DoesNotContain(forbidden, markup.Html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Should_keep_an_ordinary_link_intact()
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", "[Docs](https://example.com/docs)");
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Contains("https://example.com/docs", markup.Html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[Mail](mailto:team@example.com)", "mailto:team@example.com")]
    [InlineData("[Sibling](./other.md)", "./other.md")]
    [InlineData("[Anchor](#what-survives)", "#what-survives")]
    public async Task Should_keep_a_link_that_carries_no_script(string markdown, string expected)
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", markdown);
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Contains(expected, markup.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_return_nothing_when_the_reader_does_not_have_the_content()
    {
        // Arrange
        var provider = new MarkdownResourceProvider(new FakeResourceContentReader());

        // Act
        var resource = await provider.GetResourceAsync("/media/missing.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(resource);
    }

    [Fact]
    public async Task Should_report_the_size_of_the_document_it_read()
    {
        // Arrange
        const string Markdown = "# Sized \u00e9";
        var reader = new FakeResourceContentReader().Add("/media/notes.md", Markdown);
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(System.Text.Encoding.UTF8.GetByteCount(Markdown), resource?.Size);
    }

    [Fact]
    public async Task Should_read_a_document_that_begins_with_a_byte_order_mark()
    {
        // Arrange
        var bytes = new List<byte>([0xEF, 0xBB, 0xBF]);

        bytes.AddRange(System.Text.Encoding.UTF8.GetBytes("# Heading"));

        var reader = new FakeResourceContentReader().Add("/media/notes.md", [.. bytes]);
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        var markup = Assert.IsType<MarkupResourceInfo>(resource);

        Assert.Contains(">Heading</h1>", markup.Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Should_close_the_stream_the_reader_handed_it()
    {
        // Arrange
        var reader = new FakeResourceContentReader().Add("/media/notes.md", "# Closed");
        var provider = new MarkdownResourceProvider(reader);

        // Act
        await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.False(reader.HasOpenStream);
    }

    [Fact]
    public void Should_claim_both_markdown_extensions()
    {
        // Act & Assert
        Assert.Equal([".markdown", ".md"], MarkdownResourceProvider.ClaimedExtensions.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Should_reject_an_address_that_is_missing()
    {
        // Arrange
        var provider = new MarkdownResourceProvider(new FakeResourceContentReader());

        // Act
        var thrown = await Record.ExceptionAsync(
            () => provider.GetResourceAsync(" ", TestContext.Current.CancellationToken).AsTask());

        // Assert
        Assert.IsType<ArgumentException>(thrown);
    }

    [Fact]
    public void Should_reject_construction_without_a_reader()
    {
        // Act
        var thrown = Record.Exception(() => new MarkdownResourceProvider(null!));

        // Assert
        Assert.IsType<ArgumentNullException>(thrown);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_refuse_a_document_past_the_bytes_it_converts_by_default(bool isSeekable)
    {
        // Arrange — a document one byte past 1 MiB
        var reader = new FakeResourceContentReader { IsSeekable = isSeekable }.Add("/media/notes.md", new string('a', (1024 * 1024) + 1));
        var provider = new MarkdownResourceProvider(reader);

        // Act
        var resource = await provider.GetResourceAsync("/media/notes.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.Multiple(
            () => Assert.Null(resource),
            () => Assert.False(reader.HasOpenStream));
    }

    [Fact]
    public async Task Should_convert_a_document_of_the_bytes_it_is_told_to_convert_and_refuse_a_longer_one()
    {
        // Arrange
        var reader = new FakeResourceContentReader { IsSeekable = false }.Add("/media/short.md", "12345").Add("/media/long.md", "123456");
        var provider = new MarkdownResourceProvider(reader) { MaxContentBytes = 5 };

        // Act
        var shortResource = await provider.GetResourceAsync("/media/short.md", TestContext.Current.CancellationToken);
        var longResource = await provider.GetResourceAsync("/media/long.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.Multiple(
            () => Assert.Equal(5, Assert.IsType<MarkupResourceInfo>(shortResource).Size),
            () => Assert.Null(longResource),
            () => Assert.Equal(1024 * 1024, MarkdownResourceProvider.DefaultMaxContentBytes),
            () => Assert.Throws<ArgumentOutOfRangeException>(() => new MarkdownResourceProvider(reader) { MaxContentBytes = 0 }));
    }
}
