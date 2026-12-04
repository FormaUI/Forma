namespace Forma.Framework.Icons.Glyphs;

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Forma.Framework.Icons;

/// <summary>Provides the library's own artwork: every glyph and brand mark embedded in this assembly, and any character.</summary>
public sealed class GlyphIconProvider : IIconProvider
{
    /// <summary>The provider every component without a registered one draws through.</summary>
    public static GlyphIconProvider Instance { get; } = new();

    private const string GlyphResourceName = "Forma.Framework.Icons.Glyphs._assets.glyphs.json";
    private const string BrandResourceName = "Forma.Framework.Icons.Glyphs._assets.brands.json";

    private static readonly Lazy<GlyphSet> Glyphs = new(LoadGlyphs);
    private static readonly Lazy<FrozenDictionary<Brand, IconArtwork>> Brands = new(LoadBrands);

    /// <inheritdoc />
    public bool TryGetArtwork(Icon icon, IconSize size, out IconArtwork artwork)
    {
        ArgumentNullException.ThrowIfNull(icon);

        switch (icon)
        {
            case GlyphIcon { Glyph: Glyph.None }:
                throw new ArgumentOutOfRangeException(nameof(icon), "Glyph.None names no artwork.");
            case BrandIcon { Brand: Brand.None }:
                throw new ArgumentOutOfRangeException(nameof(icon), "Brand.None names no artwork.");
            case GlyphIcon glyph:
                return TryGetGlyph(glyph, size, out artwork);
            case BrandIcon brand:
                if (Brands.Value.TryGetValue(brand.Brand, out var mark))
                {
                    artwork = mark;
                    return true;
                }

                artwork = IconArtwork.None;
                return false;
            case CharacterIcon character:
                artwork = IconArtwork.Character(character.Character);
                return true;
            default:
                artwork = IconArtwork.None;
                return false;
        }
    }

    /// <inheritdoc />
    public IconArtwork GetArtwork(Icon icon, IconSize size)
    {
        if (!TryGetArtwork(icon, size, out var artwork))
        {
            throw new ArgumentOutOfRangeException(nameof(icon), $"No artwork is embedded for {icon}; rebuild it with scripts/Build-GlyphPack.ps1 or scripts/Build-BrandPack.ps1.");
        }

        return artwork;
    }

    private static bool TryGetGlyph(GlyphIcon icon, IconSize size, out IconArtwork artwork)
    {
        var index = (int)icon.Variant;

        foreach (var grid in GetGrids(size))
        {
            if (Glyphs.Value.TryGetVariants(icon.Glyph, grid, out var variants)
                && (uint)index < (uint)variants.Length
                && variants[index] is { } foundArtwork)
            {
                artwork = foundArtwork;
                return true;
            }
        }

        artwork = IconArtwork.None;
        return false;
    }

    // The grid whose stroke lands on whole pixels at the size, then the other as a fallback.
    private static ReadOnlySpan<int> GetGrids(IconSize size)
        => size is IconSize.Small or IconSize.Large ? [24, 32] : [32, 24];

