namespace Forma.LocaleFileFormats.Integration.Tests.Support;

using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

using Forma.Tests.Shared;

/// <summary>The projects in <c>Fixtures</c>, a developer's own, reaching Forma through its packages alone, those the examples' step packed and those a release carries forward: a format of locale files written as lines, another vendor's format of the same extension, a library whose package brings the first, and the applications built on them.</summary>
/// <remarks>
/// Before any check, each package the step packed is cleared from the folder the projects restore into, at the version
/// it packed it at, with the formats' and the library's packages, which are then packed into the fixture's feed, so every
/// restore takes what this run packed. Where a release's packages take versions of their own, the projects build at the
/// versions the file the step wrote lists, a package the release carries forward restored as published. Every build
/// writes beneath <c>artifacts/browser/formats</c>, which a run starts empty, and runs with no build server, so nothing it
/// starts outlives it.
/// </remarks>
public sealed partial class ConsumerProjects : IAsyncLifetime
{
    private static readonly string Repository = RepositoryFolder.Find();
    private static readonly string FormaPackages = Path.Combine(Repository, "artifacts", "browser", "packages");
    private static readonly string FormaPackageVersions = Path.Combine(Repository, "artifacts", "browser", "package-versions.props");
    private static readonly string RestoreFolder = Path.Combine(Repository, "artifacts", "r");
    private static readonly string[] FixturePackages = ["Contoso.Localization.Lines", "Fabrikam.Localization.Lines", "Contoso.Widgets"];

    // A guard against a command that stopped, never a limit on a slow one.
    private static readonly TimeSpan CommandGuard = TimeSpan.FromMinutes(10);

    /// <summary>The folder the projects stand in.</summary>
    public string Folder { get; } = Path.Combine(Repository, "tests", "integration", "Framework", "Forma.LocaleFileFormats.Integration.Tests", "Fixtures");

    /// <summary>The folder every build writes beneath, a published application's among them.</summary>
    public string Output { get; } = Path.Combine(Repository, "artifacts", "browser", "formats");

    // The property that gives every build the versions of Forma's packages: the file of each package's version the
    // examples' step wrote, or the one version it packed every package at.
    private string _formaVersionProperty = string.Empty;

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        _formaVersionProperty = File.Exists(FormaPackageVersions) ? $"-p:FormaPackageVersions={FormaPackageVersions}" : $"-p:FormaVersion={ReadFormaVersion()}";
        HashSet<string> packedPackages = Directory.Exists(FormaPackages)
            ? Directory.GetFiles(FormaPackages, "*.nupkg").Select(path => Path.GetFileName(path)).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

        if (Directory.Exists(Output))
        {
            Directory.Delete(Output, recursive: true);
        }

        // NuGet names a restored package's folders in lowercase, so they are compared without case.
        foreach (var package in Directory.Exists(RestoreFolder) ? Directory.GetDirectories(RestoreFolder) : [])
        {
            var id = Path.GetFileName(package);

            if (FixturePackages.Contains(id, StringComparer.OrdinalIgnoreCase))
            {
                Directory.Delete(package, recursive: true);
            }
            else if (id.StartsWith("formaui-net.", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var version in Directory.GetDirectories(package).Where(version => packedPackages.Contains($"{id}.{Path.GetFileName(version)}.nupkg")))
                {
                    Directory.Delete(version, recursive: true);
                }
            }
        }

