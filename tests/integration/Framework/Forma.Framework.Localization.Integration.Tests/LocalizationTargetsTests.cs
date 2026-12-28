namespace Forma.Framework.Localization.Integration.Tests;

using Forma.Framework.Localization.Integration.Tests.Support;

using Xunit;

public sealed class LocalizationTargetsTests
{
    private const string LocaleReferenceAttribute = "Forma.Framework.Localization.LocaleReferenceAttribute";
    private const string LocaleApplicationAttribute = "Forma.Framework.Localization.LocaleApplicationAttribute";
    private const string LocaleFileFormatReferenceAttribute = "Forma.Framework.Localization.LocaleFileFormatReferenceAttribute";
    private const string LocaleFileFormatAttribute = "Forma.Framework.Localization.Files.LocaleFileFormatAttribute";
    private const string LocalePackAttribute = "Forma.Framework.Localization.LocalePackAttribute";

    // The build file the JSON format's package carries.
    private const string JsonFormat = FixtureProjects.JsonFormat;

    // What a server built on the Web SDK and a WebAssembly client declare, which is how the targets know an application.
    private const string Server = "<UsingMicrosoftNETSdkWeb>true</UsingMicrosoftNETSdkWeb>";
    private const string Client = "<UsingMicrosoftNETSdkBlazorWebAssembly>true</UsingMicrosoftNETSdkBlazorWebAssembly>";

    // What a .NET MAUI project declares, with the MAUI workload's own build left out, which a machine without the workload lacks.
    private const string Maui = "<UseMaui>true</UseMaui><SkipMauiWorkloadManifest>true</SkipMauiWorkloadManifest>";

    // A format of YAML files, declared in its project file, and in the build file its package ships, which names the format's
    // assembly as the build writes it.
    private const string YamlDeclaration = """<LocaleFileFormat Include=".yaml" Marker="(?m)^\$localization\s*:" ImplementationType="Contoso.Yaml.YamlLocaleFileFormat" />""";
    private const string YamlFormatFile = "Contoso.Yaml.Package/buildTransitive/Contoso.Yaml.props";
    private const string YamlFormat = """<Project><ItemGroup><LocaleFileFormat Include=".yaml" Marker="(?m)^\$localization\s*:" ImplementationType="Contoso.Yaml.YamlLocaleFileFormat" AssemblyFileName="Contoso.Yaml.dll" /></ItemGroup></Project>""";

