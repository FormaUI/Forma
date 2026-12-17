namespace Forma.Framework.Localization.Integration.Tests.Support;

using System.Diagnostics;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

using Forma.Tests.Shared;

/// <summary>A folder of projects made for one case, each importing the localization package's targets, which MSBuild is asked what a build of them would embed, record and pack.</summary>
/// <remarks>The folder sits under the repository's ignored <c>.sandbox/tmp</c> with build files of its own, empty but for central package management turned off, which MSBuild finds before the repository's, so a project builds there as it would outside the repository.</remarks>
public sealed class FixtureProjects : IDisposable
{
    private static readonly string Repository = RepositoryFolder.Find();
    private static readonly string Targets = Path.Combine(Repository, "src", "Framework", "Forma.Framework.Localization", "build", "Forma.Framework.Localization.targets");
    private static readonly string JsonProject = Path.Combine(Repository, "src", "Framework", "Forma.Framework.Localization.Json", "Forma.Framework.Localization.Json.csproj");

    private readonly TempDirectory _folder = new("forma-locale-targets-");

    /// <summary>The build file the JSON format's package carries, declaring the format as JSON's project file does.</summary>
    public const string JsonFormat = "Forma.Framework.Localization.Json/buildTransitive/formaui-net.Framework.Localization.Json.props";

    /// <summary>Creates the folder, building with the SDK the repository names.</summary>
    public FixtureProjects()
    {
        File.Copy(Path.Combine(Repository, "global.json"), Path.Combine(_folder.Root, "global.json"));
        _folder.Write("Directory.Build.props", "<Project />");
        _folder.Write("Directory.Build.targets", "<Project />");
        _folder.Write("Directory.Packages.props", "<Project><PropertyGroup><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup></Project>");
        _folder.Write(".editorconfig", "root = true");
        WriteFile(JsonFormat, $"<Project><ItemGroup>{XDocument.Load(JsonProject).Descendants("LocaleFileFormat").Single()}</ItemGroup></Project>");
    }

    /// <summary>Writes the project <paramref name="name"/>, a library unless <paramref name="properties"/> makes it an application, with <paramref name="items"/> of its own.</summary>
    /// <param name="name">The project's name, which its folder and assembly take.</param>
    /// <param name="properties">The project's own properties, as MSBuild elements.</param>
    /// <param name="items">The project's own items, as MSBuild elements.</param>
    /// <param name="sdk">The SDK the project builds with.</param>
    /// <param name="imports">The build files the project imports after the localization package's targets, by their paths in the folder, as a package's build files are imported.</param>
    public void WriteProject(string name, string properties = "", string items = "", string sdk = "Microsoft.NET.Sdk", params string[] imports)
        => WriteFile(Path.Combine(name, $"{name}.csproj"), $"""
            <Project Sdk="{sdk}">
                <PropertyGroup>
                    <TargetFramework>net11.0</TargetFramework>
                    {properties}
                </PropertyGroup>
                <ItemGroup>
                    {items}
                </ItemGroup>
                <Import Project="{Targets}" />
                {string.Concat(imports.Select(import => $"""<Import Project="{Path.Combine(_folder.Root, import)}" />"""))}
            </Project>
            """);

    /// <summary>Writes a locale file of <paramref name="culture"/>, carrying the entry every locale file carries, at <paramref name="path"/>.</summary>
    /// <param name="path">The file's path in the folder, its project's folder first.</param>
    /// <param name="culture">The culture the file is for.</param>
    public void WriteLocaleFile(string path, string culture = "he")
        => WriteFile(path, $$"""{ "$localization": "SchemaVersion: 1.0.0; Culture: {{culture}};" }""");

    /// <summary>Writes <paramref name="content"/> at <paramref name="path"/>.</summary>
    /// <param name="path">The file's path in the folder, its project's folder first.</param>
    /// <param name="content">The file's content.</param>
    public void WriteFile(string path, string content)
    {
        var fullPath = Path.Combine(_folder.Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content);
    }

