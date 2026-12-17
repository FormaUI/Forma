namespace Forma.Blazor.Browser.Components.Checks.Services;

using Forma.Framework.Resources;

/// <summary>A resource provider resolving the checks' own <c>check:</c> addresses: documents it holds already converted to markup, and a page
/// that runs script, which the server serves as HTML, declared as other types.</summary>
public sealed class CheckResourceProvider : IResourceProvider
{
    private const string HostilePage = "_content/Forma.Blazor.Browser.Components.Checks/hostile.html";

    private static readonly Dictionary<string, ResourceInfo> Documents = new(StringComparer.Ordinal)
    {
        ["check:notes.md"] = new MarkupResourceInfo("check:notes.md", "<h1>Notes</h1><p>The first document.</p>") { Name = "notes.md" },
        ["check:todo.md"] = new MarkupResourceInfo("check:todo.md", "<h1>To Do</h1><p>The second document.</p><p id=\"pinned\" style=\"position: fixed; top: 0; left: 0\">Pinned</p>") { Name = "todo.md" },
        ["check:hostile.txt"] = new DocumentResourceInfo(HostilePage) { Name = "notes.txt", ContentType = "text/plain" },
        ["check:hostile.svg"] = new DocumentResourceInfo(HostilePage) { Name = "drawing.svg", ContentType = "image/svg+xml" },
        ["check:hostile.pdf"] = new DocumentResourceInfo(HostilePage) { Name = "brief.pdf", ContentType = "application/pdf" },
    };

    /// <inheritdoc />
    public ValueTask<ResourceInfo?> GetResourceAsync(string source, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return ValueTask.FromResult(Documents.GetValueOrDefault(source));
    }
}