    public sealed class OwnFiles
    {
        [Fact]
        public async Task Should_embed_each_file_carrying_the_entry_once_under_the_name_its_path_forms()
        {
            // Arrange — a library's files in the default layout and one at a path its config would state
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", items: """<EmbeddedResource Include="Strings\Other.json" LogicalName="Contoso.Library/.locales/he.json" WithCulture="false" />""", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", items: """<EmbeddedResource Include=".locales\he.json" LogicalName="Contoso.Strings.he.json" WithCulture="false" />""", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Client", Client, """<EmbeddedResource Include="**\.locales\*.json" WithCulture="false" />""", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", items: """<Content Include="Hosts\**\*.json" CopyToOutputDirectory="PreserveNewest" />""", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Server", sdk: "Microsoft.NET.Sdk.Web", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Server", Server, imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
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

    public sealed class Formats
    {
        [Fact]
        public async Task Should_embed_each_declared_format_s_files_its_marker_finds_under_the_names_their_paths_form()
        {
            // Arrange — a JSON locale file, two of another format's, and a file of that format that isn't a locale file
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Library", imports: [JsonFormat, YamlFormatFile]);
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

        [Fact]
        public async Task Should_embed_a_file_of_a_format_whose_extension_the_sdk_compiles_as_written()
        {
            // Arrange — a format reading RESX's XML, an extension the SDK otherwise compiles into a binary stream
            const string Resx = """
                <?xml version="1.0" encoding="utf-8"?>
                <root>
                  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
                  <resheader name="version"><value>2.0</value></resheader>
                  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
                  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
                  <data name="$localization" xml:space="preserve"><value>SchemaVersion: 1.0.0; Culture: he;</value></data>
                  <data name="Hello" xml:space="preserve"><value>שלום</value></data>
                </root>
                """;
            using var projects = new FixtureProjects();
            projects.WriteFile("Contoso.Resx.Package/buildTransitive/Contoso.Resx.props", """<Project><ItemGroup><LocaleFileFormat Include=".resx" Marker="\$localization" ImplementationType="Contoso.Resx.ResxLocaleFileFormat" AssemblyFileName="Contoso.Resx.dll" /></ItemGroup></Project>""");
            projects.WriteProject("Contoso.Library", imports: "Contoso.Resx.Package/buildTransitive/Contoso.Resx.props");
            projects.WriteFile("Contoso.Library/.locales/Greeter.he.resx", Resx);

            // Act
            var embedded = await projects.GetEmbeddedResourceTextAsync("Contoso.Library", "Contoso.Library/.locales/Greeter.he.resx");

            // Assert
            Assert.Equal(Resx, embedded);
        }

        [Fact]
        public async Task Should_embed_no_file_where_no_format_is_declared()
        {
            // Arrange — a project that references no format, with a file JSON's format would read
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library");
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
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteLocaleFile("Contoso.Library/.locales/es.JSON", "es");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/he.json", "Contoso.Library/.locales/he.json", "false")], resources);
        }

        [Theory]
        [InlineData(".json")]
        [InlineData(".JSON")]
        [InlineData(".strings.json")]
        public async Task Should_fail_where_two_formats_claim_the_same_files_naming_the_file_and_type_of_each(string extension)
        {
            // Arrange — a package's format whose files JSON's would claim too, in a project with no locale files
            using var projects = new FixtureProjects();
            projects.WriteFile("Contoso.Strings/buildTransitive/Contoso.Strings.targets", $"""<Project><ItemGroup><LocaleFileFormat Include="{extension}" Marker="^\$localization:" ImplementationType="Contoso.Strings.StringsLocaleFileFormat" /></ItemGroup></Project>""");
            projects.WriteProject("Contoso.Library", imports: [JsonFormat, "Contoso.Strings/buildTransitive/Contoso.Strings.targets"]);

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Multiple(
                () => Assert.Contains($"'{extension}'", failure, StringComparison.Ordinal),
                () => Assert.Contains("claim the same files", failure, StringComparison.Ordinal),
                () => Assert.Contains("Contoso.Strings.targets", failure, StringComparison.Ordinal),
                () => Assert.Contains("Contoso.Strings.StringsLocaleFileFormat", failure, StringComparison.Ordinal),
                () => Assert.Contains("formaui-net.Framework.Localization.Json.props", failure, StringComparison.Ordinal),
                () => Assert.Contains("Forma.Framework.Localization.Json.JsonLocaleFileFormat", failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_fail_where_two_declarations_of_one_extension_name_different_types()
        {
            // Arrange — two packages, each reading YAML files through a type of its own
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteFile("Fabrikam.Yaml/buildTransitive/Fabrikam.Yaml.props", YamlFormat.Replace("Contoso.Yaml.", "Fabrikam.Yaml.", StringComparison.Ordinal));
            projects.WriteProject("Contoso.Library", imports: [YamlFormatFile, "Fabrikam.Yaml/buildTransitive/Fabrikam.Yaml.props"]);

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Multiple(
                () => Assert.Contains("claim the same files", failure, StringComparison.Ordinal),
                () => Assert.Contains("Contoso.Yaml.YamlLocaleFileFormat", failure, StringComparison.Ordinal),
                () => Assert.Contains("Fabrikam.Yaml.YamlLocaleFileFormat", failure, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("yaml", "^\\$localization:", "Contoso.Yaml.YamlLocaleFileFormat", "isn't an extension")]
        [InlineData(".", "^\\$localization:", "Contoso.Yaml.YamlLocaleFileFormat", "isn't an extension")]
        [InlineData(".yaml", "^\\$localization:", "", "with no ImplementationType")]
        [InlineData(".yaml", "^\\$localization:", "Contoso Yaml", "isn't a type's full name")]
        [InlineData(".yaml", "^\\$localization:", "Contoso..Yaml", "isn't a type's full name")]
        [InlineData(".yaml", "^\\$localization:", "Contoso.Yaml.Format+Nested", "isn't a type's full name")]
        [InlineData(".yaml", "", "Contoso.Yaml.YamlLocaleFileFormat", "with no Marker")]
        [InlineData(".yaml", "(", "Contoso.Yaml.YamlLocaleFileFormat", "isn't a regular expression")]
        public async Task Should_fail_where_a_format_declares_no_extension_implementation_type_or_marker_it_reads(string extension, string marker, string implementationType, string reason)
        {
            // Arrange — a project with no locale files
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", items: $"""<LocaleFileFormat Include="{extension}" Marker="{marker}" ImplementationType="{implementationType}" />""");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Contains(reason, failure, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_embed_a_file_of_a_format_whose_extension_the_sdk_compiles_outside_a_dot_folder_as_written()
        {
            // Arrange — a RESX locale file where the SDK's own items take every .resx file to compile it
            using var projects = new FixtureProjects();
            projects.WriteFile("Contoso.Resx.Package/buildTransitive/Contoso.Resx.props", """<Project><ItemGroup><LocaleFileFormat Include=".resx" Marker="\$localization" ImplementationType="Contoso.Resx.ResxLocaleFileFormat" AssemblyFileName="Contoso.Resx.dll" /></ItemGroup></Project>""");
            projects.WriteProject("Contoso.Library", imports: "Contoso.Resx.Package/buildTransitive/Contoso.Resx.props");
            projects.WriteFile("Contoso.Library/Strings/Greeter.he.resx", """<root><data name="$localization"><value>SchemaVersion: 1.0.0; Culture: he;</value></data></root>""");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([("Strings/Greeter.he.resx", "Contoso.Library/Strings/Greeter.he.resx", "false")], resources);
        }

        [Fact]
        public async Task Should_fail_where_two_declarations_of_one_type_name_different_extensions()
        {
            // Arrange — a second package declaring the YAML format's type for another extension, which its Extension can't be
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteFile("Contoso.Yml/buildTransitive/Contoso.Yml.props", YamlFormat.Replace("\".yaml\"", "\".yml\"", StringComparison.Ordinal));
            projects.WriteProject("Contoso.Library", imports: [YamlFormatFile, "Contoso.Yml/buildTransitive/Contoso.Yml.props"]);

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Library", "CollectLocaleFiles");

            // Assert
            Assert.Multiple(
                () => Assert.Contains("'.yaml'", failure, StringComparison.Ordinal),
                () => Assert.Contains("'.yml'", failure, StringComparison.Ordinal),
                () => Assert.Contains("Contoso.Yaml.props", failure, StringComparison.Ordinal),
                () => Assert.Contains("Contoso.Yml.props", failure, StringComparison.Ordinal),
                () => Assert.Contains("reads one extension", failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_read_a_marker_holding_a_percent_sign_as_written()
        {
            // Arrange — a marker matching a literal "%41", which MSBuild would read as an escaped "A"
            using var projects = new FixtureProjects();
            projects.WriteFile("Contoso.Lines/buildTransitive/Contoso.Lines.props", """<Project><ItemGroup><LocaleFileFormat Include=".lines" Marker="%2541localization" ImplementationType="Contoso.Lines.LinesLocaleFileFormat" AssemblyFileName="Contoso.Lines.dll" /></ItemGroup></Project>""");
            projects.WriteProject("Contoso.Library", imports: "Contoso.Lines/buildTransitive/Contoso.Lines.props");
            projects.WriteFile("Contoso.Library/.locales/he.lines", "%41localization: he\n");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/he.lines", "Contoso.Library/.locales/he.lines", "false")], resources);
        }

        [Fact]
        public async Task Should_embed_a_file_whose_name_holds_a_percent_sign_under_its_name_as_written()
        {
            // Arrange — a name MSBuild would read "%41" in as an escaped "A"
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Library/.locales/Save%41.he.json");

            // Act
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Library");

            // Assert
            Assert.Equal([(".locales/Save%41.he.json", "Contoso.Library/.locales/Save%41.he.json", "false")], resources);
        }
    }

    public sealed class FormatRecords
    {
        [Fact]
        public async Task Should_record_every_format_in_an_application_with_its_extension()
        {
            // Arrange — a server referencing the JSON format's package and another format's
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Server", Server, imports: [JsonFormat, YamlFormatFile]);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);
            var typeNames = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute, "_Parameter1_TypeName");
            var extensions = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute, "_Parameter2");

            // Assert — the first argument is a type, which the attribute's code names with typeof
            Assert.Multiple(
                () => Assert.Equal(["Forma.Framework.Localization.Json.JsonLocaleFileFormat", "Contoso.Yaml.YamlLocaleFileFormat"], types),
                () => Assert.Equal(["System.Type", "System.Type"], typeNames),
                () => Assert.Equal([".json", ".yaml"], extensions));
        }

        [Fact]
        public async Task Should_record_a_format_once_where_several_files_declare_it_alike()
        {
            // Arrange — a server reaching one declaration through two packages' build files
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteFile("Fabrikam.Localization/buildTransitive/Fabrikam.Localization.props", YamlFormat);
            projects.WriteProject("Contoso.Server", Server, imports: [YamlFormatFile, "Fabrikam.Localization/buildTransitive/Fabrikam.Localization.props"]);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);

            // Assert
            Assert.Equal(["Contoso.Yaml.YamlLocaleFileFormat"], types);
        }

        [Theory]
        [InlineData("Exe")]
        [InlineData("WinExe")]
        public async Task Should_record_every_format_in_an_executable_the_runtime_reads_as_the_entry_assembly(string outputType)
        {
            // Arrange — an executable that is no application, as a console program and a test runner's are
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Tool", $"<OutputType>{outputType}</OutputType>", imports: JsonFormat);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Tool", LocaleFileFormatReferenceAttribute);
            var marks = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Tool", LocaleApplicationAttribute);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Forma.Framework.Localization.Json.JsonLocaleFileFormat"], types),
                () => Assert.Empty(marks));
        }

        [Theory]
        [InlineData("<OutputType>Exe</OutputType>")]
        [InlineData("<OutputType>WinExe</OutputType>")]
        [InlineData("<AndroidApplication>true</AndroidApplication>")]
        public async Task Should_mark_a_maui_application_referencing_no_web_view_and_record_every_format_in_it(string output)
        {
            // Arrange — a .NET MAUI application as each platform builds it, Android's compiling its code as a library
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.App", Maui + output, imports: JsonFormat);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.App", LocaleFileFormatReferenceAttribute);
            var marks = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.App", LocaleApplicationAttribute);

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Forma.Framework.Localization.Json.JsonLocaleFileFormat"], types),
                () => Assert.Equal(["\"Contoso.App\""], marks));
        }

        [Fact]
        public async Task Should_mark_no_maui_library_and_record_no_format_in_it()
        {
            // Arrange — a .NET MAUI class library, as an application's shared code is
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Core", Maui, imports: JsonFormat);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Core", LocaleFileFormatReferenceAttribute);
            var marks = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Core", LocaleApplicationAttribute);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(types),
                () => Assert.Empty(marks));
        }

        [Fact]
        public async Task Should_record_no_format_reference_in_a_library_and_no_format_it_doesn_t_declare_itself()
        {
            // Arrange — a library whose own locale files are a package's format
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Library", imports: YamlFormatFile);
            projects.WriteFile("Contoso.Library/.locales/he.yaml", YamlLocaleFile("he"));

            // Act
            var references = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Library", LocaleFileFormatReferenceAttribute);
            var declarations = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Library", LocaleFileFormatAttribute);

            // Assert
            Assert.Multiple(
                () => Assert.Empty(references),
                () => Assert.Empty(declarations));
        }

        [Fact]
        public async Task Should_declare_a_format_its_project_file_declares_in_its_assembly_once()
        {
            // Arrange — a format's own project, whose declaration also reaches it through a package's build file
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration, imports: YamlFormatFile);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Yaml", LocaleFileFormatAttribute);
            var typeNames = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Yaml", LocaleFileFormatAttribute, "_Parameter1_TypeName");
            var extensions = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Yaml", LocaleFileFormatAttribute, "_Parameter2");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Contoso.Yaml.YamlLocaleFileFormat"], types),
                () => Assert.Equal(["System.Type"], typeNames),
                () => Assert.Equal([".yaml"], extensions));
        }
    }

    public sealed class ReferencedFormats
    {
        // The format's type and the attributes its project and an executable referencing it record, which they compile against.
        private const string RecordedTypes = """
            namespace Forma.Framework.Localization
            {
                public sealed class LocaleFileFormatReferenceAttribute : System.Attribute
                {
                    public LocaleFileFormatReferenceAttribute(System.Type implementationType, string extension) { }
                }
            }

            namespace Forma.Framework.Localization.Files
            {
                public sealed class LocaleFileFormatAttribute : System.Attribute
                {
                    public LocaleFileFormatAttribute(System.Type implementationType, string extension) { }
                }
            }

            namespace Contoso.Yaml
            {
                public sealed class YamlLocaleFileFormat { }
            }
            """;

        [Fact]
        public async Task Should_read_the_formats_a_referenced_project_declares_without_building_it()
        {
            // Arrange — a server referencing a format's project, with a locale file of the format
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteFile("Contoso.Server/.locales/he.yaml", YamlLocaleFile("he"));

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Server");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Contoso.Yaml.YamlLocaleFileFormat"], types),
                () => Assert.Equal([(".locales/he.yaml", "Contoso.Server/.locales/he.yaml", "false")], resources),
                () => Assert.False(projects.HasBuildOutput("Contoso.Yaml")));
        }

        [Fact]
        public async Task Should_read_a_format_a_referenced_project_takes_from_its_own_reference()
        {
            // Arrange — a server referencing a library that references a format's project
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteProject("Contoso.Library", items: """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""");

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);

            // Assert
            Assert.Equal(["Contoso.Yaml.YamlLocaleFileFormat"], types);
        }

        [Fact]
        public async Task Should_take_no_format_from_a_project_referenced_without_its_assembly()
        {
            // Arrange — a server referencing a format's project for its build alone, with a locale file of the format
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" ReferenceOutputAssembly="false" />""");
            projects.WriteFile("Contoso.Server/.locales/he.yaml", YamlLocaleFile("he"));

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Server");

