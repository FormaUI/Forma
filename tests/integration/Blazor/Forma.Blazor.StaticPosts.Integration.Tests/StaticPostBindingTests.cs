namespace Forma.Blazor.StaticPosts.Integration.Tests;

using System.Net;
using System.Text;

using Forma.Blazor.StaticPosts.Integration.Tests.Support;

/// <summary>Probe P6 of the static rendering plan: what the framework's form mapping binds from a static post, in a request rendered in <c>de-DE</c>, of the values Forma's composite fields, its composer and its file pickers post.</summary>
public sealed class StaticPostBindingTests
{
    public sealed class Parsable
    {
        [Fact]
        public async Task Should_bind_a_range_of_dates_from_its_invariant_text()
        {
            // Arrange
            await using var host = await StaticPostHost.StartAsync();

            // Act
            var result = await host.PostAsync("/period", [new("Model.Period", "2026-03-14/2026-03-20")]);

            // Assert
            Assert.Equal(new StaticPostResult(HttpStatusCode.OK, "2026-03-14/2026-03-20", string.Empty), result);
        }

        [Fact]
        public async Task Should_report_a_range_its_parser_refuses_as_a_mapping_error_at_the_model_s_path()
        {
            // Arrange
            await using var host = await StaticPostHost.StartAsync();

            // Act
            var result = await host.PostAsync("/period", [new("Model.Period", "2026-03-20/2026-03-14")]);

            // Assert
            Assert.Equal(new StaticPostResult(HttpStatusCode.OK, "null", "Model: The value '2026-03-20/2026-03-14' is not valid for 'Period'."), result);
        }
    }

    public sealed class Moment
    {
        [Fact]
        public async Task Should_bind_a_moment_with_the_offset_its_companion_field_posts()
        {
            // Arrange — the second 02:30 of the day Berlin leaves summer time, at +01:00, as the date and time picker formats it
            await using var host = await StaticPostHost.StartAsync();

            // Act
            var result = await host.PostAsync("/moment", [new("Model.At", "2026-10-25T02:30:00.0000000+01:00")]);

            // Assert
            Assert.Equal(new StaticPostResult(HttpStatusCode.OK, "2026-10-25T02:30:00+01:00|null", string.Empty), result);
        }

        [Fact]
        public async Task Should_bind_a_clock_with_no_offset_at_the_server_s_own_offset()
        {
            // Arrange
            await using var host = await StaticPostHost.StartAsync();
            var serverOffset = TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 3, 14, 9, 30, 0, DateTimeKind.Unspecified));

            // Act
            var result = await host.PostAsync("/moment", [new("Model.Clock", "2026-03-14T09:30")]);

            // Assert
            Assert.Equal(new StaticPostResult(HttpStatusCode.OK, $"null|{new DateTimeOffset(2026, 3, 14, 9, 30, 0, serverOffset):yyyy-MM-ddTHH:mm:sszzz}", string.Empty), result);
        }
    }

    public sealed class Document
    {
        [Fact]
        public async Task Should_bind_a_composer_s_document_from_its_format_and_content()
        {
            // Arrange
            await using var host = await StaticPostHost.StartAsync();

            // Act
            var result = await host.PostAsync("/document", [new("Model.Document.Format.Id", "markdown"), new("Model.Document.Content", "**Ada**")]);

            // Assert
            Assert.Equal(new StaticPostResult(HttpStatusCode.OK, "markdown|**Ada**", string.Empty), result);
        }
    }

    public sealed class Files
    {
        [Fact]
        public async Task Should_bind_a_file_and_a_list_of_files_a_multipart_post_carries()
        {
            // Arrange
            await using var host = await StaticPostHost.StartAsync();

            // Act
            var result = await host.PostAsync(
                "/files",
                [],
                [
                    new("Model.Attachment", "notes.txt", "text/plain", Encoding.UTF8.GetBytes("first")),
                    new("Model.Attachments", "a.txt", "text/plain", Encoding.UTF8.GetBytes("second")),
                    new("Model.Attachments", "b.csv", "text/csv", Encoding.UTF8.GetBytes("third")),
                ]);

            // Assert
            Assert.Equal(new StaticPostResult(HttpStatusCode.OK, "notes.txt text/plain 5 first|a.txt text/plain 6 second|b.csv text/csv 5 third", string.Empty), result);
        }
    }
}
