#!/usr/bin/env dotnet
#:property PublishAot=false

// Builds the world map's data from Natural Earth and CLDR: each country's shape or label point in the Equal Earth
// projection, the dots and clusters for each width, the English names as the component's lookups, and the Hebrew and
// Spanish names in their language packs.
//
//   usage: dotnet run scripts/cs/BuildWorldMapData.cs -- <natural earth folder> <cldr folder> <repository root>
//          <natural earth version> <cldr version> [--format]
//
// The Natural Earth folder holds the GeoJSON of the 1:110m map units and the 1:10m countries and map units. The CLDR
// folder holds the cldr-core and cldr-localenames-full packages, each unpacked into a folder of its name.
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

var switches = args.Where(argument => argument.StartsWith("--", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
var positional = args.Where(argument => !argument.StartsWith("--", StringComparison.Ordinal)).ToArray();
if (positional.Length != 5)
{
    Console.Error.WriteLine("usage: BuildWorldMapData.cs <natural earth folder> <cldr folder> <repository root> <natural earth version> <cldr version> [--format]");
    return 2;
}

var (naturalEarthFolder, cldrFolder, repositoryRoot, naturalEarthVersion, cldrVersion) = (positional[0], positional[1], positional[2], positional[3], positional[4]);

try
{
    var accepted = WorldMapSources.ReadAcceptedCodes(cldrFolder);
    var names = WorldMapSources.ReadNames(cldrFolder, accepted, ["en", "he", "es"]);
    var countries = WorldMapSources.ReadCountries(naturalEarthFolder, accepted);
    var drawing = WorldMapDrawing.Create(countries);

    var mapsFolder = Path.Combine(repositoryRoot, "src", "Blazor", "Forma.Blazor.Maps");
    WorldMapOutput.WriteAsset(Path.Combine(mapsFolder, "_assets", "world.json"), drawing, accepted, naturalEarthVersion, cldrVersion, switches.Contains("--format"));
    WorldMapOutput.WriteNameLookups(Path.Combine(mapsFolder, "FormaWorldMap.Countries.cs"), accepted, names["en"], cldrVersion);
    var ownKeys = WorldMapSources.ReadOwnKeys(mapsFolder);
    WorldMapOutput.WriteLanguagePack(Path.Combine(repositoryRoot, "src", "Locales", "Forma.Blazor.Locales.Hebrew", "Forma.Blazor.Maps", "he.json"), "he", ownKeys, accepted, names["en"], names["he"]);
    WorldMapOutput.WriteLanguagePack(Path.Combine(repositoryRoot, "src", "Locales", "Forma.Blazor.Locales.Spanish", "Forma.Blazor.Maps", "es.json"), "es", ownKeys, accepted, names["en"], names["es"]);

    Console.WriteLine($"{drawing.Countries.Count} countries drawn, {drawing.Countries.Count(country => country.Shape is not null)} of them as shapes, and {accepted.Count - drawing.Countries.Count} in the table alone.");
    foreach (var tier in drawing.Tiers)
    {
        Console.WriteLine($"At {tier.Width}px: {tier.Dots.Count} dots and {tier.Clusters.Count} clusters of {tier.Clusters.Sum(cluster => cluster.Codes.Count)} countries.");
    }

    return 0;
}
catch (InvalidDataException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

/// <summary>A point in the map's drawing, in units of a drawing 1,000 wide.</summary>
internal readonly record struct MapPoint(double X, double Y);

/// <summary>A country as Natural Earth gives it: its shape's rings in longitude and latitude, and its label point.</summary>
internal sealed record SourceCountry(string Code, IReadOnlyList<IReadOnlyList<(double Longitude, double Latitude)>> Polygons, (double Longitude, double Latitude)? Label);

/// <summary>A country as the map draws it: its shape's path, its label point and the extent of its largest part.</summary>
internal sealed record DrawnCountry(string Code, string? Shape, MapPoint Label, double Extent);

/// <summary>A cluster of countries whose dots would overlap, drawn as one mark at its members' center.</summary>
internal sealed record MapCluster(MapPoint At, IReadOnlyList<string> Codes);

/// <summary>The dots and clusters a map of one width draws.</summary>
internal sealed record MapTier(int Width, IReadOnlyList<string> Dots, IReadOnlyList<MapCluster> Clusters);

/// <summary>The whole drawing: its size, its countries and its tiers.</summary>
internal sealed record WorldMapDrawingData(int Width, int Height, IReadOnlyList<DrawnCountry> Countries, IReadOnlyList<MapTier> Tiers);

/// <summary>Reads the countries and their names from Natural Earth and CLDR, and the strings the component looks up itself.</summary>
internal static class WorldMapSources
{
    private const string LookupStart = "L[\"";
    private const string LookupEnd = "\"";

    // Natural Earth's units without an ISO code, drawn as part of the country whose code their values arrive under.
    private static readonly Dictionary<string, string> s_foldedUnits = new(StringComparer.Ordinal)
    {
        ["CYN"] = "CY",
        ["SOL"] = "SO",
    };

    /// <summary>The codes the map accepts: CLDR's territories that carry an ISO numeric code.</summary>
    public static IReadOnlyList<string> ReadAcceptedCodes(string cldrFolder)
    {
        var supplemental = Path.Combine(cldrFolder, "cldr-core", "package", "supplemental");
        var containment = ReadJson(Path.Combine(supplemental, "territoryContainment.json"))["supplemental"]!["territoryContainment"]!.AsObject();
        var mappings = ReadJson(Path.Combine(supplemental, "codeMappings.json"))["supplemental"]!["codeMappings"]!.AsObject();

        var groups = containment.Select(entry => entry.Key.Split('-')[0]).ToHashSet(StringComparer.Ordinal);
        var territories = containment
            .Where(entry => !entry.Key.Contains('-', StringComparison.Ordinal))
            .SelectMany(entry => entry.Value!["_contains"]!.AsArray().Select(member => member!.GetValue<string>()))
            .Where(code => IsTerritoryCode(code) && !groups.Contains(code))
            .ToHashSet(StringComparer.Ordinal);

        return [.. territories.Where(code => mappings[code]?["_numeric"] is not null).Order(StringComparer.Ordinal)];
    }

    /// <summary>Each culture's standard name for each accepted code.</summary>
    public static Dictionary<string, Dictionary<string, string>> ReadNames(string cldrFolder, IReadOnlyList<string> accepted, IReadOnlyList<string> cultures)
    {
        var names = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var culture in cultures)
        {
            var path = Path.Combine(cldrFolder, "cldr-localenames-full", "package", "main", culture, "territories.json");
            var territories = ReadJson(path)["main"]![culture]!["localeDisplayNames"]!["territories"]!.AsObject();
            var missing = accepted.Where(code => territories[code] is null).ToList();
            if (missing.Count > 0)
            {
                throw new InvalidDataException($"CLDR names no {culture} name for {string.Join(", ", missing)}.");
            }

            names[culture] = accepted.ToDictionary(code => code, code => territories[code]!.GetValue<string>(), StringComparer.Ordinal);
        }

        var english = names["en"].Values.GroupBy(name => name, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToList();
        if (english.Count > 0)
        {
            throw new InvalidDataException($"CLDR gives two countries the English name {string.Join(", ", english)}, which can't key a locale file.");
        }

        return names;
    }

    /// <summary>Every accepted country Natural Earth draws: its shape from the 1:110m map units, and its label point.</summary>
    public static IReadOnlyList<SourceCountry> ReadCountries(string naturalEarthFolder, IReadOnlyList<string> accepted)
    {
        var acceptedSet = accepted.ToHashSet(StringComparer.Ordinal);
        var shapes = new Dictionary<string, List<IReadOnlyList<(double, double)>>>(StringComparer.Ordinal);
        foreach (var feature in ReadFeatures(Path.Combine(naturalEarthFolder, "ne_110m_admin_0_map_units.geojson")))
        {
            var code = CodeOf(feature) ?? throw new InvalidDataException($"Natural Earth's 1:110m map unit {feature["properties"]!["NAME_EN"]} carries no ISO code, and the map folds it into none.");
            if (code == "AQ")
            {
                continue;
            }

            if (!acceptedSet.Contains(code))
            {
                throw new InvalidDataException($"Natural Earth's 1:110m map units draw {code}, which isn't a country CLDR names.");
            }

            if (!shapes.TryGetValue(code, out var polygons))
            {
                shapes[code] = polygons = [];
            }

            polygons.AddRange(ReadPolygons(feature["geometry"]!));
        }

        // A label point from the 1:10m countries, or failing them the 1:10m map units, which part territories the
        // countries draw within another.
        var labels = new Dictionary<string, (double, double)>(StringComparer.Ordinal);
        foreach (var file in new[] { "ne_10m_admin_0_countries.geojson", "ne_10m_admin_0_map_units.geojson" })
        {
            foreach (var feature in ReadFeatures(Path.Combine(naturalEarthFolder, file)))
            {
                var code = CodeOf(feature);
                if (code is null || code == "AQ" || !acceptedSet.Contains(code) || labels.ContainsKey(code))
                {
                    continue;
                }

                var properties = feature["properties"]!;
                labels[code] = (properties["LABEL_X"]!.GetValue<double>(), properties["LABEL_Y"]!.GetValue<double>());
            }
        }

        var drawn = accepted.Where(code => code != "AQ").ToList();
        var unplaced = drawn.Where(code => !labels.ContainsKey(code)).ToList();
        if (unplaced.Count > 0)
        {
            throw new InvalidDataException($"Natural Earth places no label point for {string.Join(", ", unplaced)}, so the map can't draw every country but Antarctica.");
        }

        return [.. drawn.Select(code => new SourceCountry(code, shapes.TryGetValue(code, out var polygons) ? polygons : [], labels[code]))];
    }

    // Whether a code is a territory's, two letters from A to Z, rather than a group's number or anything else a download holds,
    // since each code is written into the component's source.
    private static bool IsTerritoryCode(string code)
        => code is [>= 'A' and <= 'Z', >= 'A' and <= 'Z'];

    private static string? CodeOf(JsonNode feature)
    {
        var properties = feature["properties"]!;
        foreach (var field in new[] { "ISO_A2_EH", "ISO_A2" })
        {
            var code = properties[field]?.GetValue<string>();
            if (code is not null and not "-99")
            {
                return code;
            }
        }

        var unit = properties["ADM0_A3"]?.GetValue<string>();
        return unit is not null && s_foldedUnits.TryGetValue(unit, out var folded) ? folded : null;
    }

    private static IEnumerable<IReadOnlyList<(double, double)>> ReadPolygons(JsonNode geometry)
    {
        var type = geometry["type"]!.GetValue<string>();
        var polygons = type switch
        {
            "Polygon" => [geometry["coordinates"]!.AsArray()],
            "MultiPolygon" => geometry["coordinates"]!.AsArray().Select(polygon => polygon!.AsArray()),
            _ => throw new InvalidDataException($"Natural Earth draws a {type}, which isn't a shape the map reads."),
        };

        foreach (var polygon in polygons)
        {
            foreach (var ring in polygon)
            {
                yield return [.. ring!.AsArray().Select(point => (point![0]!.GetValue<double>(), point[1]!.GetValue<double>()))];
            }
        }
    }

    private static IEnumerable<JsonNode> ReadFeatures(string path)
        => ReadJson(path)["features"]!.AsArray().Select(feature => feature!);

    private static JsonNode ReadJson(string path)
    {
        if (!File.Exists(path))
        {
            throw new InvalidDataException($"{path} isn't there to read.");
        }

        return JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    }

    // The keys the component's markup and code look up, the generated name lookups aside.
    public static IReadOnlySet<string> ReadOwnKeys(string mapsFolder)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var path in Directory.EnumerateFiles(mapsFolder, "*.razor").Concat(Directory.EnumerateFiles(mapsFolder, "*.razor.cs")))
        {
            var text = File.ReadAllText(path);

            for (var start = text.IndexOf(LookupStart, StringComparison.Ordinal); start >= 0; start = text.IndexOf(LookupStart, start + 1, StringComparison.Ordinal))
            {
                var keyStart = start + LookupStart.Length;
                var keyEnd = text.IndexOf(LookupEnd, keyStart, StringComparison.Ordinal);

                if (keyEnd > keyStart)
                {
                    keys.Add(text[keyStart..keyEnd]);
                }
            }
        }

        return keys;
    }
}

/// <summary>Projects the countries by Equal Earth and forms each width's dots and clusters.</summary>
internal static class WorldMapDrawing
{
    private const double DrawingWidth = 1000;
    private const double Margin = 4;
    private const double SmallestShape = 4;
    private const double TargetSize = 24;
    private static readonly int[] s_tierWidths = [320, 640, 1280];

    private const double A1 = 1.340264;
    private const double A2 = -0.081106;
    private const double A3 = 0.000893;
    private const double A4 = 0.003796;
    private static readonly double s_m = Math.Sqrt(3) / 2;
    private static readonly double s_scale = DrawingWidth / 2 / Project(180, 0).X;

    public static WorldMapDrawingData Create(IReadOnlyList<SourceCountry> countries)
    {
        var projected = countries.Select(country => (
            country.Code,
            Polygons: country.Polygons.Select(ring => ring.Select(point => ToDrawing(point.Longitude, point.Latitude)).ToList()).ToList(),
            Label: ToDrawing(country.Label!.Value.Longitude, country.Label.Value.Latitude))).ToList();

        var points = projected.SelectMany(country => country.Polygons.SelectMany(ring => ring).Append(country.Label)).ToList();
        var top = points.Min(point => point.Y) - Margin;
        var height = (int)Math.Ceiling(points.Max(point => point.Y) - top + Margin);

        var drawn = projected.Select(country =>
        {
            var rings = country.Polygons.Select(ring => Quantize(ring, top)).Where(ring => ring.Count >= 3 && Area(ring) > 0).ToList();
            var extent = rings.Count == 0 ? 0 : rings.Max(MeasureExtent);
            var label = new MapPoint(Math.Round(country.Label.X, 1), Math.Round(country.Label.Y - top, 1));
            return new DrawnCountry(country.Code, rings.Count == 0 ? null : WritePath(rings), label, extent);
        }).ToList();

        var tiers = s_tierWidths.Select(width => CreateTier(width, drawn)).ToList();
        return new WorldMapDrawingData((int)DrawingWidth, height, drawn, tiers);
    }

    // A country takes a dot where it has no shape or its largest part spans fewer pixels than the smallest shape the map
    // draws alone at the tier's width; dots whose targets would overlap merge, the closest pair first, into clusters at
    // their members' center, until no two overlap.
    private static MapTier CreateTier(int width, IReadOnlyList<DrawnCountry> countries)
    {
        var unitsPerPixel = DrawingWidth / width;
        var marks = countries
            .Where(country => country.Shape is null || country.Extent < SmallestShape * unitsPerPixel)
            .Select(country => (Codes: new List<string> { country.Code }, At: country.Label))
            .ToList();

        var reach = TargetSize * unitsPerPixel;
        while (true)
        {
            var closest = (First: -1, Second: -1, Distance: double.MaxValue);
            for (var first = 0; first < marks.Count; first++)
            {
                for (var second = first + 1; second < marks.Count; second++)
                {
                    var distance = Distance(marks[first].At, marks[second].At);
                    if (distance < closest.Distance)
                    {
                        closest = (first, second, distance);
                    }
                }
            }

            if (closest.Distance >= reach)
            {
                break;
            }

            var (one, other) = (marks[closest.First], marks[closest.Second]);
            var count = one.Codes.Count + other.Codes.Count;
            var at = new MapPoint(
                ((one.At.X * one.Codes.Count) + (other.At.X * other.Codes.Count)) / count,
                ((one.At.Y * one.Codes.Count) + (other.At.Y * other.Codes.Count)) / count);
            marks[closest.First] = ([.. one.Codes, .. other.Codes], at);
            marks.RemoveAt(closest.Second);
        }

        var dots = marks.Where(mark => mark.Codes.Count == 1).Select(mark => mark.Codes[0]).Order(StringComparer.Ordinal).ToList();
        var clusters = marks
            .Where(mark => mark.Codes.Count > 1)
            .Select(mark => new MapCluster(new MapPoint(Math.Round(mark.At.X, 1), Math.Round(mark.At.Y, 1)), [.. mark.Codes.Order(StringComparer.Ordinal)]))
            .OrderBy(cluster => cluster.Codes[0], StringComparer.Ordinal)
            .ToList();
        return new MapTier(width, dots, clusters);
    }

    // The longer of a ring's width and height.
    private static double MeasureExtent(List<(int X, int Y)> ring)
    {
        var (left, right, top, bottom) = (int.MaxValue, int.MinValue, int.MaxValue, int.MinValue);
        foreach (var (x, y) in ring)
        {
            (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
        }

        return Math.Max(right - left, bottom - top);
    }

    private static MapPoint ToDrawing(double longitude, double latitude)
    {
        var (x, y) = Project(longitude, latitude);
        return new MapPoint((DrawingWidth / 2) + (x * s_scale), -y * s_scale);
    }

    private static (double X, double Y) Project(double longitude, double latitude)
    {
        var lambda = longitude * Math.PI / 180;
        var theta = Math.Asin(s_m * Math.Sin(latitude * Math.PI / 180));
        var theta2 = theta * theta;
        var theta6 = theta2 * theta2 * theta2;
        var x = lambda * Math.Cos(theta) / (s_m * (A1 + (3 * A2 * theta2) + (theta6 * ((7 * A3) + (9 * A4 * theta2)))));
        var y = theta * (A1 + (A2 * theta2) + (theta6 * (A3 + (A4 * theta2))));
        return (x, y);
    }

    private static List<(int X, int Y)> Quantize(List<MapPoint> ring, double top)
    {
        var quantized = new List<(int X, int Y)>(ring.Count);
        foreach (var point in ring)
        {
            var next = ((int)Math.Round(point.X), (int)Math.Round(point.Y - top));
            if (quantized.Count == 0 || quantized[^1] != next)
            {
                quantized.Add(next);
            }
        }

        if (quantized.Count > 1 && quantized[0] == quantized[^1])
        {
            quantized.RemoveAt(quantized.Count - 1);
        }

        return quantized;
    }

    private static double Area(List<(int X, int Y)> ring)
    {
        var area = 0d;
        for (var index = 0; index < ring.Count; index++)
        {
            var (current, next) = (ring[index], ring[(index + 1) % ring.Count]);
            area += (current.X * next.Y) - (next.X * current.Y);
        }

        return Math.Abs(area) / 2;
    }

    // Each ring starts at an absolute point and goes on in relative steps, a minus sign parting two numbers where it
    // stands and a space where none does.
    private static string WritePath(List<List<(int X, int Y)>> rings)
    {
        var path = new StringBuilder();
        foreach (var ring in rings)
        {
            path.Append(CultureInfo.InvariantCulture, $"M{ring[0].X} {ring[0].Y}l");
            for (var index = 1; index < ring.Count; index++)
            {
                AppendNumber(path, ring[index].X - ring[index - 1].X, index > 1);
                AppendNumber(path, ring[index].Y - ring[index - 1].Y, true);
            }

            path.Append('z');
        }

        return path.ToString();
    }

    private static void AppendNumber(StringBuilder path, int number, bool follows)
    {
        if (follows && number >= 0)
        {
            path.Append(' ');
        }

        path.Append(number.ToString(CultureInfo.InvariantCulture));
    }

    private static double Distance(MapPoint one, MapPoint other)
        => Math.Sqrt(((one.X - other.X) * (one.X - other.X)) + ((one.Y - other.Y) * (one.Y - other.Y)));
}

/// <summary>Writes the asset, the English lookups and the language packs.</summary>
internal static class WorldMapOutput
{
    private static readonly JsonSerializerOptions s_indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly JsonSerializerOptions s_compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static void WriteAsset(string path, WorldMapDrawingData drawing, IReadOnlyList<string> accepted, string naturalEarthVersion, string cldrVersion, bool format)
    {
        var drawnCodes = drawing.Countries.Select(country => country.Code).ToHashSet(StringComparer.Ordinal);
        var asset = new JsonObject
        {
            ["source"] = $"Natural Earth {naturalEarthVersion}, CLDR {cldrVersion}",
            ["width"] = drawing.Width,
            ["height"] = drawing.Height,
            ["countries"] = new JsonArray([.. drawing.Countries.Select(country =>
            {
                var entry = new JsonObject { ["code"] = country.Code };
                if (country.Shape is not null)
                {
                    entry["shape"] = country.Shape;
                }

                entry["label"] = new JsonArray(country.Label.X, country.Label.Y);
                return (JsonNode)entry;
            })]),
            ["tableOnly"] = new JsonArray([.. accepted.Where(code => !drawnCodes.Contains(code)).Select(code => (JsonNode)code)]),
            ["tiers"] = new JsonArray([.. drawing.Tiers.Select(tier => (JsonNode)new JsonObject
            {
                ["width"] = tier.Width,
                ["dots"] = new JsonArray([.. tier.Dots.Select(code => (JsonNode)code)]),
                ["clusters"] = new JsonArray([.. tier.Clusters.Select(cluster => (JsonNode)new JsonObject
                {
                    ["at"] = new JsonArray(cluster.At.X, cluster.At.Y),
                    ["codes"] = new JsonArray([.. cluster.Codes.Select(code => (JsonNode)code)]),
                })]),
            })]),
        };

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, asset.ToJsonString(format ? s_indented : s_compact) + "\n", new UTF8Encoding(false));
    }

    public static void WriteNameLookups(string path, IReadOnlyList<string> accepted, IReadOnlyDictionary<string, string> english, string cldrVersion)
    {
        var source = new StringBuilder();
        source.Append("namespace Forma.Blazor.Components.Maps;\n\n");
        source.Append(CultureInfo.InvariantCulture, $"// Written by scripts/Update-WorldMapData.ps1 from CLDR {cldrVersion}'s English names; run it again rather than editing this file.\n");
        source.Append("public sealed partial class FormaWorldMap\n{\n");
        source.Append("    /// <summary>The name of the country <paramref name=\"code\"/> stands for, in the map's culture.</summary>\n");
        source.Append("    private string GetCountryName(string code)\n");
        source.Append("        => code switch\n        {\n");
        foreach (var code in accepted)
        {
            source.Append(CultureInfo.InvariantCulture, $"            \"{code}\" => L[\"{english[code].Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"],\n");
        }

        source.Append("            _ => throw new ArgumentOutOfRangeException(nameof(code), code, \"The map knows no country by this code.\"),\n");
        source.Append("        };\n}\n");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, source.ToString(), new UTF8Encoding(false));
    }

    // The pack's section keeps the localizations of the component's own strings first, in their order, and takes the names after them.
    public static void WriteLanguagePack(string path, string culture, IReadOnlySet<string> ownKeys, IReadOnlyList<string> accepted, IReadOnlyDictionary<string, string> english, IReadOnlyDictionary<string, string> localized)
    {
        var existing = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path))!.AsObject() : null;
        var ownStrings = existing?["FormaWorldMap"]?.AsObject().Where(entry => ownKeys.Contains(entry.Key)).ToList() ?? [];

        var section = new JsonObject();
        foreach (var (key, value) in ownStrings)
        {
            section[key] = value!.DeepClone();
        }

        foreach (var code in accepted.OrderBy(code => english[code], StringComparer.Ordinal))
        {
            section[english[code]] = localized[code];
        }

        var pack = new JsonObject
        {
            ["$localization"] = existing?["$localization"]?.GetValue<string>() ?? $"SchemaVersion: 1.0.0; Culture: {culture};",
            ["FormaWorldMap"] = section,
        };

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, pack.ToJsonString(s_indented).ReplaceLineEndings("\n") + "\n", new UTF8Encoding(false));
    }
}
