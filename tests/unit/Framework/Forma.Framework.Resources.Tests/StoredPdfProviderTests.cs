namespace Forma.Framework.Resources.Tests;

using System.Reflection;
using System.Text.RegularExpressions;

using Xunit;

public sealed partial class StoredPdfProviderTests
{
    public sealed class Readme
    {
        [Fact]
        public void Should_document_the_provider_its_tests_run()
        {
            // Arrange
            var readme = ReadResource("README.md").ReplaceLineEndings("\n");
            var sample = ReadResource("StoredPdfProvider.cs");

            // Act
            var documented = DocumentedProvider().Match(readme);

            // Assert — the README's block is the sample file from its class on, line for line
            Assert.True(documented.Success, "The README holds no block declaring StoredPdfProvider.");
            Assert.Equal(GetLines(sample[sample.IndexOf("public sealed class", StringComparison.Ordinal)..]), GetLines(documented.Value));
        }

        private static string ReadResource(string name)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }

        private static string[] GetLines(string text)
            => [.. text.ReplaceLineEndings("\n").TrimEnd().Split('\n')];
    }

    public sealed class GetResourceAsync
    {
        [Theory]
        [InlineData("/stored/report.pdf")]
        [InlineData("/stored/report.pdf?v=2")]
        [InlineData("/stored/report.pdf#page=3")]
        public async Task Should_vouch_for_a_pdf_its_server_rule_answers(string source)
        {
            // Arrange
            var provider = new StoredPdfProvider();

            // Act
            var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

            // Assert
            var document = Assert.IsType<DocumentResourceInfo>(resource);
            Assert.Multiple(
                () => Assert.True(document.IsTrusted),
                () => Assert.Equal("application/pdf", document.ContentType));
        }

        [Theory]
        [InlineData("/stored/x.html?.pdf")]
        [InlineData("/stored/x.html#.pdf")]
        [InlineData("/stored/../uploads/evil.html?.pdf")]
        [InlineData("/stored/../uploads/evil.pdf")]
        [InlineData("/stored/./../uploads/evil.pdf")]
        [InlineData("/stored/%2e%2e/uploads/evil.pdf")]
        [InlineData("/stored/..%2fuploads%2fevil.pdf")]
        [InlineData("/stored/..\\uploads\\evil.pdf")]
        [InlineData("/stored/nested/report.pdf")]
        [InlineData("/uploads/report.pdf")]
        [InlineData("https://elsewhere.example.com/stored/report.pdf")]
        [InlineData("//elsewhere.example.com/stored/report.pdf")]
        public async Task Should_vouch_for_no_address_its_server_rule_does_not_answer(string source)
        {
            // Arrange
            var provider = new StoredPdfProvider();

            // Act
            var resource = await provider.GetResourceAsync(source, TestContext.Current.CancellationToken);

            // Assert
            Assert.Null(resource);
        }
    }

    [GeneratedRegex(@"(?<=```csharp\n)public sealed class StoredPdfProvider\b.*?(?=```)", RegexOptions.Singleline)]
    private static partial Regex DocumentedProvider();
}
