namespace Forma.Framework.Localization.Tests;

using System.Reflection;
using System.Reflection.Emit;

using Microsoft.Extensions.Logging;

public sealed class LocaleAssemblyLoaderTests
{
    public sealed class Loading
    {
        [Fact]
        public void Should_read_the_application_s_locales_from_the_entry_assembly()
        {
            // Arrange
            var entry = new FakeAssembly("Contoso.App");
            var library = new FakeAssembly("Contoso.Library") { Attributes = { new LocalePackAttribute("Contoso.Hebrew") } };

            // Act
            var applications = LocaleAssemblyLoader.GetApplicationAssemblies(entry, [entry, library]);

            // Assert
            Assert.Equal([entry], applications);
        }

        [Fact]
        public void Should_read_only_the_entry_assembly_where_its_build_marked_it_as_the_application()
        {
            // Arrange — a Web App's server, started as itself, beside its client, which its build marked too.
            var server = new FakeAssembly("Contoso.Server") { Attributes = { new LocaleApplicationAttribute("Contoso.Server") } };
            var client = new FakeAssembly("Contoso.Client") { Attributes = { new LocaleApplicationAttribute("Contoso.Client") } };

            // Act
            var applications = LocaleAssemblyLoader.GetApplicationAssemblies(server, [server, client]);

            // Assert
            Assert.Equal([server], applications);
        }

        [Fact]
        public void Should_read_the_application_its_build_marked_and_then_an_entry_assembly_its_build_did_not()
        {
            // Arrange — a test runner's assembly, which records a pack of its own, hosting the application it tests.
            var tests = new FakeAssembly("Contoso.App.Tests") { Attributes = { new LocalePackAttribute("Contoso.Spanish") } };
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleApplicationAttribute("Contoso.App"), new LocalePackAttribute("Contoso.Hebrew") } };
            var library = new FakeAssembly("Contoso.Library") { Attributes = { new LocalePackAttribute("Contoso.Spanish") } };

            // Act
            var applications = LocaleAssemblyLoader.GetApplicationAssemblies(tests, [tests, library, application]);

