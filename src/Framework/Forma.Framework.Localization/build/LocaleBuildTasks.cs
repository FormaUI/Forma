// The build's reading of locale files, compiled by MSBuild's inline task factory against .NET Standard wherever MSBuild runs, so
// that the targets beside it only say when each task runs and what it is given.
namespace Forma.Framework.Localization.Build;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

/// <summary>Reads the folder of locale files an assembly's <c>.locale.json</c> names, <c>.locales</c> where it names none.</summary>
public sealed class ReadLocaleConfiguration : Task
{
    private const string DefaultLocalesDir = ".locales";

    private static readonly Regex LocalesDirEntry = new("\"localesDir\"\\s*:\\s*\"(?<value>(?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.CultureInvariant);

    /// <summary>The assembly's config file, which needn't exist.</summary>
    [Required]
    public string ConfigFile { get; set; } = string.Empty;

    /// <summary>The folder of locale files, written with <c>/</c>.</summary>
    [Output]
    public string LocalesDir { get; set; } = DefaultLocalesDir;

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!File.Exists(ConfigFile))
        {
            return true;
        }

        var match = LocalesDirEntry.Match(LocaleJson.WithoutComments(File.ReadAllText(ConfigFile)));

        if (!match.Success)
        {
            return true;
        }

        var localesDir = Regex.Unescape(match.Groups["value"].Value).Replace('\\', '/').Trim('/');

        if (localesDir.Length == 0)
        {
            Log.LogError($"{ConfigFile} names an empty localesDir; it names the folder of locale files, .locales unless it names another.");
            return false;
        }

        LocalesDir = localesDir;
        return true;
    }
}

/// <summary>Resolves a project's locale file formats: the declarations its project file and its packages' build files hold and those its project references answer with, each declaration once, refusing one that breaks a rule and two that claim the same files.</summary>
public sealed class ResolveLocaleFileFormats : Task
{
    private static readonly char[] NotInExtension = ['*', '?', '/', '\\'];

    // A type's full name as C# writes it: identifiers joined by dots.
    private static readonly Regex TypeName = new(@"^@?[_\p{L}\p{Nl}][\p{L}\p{Nl}\p{Mn}\p{Mc}\p{Nd}\p{Pc}\p{Cf}]*(\.@?[_\p{L}\p{Nl}][\p{L}\p{Nl}\p{Mn}\p{Mc}\p{Nd}\p{Pc}\p{Cf}]*)*$", RegexOptions.CultureInvariant);

    /// <summary>The <c>LocaleFileFormat</c> items the project holds, from its project file or a package's build files, each its extension carrying its <c>Marker</c> and its <c>ImplementationType</c>.</summary>
    public ITaskItem[] Formats { get; set; } = [];

    /// <summary>The formats the project's references answered with, each carrying the file that declared it as <c>DeclaredIn</c>.</summary>
    public ITaskItem[] ReferencedFormats { get; set; } = [];

    /// <summary>The project file, whose own declarations are formats compiled in the project.</summary>
    [Required]
    public string ProjectFile { get; set; } = string.Empty;

    /// <summary>The file name of the project's assembly, which the project's own formats are compiled in.</summary>
    [Required]
    public string AssemblyFileName { get; set; } = string.Empty;

    /// <summary>The project's formats, each its extension carrying its <c>Marker</c>, its <c>ImplementationType</c>, the file that declared it as <c>DeclaredIn</c>, whether the project file declared it as <c>IsOwn</c>, and the file name of the assembly it is compiled in as <c>AssemblyFileName</c>.</summary>
    [Output]
    public ITaskItem[] ResolvedFormats { get; set; } = [];

