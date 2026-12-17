namespace Forma.Blazor.Components.Files;

/// <summary>The surface <see cref="FormaFileViewer"/> previews a document on.</summary>
internal enum DocumentSurface
{
    /// <summary>The document's text, escaped.</summary>
    Text,

    /// <summary>A frame sandboxed with neither scripts nor an origin of its own.</summary>
    SandboxedFrame,

    /// <summary>A link that downloads the document.</summary>
    Download,
}
