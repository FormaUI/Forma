namespace Forma.Blazor.Showcase.Components.Pages.Maps;

public sealed partial class FormaWorldMapPage
{
    // Countries in the order the demonstrations rank them, the first holding the most.
    private static readonly string[] RankedCountries =
    [
        "US", "DE", "GB", "FR", "IN", "BR", "JP", "CA", "ES", "IT", "NL", "AU", "MX", "PL", "SE", "IL", "KR", "TR", "AR", "CH",
        "BE", "ZA", "ID", "NG", "EG", "CO", "AT", "NO", "DK", "FI", "PT", "IE", "CZ", "RO", "GR", "HU", "CL", "PE", "PH", "VN",
        "TH", "MY", "SG", "NZ", "KE", "MA", "UA", "SA", "AE", "PK", "BD", "LK", "CR", "UY", "EC", "IS", "LU", "MT", "CY", "EE",
        "LV", "LT", "SI", "HR", "RS", "MC", "SH", "FJ", "MU", "BB",
    ];

    private readonly Dictionary<string, double> _revenue = RankedCountries.Take(40).Select((code, rank) => (code, rank)).ToDictionary(entry => entry.code, entry => Math.Round(250_000 / Math.Pow(entry.rank + 1, 1.6)), StringComparer.Ordinal);

    private readonly double[] _revenueBreakpoints = [1_000, 10_000, 50_000];

    private readonly Dictionary<string, double> _orders = RankedCountries.Take(30).Select((code, rank) => (code, rank)).ToDictionary(entry => entry.code, entry => entry.rank % 7 == 6 ? 0 : Math.Round(900 / (entry.rank + 1.0)), StringComparer.Ordinal);

    private readonly Dictionary<string, double> _offices = new(StringComparer.Ordinal) { ["US"] = 1, ["DE"] = 1, ["IL"] = 1, ["JP"] = 1, ["BR"] = 1 };

    private readonly Dictionary<string, double> _empty = [];

    // The country the reader selected on the map to choose from, and the last one chosen.
    private string? _selectedCountry;
    private string? _chosenCountry;

    // The country selected on the map whose host selects a country without data, and the last one chosen from it.
    private string? _selectedCountryWithoutData = "GL";
    private string? _chosenCountryWithoutData;

    /// <summary>The visitors from each ranked country, fewer for each rank down, which the page and its static variant draw.</summary>
    internal static IReadOnlyDictionary<string, double> Visitors { get; } = RankedCountries.Select((code, rank) => (code, rank)).ToDictionary(entry => entry.code, entry => Math.Round(48_000 / Math.Pow(entry.rank + 1, 1.15)), StringComparer.Ordinal);

    private void Choose(string code)
        => _chosenCountry = code;

    private void ChooseWithoutData(string code)
        => _chosenCountryWithoutData = code;
}