    /// <inheritdoc />
    public override bool Execute()
    {
        var declarations = Formats.Select(format => (Format: format, DeclaredIn: format.GetMetadata("DefiningProjectFullPath")))
            .Concat(ReferencedFormats.Select(format => (Format: format, DeclaredIn: format.GetMetadata("DeclaredIn"))));
        var formats = new List<ITaskItem>();

        foreach (var (format, declaredIn) in declarations)
        {
            if (Read(format, declaredIn) is not { } resolved)
            {
                continue;
            }

            // A declaration reaching the project by several routes is one, and is the project's own where its project file is one of them.
            var same = formats.FirstOrDefault(other => IsSameDeclaration(other, resolved));

            if (same is null)
            {
                formats.Add(resolved);
            }
            else if (resolved.GetMetadata("IsOwn") == "true")
            {
                same.SetMetadata("IsOwn", "true");
            }
        }

        // Two formats whose files could share a name, one's extension the other's or ending with it, compared without case as
        // Windows compares file names, are refused.
        for (var first = 0; first < formats.Count; first++)
        {
            for (var second = first + 1; second < formats.Count; second++)
            {
                var firstExtension = formats[first].ItemSpec;
                var secondExtension = formats[second].ItemSpec;

                if (firstExtension.EndsWith(secondExtension, StringComparison.OrdinalIgnoreCase) || secondExtension.EndsWith(firstExtension, StringComparison.OrdinalIgnoreCase))
                {
                    Log.LogError($"{formats[first].GetMetadata("DeclaredIn")} declares the locale file format '{firstExtension}' read by {formats[first].GetMetadata("ImplementationType")}, and {formats[second].GetMetadata("DeclaredIn")} the format '{secondExtension}' read by {formats[second].GetMetadata("ImplementationType")}, which claim the same files. A format's extension is its own, which no other format's ends with.");
                }
                else if (string.Equals(formats[first].GetMetadata("ImplementationType"), formats[second].GetMetadata("ImplementationType"), StringComparison.Ordinal))
                {
                    Log.LogError($"{formats[first].GetMetadata("DeclaredIn")} declares the locale file format '{firstExtension}' read by {formats[first].GetMetadata("ImplementationType")}, and {formats[second].GetMetadata("DeclaredIn")} the format '{secondExtension}' read by the same type. A format's type reads one extension, the one its Extension gives.");
                }
            }
        }

        ResolvedFormats = formats.ToArray();
        return !Log.HasLoggedErrors;
    }

    // A declaration as the project's format: an extension that starts with a dot and names no folder or wildcard, a marker .NET
    // reads as a regular expression, and the full name of the format's type.
    private TaskItem Read(ITaskItem format, string declaredIn)
    {
        var extension = format.ItemSpec;

        if (extension.Length < 2 || extension[0] != '.' || extension.IndexOfAny(NotInExtension) >= 0)
        {
            Log.LogError($"{declaredIn} declares the locale file format '{extension}', which isn't an extension: a format's extension starts with a dot and names no folder or wildcard, as .json does.");
            return null;
        }

        var implementationType = format.GetMetadata("ImplementationType");

        if (implementationType.Length == 0)
        {
            Log.LogError($"{declaredIn} declares the locale file format '{extension}' with no ImplementationType, the full name of the format's type, which reads its files.");
            return null;
        }

        if (!TypeName.IsMatch(implementationType))
        {
            Log.LogError($"{declaredIn} declares the locale file format '{extension}' with the ImplementationType '{implementationType}', which isn't a type's full name as C# writes it, such as Contoso.Localization.Yaml.YamlLocaleFileFormat.");
            return null;
        }

        var marker = format.GetMetadata("Marker");

        if (marker.Length == 0)
        {
            Log.LogError($"{declaredIn} declares the locale file format '{extension}' with no Marker, the regular expression its locale files match where they write the $localization entry.");
            return null;
        }

        try
        {
            _ = new Regex(marker, RegexOptions.CultureInvariant);
        }
        catch (ArgumentException exception)
        {
            Log.LogError($"{declaredIn} declares the locale file format '{extension}' with the Marker '{marker}', which isn't a regular expression .NET reads: {exception.Message}");
            return null;
        }

        // Each value is set as written, since one set as MSBuild escapes it would read a percent sign and two hexadecimal digits back
        // as the character they escape.
        var isOwn = string.Equals(declaredIn, ProjectFile, StringComparison.Ordinal);
        var resolved = new TaskItem(extension);
        ITaskItem2 literal = resolved;
        literal.SetMetadataValueLiteral("Marker", marker);
        literal.SetMetadataValueLiteral("ImplementationType", implementationType);
        literal.SetMetadataValueLiteral("DeclaredIn", declaredIn);
        literal.SetMetadataValueLiteral("IsOwn", isOwn ? "true" : "false");
        literal.SetMetadataValueLiteral("AssemblyFileName", isOwn ? AssemblyFileName : format.GetMetadata("AssemblyFileName"));
        return resolved;
    }

