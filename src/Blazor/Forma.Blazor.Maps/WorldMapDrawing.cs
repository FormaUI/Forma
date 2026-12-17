namespace Forma.Blazor.Components.Maps;

using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>The world as a map draws it, from the snapshot of Natural Earth and Unicode CLDR the assembly embeds: its size, each country's shape or label point, and the dots and clusters a map of each width draws.</summary>
internal sealed class WorldMapDrawing
{
    private const string ResourceName = "Forma.Blazor.Components.Maps._assets.world.json";

    // Read on first use and held while the assembly is loaded, since the asset it reads is part of the assembly.
    private static readonly Lazy<WorldMapDrawing> Data = new(Load);

    private WorldMapDrawing(int width, int height, IReadOnlyList<WorldMapCountry> countries, FrozenSet<string> codes, IReadOnlyList<WorldMapTier> tiers)
    {
        Width = width;
        Height = height;
        Countries = countries;
        DrawnCodes = countries.Select(country => country.Code).ToFrozenSet(StringComparer.Ordinal);
        Codes = codes;
        Tiers = tiers;
    }

    /// <summary>The world as the embedded snapshot draws it.</summary>
    public static WorldMapDrawing Current
        => Data.Value;

    /// <summary>The drawing's width, in its own units.</summary>
    public int Width { get; }

    /// <summary>The drawing's height, in its own units.</summary>
    public int Height { get; }

    /// <summary>The countries the map draws, as a shape or as a dot, by code.</summary>
    public IReadOnlyList<WorldMapCountry> Countries { get; }

    /// <summary>The code of every country the map draws.</summary>
    public FrozenSet<string> DrawnCodes { get; }

    /// <summary>The code of every country the map knows: those it draws and those its table alone holds.</summary>
    public FrozenSet<string> Codes { get; }

    /// <summary>The clusters for each width a map is drawn at, the narrowest first.</summary>
    public IReadOnlyList<WorldMapTier> Tiers { get; }

    private static WorldMapDrawing Load()
    {
        using var stream = typeof(WorldMapDrawing).GetTypeInfo().Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The resource '{ResourceName}' is missing; regenerate it with scripts/Update-WorldMapData.ps1.");

        var rawData = JsonSerializer.Deserialize(stream, WorldMapJsonContext.Default.RawWorldMap)
            ?? throw new InvalidOperationException($"The resource '{ResourceName}' could not be read.");

        var dotWidths = rawData.Tiers
            .SelectMany(tier => tier.Dots.Select(code => (Code: code, tier.Width)))
            .GroupBy(dot => dot.Code, StringComparer.Ordinal)
            .ToFrozenDictionary(dots => dots.Key, dots => (IReadOnlyList<int>)Array.AsReadOnly([.. dots.Select(dot => dot.Width)]), StringComparer.Ordinal);
        var countries = rawData.Countries.Select(country => new WorldMapCountry(country.Code, country.Shape, country.Label[0], country.Label[1], dotWidths.GetValueOrDefault(country.Code, []))).ToArray();

        return new WorldMapDrawing(
            rawData.Width,
            rawData.Height,
            Array.AsReadOnly(countries),
            rawData.Countries.Select(country => country.Code).Concat(rawData.TableOnly).ToFrozenSet(StringComparer.Ordinal),
            Array.AsReadOnly([.. rawData.Tiers.Select(tier => new WorldMapTier(
                tier.Width,
                Array.AsReadOnly([.. tier.Clusters.Select(cluster => new WorldMapCluster(cluster.At[0], cluster.At[1], cluster.Codes))])))]));
    }
}

/// <summary>A country the map draws: its code, the path of its shape where it has one, its label point, in the drawing's units, and the widths of the maps that draw it as a dot.</summary>
internal sealed record WorldMapCountry(string Code, string? Shape, double LabelX, double LabelY, IReadOnlyList<int> DotWidths);

/// <summary>The clusters a map of a width draws.</summary>
internal sealed record WorldMapTier(int Width, IReadOnlyList<WorldMapCluster> Clusters);

/// <summary>Countries whose dots would overlap, drawn as one mark at their center, in the drawing's units.</summary>
internal sealed record WorldMapCluster(double X, double Y, IReadOnlyList<string> Codes);

/// <summary>The drawing as its embedded resource holds it.</summary>
internal sealed record RawWorldMap(
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("height")] int Height,
    [property: JsonPropertyName("countries")] IReadOnlyList<RawWorldMapCountry> Countries,
    [property: JsonPropertyName("tableOnly")] IReadOnlyList<string> TableOnly,
    [property: JsonPropertyName("tiers")] IReadOnlyList<RawWorldMapTier> Tiers);

/// <summary>A country as the embedded resource holds it.</summary>
internal sealed record RawWorldMapCountry(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("shape")] string? Shape,
    [property: JsonPropertyName("label")] IReadOnlyList<double> Label);

/// <summary>A width's dots and clusters as the embedded resource holds them.</summary>
internal sealed record RawWorldMapTier(
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("dots")] IReadOnlyList<string> Dots,
    [property: JsonPropertyName("clusters")] IReadOnlyList<RawWorldMapCluster> Clusters);

/// <summary>A cluster as the embedded resource holds it.</summary>
internal sealed record RawWorldMapCluster(
    [property: JsonPropertyName("at")] IReadOnlyList<double> At,
    [property: JsonPropertyName("codes")] IReadOnlyList<string> Codes);

[JsonSerializable(typeof(RawWorldMap))]
internal sealed partial class WorldMapJsonContext : JsonSerializerContext;
