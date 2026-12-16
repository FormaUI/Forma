namespace Forma.Framework.Localization.Integration.Tests;

using Forma.Framework.Localization.Integration.Tests.Support;

using Xunit;

public sealed class LocalizationTargetsTests
{
    private const string LocaleReferenceAttribute = "Forma.Framework.Localization.LocaleReferenceAttribute";
    private const string LocaleApplicationAttribute = "Forma.Framework.Localization.LocaleApplicationAttribute";

    // What a server built on the Web SDK and a WebAssembly client declare, which is how the targets know an application.
    private const string Server = "<UsingMicrosoftNETSdkWeb>true</UsingMicrosoftNETSdkWeb>";
    private const string Client = "<UsingMicrosoftNETSdkBlazorWebAssembly>true</UsingMicrosoftNETSdkBlazorWebAssembly>";

    // A format of YAML files, declared in the build file its package would ship.
    private const string YamlFormatFile = "Contoso.Yaml/buildTransitive/Contoso.Yaml.targets";
    private const string YamlFormat = """<Project><ItemGroup><LocaleFileFormat Include=".yaml" Marker="(?m)^\$localization\s*:" /></ItemGroup></Project>""";

    public sealed class OwnFiles
    {
        [Fact]
        public async Task Should_embed_each_file_carrying_the_entry_once_under_the_name_its_path_forms()
        {
            // Arrange — a library's files in the default layout and one at a path its config would state
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Library/Components/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Library/Components/.locales/Toolbar.he.json");
            projects.WriteLocaleFile("Contoso.Library/Strings/App.he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal(
                [
                    (".locales/he.json", "Contoso.Library/.locales/he.json", "false"),
                    ("Components/.locales/Toolbar.he.json", "Contoso.Library/Components/.locales/Toolbar.he.json", "false"),
                    ("Components/.locales/he.json", "Contoso.Library/Components/.locales/he.json", "false"),
                    ("Strings/App.he.json", "Contoso.Library/Strings/App.he.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Fact]
        public async Task Should_embed_a_folder_and_a_dot_naming_one_namespace_under_names_of_their_own()
        {
            // Arrange — one file in a folder for its namespace, one with the namespace in its name
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/Uploads/UploadStatus.he.json");
            projects.WriteLocaleFile("Contoso.Library/Uploads.UploadStatus.he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal(
                [
                    ("Uploads.UploadStatus.he.json", "Contoso.Library/Uploads.UploadStatus.he.json", "false"),
                    ("Uploads/UploadStatus.he.json", "Contoso.Library/Uploads/UploadStatus.he.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Fact]
        public async Task Should_fail_where_an_item_of_the_project_s_own_embeds_a_file_under_a_locale_file_s_name()
        {
            // Arrange — the project embeds a file of its own under the name the build gives its root's locale file
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", items: """<EmbeddedResource Include="Strings\Other.json" LogicalName="Contoso.Library/.locales/he.json" WithCulture="false" />""");
            projects.WriteFile("Contoso.Library/Strings/Other.json", "{}");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "Build");

            // Assert
            Assert.Contains("Contoso.Library/.locales/he.json", failure, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_accept_files_whose_names_differ_however_their_layouts_place_them()
        {
            // Arrange — the root's file, a namespace's, a type's and a culture folder's, each named apart
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Library/Uploads/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Library/Uploads/.locales/UploadStatus.he.json");
            projects.WriteLocaleFile("Contoso.Library/.locales/he/Uploads.json");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Null(failure);
        }

        [Fact]
        public async Task Should_embed_the_files_in_the_folder_of_locale_files_its_config_names()
        {
            // Arrange — a folder of locale files named .strings, whose name starts with a dot as .locales does
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteFile("Contoso.Library/.locale.json", """{ /* the folder of locale files */ "localesDir": ".strings" }""");
            projects.WriteLocaleFile("Contoso.Library/.strings/he.json");
            projects.WriteLocaleFile("Contoso.Library/Uploads/.strings/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal(
                [
                    (".locale.json", "Contoso.Library/.locale.json", "false"),
                    (".strings/he.json", "Contoso.Library/.strings/he.json", "false"),
                    ("Uploads/.strings/he.json", "Contoso.Library/Uploads/.strings/he.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Fact]
        public async Task Should_leave_a_file_the_project_embeds_itself_to_its_own_item()
        {
            // Arrange
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", items: """<EmbeddedResource Include=".locales\he.json" LogicalName="Contoso.Strings.he.json" WithCulture="false" />""");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/he.json", "Contoso.Strings.he.json", "false")], resources);
        }

        [Fact]
        public async Task Should_keep_a_culture_folder_s_name_as_written()
        {
            // Arrange — culture folders in the root .locales, one of them regional, which the SDK's own naming would spell es_419
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/es/Accounts.Admin.json", "es");
            projects.WriteLocaleFile("Contoso.Library/.locales/es-419/Accounts.Admin.json", "es-419");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal(
                [
                    (".locales/es-419/Accounts.Admin.json", "Contoso.Library/.locales/es-419/Accounts.Admin.json", "false"),
                    (".locales/es/Accounts.Admin.json", "Contoso.Library/.locales/es/Accounts.Admin.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Fact]
        public async Task Should_embed_each_file_once_where_the_project_embeds_some_of_its_root_locales_itself()
        {
            // Arrange — a client keeping its own root file and a folder for another assembly in one .locales, with an item of its own for the files directly in a .locales
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Client", Client, """<EmbeddedResource Include="**\.locales\*.json" WithCulture="false" />""");
            projects.WriteLocaleFile("Contoso.Client/.locales/es.json", "es");
            projects.WriteLocaleFile("Contoso.Client/Layout/.locales/es.json", "es");
            projects.WriteLocaleFile("Contoso.Client/.locales/Forma.Blazor/Components/Bars/es.json", "es");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Client");

            // Assert
            Assert.Equal(
                [
                    (".locales/Forma.Blazor/Components/Bars/es.json", "Contoso.Client/.locales/Forma.Blazor/Components/Bars/es.json", "false"),
                    (".locales/es.json", "Contoso.Client..locales.es.json", "false"),
                    ("Layout/.locales/es.json", "Contoso.Client.Layout..locales.es.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }
    }

    public sealed class CopiedFiles
    {
        [Fact]
        public async Task Should_leave_a_file_the_project_copies_beside_its_output_to_its_own_item()
        {
            // Arrange — a folder of locale files the project copies beside its output, as a test reading a host's folder from disk does
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", items: """<Content Include="Hosts\**\*.json" CopyToOutputDirectory="PreserveNewest" />""");
            projects.WriteLocaleFile("Contoso.Library/Hosts/Contoso.Library/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");
            var content = await projects.GetContentAsync("Contoso.Library");

            // Assert
            Assert.Multiple(
                () => Assert.Empty(resources),
                () => Assert.Equal(["Hosts/Contoso.Library/he.json"], content));
        }

        [Fact]
        public async Task Should_embed_a_server_s_own_file_its_sdk_takes_as_content_and_leave_it_out_of_the_content()
        {
            // Arrange — a file at a path a config states, which the Web SDK takes as content by default
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Server", sdk: "Microsoft.NET.Sdk.Web");
            projects.WriteLocaleFile("Contoso.Server/Strings/App.he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Server");
            var content = await projects.GetContentAsync("Contoso.Server");

            // Assert
            Assert.Multiple(
                () => Assert.Equal([("Strings/App.he.json", "Contoso.Server/Strings/App.he.json", "false")], resources),
                () => Assert.DoesNotContain("Strings/App.he.json", content));
        }
    }

    public sealed class OtherAssembliesFiles
    {
        [Fact]
        public async Task Should_embed_an_application_s_files_for_another_assembly_as_its_own_are()
        {
            // Arrange
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Server", Server);
            projects.WriteLocaleFile("Contoso.Server/.locales/Forma.Blazor/Components/Bars/he.json");
            projects.WriteLocaleFile("Contoso.Server/.locales/Forma.Blazor/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Server");

            // Assert
            Assert.Equal(
                [
                    (".locales/Forma.Blazor/Components/Bars/he.json", "Contoso.Server/.locales/Forma.Blazor/Components/Bars/he.json", "false"),
                    (".locales/Forma.Blazor/he.json", "Contoso.Server/.locales/Forma.Blazor/he.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Fact]
        public async Task Should_embed_a_library_s_file_for_another_assembly_as_any_other()
        {
            // Arrange — a library's folder for another assembly, which the runtime reads only from an application
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/Forma.Blazor/Components/Bars/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/Forma.Blazor/Components/Bars/he.json", "Contoso.Library/.locales/Forma.Blazor/Components/Bars/he.json", "false")], resources);
        }
    }

    public sealed class Exclusions
    {
        [Fact]
        public async Task Should_leave_out_json_without_the_entry_the_build_output_and_folders_whose_names_start_with_a_dot()
        {
            // Arrange — a locale file beside JSON that isn't one, and locale files where no locale file belongs
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteFile("Contoso.Library/appsettings.json", """{ "Logging": { "LogLevel": { "Default": "Information" } } }""");
            projects.WriteLocaleFile("Contoso.Library/bin/Debug/he.json");
            projects.WriteLocaleFile("Contoso.Library/obj/he.json");
            projects.WriteLocaleFile("Contoso.Library/.vscode/he.json");
            projects.WriteLocaleFile("Contoso.Library/node_modules/contoso/.locales/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/he.json", "Contoso.Library/.locales/he.json", "false")], resources);
        }
    }

    public sealed class OtherFormats
    {
        [Fact]
        public async Task Should_embed_another_format_s_files_its_marker_finds_under_the_names_their_paths_form()
        {
            // Arrange — a JSON locale file, two of another format's, and a file of that format that isn't a locale file
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Library", imports: YamlFormatFile);
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteFile("Contoso.Library/.locales/he.yaml", YamlLocaleFile("he"));
            projects.WriteFile("Contoso.Library/Strings/App.es-419.yaml", YamlLocaleFile("es-419"));
            projects.WriteFile("Contoso.Library/pipeline.yaml", "steps:\n  - run: build\n");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal(
                [
                    (".locales/he.json", "Contoso.Library/.locales/he.json", "false"),
                    (".locales/he.yaml", "Contoso.Library/.locales/he.yaml", "false"),
                    ("Strings/App.es-419.yaml", "Contoso.Library/Strings/App.es-419.yaml", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Theory]
        [InlineData(".json")]
        [InlineData(".JSON")]
        [InlineData(".strings.json")]
        public async Task Should_fail_where_two_formats_claim_the_same_files_naming_the_file_that_declared_each(string extension)
        {
            // Arrange — a package's format whose files JSON's would claim too, in a project with no locale files
            using var projects = new FixtureProjects();
            projects.WriteFile("Contoso.Strings/buildTransitive/Contoso.Strings.targets", $"""<Project><ItemGroup><LocaleFileFormat Include="{extension}" Marker="^\$localization:" /></ItemGroup></Project>""");
            projects.WriteProject("Contoso.Library", imports: "Contoso.Strings/buildTransitive/Contoso.Strings.targets");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Multiple(
                () => Assert.Contains($"'{extension}'", failure, StringComparison.Ordinal),
                () => Assert.Contains("claim the same files", failure, StringComparison.Ordinal),
                () => Assert.Contains("Contoso.Strings.targets", failure, StringComparison.Ordinal),
                () => Assert.Contains("Forma.Framework.Localization.targets", failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_embed_no_file_where_no_format_is_declared()
        {
            // Arrange — a build file taking JSON's declaration away, as a project opting out of every format does
            using var projects = new FixtureProjects();
            projects.WriteFile("Contoso.Library/NoFormats.targets", """<Project><ItemGroup><LocaleFileFormat Remove="@(LocaleFileFormat)" /></ItemGroup></Project>""");
            projects.WriteProject("Contoso.Library", imports: "Contoso.Library/NoFormats.targets");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Empty(resources);
        }

        [Fact]
        public async Task Should_leave_a_file_whose_extension_differs_from_its_format_s_in_case_to_no_format()
        {
            // Arrange — a locale file whose extension the runtime, matching it as written, would never read
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Library/.locales/es.JSON", "es");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/he.json", "Contoso.Library/.locales/he.json", "false")], resources);
        }

        [Theory]
        [InlineData("yaml", "^\\$localization:", "isn't an extension")]
        [InlineData(".", "^\\$localization:", "isn't an extension")]
        [InlineData(".yaml", "", "with no Marker")]
        [InlineData(".yaml", "(", "isn't a regular expression")]
        public async Task Should_fail_where_a_format_declares_no_extension_or_no_marker_it_reads(string extension, string marker, string reason)
        {
            // Arrange — a project with no locale files
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", items: $"""<LocaleFileFormat Include="{extension}" Marker="{marker}" />""");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Contains(reason, failure, StringComparison.Ordinal);
        }
    }

    public sealed class Servers
    {
        [Fact]
        public async Task Should_record_the_client_a_server_references_whose_build_embeds_files_for_another_assembly()
        {
            // Arrange
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Client", Client);
            projects.WriteLocaleFile("Contoso.Client/.locales/Forma.Blazor/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" />""");

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleReferenceAttribute);

            // Assert
            Assert.Equal(["Contoso.Client"], named);
        }

        [Fact]
        public async Task Should_record_a_client_whose_build_embeds_its_own_strings_alone()
        {
            // Arrange
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Client", Client);
            projects.WriteLocaleFile("Contoso.Client/Components/.locales/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" />""");

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleReferenceAttribute);

            // Assert
            Assert.Equal(["Contoso.Client"], named);
        }

        [Fact]
        public async Task Should_record_nothing_for_a_client_with_no_locale_files_or_a_library()
        {
            // Arrange — a client with no locale files, and a library with some, which isn't an application
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Client", Client);
            projects.WriteProject("Contoso.Library");
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" /><ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""");

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleReferenceAttribute);

            // Assert
            Assert.Empty(named);
        }

        [Fact]
        public async Task Should_mark_an_application_with_the_root_namespace_its_files_are_named_under()
        {
            // Arrange — a server whose root namespace isn't its name
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Server", Server + "<RootNamespace>Contoso.Web</RootNamespace>");

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleApplicationAttribute);

            // Assert
            Assert.Equal(["\"Contoso.Web\""], named);
        }
    }

    public sealed class Packs
    {
        // What a pack of Hebrew declares.
        private const string HebrewPack = "<IsLocalePack>true</IsLocalePack><LocalePackCulture>he</LocalePackCulture>";

        [Fact]
        public async Task Should_accept_a_pack_s_files_whose_culture_a_folder_or_a_name_gives()
        {
            // Arrange — the culture in a name, in a folder before the assembly's name, and in a .locales folder
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor/Components/Bars/he.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/he/Forma.Blazor.Composer.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor.Explorer/.locales/he.json");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Locales.Hebrew", "CollectLocaleFiles");

            // Assert
            Assert.Null(failure);
        }

        [Fact]
        public async Task Should_embed_a_pack_s_files_under_their_paths_a_locales_folder_s_among_them()
        {
            // Arrange — the culture in a name, in a folder before the assembly's name, and in a .locales folder
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor/Components/Bars/he.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/he/Forma.Blazor.Composer.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor.Explorer/.locales/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Locales.Hebrew");

            // Assert
            Assert.Equal(
                [
                    ("Forma.Blazor.Explorer/.locales/he.json", "Forma.Blazor.Explorer/.locales/he.json", "false"),
                    ("Forma.Blazor/Components/Bars/he.json", "Forma.Blazor/Components/Bars/he.json", "false"),
                    ("he/Forma.Blazor.Composer.json", "he/Forma.Blazor.Composer.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }

        [Fact]
        public async Task Should_read_a_pack_s_folder_of_locale_files_as_locales_whatever_a_config_names()
        {
            // Arrange — a config naming another folder, which a pack, read by the runtime with .locales left out, has no use for
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack);
            projects.WriteFile("Contoso.Locales.Hebrew/.locale.json", """{ "localesDir": ".strings" }""");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor/.strings/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Locales.Hebrew");

            // Assert
            Assert.Equal(
                ["Forma.Blazor/.locales/he.json"],
                resources.Where(resource => resource.Path.EndsWith("he.json", StringComparison.Ordinal)).Select(resource => resource.Name));
        }

        [Fact]
        public async Task Should_refuse_a_pack_s_file_for_another_culture_or_for_none()
        {
            // Arrange — a Spanish folder, and a name with no culture at all
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor/he.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/es/Forma.Blazor.Composer.json", "es");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor.Explorer/Strings.json");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Locales.Hebrew", "CollectLocaleFiles");

            // Assert
            Assert.Multiple(
                () => Assert.Contains("Forma.Blazor.Composer.json", failure, StringComparison.Ordinal),
                () => Assert.Contains("Strings.json", failure, StringComparison.Ordinal),
                () => Assert.DoesNotContain(Path.Combine("Forma.Blazor", "he.json"), failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_hold_a_pack_s_files_of_another_format_to_its_cultures()
        {
            // Arrange — a file of the format for the pack's culture, and one for Spanish
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: YamlFormatFile);
            projects.WriteFile("Contoso.Locales.Hebrew/Forma.Blazor/he.yaml", YamlLocaleFile("he"));
            projects.WriteFile("Contoso.Locales.Hebrew/es/Forma.Blazor.Composer.yaml", YamlLocaleFile("es"));

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Locales.Hebrew", "CollectLocaleFiles");

            // Assert
            Assert.Multiple(
                () => Assert.Contains("Forma.Blazor.Composer.yaml", failure, StringComparison.Ordinal),
                () => Assert.DoesNotContain(Path.Combine("Forma.Blazor", "he.yaml"), failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_embed_a_pack_s_folder_and_dot_naming_one_namespace_under_names_of_their_own()
        {
            // Arrange — one file in a folder for each part of the namespace, one with the namespace in a folder's name
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor/Components/he.json");
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Forma.Blazor.Components/he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Locales.Hebrew");

            // Assert
            Assert.Equal(
                [
                    ("Forma.Blazor.Components/he.json", "Forma.Blazor.Components/he.json", "false"),
                    ("Forma.Blazor/Components/he.json", "Forma.Blazor/Components/he.json", "false"),
                ],
                resources.OrderBy(resource => resource.Path, StringComparer.Ordinal));
        }
    }

    // A locale file of the YAML format for the culture.
    private static string YamlLocaleFile(string culture)
        => $$"""
            $localization: "SchemaVersion: 1.0.0; Culture: {{culture}};"
            Save: Save
            """;
}
