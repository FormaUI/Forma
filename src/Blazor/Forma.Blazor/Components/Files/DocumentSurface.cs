namespace Forma.Blazor.Components.Files;

/// <summary>The surface <see cref="FormaFileViewer"/> previews a document on.</summary>
internal enum DocumentSurface
{
    /// <summary>The document's text, escaped.</summary>
    Text,

    /// <summary>A frame sandboxed with neither scripts nor an origin of its own.</summary>
    SandboxedFrame,

    /// <summary>An object the browser shows a PDF in, for a PDF its provider vouches for.</summary>
    EmbeddedPdf,

    /// <summary>A link that downloads the document.</summary>
    Download,
}