    private static Stream OpenResource(string name, string script)
        => typeof(GlyphIconProvider).GetTypeInfo().Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"The resource '{name}' is missing; rebuild it with {script}.");

    private static GlyphSet LoadGlyphs()
    {
        using var stream = OpenResource(GlyphResourceName, "scripts/Build-GlyphPack.ps1");

        var json = new byte[stream.Length];
        stream.ReadExactly(json);

        return new GlyphSet(json);
    }

    private static FrozenDictionary<Brand, IconArtwork> LoadBrands()
    {
        using var stream = OpenResource(BrandResourceName, "scripts/Build-BrandPack.ps1");

        var rawBrandSet = JsonSerializer.Deserialize(stream, IconSetJsonContext.Default.RawBrandSet)
            ?? throw new InvalidOperationException($"The resource '{BrandResourceName}' could not be read.");

        var set = new Dictionary<Brand, IconArtwork>(rawBrandSet.Brands.Count);

        foreach (var (name, mark) in rawBrandSet.Brands)
        {
            if (Enum.TryParse<Brand>(name, out var brand) && brand is not Brand.None)
            {
                set[brand] = IconArtwork.Brand(mark.ViewBox, [new IconPath { Data = mark.D }], mark.Title);
            }
        }

        return set.ToFrozenDictionary();
    }

    private static bool TryMapVariant(string styleName, out GlyphVariant variant)
    {
        if (string.Equals(styleName, "regular", StringComparison.OrdinalIgnoreCase))
        {
            variant = GlyphVariant.Default;
            return true;
        }

        if (string.Equals(styleName, "filled", StringComparison.OrdinalIgnoreCase))
        {
            variant = GlyphVariant.Alternate;
            return true;
        }

        variant = default;
        return false;
    }

    /// <summary>The embedded glyph set, each glyph read from its JSON the first time it is asked for.</summary>
    /// <remarks>
    /// The set holds every glyph at two grids in two variants, close to a megabyte of JSON, which under WebAssembly took the page's main
    /// thread most of a second to read whole. The set keys each glyph by its name, which no other key and no path's data spells, so a glyph
    /// is found by its key's bytes and its value alone is read: the first icon drawn reads its own glyph.
    /// </remarks>
    /// <param name="json">The set's JSON.</param>
    private sealed class GlyphSet(byte[] json)
    {
        private static readonly int VariantCount = Enum.GetValues<GlyphVariant>().Length;

        private readonly ConcurrentDictionary<Glyph, Dictionary<int, IconArtwork[]>> _glyphs = [];

        /// <summary>Finds a glyph's variants at a grid, reading the glyph the first time it is asked for.</summary>
        /// <param name="glyph">The glyph.</param>
        /// <param name="grid">The grid it is drawn on.</param>
        /// <param name="variants">Its variants, by <see cref="GlyphVariant"/>.</param>
        public bool TryGetVariants(Glyph glyph, int grid, [MaybeNullWhen(false)] out IconArtwork[] variants)
            => _glyphs.GetOrAdd(glyph, static (glyph, set) => set.ReadGlyph(glyph), this).TryGetValue(grid, out variants);

        // The glyph's grids, none where the set holds no glyph of that name.
        private Dictionary<int, IconArtwork[]> ReadGlyph(Glyph glyph)
        {
            var key = Encoding.UTF8.GetBytes($"\"{glyph}\":");
            var keyIndex = json.AsSpan().IndexOf(key);

            if (keyIndex < 0)
            {
                return [];
            }

            var value = json.AsSpan(keyIndex + key.Length);
            var reader = new Utf8JsonReader(value);

            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                throw new InvalidOperationException($"The glyph {glyph} in the resource '{GlyphResourceName}' could not be read.");
            }

            reader.Skip();

            var byGrid = JsonSerializer.Deserialize(value[..(int)reader.BytesConsumed], IconSetJsonContext.Default.DictionaryStringDictionaryStringRawGlyphStyle)
                ?? throw new InvalidOperationException($"The glyph {glyph} in the resource '{GlyphResourceName}' could not be read.");
            Dictionary<int, IconArtwork[]> glyphGrids = [];

            foreach (var (gridName, byStyle) in byGrid)
            {
                var grid = int.Parse(gridName, CultureInfo.InvariantCulture);
                var variants = new IconArtwork[VariantCount];

                foreach (var (styleName, style) in byStyle)
                {
                    if (TryMapVariant(styleName, out var variant))
                    {
                        variants[(int)variant] = IconArtwork.Vector(
                            $"0 0 {grid} {grid}",
                            [.. style.Paths.Select(path => new IconPath
                            {
                                Data = path.D,
                                Opacity = path.O ?? 1,
                                StrokeWidth = path.F is true ? 0 : style.Stroke,
                            })]);
                    }
                }

                glyphGrids[grid] = variants;
            }

            return glyphGrids;
        }
    }
}

/// <summary>One style of one glyph: the stroke width its paths are drawn with, zero for a filled drawing, and the paths.</summary>
internal sealed record RawGlyphStyle(
    [property: JsonPropertyName("stroke")] double Stroke,
    [property: JsonPropertyName("paths")] RawGlyphPath[] Paths);

/// <summary>One path of one glyph: its data, an optional opacity, and whether it is filled inside a stroke drawing.</summary>
internal sealed record RawGlyphPath(
    [property: JsonPropertyName("d")] string D,
    [property: JsonPropertyName("o")] double? O,
    [property: JsonPropertyName("f")] bool? F);

/// <summary>The embedded brand set, keyed by brand name.</summary>
internal sealed record RawBrandSet(
    [property: JsonPropertyName("brands")] Dictionary<string, RawBrandMark> Brands);

/// <summary>One brand mark: its view box, its single solid path, and the brand's name.</summary>
internal sealed record RawBrandMark(
    [property: JsonPropertyName("viewBox")] string ViewBox,
    [property: JsonPropertyName("d")] string D,
    [property: JsonPropertyName("title")] string Title);

// One glyph of the embedded set, keyed by grid size, then style name.
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, RawGlyphStyle>>))]
[JsonSerializable(typeof(RawBrandSet))]
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
internal sealed partial class IconSetJsonContext : JsonSerializerContext;
