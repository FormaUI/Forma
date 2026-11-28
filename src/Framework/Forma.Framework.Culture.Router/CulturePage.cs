namespace Forma.Framework.Culture.Router;

/// <summary>A page whose path differs by culture: its path in each culture that has it, and the address a reader is led to in a culture without it.</summary>
public sealed record CulturePage
{
    /// <summary>The page's name, which names it in the router's messages and the mapping a page publishes.</summary>
    public required string Name { get; init; }

    /// <summary>The page's path in each culture that has it, by the culture's <see cref="CultureRoute.Token"/>: its address after the culture segment, unescaped, as <c>noticias</c> or <c>news/archive</c>.</summary>
    public required IReadOnlyDictionary<string, string> Paths { get; init; }

    /// <summary>The address a reader is led to in a culture without the page, unescaped and without the culture segment; the culture's home page where it is <see langword="null"/>.</summary>
    public string? Fallback { get; init; }
}
