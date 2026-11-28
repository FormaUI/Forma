namespace Forma.Framework.Culture.Router;

/// <summary>A page's address in one culture, an alternate of its address in every other culture that has the page.</summary>
/// <param name="Route">The culture.</param>
/// <param name="Address">The page's address in the culture, relative to the application's root, escaped, its culture segment and query included.</param>
public sealed record CultureAlternate(CultureRoute Route, string Address);