            // Assert
            Assert.Multiple(
                () => Assert.Empty(types),
                () => Assert.Empty(resources));
        }

        [Fact]
        public async Task Should_build_an_executable_compiling_against_every_format_it_records()
        {
            // Arrange — a tool referencing a library that references a format's project
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteFile("Contoso.Yaml/YamlLocaleFileFormat.cs", RecordedTypes);
            projects.WriteProject("Contoso.Library", items: """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteProject("Contoso.Tool", "<OutputType>Exe</OutputType>", """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""");
            projects.WriteFile("Contoso.Tool/Program.cs", "System.Console.WriteLine();");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Tool", "Build");

            // Assert
            Assert.Null(failure);
        }

        [Fact]
        public async Task Should_build_an_executable_whose_compile_knows_its_references_by_their_files_alone()
        {
            // Arrange — a tool referencing a library that references a format's project, its references stripped to their
            // files before it compiles, as WPF's temporary assembly's are
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteFile("Contoso.Yaml/YamlLocaleFileFormat.cs", RecordedTypes);
            projects.WriteProject("Contoso.Library", items: """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteFile("Contoso.Tool/BareReferences.targets", """
                <Project>
                    <Target Name="StripReferences" AfterTargets="ResolveAssemblyReferences">
                        <ItemGroup>
                            <_BareReference Include="%(ReferencePath.FullPath)" />
                            <ReferencePath Remove="@(ReferencePath)" />
                            <ReferencePath Include="@(_BareReference)" />
                        </ItemGroup>
                    </Target>
                </Project>
                """);
            projects.WriteProject("Contoso.Tool", "<OutputType>Exe</OutputType>", """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""", imports: "Contoso.Tool/BareReferences.targets");
            projects.WriteFile("Contoso.Tool/Program.cs", "System.Console.WriteLine();");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Tool", "Build");

            // Assert
            Assert.Null(failure);
        }

        [Fact]
        public async Task Should_fail_naming_the_format_s_project_where_the_compile_doesn_t_reach_its_assembly()
        {
            // Arrange — a tool whose compile takes a library alone, not the format's project the library references
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteFile("Contoso.Yaml/YamlLocaleFileFormat.cs", RecordedTypes);
            projects.WriteProject("Contoso.Library", items: """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteProject("Contoso.Tool", "<OutputType>Exe</OutputType><DisableTransitiveProjectReferences>true</DisableTransitiveProjectReferences>", """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""");
            projects.WriteFile("Contoso.Tool/Program.cs", "System.Console.WriteLine();");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Tool", "Build");

            // Assert — the build stops before the compiler meets the format's type
            Assert.Multiple(
                () => Assert.Contains("Contoso.Yaml.YamlLocaleFileFormat", failure, StringComparison.Ordinal),
                () => Assert.Contains($"Contoso.Yaml{Path.DirectorySeparatorChar}Contoso.Yaml.csproj from the project.", failure, StringComparison.Ordinal),
                () => Assert.DoesNotContain("CS0246", failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_fail_naming_the_format_s_package_where_the_compile_doesn_t_reach_its_assembly()
        {
            // Arrange — a tool referencing a library that takes a format's package, whose assembly the tool doesn't compile against
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Library", imports: YamlFormatFile);
            projects.WriteProject("Contoso.Tool", "<OutputType>Exe</OutputType>", """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""");
            projects.WriteFile("Contoso.Tool/Program.cs", "System.Console.WriteLine();");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Tool", "Build");

            // Assert — the build stops before the compiler meets the format's type
            Assert.Multiple(
                () => Assert.Contains("Contoso.Yaml.YamlLocaleFileFormat, which the package Contoso.Yaml declares", failure, StringComparison.Ordinal),
                () => Assert.Contains("Reference Contoso.Yaml from the project.", failure, StringComparison.Ordinal),
                () => Assert.DoesNotContain("CS0246", failure, StringComparison.Ordinal));
        }

        [Fact]
        public async Task Should_read_a_format_once_where_a_package_and_a_referenced_project_both_bring_it()
        {
            // Arrange — a server referencing a format's package, and a library whose project declares the same format
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""", imports: [JsonFormat, YamlFormatFile]);

            // Act
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);

            // Assert
            Assert.Equal(["Forma.Framework.Localization.Json.JsonLocaleFileFormat", "Contoso.Yaml.YamlLocaleFileFormat"], types);
        }
    }

    public sealed class PackagedFormats
    {
        // A marker carrying the characters MSBuild reads in a build file, which the package's build file escapes.
        private const string EscapedDeclaration = """<LocaleFileFormat Include=".yaml" Marker="(?m)^\$localization\s*:(?=[^;]*;)" ImplementationType="Contoso.Yaml.YamlLocaleFileFormat" />""";

        // The attribute a format's build writes and the type it names, which a format's project compiles against.
        private const string FormatSources = """
            namespace Forma.Framework.Localization.Files
            {
                public sealed class LocaleFileFormatAttribute : System.Attribute
                {
                    public LocaleFileFormatAttribute(System.Type implementationType, string extension) { }
                }
            }

            namespace Contoso.Yaml
            {
                public sealed class YamlLocaleFileFormat { }
            }
            """;

        [Fact]
        public async Task Should_pack_the_formats_its_project_file_declares_for_every_project_referencing_its_package()
        {
            // Arrange — a format's project, compiling against the attribute its build writes and the type it names
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: EscapedDeclaration);
            projects.WriteFile("Contoso.Yaml/YamlLocaleFileFormat.cs", FormatSources);

            // Act — pack, then build a server that imports the package's build file as NuGet would
            var files = await projects.GetPackageBuildFilesAsync("Contoso.Yaml");
            projects.WriteFile("Contoso.Yaml.Package/buildTransitive/Contoso.Yaml.props", files["buildTransitive/Contoso.Yaml.props"]);
            projects.WriteProject("Contoso.Server", Server, imports: "Contoso.Yaml.Package/buildTransitive/Contoso.Yaml.props");
            projects.WriteFile("Contoso.Server/.locales/he.yaml", YamlLocaleFile("he"));
            var types = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute);
            var extensions = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleFileFormatReferenceAttribute, "_Parameter2");
            var resources = await projects.GetEmbeddedResourcesAsync("Contoso.Server");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["buildTransitive/Contoso.Yaml.props"], files.Keys),
                () => Assert.Contains("""AssemblyFileName="Contoso.Yaml.dll" """, files["buildTransitive/Contoso.Yaml.props"], StringComparison.Ordinal),
                () => Assert.Equal(["Contoso.Yaml.YamlLocaleFileFormat"], types),
                () => Assert.Equal([".yaml"], extensions),
                () => Assert.Equal([(".locales/he.yaml", "Contoso.Server/.locales/he.yaml", "false")], resources));
        }

        [Fact]
        public async Task Should_pack_one_build_file_for_a_format_project_targeting_several_frameworks()
        {
            // Arrange — a format's project whose build for each framework resolves the format
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", "<TargetFramework></TargetFramework><TargetFrameworks>net11.0;net11.0-windows</TargetFrameworks><EnableWindowsTargeting>true</EnableWindowsTargeting>", EscapedDeclaration);
            projects.WriteFile("Contoso.Yaml/YamlLocaleFileFormat.cs", FormatSources);

            // Act
            var files = await projects.GetPackageBuildFilesAsync("Contoso.Yaml");

            // Assert
            Assert.Equal(["buildTransitive/Contoso.Yaml.props"], files.Keys);
        }

        [Fact]
        public async Task Should_pack_no_format_its_project_file_doesn_t_declare()
        {
            // Arrange — a library whose locale files are a package's format
            using var projects = new FixtureProjects();
            projects.WriteFile(YamlFormatFile, YamlFormat);
            projects.WriteProject("Contoso.Library", imports: YamlFormatFile);
            projects.WriteFile("Contoso.Library/.locales/he.yaml", YamlLocaleFile("he"));

            // Act
            var files = await projects.GetPackageBuildFilesAsync("Contoso.Library");

            // Assert
            Assert.Empty(files);
        }
    }

    public sealed class Servers
    {
        [Fact]
        public async Task Should_record_the_client_a_server_references_whose_build_embeds_files_for_another_assembly()
        {
            // Arrange
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Client", Client, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Client/.locales/Forma.Blazor/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" />""", imports: JsonFormat);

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
            projects.WriteProject("Contoso.Client", Client, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Client/Components/.locales/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" />""", imports: JsonFormat);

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
            projects.WriteProject("Contoso.Client", Client, imports: JsonFormat);
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" /><ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""", imports: JsonFormat);

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocaleReferenceAttribute);

            // Assert
            Assert.Empty(named);
        }

        [Fact]
        public async Task Should_record_no_client_a_server_references_without_its_assembly()
        {
            // Arrange — a client embedding files for another assembly, whose assembly the server leaves out of its own output
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Client", Client, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Client/.locales/Forma.Blazor/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Client\Contoso.Client.csproj" ReferenceOutputAssembly="false" />""", imports: JsonFormat);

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
            projects.WriteProject("Contoso.Server", Server + "<RootNamespace>Contoso.Web</RootNamespace>", imports: JsonFormat);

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
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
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
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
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
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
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
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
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
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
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

        [Fact]
        public async Task Should_record_and_root_a_pack_an_application_references_as_a_project()
        {
            // Arrange — a server referencing the pack's project, which imports no build file from it
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Contoso.Catalog/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Locales.Hebrew\Contoso.Locales.Hebrew.csproj" />""", imports: JsonFormat);

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocalePackAttribute);
            var rooted = await projects.GetItemIdentitiesAsync("Contoso.Server", "GetAssemblyAttributes", "TrimmerRootAssembly");

            // Assert
            Assert.Multiple(
                () => Assert.Equal(["Contoso.Locales.Hebrew"], named),
                () => Assert.Contains("Contoso.Locales.Hebrew", rooted));
        }

        [Fact]
        public async Task Should_root_a_pack_an_application_references_as_a_project_in_a_publish_that_compiles_nothing()
        {
            // Arrange — a server whose publish trims without compiling, as a server publishing its client does
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Contoso.Catalog/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Locales.Hebrew\Contoso.Locales.Hebrew.csproj" />""", imports: JsonFormat);

            // Act
            var rooted = await projects.GetItemIdentitiesAsync("Contoso.Server", "PrepareForPublish", "TrimmerRootAssembly");

            // Assert
            Assert.Contains("Contoso.Locales.Hebrew", rooted);
        }

        [Fact]
        public async Task Should_record_no_pack_a_project_references_without_its_assembly()
        {
            // Arrange
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Contoso.Catalog/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Locales.Hebrew\Contoso.Locales.Hebrew.csproj" ReferenceOutputAssembly="false" />""", imports: JsonFormat);

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocalePackAttribute);
            var rooted = await projects.GetItemIdentitiesAsync("Contoso.Server", "GetAssemblyAttributes", "TrimmerRootAssembly");

            // Assert
            Assert.Multiple(
                () => Assert.Empty(named),
                () => Assert.DoesNotContain("Contoso.Locales.Hebrew", rooted));
        }

        [Fact]
        public async Task Should_refuse_a_pack_that_embeds_no_locale_file()
        {
            // Arrange — a pack referencing no format, so no format reads its file
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Contoso.Catalog/he.json");

            // Act
            var failure = await projects.GetFailureAsync("Contoso.Locales.Hebrew", "CollectLocaleFiles");

            // Assert
            Assert.Contains("embeds no locale file", failure, StringComparison.Ordinal);
        }

        [Fact]
        public async Task Should_record_no_pack_a_referenced_library_references()
        {
            // Arrange — a server referencing a library, which references the pack's project and is stamped with it itself
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Locales.Hebrew", HebrewPack, imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Locales.Hebrew/Contoso.Catalog/he.json");
            projects.WriteProject("Contoso.Library", items: """<ProjectReference Include="..\Contoso.Locales.Hebrew\Contoso.Locales.Hebrew.csproj" />""", imports: JsonFormat);
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""", imports: JsonFormat);

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocalePackAttribute);

            // Assert
            Assert.Empty(named);
        }

        [Fact]
        public async Task Should_record_no_pack_for_a_referenced_project_that_isn_t_one()
        {
            // Arrange — a server referencing a library with locale files of its own
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Library", imports: JsonFormat);
            projects.WriteLocaleFile("Contoso.Library/.locales/he.json");
            projects.WriteProject("Contoso.Server", Server, """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" />""", imports: JsonFormat);

            // Act
            var named = await projects.GetAssemblyAttributeArgumentsAsync("Contoso.Server", LocalePackAttribute);
            var rooted = await projects.GetItemIdentitiesAsync("Contoso.Server", "GetAssemblyAttributes", "TrimmerRootAssembly");

            // Assert
            Assert.Multiple(
                () => Assert.Empty(named),
                () => Assert.DoesNotContain("Contoso.Library", rooted));
        }
    }

    public sealed class GraphBuilds
    {
        // The format's type and the attributes an executable referencing it and a pack records, which it compiles against.
        private const string RecordedTypes = """
            namespace Forma.Framework.Localization
            {
                public sealed class LocaleFileFormatReferenceAttribute : System.Attribute
                {
                    public LocaleFileFormatReferenceAttribute(System.Type implementationType, string extension) { }
                }

                [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)]
                public sealed class LocalePackAttribute : System.Attribute
                {
                    public LocalePackAttribute(string name) { }
                }
            }

            namespace Forma.Framework.Localization.Files
            {
                public sealed class LocaleFileFormatAttribute : System.Attribute
                {
                    public LocaleFileFormatAttribute(System.Type implementationType, string extension) { }
                }
            }

            namespace Contoso.Yaml
            {
                public sealed class YamlLocaleFileFormat { }
            }
            """;

        [Theory]
        [InlineData("Build")]
        [InlineData("Publish")]
        public async Task Should_run_in_isolation_asking_each_reference_and_its_own_references(string target)
        {
            // Arrange — a tool referencing a pack's project and a library, each of which references a format's project
            using var projects = new FixtureProjects();
            projects.WriteProject("Contoso.Yaml", items: YamlDeclaration);
            projects.WriteFile("Contoso.Yaml/YamlLocaleFileFormat.cs", RecordedTypes);
            projects.WriteProject("Contoso.Library", items: """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteProject("Contoso.Locales.Hebrew", "<IsLocalePack>true</IsLocalePack><LocalePackCulture>he</LocalePackCulture>", """<ProjectReference Include="..\Contoso.Yaml\Contoso.Yaml.csproj" />""");
            projects.WriteFile("Contoso.Locales.Hebrew/Contoso.Catalog/he.yaml", YamlLocaleFile("he"));
            projects.WriteProject("Contoso.Tool", "<OutputType>Exe</OutputType>", """<ProjectReference Include="..\Contoso.Library\Contoso.Library.csproj" /><ProjectReference Include="..\Contoso.Locales.Hebrew\Contoso.Locales.Hebrew.csproj" />""");
            projects.WriteFile("Contoso.Tool/Program.cs", "System.Console.WriteLine();");

            // Act
            var failure = await projects.GetIsolatedGraphFailureAsync("Contoso.Tool", target);

            // Assert
            Assert.Null(failure);
        }
    }

    // A locale file of the YAML format for the culture.
    private static string YamlLocaleFile(string culture)
        => $$"""
            $localization: "SchemaVersion: 1.0.0; Culture: {{culture}};"
            Save: Save
            """;
}
