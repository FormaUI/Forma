namespace Forma.Framework.Culture.Router;

/// <summary>The result of matching a path against the registered routes.</summary>
/// <param name="Route">The route the path resolves to.</param>
/// <param name="Path">The path with its culture segment removed.</param>
/// <param name="CanonicalPath">The canonical address of <paramref name="Route"/> for <paramref name="Path"/>.</param>
/// <param name="IsCanonical">Whether the matched path is already <paramref name="CanonicalPath"/>.</param>
public readonly record struct CultureMatch(CultureRoute Route, string Path, string CanonicalPath, bool IsCanonical)
{
    /// <summary>Whether <see cref="CanonicalPath"/> is the fallback of a declared page <see cref="Route"/> lacks, which stands for the whole path and its query.</summary>
    public bool IsFallback { get; init; }
}
