namespace Forma.Blazor.Showcase;

using Forma.Framework.Resources;

/// <summary>A resource provider vouching for the PDF the Showcase ships, which it answers as <c>application/pdf</c> with <c>X-Content-Type-Options: nosniff</c>.</summary>
public sealed class ShowcasePdfProvider : IResourceProvider
{
    /// <summary>The address of the PDF the Showcase ships.</summary>
    public const string Address = "/media/sample.pdf";

    /// <inheritdoc />
    public ValueTask<ResourceInfo?> GetResourceAsync(string source, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        var path = source.Split('?', 2)[0];

        return ValueTask.FromResult<ResourceInfo?>(path.Equals(Address, StringComparison.Ordinal)
            ? new DocumentResourceInfo(source) { ContentType = "application/pdf", IsTrusted = true }
            : null);
    }
}