        // The library references the format's package, so the formats are packed before it.
        foreach (var package in FixturePackages)
        {
            var result = await RunDotnetAsync("pack", GetProjectPath(package), "-c", "Release").ConfigureAwait(false);

            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException($"{package} failed to pack:{Environment.NewLine}{result.Output}");
            }
        }
    }

    /// <summary>The project file of the project <paramref name="name"/> names.</summary>
    /// <param name="name">The project's name, its folder's.</param>
    /// <returns>The project file's path.</returns>
    public string GetProjectPath(string name)
        => Path.Combine(Folder, name, $"{name}.csproj");

    /// <summary>Runs dotnet with <paramref name="arguments"/>, against Forma's packages at the versions the step packed them at.</summary>
    /// <param name="arguments">The command and its arguments.</param>
    /// <returns>What dotnet answered.</returns>
    public Task<CommandResult> RunDotnetAsync(params string[] arguments)
        => RunAsync("dotnet", [.. arguments, _formaVersionProperty, "--disable-build-servers", "-nologo"]);

    /// <summary>Publishes the project <paramref name="name"/> names in Release, into a folder of its own.</summary>
    /// <param name="name">The project's name.</param>
    /// <param name="arguments">The publish's arguments beside its project, configuration and folder.</param>
    /// <returns>The folder the project was published to.</returns>
    /// <exception cref="InvalidOperationException">The publish failed; the message holds everything it wrote.</exception>
    public async Task<string> PublishAsync(string name, params string[] arguments)
    {
        var folder = Path.Combine(Output, "published", name);
        var result = await RunDotnetAsync(["publish", GetProjectPath(name), "-c", "Release", "-o", folder, .. arguments]).ConfigureAwait(false);

        return result.ExitCode == 0 ? folder : throw new InvalidOperationException($"{name} failed to publish:{Environment.NewLine}{result.Output}");
    }

    /// <summary>Builds the project <paramref name="name"/> names in Release, into a folder of its own.</summary>
    /// <param name="name">The project's name.</param>
    /// <returns>The folder the project was built to.</returns>
    /// <exception cref="InvalidOperationException">The build failed; the message holds everything it wrote.</exception>
    public async Task<string> BuildAsync(string name)
    {
        var folder = Path.Combine(Output, "built", name);
        var result = await RunDotnetAsync("build", GetProjectPath(name), "-c", "Release", "-o", folder).ConfigureAwait(false);

        return result.ExitCode == 0 ? folder : throw new InvalidOperationException($"{name} failed to build:{Environment.NewLine}{result.Output}");
    }

    /// <summary>Runs the published application <paramref name="name"/> names from <paramref name="folder"/>, through its own runtime where it carries one and through dotnet otherwise.</summary>
    /// <param name="folder">The folder the application was published to.</param>
    /// <param name="name">The application's name, its assembly's.</param>
    /// <returns>The lines the application wrote.</returns>
    /// <exception cref="InvalidOperationException">The application failed; the message holds everything it wrote.</exception>
    public static async Task<IReadOnlyList<string>> RunApplicationAsync(string folder, string name)
    {
        var isSelfContained = (await File.ReadAllTextAsync(Path.Combine(folder, $"{name}.runtimeconfig.json")).ConfigureAwait(false)).Contains("\"includedFrameworks\"", StringComparison.Ordinal);
        var result = isSelfContained
            ? await RunAsync(Path.Combine(folder, OperatingSystem.IsWindows() ? $"{name}.exe" : name), []).ConfigureAwait(false)
            : await RunAsync("dotnet", [Path.Combine(folder, $"{name}.dll")]).ConfigureAwait(false);

        return result.ExitCode == 0
            ? result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : throw new InvalidOperationException($"{name} exited with {result.ExitCode}:{Environment.NewLine}{result.Output}");
    }

    /// <summary>Reads the file at <paramref name="path"/> in the package <paramref name="package"/> names, which the fixture packed.</summary>
    /// <param name="package">The package's id.</param>
    /// <param name="path">The file's path in the package.</param>
    /// <returns>The file's bytes.</returns>
    public async Task<byte[]> ReadPackageFileAsync(string package, string path)
    {
        var packed = Directory.GetFiles(Path.Combine(Output, "feed"), $"{package}.*.nupkg");
        var archive = await ZipFile.OpenReadAsync(packed is [var file] ? file : throw new InvalidOperationException($"The fixture's feed holds {packed.Length} packages of {package}.")).ConfigureAwait(false);

        await using (archive.ConfigureAwait(false))
        {
            var entry = archive.GetEntry(path) ?? throw new InvalidOperationException($"{package} carries no {path}; it carries {string.Join(", ", archive.Entries.Select(entry => entry.FullName))}.");
            var stream = await entry.OpenAsync().ConfigureAwait(false);

            await using (stream.ConfigureAwait(false))
            {
                using var bytes = new MemoryStream();
                await stream.CopyToAsync(bytes).ConfigureAwait(false);

                return bytes.ToArray();
            }
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;

    // The version of the localization runtime's package in the folder the examples' step packs Forma's packages into,
    // which holds one version where the step wrote no file of each package's version.
    private static string ReadFormaVersion()
    {
        if (!Directory.Exists(FormaPackages))
        {
            throw new InvalidOperationException($"{FormaPackages} holds no packages; the examples' step packs them first.");
        }

        var versions = Directory.EnumerateFiles(FormaPackages, "*.nupkg")
            .Select(path => RuntimePackageName().Match(Path.GetFileName(path)))
            .Where(match => match.Success)
            .Select(match => match.Groups["version"].Value)
            .ToList();

        return versions is [var version]
            ? version
            : throw new InvalidOperationException($"{FormaPackages} holds {versions.Count} versions of formaui-net.Framework.Localization.Runtime, where the examples' step packs one.");
    }

    // Runs the program and answers its exit code with everything it wrote, stopping it, and every process it started,
    // where the check is cancelled or the guard runs out.
    private static async Task<CommandResult> RunAsync(string program, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{program} didn't start.");
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var error = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        guard.CancelAfter(CommandGuard);

        try
        {
            await process.WaitForExitAsync(guard.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!TestContext.Current.CancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);

            throw new TimeoutException($"{program} {string.Join(' ', start.ArgumentList)} ran past {CommandGuard.TotalMinutes} minutes, so it was stopped. It wrote:{Environment.NewLine}{await output.ConfigureAwait(false)}{await error.ConfigureAwait(false)}");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }

        return new(process.ExitCode, await output.ConfigureAwait(false) + await error.ConfigureAwait(false));
    }

    [GeneratedRegex(@"^formaui-net\.Framework\.Localization\.Runtime\.(?<version>\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?)\.nupkg$")]
    private static partial Regex RuntimePackageName();
}
