namespace Forma.Framework.Resources.Tests;

// The README's sample provider, word for word from its class on, so the code it documents is the code its tests run.
public sealed class StoredPdfProvider : IResourceProvider
{
    private const string Folder = "/stored/";

    // The server answers a file in /stored/ named *.pdf as application/pdf with X-Content-Type-Options: nosniff.
    public ValueTask<ResourceInfo?> GetResourceAsync(string source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        // The path the browser asks for, without its query or fragment, naming one file in the folder: no dot segment,
        // separator or escape that the browser resolves to an address the rule doesn't answer.
        var path = source.Split('?', '#')[0];
        var name = path.StartsWith(Folder, StringComparison.Ordinal) ? path[Folder.Length..] : string.Empty;
        var isStoredPdf = name.EndsWith(".pdf", StringComparison.Ordinal) && name.IndexOfAny(['/', '\\', '%']) < 0;

        return ValueTask.FromResult<ResourceInfo?>(isStoredPdf
            ? new DocumentResourceInfo(source) { ContentType = "application/pdf", IsTrusted = true }
            : null);
    }
}