    private static bool IsSameDeclaration(ITaskItem first, ITaskItem second)
        => string.Equals(first.ItemSpec, second.ItemSpec, StringComparison.Ordinal)
            && string.Equals(first.GetMetadata("Marker"), second.GetMetadata("Marker"), StringComparison.Ordinal)
            && string.Equals(first.GetMetadata("ImplementationType"), second.GetMetadata("ImplementationType"), StringComparison.Ordinal);
}

/// <summary>Refuses a format a project records whose assembly the project doesn't compile against, since the record names the format's type, naming the project or the package to reference.</summary>
public sealed class CheckLocaleFileFormatAssemblies : Task
{
    /// <summary>The formats the project records, each carrying the file that declared it as <c>DeclaredIn</c>, whether the project file declared it as <c>IsOwn</c>, and the file name of the assembly it is compiled in as <c>AssemblyFileName</c>.</summary>
    public ITaskItem[] Formats { get; set; } = [];

    /// <summary>The assemblies the project compiles against.</summary>
    public ITaskItem[] References { get; set; } = [];

    /// <summary>The project file.</summary>
    [Required]
    public string ProjectFile { get; set; } = string.Empty;

    /// <inheritdoc />
    public override bool Execute()
    {
        // Every compile lists its references' files, WPF's temporary assembly's among them, which lists nothing more.
        var referenced = new HashSet<string>(References.Select(reference => Path.GetFileName(reference.ItemSpec)), Path.DirectorySeparatorChar == '\\' ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (var format in Formats.Where(format => format.GetMetadata("IsOwn") != "true"))
        {
            var assemblyFileName = format.GetMetadata("AssemblyFileName");

            if (assemblyFileName.Length == 0 || referenced.Contains(assemblyFileName))
            {
                continue;
            }

            var declaredIn = format.GetMetadata("DeclaredIn");
            var recorded = $"{ProjectFile} records the locale file format '{format.ItemSpec}' read by {format.GetMetadata("ImplementationType")}";

            if (GetDeclaringPackage(declaredIn) is { } package)
            {
                Log.LogError($"{recorded}, which the package {package} declares, but doesn't compile against the package's assembly, {assemblyFileName}, as where a project it references takes the package with PrivateAssets=\"all\". Reference {package} from the project.");
            }
            else
            {
                Log.LogError($"{recorded}, which {declaredIn} declares, but doesn't compile against its assembly, {assemblyFileName}, as where DisableTransitiveProjectReferences keeps a referenced project's own references from it. Reference {declaredIn} from the project.");
            }
        }

        return !Log.HasLoggedErrors;
    }

    // The package whose build file declared a format, which NuGet imports from the package's buildTransitive folder under the
    // package's id; null where a package's build file didn't declare it.
    private static string GetDeclaringPackage(string declaredIn)
        => string.Equals(Path.GetFileName(Path.GetDirectoryName(declaredIn)), "buildTransitive", StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetExtension(declaredIn), ".props", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(declaredIn)
                : null;
}

/// <summary>Writes the build file a format's package carries under <c>buildTransitive</c>, declaring the formats the project file declares to every project that references the package, directly or through another.</summary>
public sealed class WriteLocaleFileFormatProps : Task
{
    /// <summary>The formats the project file declares, each its extension carrying its <c>Marker</c>, its <c>ImplementationType</c> and the file name of the project's assembly as <c>AssemblyFileName</c>.</summary>
    [Required]
    public ITaskItem[] Formats { get; set; } = [];

    /// <summary>The build file to write.</summary>
    [Required]
    public string File { get; set; } = string.Empty;

    /// <inheritdoc />
    public override bool Execute()
    {
        var content = new StringBuilder();
        content.Append("<Project>\n\n");
        content.Append("    <!-- The locale file formats this package declares, written by Forma.Framework.Localization's build from the LocaleFileFormat items in the package's project file. -->\n");
        content.Append("    <ItemGroup>\n");

        foreach (var format in Formats)
        {
            content.Append($"        <LocaleFileFormat Include=\"{Escape(format.ItemSpec)}\" Marker=\"{Escape(format.GetMetadata("Marker"))}\" ImplementationType=\"{Escape(format.GetMetadata("ImplementationType"))}\" AssemblyFileName=\"{Escape(format.GetMetadata("AssemblyFileName"))}\" />\n");
        }

        content.Append("    </ItemGroup>\n\n");
        content.Append("</Project>\n");

        var text = content.ToString();

        if (!System.IO.File.Exists(File) || System.IO.File.ReadAllText(File) != text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(File)));
            System.IO.File.WriteAllText(File, text);
        }

        return true;
    }

