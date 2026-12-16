namespace Forma.Framework.Localization.Runtime.Tests;

using Forma.Framework.Localization.Runtime.Tests.Fixtures;
using Forma.Tests.Localization.Rooted;

public sealed class HostFilesTests
{
    private static IStringLocale CreateLocale<T>(LocalizationOptions? options = null)
        => new StringLocaleFactory(options ?? new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()] }).Create(typeof(T));

    public sealed class Precedence
    {
        [Fact]
        public void Should_keep_the_assemblys_entry_when_no_host_file_names_it()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Open"];

            // Assert
            Assert.Equal("פתח", localized.Value);
        }

        [Fact]
        public void Should_prefer_the_roots_file_over_the_assemblys_entry()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("root file", localized.Value);
        }

        [Fact]
        public void Should_settle_a_key_a_parent_folders_file_and_the_roots_both_give_by_the_file_whose_name_sorts_last()
        {
            // Arrange — the host's root file and a parent folder's both localize the key, and the parent folder's name sorts last.
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Cancel"];

            // Assert
            Assert.Equal("parent folder file", localized.Value);
        }

        [Fact]
        public void Should_settle_a_key_every_host_file_gives_by_the_file_whose_name_sorts_last()
        {
            // Arrange — every one of the host's files localizes the key, and the type folder's name sorts after the others.
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Delete"];

            // Assert
            Assert.Equal("type folder file", localized.Value);
        }

        [Fact]
        public void Should_add_a_key_the_assembly_never_had()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Export"];

            // Assert
            Assert.Multiple(
                () => Assert.Equal("added", localized.Value),
                () => Assert.False(localized.ResourceNotFound));
        }

        [Fact]
        public void Should_prefer_a_host_file_directly_in_the_types_folder()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostDotted>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("host file in the folder itself", localized.Value);
        }

        [Fact]
        public void Should_keep_the_assemblys_entry_a_host_file_directly_in_the_folder_leaves_out()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostDotted>();

            // Act
            var localized = strings["Open"];

            // Assert
            Assert.Equal("embedded file", localized.Value);
        }
    }

    public sealed class Forms
    {
        [Fact]
        public void Should_read_a_host_file_named_for_the_type_directly_in_its_folder()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostNamed>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("host file named for the type", localized.Value);
        }

        [Fact]
        public void Should_read_a_rooted_section_from_a_host_file_in_an_unrelated_folder()
        {
            // Arrange — the file sits under a folder no type is named for, beside host files that cannot be read.
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostRooted>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("rooted host file", localized.Value);
        }
    }

    public sealed class RootNamespaces
    {
        private static IStringLocale CreateRootedLocale<T>()
            => CreateLocale<T>(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()], LocalesPath = "Hosts/Rooted" });

        [Fact]
        public void Should_lay_the_hosts_files_out_by_the_root_namespace_the_assembly_declares()
        {
            // Arrange
            using var culture = new CultureScope("es");
            var strings = CreateRootedLocale<RootedWidget>();

            // Act
            var localized = strings["Open"];

            // Assert
            Assert.Equal("type folder file under the assembly's root namespace", localized.Value);
        }

        [Fact]
        public void Should_read_the_roots_file_under_the_assemblys_root_namespace()
        {
            // Arrange
            using var culture = new CultureScope("es");
            var strings = CreateRootedLocale<RootedWidget>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("root file under the assembly's root namespace", localized.Value);
        }

        [Fact]
        public void Should_ignore_a_file_laid_out_by_the_full_name_the_root_namespace_shortens()
        {
            // Arrange
            using var culture = new CultureScope("es");
            var strings = CreateRootedLocale<RootedWidget>();

            // Act
            var localized = strings["Delete"];

            // Assert
            Assert.True(localized.ResourceNotFound);
        }
    }

    public sealed class Layout
    {
        [Fact]
        public void Should_read_a_section_nested_as_objects()
        {
            // Arrange
            using var culture = new CultureScope("es");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("Guardar", localized.Value);
        }

        [Fact]
        public void Should_lay_files_out_by_the_types_name_rather_than_the_embedded_folder()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<PathScoped>();

            // Act
            var localized = strings["Open"];

            // Assert
            Assert.Equal("type folder file", localized.Value);
        }

        [Fact]
        public void Should_lay_files_out_by_the_full_name_of_a_type_rooted_outside_the_assembly()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<Contoso.Widgets.ForeignRoot>();

            // Act
            var localized = strings["Open"];

            // Assert
            Assert.Equal("type folder file", localized.Value);
        }

        [Fact]
        public void Should_read_the_roots_file_from_the_root_itself()
        {
            // Arrange
            using var culture = new CultureScope("es");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Open"];

            // Assert
            Assert.Equal("root file in the root itself", localized.Value);
        }

        [Fact]
        public void Should_read_a_parent_folders_file_from_the_folder_itself()
        {
            // Arrange
            using var culture = new CultureScope("es");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Cancel"];

            // Assert
            Assert.Equal("parent folder file in the folder itself", localized.Value);
        }

        [Fact]
        public void Should_treat_a_null_value_as_the_key_itself()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var localized = strings["Reset"];

            // Assert
            Assert.Multiple(
                () => Assert.Equal("Reset", localized.Value),
                () => Assert.False(localized.ResourceNotFound));
        }
    }

    public sealed class Cultures
    {
        [Fact]
        public void Should_localize_a_culture_the_assembly_does_not_ship()
        {
            // Arrange
            using var culture = new CultureScope("fr");
            var strings = CreateLocale<HostLocalized>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("Enregistrer", localized.Value);
        }

        [Fact]
        public void Should_walk_a_regional_culture_up_to_the_hosts_file()
        {
            // Arrange
            using var culture = new CultureScope("fr-CA");
            var strings = CreateLocale<HostLocalized>();

            // Act
            var localized = strings["Save"];

            // Assert
            Assert.Equal("Enregistrer", localized.Value);
        }

        [Fact]
        public void Should_list_the_hosts_keys_among_all_strings()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>();

            // Act
            var names = strings.GetAllStrings(includeParentCultures: false).Select(text => text.Name).ToList();

            // Assert
            Assert.Multiple(
                () => Assert.Contains("Export", names),
                () => Assert.Contains("Open", names),
                () => Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count()));
        }
    }

    public sealed class Configuration
    {
        [Fact]
        public void Should_read_no_host_file_when_the_path_is_empty()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()], LocalesPath = string.Empty });

            // Act
            var localized = strings["Delete"];

            // Assert
            Assert.Equal("מחק", localized.Value);
        }

        [Fact]
        public void Should_read_no_host_file_when_the_folder_does_not_exist()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostOverridden>(new LocalizationOptions { LocaleFileFormats = [new JsonLocaleFileFormat()], LocalesPath = "nowhere" });

            // Act
            var localized = strings["Delete"];

            // Assert
            Assert.Equal("מחק", localized.Value);
        }
    }

    public sealed class Faults
    {
        [Fact]
        public void Should_reject_a_host_file_carrying_no_metadata()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostUnmarked>();

            // Act
            var thrown = Assert.Throws<LocalizationMetadataException>(() => strings["Save"]);

            // Assert
            Assert.Contains(Path.Combine("HostUnmarked", ".locales", "he.json"), thrown.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void Should_reject_a_value_that_is_not_text()
        {
            // Arrange
            using var culture = new CultureScope("he");
            var strings = CreateLocale<HostMistyped>();

            // Act
            var thrown = Assert.Throws<LocaleFileException>(() => strings["Save"]);

            // Assert
            Assert.Contains("'Save'", thrown.Message, StringComparison.Ordinal);
        }
    }
}
