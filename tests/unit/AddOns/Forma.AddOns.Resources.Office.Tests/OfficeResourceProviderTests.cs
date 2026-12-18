namespace Forma.AddOns.Resources.Office.Tests;

using Forma.Framework.Localization;
using Forma.Framework.Localization.Json;
using Forma.Framework.Localization.Runtime;
using Forma.Framework.Resources;
using Forma.Framework.Resources.Office;
using Forma.Tests.Resources;
using Forma.Tests.Shared;

using OfficeIMO;

public sealed class OfficeResourceProviderTests
{
    private static StringLocale<OfficeResourceProvider> CreateLocalizer()
        => new(new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] }));

    public sealed class Claims
    {
        [Fact]
        public void Should_claim_the_three_open_xml_formats()
        {
            // Arrange
            var provider = new OfficeResourceProvider(new FakeResourceContentReader(), CreateLocalizer());

            // Act & Assert
            Assert.Equal(
                [".docx", ".pptx", ".xlsx"],
                provider.ClaimedExtensions.Order(StringComparer.Ordinal));
        }

        [Theory]
        [InlineData("/media/report.pdf")]
        [InlineData("/media/photo.png")]
        [InlineData("/media/notes.md")]
        [InlineData("/media/report")]
        [InlineData("/media/legacy.doc")]
        [InlineData("/media/legacy.xls")]
        public async Task Should_leave_an_address_it_does_not_claim_to_another_provider(string source)
        {
            // Arrange
            var reader = new FakeResourceContentReader();
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(resource);
        }
    }

    public sealed class Documents
    {
        [Theory]
        [InlineData("/media/report.docx")]
        [InlineData("/media/REPORT.DOCX")]
        public async Task Should_convert_a_document_to_markup(string source)
        {
            // Arrange
            var reader = new FakeResourceContentReader()
                .Add(source, OfficeFixture.CreateDocx(document => document.AddParagraph("Quarterly revenue rose.")));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.IsAssignableFrom<DocumentResourceInfo>(markup);
                Assert.Contains("Quarterly revenue rose.", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_strip_a_link_carrying_a_script_scheme()
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add(
                "/media/report.docx",
                OfficeFixture.CreateDocx(document => document.AddHyperLink("Read more", new Uri("javascript:alert(1)"))));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.DoesNotContain("javascript:", markup.Html, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("Read more", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_keep_an_ordinary_link_intact()
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add(
                "/media/report.docx",
                OfficeFixture.CreateDocx(document => document.AddHyperLink("Read more", new Uri("https://example.com/report"))));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Contains("https://example.com/report", markup.Html, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_keep_a_link_to_a_mailbox()
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add(
                "/media/report.docx",
                OfficeFixture.CreateDocx(document => document.AddHyperLink("Contact", new Uri("mailto:team@example.com"))));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Contains("mailto:team@example.com", markup.Html, StringComparison.Ordinal);
        }
    }

    public sealed class Workbooks
    {
        [Theory]
        [InlineData("/media/budget.xlsx")]
        [InlineData("/media/BUDGET.XLSX")]
        public async Task Should_convert_a_workbook_to_a_table_per_sheet(string source)
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add(source, OfficeFixture.CreateXlsx(workbook =>
            {
                var sheet = workbook.AddSheet("Regions");

                sheet.Cell(1, 1).SetValue("Region");
                sheet.Cell(1, 2).SetValue("Change");
                sheet.Cell(2, 1).SetValue("South");
                sheet.Cell(2, 2).SetValue("11.7");
            }));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("Regions", markup.Html, StringComparison.Ordinal);
                Assert.Contains("<thead><tr><th>Region</th>", markup.Html, StringComparison.Ordinal);
                Assert.Contains("<tbody><tr><td>South</td>", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_escape_markup_a_workbook_cell_contains()
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add("/media/budget.xlsx", OfficeFixture.CreateXlsx(workbook =>
                workbook.AddSheet("Sheet1").Cell(1, 1).SetValue("<script>alert(1)</script>")));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/budget.xlsx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.DoesNotContain("<script", markup.Html, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("&lt;script", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_give_an_empty_sheet_its_heading_and_no_table()
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add("/media/budget.xlsx", OfficeFixture.CreateXlsx(workbook =>
            {
                workbook.AddSheet("Empty");
                workbook.AddSheet("Filled").Cell(1, 1).SetValue("Region");
            }));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/budget.xlsx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("<section><h2>Empty</h2></section>", markup.Html, StringComparison.Ordinal);
                Assert.Contains("<th>Region</th>", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_announce_a_truncated_sheet()
        {
            // Arrange
            using var fixture = new CultureFixture("en");
            var reader = new FakeResourceContentReader().Add("/media/big.xlsx", OfficeFixture.CreateXlsx(workbook =>
            {
                var sheet = workbook.AddSheet("Big");

                for (var row = 1; row <= 620; row++)
                {
                    sheet.Cell(row, 1).SetValue($"Row {row}");
                }
            }));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/big.xlsx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("Row 500", markup.Html, StringComparison.Ordinal);
                Assert.DoesNotContain("Row 501", markup.Html, StringComparison.Ordinal);
                Assert.Contains("Showing the first 500 rows", markup.Html, StringComparison.Ordinal);
            });
        }
    }

    public sealed class Presentations
    {
        [Theory]
        [InlineData("/media/deck.pptx")]
        [InlineData("/media/DECK.PPTX")]
        public async Task Should_convert_a_presentation_to_a_section_per_slide(string source)
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add(source, OfficeFixture.CreatePptx(presentation =>
            {
                var first = presentation.AddSlide();

                first.AddTitle("Roadmap for the year", OfficeLength.Inches(1), OfficeLength.Inches(0.5), OfficeLength.Inches(8), OfficeLength.Inches(1));
                first.AddTextBox("Opening remarks", OfficeLength.Inches(1), OfficeLength.Inches(2), OfficeLength.Inches(8), OfficeLength.Inches(1));

                presentation.AddSlide().AddTitle("Second slide", OfficeLength.Inches(1), OfficeLength.Inches(0.5), OfficeLength.Inches(8), OfficeLength.Inches(1));
            }));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("<h2>Roadmap for the year</h2>", markup.Html, StringComparison.Ordinal);
                Assert.Contains("<p>Opening remarks</p>", markup.Html, StringComparison.Ordinal);
                Assert.Contains("<h2>Second slide</h2>", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_prefer_the_slide_title_over_a_generated_heading()
        {
            // Arrange
            using var fixture = new CultureFixture("en");
            var reader = new FakeResourceContentReader().Add("/media/deck.pptx", OfficeFixture.CreatePptx(presentation =>
                presentation.AddSlide().AddTitle("Only the title", OfficeLength.Inches(1), OfficeLength.Inches(0.5), OfficeLength.Inches(8), OfficeLength.Inches(1))));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/deck.pptx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("<h2>Only the title</h2>", markup.Html, StringComparison.Ordinal);
                Assert.DoesNotContain("Slide 1", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_name_a_slide_whose_title_placeholder_is_empty()
        {
            // Arrange
            using var fixture = new CultureFixture("en");
            var reader = new FakeResourceContentReader().Add("/media/deck.pptx", OfficeFixture.CreatePptx(presentation =>
            {
                var slide = presentation.AddSlide();

                slide.AddTitle("   ", OfficeLength.Inches(1), OfficeLength.Inches(0.5), OfficeLength.Inches(8), OfficeLength.Inches(1));
                slide.AddTextBox("Body copy", OfficeLength.Inches(1), OfficeLength.Inches(2), OfficeLength.Inches(8), OfficeLength.Inches(1));
            }));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/deck.pptx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("<h2>Slide 1</h2>", markup.Html, StringComparison.Ordinal);
                Assert.Contains("<p>Body copy</p>", markup.Html, StringComparison.Ordinal);
            });
        }

        [Fact]
        public async Task Should_name_a_slide_in_the_ui_culture_the_conversion_runs_in()
        {
            // Arrange
            using var fixture = new CultureFixture("he");
            var reader = new FakeResourceContentReader().Add("/media/deck.pptx", OfficeFixture.CreatePptx(presentation =>
            {
                var slide = presentation.AddSlide();

                slide.AddTitle("   ", OfficeLength.Inches(1), OfficeLength.Inches(0.5), OfficeLength.Inches(8), OfficeLength.Inches(1));
                slide.AddTextBox("Body copy", OfficeLength.Inches(1), OfficeLength.Inches(2), OfficeLength.Inches(8), OfficeLength.Inches(1));
            }));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/deck.pptx", TestContext.Current.CancellationToken);

            // Assert
            Assert.Contains("<h2>שקופית 1</h2>", Assert.IsType<MarkupResourceInfo>(resource).Html, StringComparison.Ordinal);
        }

        [Theory]
        [InlineData("he", "\u05e9\u05e7\u05d5\u05e4\u05d9\u05ea 1")]
        [InlineData("es", "Diapositiva 1")]
        [InlineData("en", "Slide 1")]
        public async Task Should_name_an_untitled_slide_in_the_current_culture(string culture, string expected)
        {
            // Arrange
            using var fixture = new CultureFixture(culture);
            var reader = new FakeResourceContentReader().Add("/media/deck.pptx", OfficeFixture.CreatePptx(presentation =>
                presentation.AddSlide().AddTextBox("Body only", OfficeLength.Inches(1), OfficeLength.Inches(1), OfficeLength.Inches(4), OfficeLength.Inches(1))));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/deck.pptx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Contains($"<h2>{expected}</h2>", markup.Html, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_escape_markup_a_slide_contains()
        {
            // Arrange
            var reader = new FakeResourceContentReader().Add("/media/deck.pptx", OfficeFixture.CreatePptx(presentation =>
                presentation.AddSlide().AddTextBox("<img src=x onerror=alert(1)>", OfficeLength.Inches(1), OfficeLength.Inches(1), OfficeLength.Inches(4), OfficeLength.Inches(1))));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/deck.pptx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.DoesNotContain("<img", markup.Html, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("&lt;img", markup.Html, StringComparison.Ordinal);
            });
        }
    }

    public sealed class Reading
    {
        [Fact]
        public async Task Should_return_nothing_when_the_reader_does_not_have_the_content()
        {
            // Arrange
            var provider = new OfficeResourceProvider(new FakeResourceContentReader(), CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/missing.docx", TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(resource);
        }

        [Fact]
        public async Task Should_report_the_size_of_the_document_it_read()
        {
            // Arrange
            var content = OfficeFixture.CreateDocx(document => document.AddParagraph("Sized."));
            var reader = new FakeResourceContentReader().Add("/media/report.docx", content);
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(content.Length, resource?.Size);
        }

        [Fact]
        public async Task Should_convert_a_document_a_reader_could_not_seek()
        {
            // Arrange
            var reader = new FakeResourceContentReader { IsSeekable = false }
                .Add("/media/report.docx", OfficeFixture.CreateDocx(document => document.AddParagraph("Streamed in one pass.")));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            var markup = Assert.IsType<MarkupResourceInfo>(resource);

            Assert.Multiple(() =>
            {
                Assert.Contains("Streamed in one pass.", markup.Html, StringComparison.Ordinal);
                Assert.False(reader.HasOpenStream);
            });
        }

        [Fact]
        public async Task Should_close_the_stream_the_reader_handed_it()
        {
            // Arrange
            var reader = new FakeResourceContentReader()
                .Add("/media/report.docx", OfficeFixture.CreateDocx(document => document.AddParagraph("Closed.")));
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            Assert.False(reader.HasOpenStream);
        }
    }

    public sealed class Limits
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Should_refuse_a_document_past_the_bytes_it_converts_by_default(bool isSeekable)
        {
            // Arrange — a document one byte past 16 MiB
            var reader = new FakeResourceContentReader { IsSeekable = isSeekable }.Add("/media/report.docx", new byte[(16 * 1024 * 1024) + 1]);
            var provider = new OfficeResourceProvider(reader, CreateLocalizer());

            // Act
            var resource = await provider.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Null(resource),
                () => Assert.False(reader.HasOpenStream));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Should_convert_a_document_of_the_bytes_it_is_told_to_convert_and_refuse_a_longer_one(bool isSeekable)
        {
            // Arrange
            var content = OfficeFixture.CreateDocx(document => document.AddParagraph("Bounded."));
            var reader = new FakeResourceContentReader { IsSeekable = isSeekable }.Add("/media/report.docx", content);
            var fitting = new OfficeResourceProvider(reader, CreateLocalizer()) { MaxContentBytes = content.Length };
            var tooSmall = new OfficeResourceProvider(reader, CreateLocalizer()) { MaxContentBytes = content.Length - 1 };

            // Act
            var fitted = await fitting.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);
            var refused = await tooSmall.GetResourceAsync("/media/report.docx", TestContext.Current.CancellationToken);

            // Assert
            Assert.Multiple(
                () => Assert.Contains("Bounded.", Assert.IsType<MarkupResourceInfo>(fitted).Html, StringComparison.Ordinal),
                () => Assert.Null(refused),
                () => Assert.False(reader.HasOpenStream),
                () => Assert.Equal(16 * 1024 * 1024, OfficeResourceProvider.DefaultMaxContentBytes),
                () => Assert.Throws<ArgumentOutOfRangeException>(() => new OfficeResourceProvider(reader, CreateLocalizer()) { MaxContentBytes = 0 }));
        }
    }

    public sealed class Arguments
    {
        [Fact]
        public async Task Should_reject_an_address_that_is_missing()
        {
            // Arrange
            var provider = new OfficeResourceProvider(new FakeResourceContentReader(), CreateLocalizer());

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
            var thrown = Record.Exception(() => new OfficeResourceProvider(null!, CreateLocalizer()));

            // Assert
            Assert.IsType<ArgumentNullException>(thrown);
        }

        [Fact]
        public void Should_reject_construction_without_a_localizer()
        {
            // Act
            var thrown = Record.Exception(() => new OfficeResourceProvider(new FakeResourceContentReader(), null!));

            // Assert
            Assert.IsType<ArgumentNullException>(thrown);
        }
    }
}
