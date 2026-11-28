namespace Forma.Framework.Culture.Browser.Interop;

/// <summary>A page whose path differs by culture, as a page publishes it: its path in each culture that has it, and the address a culture without it leads to.</summary>
public sealed record CultureRouteMapPage
{
    /// <summary>The page's name.</summary>
    public required string Name { get; init; }

    /// <summary>The page's path in each culture that has it, by the culture's token, unescaped and without the culture segment.</summary>
    public required IReadOnlyDictionary<string, string> Paths { get; init; }

    /// <summary>The address a culture without the page leads to, unescaped and without the culture segment; the culture's home page where it is <see langword="null"/>.</summary>
    public string? Fallback { get; init; }
}
