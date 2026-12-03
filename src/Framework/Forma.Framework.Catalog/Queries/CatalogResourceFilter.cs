namespace Forma.Framework.Catalog.Queries;

using System.IO.Enumeration;

using Forma.Framework.Resources;

/// <summary>A filter of the resources a catalog accepts, parsed from a pattern.</summary>
/// <remarks>
/// Written either as <c>globs:*.jpg;*.pdf</c> or as <c>contentType:image;video</c>. A glob matches a
/// file's name. A content type matches a resource's own media type, and failing that the kind its type
/// stands for, <c>folder</c> naming folders. A filter naming nothing accepts every resource.
/// </remarks>
public sealed class CatalogResourceFilter
{
    private const string ContentTypePrefix = "contentType:";

    private const string GlobsPrefix = "globs:";

    private const string FolderKind = "folder";

    private const string AnyName = "*";

    private CatalogResourceFilter(string[] globs, string[] contentTypes)
    {
        Globs = Array.AsReadOnly(globs);
        ContentTypes = Array.AsReadOnly(contentTypes);
    }

    /// <summary>The pattern the filter was parsed from.</summary>
    public string Pattern { get; private init; } = string.Empty;

    /// <summary>The globs a file's name is matched against.</summary>
    public IReadOnlyList<string> Globs { get; }

    /// <summary>The content types the filter accepts, each a media type or the kind of type it stands for.</summary>
    public IReadOnlyList<string> ContentTypes { get; }

    /// <summary>Whether the filter accepts folders.</summary>
    public bool AcceptsFolders
        => AcceptsAll(CatalogItemKind.Folder);

    /// <summary>Parses the pattern into a filter.</summary>
    /// <exception cref="ArgumentException">The pattern names neither globs nor content types.</exception>
    public static CatalogResourceFilter? Parse(string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return null;
        }

        if (pattern.StartsWith(GlobsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return new CatalogResourceFilter(Split(pattern[GlobsPrefix.Length..]), []) { Pattern = pattern };
        }

        if (pattern.StartsWith(ContentTypePrefix, StringComparison.OrdinalIgnoreCase))
        {
            return new CatalogResourceFilter([], Split(pattern[ContentTypePrefix.Length..])) { Pattern = pattern };
        }

        throw new ArgumentException(
            $"'{pattern}' has to start with '{GlobsPrefix}' or '{ContentTypePrefix}'.",
            nameof(pattern));
    }

    /// <summary>Whether the filter accepts every item of the kind.</summary>
    /// <param name="kind">The kind of item.</param>
    public bool AcceptsAll(CatalogItemKind kind)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        if (Globs.Count == 0 && ContentTypes.Count == 0)
        {
            return true;
        }

        if (kind == CatalogItemKind.Folder)
        {
            return ContentTypes.Contains(FolderKind, StringComparer.OrdinalIgnoreCase);
        }

        if (Globs.Count > 0)
        {
            return Globs.Contains(AnyName, StringComparer.Ordinal);
        }

        return GetKindName(kind) is { } kindName && ContentTypes.Contains(kindName, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether the resource is one the catalog accepts.</summary>
    public bool Accepts(ResourceInfo resource)
    {
        ArgumentNullException.ThrowIfNull(resource);

        return resource is FolderResourceInfo
            ? AcceptsFolders
            : Accepts(resource.Name, (resource as FileResourceInfo)?.ContentType, resource);
    }

    /// <summary>Whether a file with the name and content type is one the catalog accepts.</summary>
    public bool Accepts(string name, string? contentType)
        => Accepts(name, contentType, resource: null);

    private static string[] Split(string values)
        => [.. values.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private static string? GetKindName(CatalogItemKind kind)
        => kind switch
        {
            CatalogItemKind.Image => "image",
            CatalogItemKind.Video => "video",
            CatalogItemKind.Audio => "audio",
            CatalogItemKind.Document => "text",
            CatalogItemKind.Archive => "archive",
            _ => null,
        };

    private bool Accepts(string name, string? contentType, ResourceInfo? resource)
    {
        if (Globs.Count > 0)
        {
            return Globs.Any(glob => FileSystemName.MatchesSimpleExpression(glob, name));
        }

        if (ContentTypes.Count == 0)
        {
            return true;
        }

        foreach (var acceptedContentType in ContentTypes)
        {
            if (contentType is not null
                && (contentType.StartsWith($"{acceptedContentType}/", StringComparison.OrdinalIgnoreCase)
                    || contentType.Equals(acceptedContentType, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (resource is not null
                && GetKindName(resource.GetKind()) is { } kindName
                && kindName.Equals(acceptedContentType, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
