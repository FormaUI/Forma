namespace Forma.Blazor.Components.Maps;

/// <summary>The countries <see cref="FormaWorldMap"/> knows, by the codes its values take.</summary>
public static class WorldMapCountries
{
    /// <summary>The ISO 3166-1 alpha-2 code of every country the map knows, Kosovo's <c>XK</c> among them.</summary>
    public static IReadOnlySet<string> Codes
        => WorldMapDrawing.Current.Codes;
}
