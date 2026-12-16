namespace Forma.LocaleFileFormats.Integration.Tests;

using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Forma.LocaleFileFormats.Integration.Tests.Support;

/// <summary>A format of locale files a developer writes outside Forma, declared once in its project file and packed as a package of its own, which every application its package reaches reads through Forma's packages, no code naming the format.</summary>
public sealed class LocaleFileFormatPackageTests
{
    private const string LinesFormat = "Contoso.Localization.Lines.LinesLocaleFileFormat";
    private const string LocaleFileFormatAttribute = "Forma.Framework.Localization.Files.LocaleFileFormatAttribute";
    private const string LocaleFileFormatReferenceAttribute = "Forma.Framework.Localization.LocaleFileFormatReferenceAttribute";

    public sealed class FormatPackage(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_carry_its_declaration_in_the_build_file_every_project_referencing_it_imports()
        {
            // Act
            var buildFile = XDocument.Parse(Encoding.UTF8.GetString(await projects.ReadPackageFileAsync("Contoso.Localization.Lines", "buildTransitive/Contoso.Localization.Lines.props")));
            var declarations = buildFile.Descendants().Where(element => element.Name.LocalName == "LocaleFileFormat").Select(element => (
                Extension: (string?)element.Attribute("Include"),
                Marker: Uri.UnescapeDataString((string?)element.Attribute("Marker") ?? string.Empty),
                ImplementationType: (string?)element.Attribute("ImplementationType")));

            // Assert — MSBuild reads the marker unescaped
            Assert.Equal([(".lines", @"(?m)^\$localization=", LinesFormat)], declarations);
        }

        [Fact]
        public async Task Should_declare_the_format_to_tools_in_its_assembly()
        {
            // Arrange
            using var assembly = new MemoryStream(await projects.ReadPackageFileAsync("Contoso.Localization.Lines", "lib/net11.0/Contoso.Localization.Lines.dll"));

            // Act
            var metadata = AssemblyMetadata.Read(assembly);

            // Assert
            Assert.Equal([$"{LinesFormat}, .lines"], metadata.GetAttributeArguments(LocaleFileFormatAttribute));
        }
    }

    public sealed class DirectReference(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_read_its_files_through_the_format_once_published_trimmed_carrying_no_JSON()
        {
            // Arrange — a console program referencing the format's package, its files written as lines and as JSON
            var published = await projects.PublishAsync("Contoso.Direct", "-r", RuntimeInformation.RuntimeIdentifier, "--self-contained", "-p:PublishTrimmed=true");

            // Act
            var output = await ConsumerProjects.RunApplicationAsync(published, "Contoso.Direct");

            // Assert — no format of JSON reached the program, so the JSON file's key stands in for its text
            Assert.Multiple(
                () => Assert.Equal(["Save=שמור", "Open=Open"], output),
                () => Assert.False(File.Exists(Path.Combine(published, "Forma.Framework.Localization.Json.dll"))));
        }
    }

    public sealed class TransitiveReference(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_read_its_files_and_the_library_s_through_the_format_the_library_s_package_brings()
        {
            // Arrange — a console program referencing a library whose package references the format's
            var published = await projects.PublishAsync("Contoso.Transitive");

            // Act
            var output = await ConsumerProjects.RunApplicationAsync(published, "Contoso.Transitive");

            // Assert
            Assert.Equal(["Save=שמור", "Hello=שלום"], output);
        }
    }

    public sealed class ExcludedBuildAssets(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_read_no_file_of_a_format_referenced_without_its_build_assets()
        {
            // Arrange — a console program referencing the format's package without its build assets
            var published = await projects.PublishAsync("Contoso.Excluded");

            // Act
            var output = await ConsumerProjects.RunApplicationAsync(published, "Contoso.Excluded");

            // Assert — the key stands in for its text
            Assert.Equal(["Save=Save"], output);
        }
    }

    public sealed class MixedFormats(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_read_each_file_through_the_format_its_extension_names()
        {
            // Arrange — a Web App referencing JSON's package, the format's and the library's, its files written as lines and as JSON
            var published = await projects.PublishAsync("Contoso.Mixed");

            // Act
            var output = await ConsumerProjects.RunApplicationAsync(published, "Contoso.Mixed");

            // Assert
            Assert.Equal(["Save=שמור", "Open=פתח", "Hello=שלום"], output);
        }
    }

    public sealed class OverlappingFormats(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_fail_the_build_where_two_packages_claim_one_extension_naming_both_formats()
        {
            // Act
            var result = await projects.RunDotnetAsync("build", projects.GetProjectPath("Contoso.Overlap"), "-c", "Release");

            // Assert
            Assert.Multiple(
                () => Assert.NotEqual(0, result.ExitCode),
                () => Assert.Contains("which claim the same files", result.Output, StringComparison.Ordinal),
                () => Assert.Contains(LinesFormat, result.Output, StringComparison.Ordinal),
                () => Assert.Contains("Fabrikam.Localization.Lines.LinesLocaleFileFormat", result.Output, StringComparison.Ordinal));
        }
    }

    public sealed class WebAssembly(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_record_the_format_embed_its_files_and_keep_its_constructor_once_published_carrying_no_JSON()
        {
            // Arrange — a WebAssembly client referencing the format's package, which its publish trims
            var published = await projects.PublishAsync("Contoso.Client");
            var framework = Path.Combine(published, "wwwroot", "_framework");

            // Act
            var client = AssemblyMetadata.Read(FindPublishedAssembly(framework, "Contoso.Client"));
            var format = AssemblyMetadata.Read(FindPublishedAssembly(framework, "Contoso.Localization.Lines"));

            // Assert
            Assert.Multiple(
                () => Assert.Equal([$"{LinesFormat}, .lines"], client.GetAttributeArguments(LocaleFileFormatReferenceAttribute)),
                () => Assert.Contains("Contoso.Client/.locales/he.lines", client.Resources),
                () => Assert.True(format.HasPublicParameterlessConstructor(LinesFormat)),
                () => Assert.Empty(Directory.EnumerateFiles(framework, "Forma.Framework.Localization.Json*")));
        }
    }

    public sealed class BlazorHybrid(ConsumerProjects projects)
    {
        [Fact]
        public async Task Should_record_the_format_and_embed_its_files()
        {
            // Arrange — a Blazor Hybrid application on WPF referencing the format's package
            var built = await projects.BuildAsync("Contoso.Hybrid");

            // Act
            var application = AssemblyMetadata.Read(Path.Combine(built, "Contoso.Hybrid.dll"));

            // Assert
            Assert.Multiple(
                () => Assert.Equal([$"{LinesFormat}, .lines"], application.GetAttributeArguments(LocaleFileFormatReferenceAttribute)),
                () => Assert.Contains("Contoso.Hybrid/.locales/he.lines", application.Resources));
        }
    }

    // The assembly a WebAssembly publish wrote for the name, which its file's name can carry with a fingerprint.
    private static string FindPublishedAssembly(string framework, string name)
    {
        var fileName = new Regex($@"^{Regex.Escape(name)}(\.[0-9a-z]+)?\.dll$", RegexOptions.CultureInvariant);
        var files = Directory.EnumerateFiles(framework, "*.dll").Where(file => fileName.IsMatch(Path.GetFileName(file))).ToList();

        return files is [var file] ? file : throw new InvalidOperationException($"{framework} holds {files.Count} assemblies named {name}.");
    }
}