    // A value as MSBuild reads it back unchanged, escaping what it expands or splits, then as XML writes it in an attribute.
    private static string Escape(string value)
    {
        var escaped = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            escaped.Append(character switch
            {
                '%' => "%25",
                '$' => "%24",
                '@' => "%40",
                '\'' => "%27",
                ';' => "%3B",
                '?' => "%3F",
                '*' => "%2A",
                '&' => "&amp;",
                '<' => "&lt;",
                '>' => "&gt;",
                '"' => "&quot;",
                _ => character.ToString(),
            });
        }

        return escaped.ToString();
    }
}

/// <summary>Keeps the files whose format's marker finds the <c>$localization</c> entry in them, names each by its path, refuses two files taking one name, and holds a pack's files to the cultures it declares.</summary>
public sealed class PrepareLocaleResources : Task
{
    // The task compiles against .NET Standard, which lacks the overload the runtime calls, so it is found where MSBuild runs on
    // .NET; MSBuild on .NET Framework knows the predefined cultures alone.
    private static readonly MethodInfo PredefinedCulture = typeof(CultureInfo).GetMethod("GetCultureInfo", [typeof(string), typeof(bool)]);

    /// <summary>The project's formats, as <see cref="ResolveLocaleFileFormats"/> resolves them, each its extension carrying the <c>Marker</c> its locale files match.</summary>
    public ITaskItem[] Formats { get; set; } = [];

    /// <summary>The files of those formats a locale file may be among, by their paths in the project.</summary>
    public ITaskItem[] Files { get; set; } = [];

    /// <summary>What every resource name starts with: the project's root namespace and a <c>/</c>, or nothing for a pack.</summary>
    public string Prefix { get; set; } = string.Empty;

    /// <summary>The folder of locale files, written with <c>/</c>.</summary>
    [Required]
    public string LocalesDir { get; set; } = string.Empty;

    /// <summary>The cultures a pack declares, separated by semicolons; none for a project that isn't a pack.</summary>
    public string Cultures { get; set; } = string.Empty;

    /// <summary>The locale files, each carrying the resource name it is embedded under as <c>LogicalName</c>.</summary>
    [Output]
    public ITaskItem[] LocaleFiles { get; set; } = [];