            // Assert
            Assert.Equal([application, tests], applications);
        }

        [Fact]
        public void Should_read_them_from_the_assembly_its_build_marked_as_the_application_where_the_runtime_names_no_entry()
        {
            // Arrange — on a runtime naming no entry assembly, as .NET for Android's: the application its build marked, a library recording
            // a pack for its own use, a client embedding files for another assembly and naming none, the framework, and a dynamic assembly.
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleApplicationAttribute("Contoso.App"), new LocalePackAttribute("Contoso.Hebrew") } };
            var library = new FakeAssembly("Contoso.Library") { Attributes = { new LocalePackAttribute("Contoso.Spanish") } };
            var client = new FakeAssembly("Contoso.Client") { Resources = { ["Contoso.Client/.locales/Contoso.Library/he.json"] = "{}" } };
            var framework = new FakeAssembly("System.Runtime") { Resources = { ["System.Runtime.Strings.resources"] = string.Empty } };
            var dynamic = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Contoso.Dynamic"), AssemblyBuilderAccess.Run);

            // Act
            var applications = LocaleAssemblyLoader.GetApplicationAssemblies(null, [library, framework, client, dynamic, application]);

            // Assert
            Assert.Equal([application], applications);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Should_keep_the_application_s_packs_in_its_order_whichever_assembly_loads_first(bool isLibraryFirst)
        {
            // Arrange — the application records a pack and the host names a second, which a library records for its own use; a later pack
            // overrides an earlier one, so the order decides which of two conflicting entries is read.
            using var loggerFactory = new FakeLoggerFactory();
            var recorded = typeof(LocalizationOptions).Assembly;
            var named = typeof(LocaleAssemblyLoaderTests).Assembly;
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleApplicationAttribute("Contoso.App"), new LocalePackAttribute(recorded.GetName().Name!) } };
            var library = new FakeAssembly("Contoso.Library") { Attributes = { new LocalePackAttribute(named.GetName().Name!) } };
            var options = new LocalizationOptions { LocalePacks = [named] };
            Assembly[] loaded = isLibraryFirst ? [library, application] : [application, library];

            // Act
            var configured = LocaleAssemblyLoader.GetApplicationAssemblies(null, loaded)
                .Aggregate(options, (recordedLocales, assembly) => recordedLocales.WithRecordedLocales(assembly, loggerFactory.CreateLogger("packs")));

            // Assert
            Assert.Equal([recorded, named], configured.LocalePacks);
        }

        [Fact]
        public void Should_name_each_pack_the_assembly_was_built_against_once_in_order()
        {
            // Arrange
            var assembly = new FakeAssembly("Contoso.App")
            {
                Attributes = { new LocalePackAttribute("Contoso.Hebrew"), new LocalePackAttribute("Contoso.Spanish"), new LocalePackAttribute("Contoso.Hebrew"), new LocalePackAttribute(" ") },
            };

            // Act
            var names = LocaleAssemblyLoader.GetPackNames(assembly);

            // Assert
            Assert.Equal(["Contoso.Hebrew", "Contoso.Spanish"], names);
        }

        [Fact]
        public void Should_load_a_pack_by_the_name_recorded()
        {
            // Arrange — the localization library stands in for a pack the runtime can load by name.
            using var loggerFactory = new FakeLoggerFactory();
            var assembly = new FakeAssembly("Contoso.App") { Attributes = { new LocalePackAttribute("Forma.Framework.Localization") } };

            // Act
            var packs = LocaleAssemblyLoader.LoadPacks(assembly, loggerFactory.CreateLogger("packs"));

            // Assert
            Assert.Equal("Forma.Framework.Localization", Assert.Single(packs).GetName().Name);
        }

        [Fact]
        public void Should_report_a_pack_that_cannot_be_loaded_and_leave_it_out()
        {
            // Arrange — a recorded pack whose assembly is missing, beside one that loads.
            using var loggerFactory = new FakeLoggerFactory();
            var assembly = new FakeAssembly("Contoso.App") { Attributes = { new LocalePackAttribute("Contoso.Missing"), new LocalePackAttribute("Forma.Framework.Localization") } };

            // Act
            var packs = LocaleAssemblyLoader.LoadPacks(assembly, loggerFactory.CreateLogger("packs"));

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Forma.Framework.Localization", Assert.Single(packs).GetName().Name),
                () => Assert.Equal(LogLevel.Warning, Assert.Single(loggerFactory.Entries).Level),
                () => Assert.Contains("Contoso.Missing", Assert.Single(loggerFactory.Entries).Message, StringComparison.Ordinal));
        }
    }

    public sealed class Formats
    {
        [Fact]
        public void Should_create_each_recorded_format_once()
        {
            // Arrange — one format recorded twice
            var application = new FakeAssembly("Contoso.App")
            {
                Attributes =
                {
                    new LocaleFileFormatReferenceAttribute(typeof(RecordedLocaleFileFormat), ".recorded"),
                    new LocaleFileFormatReferenceAttribute(typeof(RecordedLocaleFileFormat), ".recorded"),
                },
            };

            // Act
            var formats = LocaleAssemblyLoader.CreateFormats(application);

            // Assert
            Assert.IsType<RecordedLocaleFileFormat>(Assert.Single(formats));
        }

        [Theory]
        [InlineData(".yaml")]
        [InlineData(".RECORDED")]
        public void Should_refuse_a_recorded_format_whose_own_extension_differs_from_the_one_recorded_naming_both(string recorded)
        {
            // Arrange — a format item giving an extension the format doesn't read
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleFileFormatReferenceAttribute(typeof(RecordedLocaleFileFormat), recorded) } };

            // Act
            var exception = Assert.Throws<InvalidOperationException>(() => LocaleAssemblyLoader.CreateFormats(application));

            // Assert
            Assert.Multiple(
                () => Assert.Contains("'Contoso.App'", exception.Message, StringComparison.Ordinal),
                () => Assert.Contains($"'{typeof(RecordedLocaleFileFormat).FullName}'", exception.Message, StringComparison.Ordinal),
                () => Assert.Contains($"'{recorded}'", exception.Message, StringComparison.Ordinal),
                () => Assert.Contains("'.recorded'", exception.Message, StringComparison.Ordinal));
        }

        [Fact]
        public void Should_create_no_format_where_the_build_recorded_none()
        {
            // Act
            var formats = LocaleAssemblyLoader.CreateFormats(new FakeAssembly("Contoso.App"));

            // Assert
            Assert.Empty(formats);
        }

        [Fact]
        public void Should_refuse_a_recorded_type_that_isn_t_a_locale_file_format_naming_it_and_the_application()
        {
            // Arrange
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleFileFormatReferenceAttribute(typeof(Uri), ".uri") } };

            // Act
            var exception = Assert.Throws<InvalidOperationException>(() => LocaleAssemblyLoader.CreateFormats(application));

            // Assert
            Assert.Multiple(
                () => Assert.Contains("'Contoso.App'", exception.Message, StringComparison.Ordinal),
                () => Assert.Contains("'System.Uri'", exception.Message, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(typeof(FakeLocaleFileFormat))]
        [InlineData(typeof(ILocaleFileFormat))]
        public void Should_refuse_a_recorded_format_with_no_public_parameterless_constructor_naming_it_and_the_application(Type formatType)
        {
            // Arrange — a format whose one constructor takes an argument, and an interface
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleFileFormatReferenceAttribute(formatType, ".fake") } };

            // Act
            var exception = Assert.Throws<InvalidOperationException>(() => LocaleAssemblyLoader.CreateFormats(application));

            // Assert
            Assert.Multiple(
                () => Assert.Contains("'Contoso.App'", exception.Message, StringComparison.Ordinal),
                () => Assert.Contains($"'{formatType.FullName}'", exception.Message, StringComparison.Ordinal),
                () => Assert.Contains("no public parameterless constructor", exception.Message, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(typeof(FileNotFoundException))]
        [InlineData(typeof(FileLoadException))]
        [InlineData(typeof(TypeLoadException))]
        public void Should_refuse_a_recorded_format_whose_type_can_t_be_loaded_naming_the_application(Type failureType)
        {
            // Arrange — a record whose format's assembly the application wasn't deployed with
            var failure = (Exception)Activator.CreateInstance(failureType, "Could not load 'Contoso.Yaml'.")!;
            var application = new FakeAssembly("Contoso.App") { AttributeFailure = failure };

            // Act
            var exception = Assert.Throws<InvalidOperationException>(() => LocaleAssemblyLoader.CreateFormats(application));

            // Assert
            Assert.Multiple(
                () => Assert.Contains("'Contoso.App'", exception.Message, StringComparison.Ordinal),
                () => Assert.Same(failure, exception.InnerException));
        }

        [Fact]
        public void Should_refuse_a_recorded_format_whose_constructor_throws_with_what_it_threw()
        {
            // Arrange
            var application = new FakeAssembly("Contoso.App") { Attributes = { new LocaleFileFormatReferenceAttribute(typeof(FailingLocaleFileFormat), ".failing") } };

            // Act
            var exception = Assert.Throws<InvalidOperationException>(() => LocaleAssemblyLoader.CreateFormats(application));

            // Assert
            Assert.Multiple(
                () => Assert.Contains($"'{typeof(FailingLocaleFileFormat).FullName}'", exception.Message, StringComparison.Ordinal),
                () => Assert.Equal("The format can't be created.", Assert.IsType<InvalidOperationException>(exception.InnerException).Message));
        }
    }
}
