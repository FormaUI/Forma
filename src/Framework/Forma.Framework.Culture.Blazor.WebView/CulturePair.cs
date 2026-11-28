namespace Forma.Framework.Culture.Blazor.WebView;

using System.Globalization;

/// <summary>A pair of cultures the application holds: the one that formats dates, numbers and collation, and the one that chooses strings and direction.</summary>
/// <param name="Culture">The culture that formats dates, numbers and collation.</param>
/// <param name="UICulture">The culture that chooses strings and direction.</param>
internal sealed record CulturePair(CultureInfo Culture, CultureInfo UICulture);