    /// <summary>The resources a build of the project <paramref name="name"/> embeds, each by the path it embeds from, with <c>/</c> between folders, and the name it is embedded under.</summary>
    /// <param name="name">The project's name.</param>
    public async Task<IReadOnlyList<(string Path, string Name, string WithCulture)>> GetEmbeddedResourcesAsync(string name)
    {
        var items = await GetItemsAsync(name, "PrepareResourceNames", "EmbeddedResource").ConfigureAwait(false);

        return [.. items.Select(item => (
            item.GetProperty("Identity").GetString()!.Replace('\\', '/'),
            item.TryGetProperty("LogicalName", out var logicalName) && logicalName.GetString() is { Length: > 0 } logical ? logical : item.GetProperty("ManifestResourceName").GetString()!,
            item.TryGetProperty("WithCulture", out var withCulture) ? withCulture.GetString() ?? string.Empty : string.Empty))];
    }

    /// <summary>The text, read as UTF-8, of the resource <paramref name="resourceName"/> a build of the project <paramref name="name"/> embeds in its assembly.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="resourceName">The name the resource is embedded under.</param>
    public async Task<string> GetEmbeddedResourceTextAsync(string name, string resourceName)
    {
        var (exitCode, output) = await RunAsync(name, "Build", []).ConfigureAwait(false);

        if (exitCode != 0)
        {
            throw new InvalidOperationException($"MSBuild failed on {name}: {output}");
        }

        using var file = File.OpenRead(Path.Combine(_folder.Root, name, "bin", "Debug", "net11.0", $"{name}.dll"));
        using var assembly = new PEReader(file);
        var metadata = assembly.GetMetadataReader();
        var resource = metadata.ManifestResources.Select(metadata.GetManifestResource).Single(each => metadata.StringComparer.Equals(each.Name, resourceName));
        var resources = assembly.GetSectionData(assembly.PEHeaders.CorHeader!.ResourcesDirectory.RelativeVirtualAddress);

        // Each resource is its length, four bytes, and its bytes, at its offset in the assembly's resources.
        var reader = resources.GetReader((int)resource.Offset, resources.Length - (int)resource.Offset);

        return Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
    }

    /// <summary>The content items a build of the project <paramref name="name"/> keeps once it has embedded its resources, each by its path, with <c>/</c> between folders.</summary>
    /// <param name="name">The project's name.</param>
    public async Task<IReadOnlyList<string>> GetContentAsync(string name)
    {
        var items = await GetItemsAsync(name, "PrepareResourceNames", "Content").ConfigureAwait(false);

        return [.. items.Select(item => item.GetProperty("Identity").GetString()!.Replace('\\', '/'))];
    }

    /// <summary>The first argument, or another of its metadata, of each assembly attribute of <paramref name="attributeType"/> a build of the project <paramref name="name"/> writes.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="attributeType">The attribute's full type name.</param>
    /// <param name="metadata">The attribute item's metadata read, such as <c>_Parameter1_TypeName</c>.</param>
    public async Task<IReadOnlyList<string>> GetAssemblyAttributeArgumentsAsync(string name, string attributeType, string metadata = "_Parameter1")
    {
        var items = await GetItemsAsync(name, "GetAssemblyAttributes", "AssemblyAttribute").ConfigureAwait(false);

        return [.. items
            .Where(item => item.GetProperty("Identity").GetString() == attributeType)
            .Select(item => item.GetProperty(metadata).GetString()!)];
    }

    /// <summary>The identity of each item of <paramref name="itemType"/> a build of the project <paramref name="name"/> holds once <paramref name="target"/> has run.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="target">The target to run.</param>
    /// <param name="itemType">The item type read, such as <c>TrimmerRootAssembly</c>.</param>
    public async Task<IReadOnlyList<string>> GetItemIdentitiesAsync(string name, string target, string itemType)
    {
        var items = await GetItemsAsync(name, target, itemType).ConfigureAwait(false);

        return [.. items.Select(item => item.GetProperty("Identity").GetString()!)];
    }

