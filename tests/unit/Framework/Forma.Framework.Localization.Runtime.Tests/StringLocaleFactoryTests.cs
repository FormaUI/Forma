namespace Forma.Framework.Localization.Runtime.Tests;

using Forma.Framework.Localization.Runtime.Tests.Fixtures;
using Forma.Tests.Localization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

public sealed class StringLocaleFactoryTests
{
    [Fact]
    public void Should_read_files_from_a_folder_by_the_path_its_settings_name()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act
        var localized = factory.Create(typeof(PathScoped))["Save"];

        // Assert
        Assert.Equal("שמור", localized.Value);
    }

    [Fact]
    public void Should_keep_reading_a_file_beside_its_type_outside_that_folder()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act
        var localized = factory.Create(typeof(Colocated))["Today"];

        // Assert
        Assert.Equal("היום", localized.Value);
    }

    [Fact]
    public void Should_return_the_same_locale_for_the_same_type()
    {
        // Arrange
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act
        var first = factory.Create(typeof(Colocated));
        var second = factory.Create(typeof(Colocated));

        // Assert
        Assert.Same(first, second);
    }

    [Fact]
    public void Should_create_a_locale_from_a_base_name_and_assembly()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act
        var localized = factory.Create("Fixtures.Colocated", typeof(Colocated).Assembly.GetName().Name!)["Today"];

        // Assert
        Assert.Equal("היום", localized.Value);
    }

    [Fact]
    public void Should_read_a_file_embedded_under_a_root_the_assembly_name_does_not_lead()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act
        var localized = factory.Create(typeof(Contoso.Widgets.ForeignRoot))["Today"];

        // Assert
        Assert.Equal("היום", localized.Value);
    }

    [Fact]
    public void Should_read_a_file_for_a_type_declared_without_a_namespace()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act
        var localized = factory.Create(typeof(GlobalRoot))["Today"];

        // Assert
        Assert.Equal("היום", localized.Value);
    }

    [Fact]
    public void Should_reject_a_null_resource_source()
    {
        // Arrange
        var factory = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] });

        // Act & Assert
        Assert.Throws<ArgumentNullException>(() => factory.Create(null!));
    }

    [Fact]
    public void Should_resolve_a_typed_locale_through_the_container()
    {
        // Arrange
        using var culture = new CultureScope("he");
        var services = new ServiceCollection().AddFormaLocalization(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] }).BuildServiceProvider();

        // Act
        var localized = services.GetRequiredService<IStringLocale<Colocated>>()["Today"];

        // Assert
        Assert.Equal("היום", localized.Value);
    }

    [Fact]
    public void Should_let_a_host_replace_the_factory()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton<IStringLocaleFactory>(new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()], RequireMatchingLocalization = true }));

        // Act
        using var provider = services.AddFormaLocalization(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] }).BuildServiceProvider();
        using var culture = new CultureScope("he");
        var strings = provider.GetRequiredService<IStringLocale<Colocated>>();

        // Assert — only the host's factory refuses a key no file localizes.
        Assert.Throws<LocalizationNotFoundException>(() => strings["No file localizes this"]);
    }

    public sealed class Formats
    {
        private const int EntryConflict = 4;
        private const int NoLocaleFileFormat = 10;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Should_read_each_file_through_the_format_its_extension_names_whatever_order_the_options_name_them_in(bool linesFirst)
        {
            // Arrange — the host's folder overrides one key in a file of lines, and the assembly's JSON file holds the rest
            using var culture = new CultureScope("he");
            using var folder = new TempDirectory("forma-locale-formats-");
            WriteHostFile(folder, "he.lines", "Save=lines file\n");
            var factory = new StringLocaleFactory(new LocalizationOptions { LocalesPath = folder.Root, LocaleFileFormats = InOrder(linesFirst) });

            // Act
            var strings = factory.Create(typeof(HostOverridden));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("lines file", strings["Save"].Value),
                () => Assert.Equal("פתח", strings["Open"].Value));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Should_let_a_later_source_win_whatever_format_either_is_written_in(bool linesFirst)
        {
            // Arrange — a pack gives the key in a file of lines, and the host's folder, a later source, in JSON
            using var culture = new CultureScope("he");
            using var folder = new TempDirectory("forma-locale-formats-");
            WriteHostFile(folder, "he.json", """{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": "host JSON" }""");
            var pack = new FakeAssembly("Contoso.Pack") { Resources = { ["Forma.Framework.Localization.Runtime.Tests.Fixtures.HostOverridden.he.lines"] = "Save=pack lines\nCancel=pack lines\n" } };
            var factory = new StringLocaleFactory(new LocalizationOptions { LocalesPath = folder.Root, LocalePacks = [pack], LocaleFileFormats = InOrder(linesFirst) });

            // Act
            var strings = factory.Create(typeof(HostOverridden));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("host JSON", strings["Save"].Value),
                () => Assert.Equal("pack lines", strings["Cancel"].Value));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Should_keep_the_text_of_the_file_whose_name_sorts_last_where_two_formats_give_an_entry_two_texts(bool linesFirst)
        {
            // Arrange — one source gives the key in a JSON file and in a file of lines, and he.lines sorts after he.json
            using var culture = new CultureScope("he");
            using var folder = new TempDirectory("forma-locale-formats-");
            WriteHostFile(folder, "he.json", """{ "$localization": "SchemaVersion: 1.0.0; Culture: he;", "Save": "json file" }""");
            WriteHostFile(folder, "he.lines", "Save=lines file\n");
            using var loggerFactory = new FakeLoggerFactory();
            var factory = new StringLocaleFactory(new LocalizationOptions { LocalesPath = folder.Root, LocaleFileFormats = InOrder(linesFirst) }, loggerFactory);

            // Act
            var localized = factory.Create(typeof(HostOverridden))["Save"];

            // Assert
            Assert.Multiple(
                () => Assert.Equal("lines file", localized.Value),
                () => Assert.Single(loggerFactory.Entries, entry => entry.EventId.Id == EntryConflict));
        }

        [Fact]
        public void Should_read_no_locale_file_where_its_options_name_no_format()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var factory = new StringLocaleFactory(new LocalizationOptions());

            // Act
            var localized = factory.Create(typeof(Colocated))["Today"];

            // Assert
            Assert.Equal("Today", localized.Value);
        }

        [Fact]
        public void Should_warn_once_created_where_its_options_name_no_format()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();

            // Act
            _ = new StringLocaleFactory(new LocalizationOptions(), loggerFactory);

            // Assert
            var entry = Assert.Single(loggerFactory.Entries);
            Assert.Multiple(
                () => Assert.Equal(LogLevel.Warning, entry.Level),
                () => Assert.Equal(NoLocaleFileFormat, entry.EventId.Id));
        }

        [Fact]
        public void Should_log_nothing_once_created_where_its_options_name_a_format()
        {
            // Arrange
            using var loggerFactory = new FakeLoggerFactory();

            // Act
            _ = new StringLocaleFactory(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] }, loggerFactory);

            // Assert
            Assert.Empty(loggerFactory.Entries);
        }

        private static ILocaleFileFormat[] InOrder(bool linesFirst)
            => linesFirst ? [new LineLocaleFileFormat(), new JsonLocaleFileFormat()] : [new JsonLocaleFileFormat(), new LineLocaleFileFormat()];

        // A file of the host's folder for HostOverridden's culture, where the folder lays the type's files out by its full name.
        private static void WriteHostFile(TempDirectory folder, string name, string content)
        {
            var typeFolder = Path.Combine(folder.Root, "Forma.Framework.Localization.Runtime.Tests", "Fixtures", "HostOverridden", ".locales");
            Directory.CreateDirectory(typeFolder);
            File.WriteAllText(Path.Combine(typeFolder, name), content);
        }
        // A format of lines, each a key, an equals sign and its text.
        private sealed class LineLocaleFileFormat : ILocaleFileFormat
        {
            public string Extension => ".lines";

            public LocaleFile Read(Stream stream, string fileName, string cultureName)
            {
                using var reader = new StreamReader(stream);
                var entries = reader.ReadToEnd()
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Split('=', 2))
                    .Select(parts => new KeyValuePair<string, string?>(parts[0], parts[1]))
                    .ToList();

                return new LocaleFile(new LocaleSection([], entries));
            }
        }
    }
}