    /// <inheritdoc />
    public override bool Execute()
    {
        var formats = Formats.Select(format => (Extension: format.ItemSpec, Marker: new Regex(format.GetMetadata("Marker"), RegexOptions.CultureInvariant))).ToList();
        var localeFiles = new List<(ITaskItem File, string Extension)>();

        foreach (var file in Files)
        {
            // A file is the format's whose extension it ends with as written, as the runtime matches a resource's name, so a
            // name Windows' glob matched in another case is no format's.
            var (extension, marker) = formats.FirstOrDefault(format => file.ItemSpec.EndsWith(format.Extension, StringComparison.Ordinal));

            if (marker is null || !marker.IsMatch(File.ReadAllText(file.GetMetadata("FullPath"))))
            {
                continue;
            }

            // The name is set as written, since one set as MSBuild escapes it would read "%41" in a file's name back as "A".
            var localeFile = new TaskItem(file);
            ((ITaskItem2)localeFile).SetMetadataValueLiteral("LogicalName", Prefix + file.ItemSpec.Replace('\\', '/'));
            localeFiles.Add((localeFile, extension));
        }

        // One assembly can't embed two files under one name.
        foreach (var sharing in localeFiles.Select(localeFile => localeFile.File).GroupBy(file => file.GetMetadata("LogicalName"), StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            Log.LogError($"{string.Join(" and ", sharing.Select(file => file.ItemSpec))} are both embedded as {sharing.Key}, and an assembly embeds one file under a name. Keep their entries in one of them.");
        }

        var cultures = Cultures.Split([';'], StringSplitOptions.RemoveEmptyEntries).Select(culture => culture.Trim()).ToArray();

        if (cultures.Length > 0)
        {
            var others = localeFiles.Where(localeFile => !cultures.Contains(ReadCulture(localeFile.File.ItemSpec, localeFile.Extension), StringComparer.Ordinal)).Select(localeFile => localeFile.File.ItemSpec).ToArray();

            if (others.Length > 0)
            {
                Log.LogError($"This locale pack declares the culture '{Cultures}', and {string.Join(", ", others)} is for another or for none.");
            }
        }

        LocaleFiles = localeFiles.Select(localeFile => localeFile.File).ToArray();
        return !Log.HasLoggedErrors;
    }

    // A file's culture, read from its path as the runtime's default reading does: a folder and a dot separate the name alike, the
    // folder of locale files is left out, a name with an empty part has none, and the first part that is a culture, written as
    // .NET names it, is the file's; empty where it has none.
    private string ReadCulture(string path, string extension)
    {
        var withoutExtension = path.Substring(0, path.Length - extension.Length);
        var parts = withoutExtension.Split('.', '/', '\\');
        var localesParts = LocalesDir.Split('.', '/');
        var culture = string.Empty;

        for (var part = 0; part < parts.Length; part++)
        {
            if (StartsWith(parts, part, localesParts))
            {
                part += localesParts.Length - 1;
            }
            else if (parts[part].Length == 0)
            {
                return string.Empty;
            }
            else if (culture.Length == 0 && IsCulture(parts[part]))
            {
                culture = parts[part];
            }
        }

        return culture;
    }

    private static bool StartsWith(string[] parts, int start, string[] prefix)
    {
        if (start + prefix.Length > parts.Length)
        {
            return false;
        }

        for (var index = 0; index < prefix.Length; index++)
        {
            if (!string.Equals(parts[start + index], prefix[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    // A culture's name starts with a language of two or three lowercase letters, which tells a part such as a type's name apart
    // without asking .NET, which answers a name it doesn't know by throwing.
    private static bool IsCulture(string part)
    {
        var hyphen = part.IndexOf('-');
        var language = hyphen >= 0 ? part.Substring(0, hyphen) : part;

        if (language.Length < 2 || language.Length > 3 || language.Any(letter => letter < 'a' || letter > 'z'))
        {
            return false;
        }

        try
        {
            var culture = PredefinedCulture is null ? CultureInfo.GetCultureInfo(part) : (CultureInfo)PredefinedCulture.Invoke(null, [part, true]);

            return string.Equals(culture.Name, part, StringComparison.Ordinal);
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
        catch (TargetInvocationException exception) when (exception.InnerException is CultureNotFoundException)
        {
            return false;
        }
    }
}

/// <summary>Reads JSON the way a locale file and its config are written, with comments allowed.</summary>
internal static class LocaleJson
{
    /// <summary>The text with its comments taken out, outside its strings.</summary>
    public static string WithoutComments(string text)
    {
        var result = new StringBuilder(text.Length);
        var index = 0;

        while (index < text.Length)
        {
            var character = text[index];

            if (character == '"')
            {
                var end = index + 1;

                while (end < text.Length && text[end] != '"')
                {
                    end += text[end] == '\\' ? 2 : 1;
                }

                end = Math.Min(end + 1, text.Length);
                result.Append(text, index, end - index);
                index = end;
            }
            else if (character == '/' && index + 1 < text.Length && text[index + 1] == '/')
            {
                index = text.IndexOf('\n', index) is var lineEnd && lineEnd < 0 ? text.Length : lineEnd;
            }
            else if (character == '/' && index + 1 < text.Length && text[index + 1] == '*')
            {
                index = text.IndexOf("*/", index + 2, StringComparison.Ordinal) is var blockEnd && blockEnd < 0 ? text.Length : blockEnd + 2;
            }
            else
            {
                result.Append(character);
                index++;
            }
        }

        return result.ToString();
    }
}