    /// <summary>The build files a package of the project <paramref name="name"/> carries, each by its path in the package, with its content, packed with a file added twice failing the pack.</summary>
    /// <param name="name">The project's name.</param>
    public async Task<IReadOnlyDictionary<string, string>> GetPackageBuildFilesAsync(string name)
    {
        var feed = Path.Combine(_folder.Root, "feed");
        var (exitCode, output) = await RunAsync(name, "Pack", [$"-p:PackageOutputPath={feed}", "-p:MSBuildWarningsAsErrors=NU5118"]).ConfigureAwait(false);

        if (exitCode != 0)
        {
            throw new InvalidOperationException($"MSBuild failed on {name}: {output}");
        }

        var package = await ZipFile.OpenReadAsync(Path.Combine(feed, $"{name}.1.0.0.nupkg"), CancellationToken.None).ConfigureAwait(false);
        await using var _ = package.ConfigureAwait(false);
        var files = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in package.Entries.Where(entry => entry.FullName.StartsWith("build", StringComparison.Ordinal)))
        {
            var stream = await entry.OpenAsync(CancellationToken.None).ConfigureAwait(false);
            using var reader = new StreamReader(stream);
            files[entry.FullName] = await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        return files;
    }

    /// <summary>Whether the project <paramref name="name"/> has a build output.</summary>
    /// <param name="name">The project's name.</param>
    public bool HasBuildOutput(string name)
        => Directory.Exists(Path.Combine(_folder.Root, name, "bin"));

    /// <summary>What a build of the project <paramref name="name"/> prints where running <paramref name="target"/> fails, and null where it succeeds.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="target">The target to run.</param>
    public async Task<string?> GetFailureAsync(string name, string target)
    {
        var (exitCode, output) = await RunAsync(name, target, []).ConfigureAwait(false);

        return exitCode == 0 ? null : output;
    }

    /// <summary>What a build of the graph of the project <paramref name="name"/> in isolation prints where restoring it or running <paramref name="target"/> fails, and null where both succeed.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="target">The target to run.</param>
    public async Task<string?> GetIsolatedGraphFailureAsync(string name, string target)
    {
        // A restore doesn't run in isolation, so it runs on its own first.
        var (restoreExitCode, restoreOutput) = await RunAsync(name, "Restore", [], restore: false).ConfigureAwait(false);

        if (restoreExitCode != 0)
        {
            return restoreOutput;
        }

        var (exitCode, output) = await RunAsync(name, target, ["-graph", "-isolate"], restore: false).ConfigureAwait(false);

        return exitCode == 0 ? null : output;
    }

    /// <inheritdoc />
    public void Dispose()
        => _folder.Dispose();

    // Runs the target and reads the item type's items after it, which MSBuild prints as JSON alone.
    private async Task<IReadOnlyList<JsonElement>> GetItemsAsync(string name, string target, string itemType)
    {
        var (exitCode, output) = await RunAsync(name, target, [$"-getItem:{itemType}"]).ConfigureAwait(false);

        if (exitCode != 0)
        {
            throw new InvalidOperationException($"MSBuild failed on {name}: {output}");
        }

        using var document = JsonDocument.Parse(output);

        return document.RootElement.GetProperty("Items").TryGetProperty(itemType, out var items)
            ? [.. items.EnumerateArray().Select(item => item.Clone())]
            : [];
    }

    // Runs the target, restoring first unless told not to, and answers its exit code and everything it printed.
    private async Task<(int ExitCode, string Output)> RunAsync(string name, string target, IEnumerable<string> arguments, bool restore = true)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _folder.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        string[] restoring = restore ? ["-restore"] : [];

        foreach (var argument in (string[])["msbuild", Path.Combine(name, $"{name}.csproj"), .. restoring, $"-t:{target}", .. arguments, "-nologo", "-nodeReuse:false"])
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

        return (process.ExitCode, await output.ConfigureAwait(false) + await error.ConfigureAwait(false));
    }
}
