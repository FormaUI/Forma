namespace Forma.Blazor.Components.Maps;

using System.Globalization;

using Forma.Framework.Css;

using Microsoft.AspNetCore.Components;

/// <summary>Renders a map of the world's countries, each shaded by the class its value falls in, with a legend and a table of the values.</summary>
/// <remarks>
/// The countries' shapes are a drawing stretched over the map's width. A country too small to see, and one without a shape, is a
/// dot placed in fractions of that width, and dots that would overlap are one cluster. The dots and clusters are formed ahead of
/// time for three widths, and a container query draws the set formed for the widest the map reaches.
/// <para>
/// Each country holds its readout beside its shape and its dots, and each cluster holds the names of its countries, so the one under
/// the pointer shows its readout by CSS alone. A range control steps through the countries holding a value in the table's order;
/// while it holds the focus, the country it reads is outlined and shows its readout.
/// </para>
/// </remarks>
public sealed partial class FormaWorldMap : FormaElementBase
{
    private const string DefaultValueFormat = "#,0.##";

    /// <summary>The map's title, which names the figure and its table.</summary>
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    /// <summary>The values the map shades the countries by, each under its country's ISO 3166-1 alpha-2 code.</summary>
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, double> Values { get; set; } = default!;

    /// <summary>The .NET numeric format the map writes its values in.</summary>
    [Parameter] public string? ValueFormat { get; set; }

    /// <summary>The values between the map's classes, ascending.</summary>
    [Parameter] public IReadOnlyList<double>? Breakpoints { get; set; }

    /// <summary>Whether a toggle beneath the map shows its table to every reader.</summary>
    [Parameter] public bool ShowTable { get; set; }

    // The classes and the rows, valid until the parameters are set again or the culture changes, and made again on the next read
    // after either.
    private WorldMapScale? _scale;
    private (string Code, string Name, double Value)[]? _rows;
    private CultureInfo? _scaleCulture;
    private bool _isScaleStale = true;

    // The row the range control reads, the first, the highest value, until the reader moves.
    private int _readIndex;

    private static WorldMapDrawing Drawing
        => WorldMapDrawing.Current;

    private string TitleId
        => $"{ElementId}-title";

    private string Format
        => ValueFormat ?? DefaultValueFormat;

    private WorldMapScale Scale
    {
        get
        {
            var culture = Context.CultureState.Culture;

            if (_scale is null || _isScaleStale || !ReferenceEquals(culture, _scaleCulture))
            {
                _scale = WorldMapScale.Create([.. Values.Values], Breakpoints, Format, culture);
                _rows = null;
                _scaleCulture = culture;
                _isScaleStale = false;
            }

            return _scale;
        }
    }

    private static string ViewBox
        => string.Create(CultureInfo.InvariantCulture, $"0 0 {Drawing.Width} {Drawing.Height}");

    // The plane the countries stand on, in the drawing's proportions.
    private static string PlaneStyle
        => string.Create(CultureInfo.InvariantCulture, $"aspect-ratio: {Drawing.Width} / {Drawing.Height};");

    private string TextDirection
        => Context.CultureState.IsRightToLeft ? "rtl" : "ltr";

    // A single class's values as the legend writes them: the lowest, and the highest where the format writes it apart.
    private (string Lowest, string? Highest) SingleClassTexts
    {
        get
        {
            var lowest = FormatValue(Values.Values.Min());
            var highest = FormatValue(Values.Values.Max());

            return (lowest, highest == lowest ? null : highest);
        }
    }

    // The countries holding a value, from the highest value as written to the lowest and, among values written alike, by name in the culture's order.
    private (string Code, string Name, double Value)[] Rows
    {
        get
        {
            var scale = Scale;

            return _rows ??= [.. Values
                .Select(entry => (Code: entry.Key, Name: GetCountryName(entry.Key), entry.Value))
                .OrderByDescending(row => scale.RoundToResolution(row.Value))
                .ThenBy(row => row.Name, NameComparer)];
        }
    }

    private StringComparer NameComparer
        => StringComparer.Create(Context.CultureState.Culture, ignoreCase: false);

    private int ReadIndex
        => Math.Min(_readIndex, Rows.Length - 1);

    // The country the range control reads, which a static render, and a map without values, draws none of.
    private string? ReadCode
        => RendererInfo.IsInteractive && Rows.Length > 0 ? Rows[ReadIndex].Code : null;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        ArgumentException.ThrowIfNullOrWhiteSpace(Title);
        ArgumentNullException.ThrowIfNull(Values);

        foreach (var (code, value) in Values)
        {
            if (!WorldMapCountries.Codes.Contains(code))
            {
                throw new ArgumentException($"A value stands under the ISO 3166-1 alpha-2 code of a country the map knows, as WorldMapCountries.Codes lists them; '{code}' is none of them.", nameof(Values));
            }

            if (!double.IsFinite(value))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"A country's value is a finite number; {code} holds {value}."), nameof(Values));
            }
        }

        ValidateValueFormat();

        if (Breakpoints is not null)
        {
            ValidateBreakpoints();
        }

        _isScaleStale = true;
    }

    private void ValidateValueFormat()
    {
        try
        {
            _ = 0d.ToString(Format, Context.CultureState.Culture);
        }
        catch (FormatException exception)
        {
            throw new ArgumentException($"The value format is a .NET numeric format string for a double; '{ValueFormat}' isn't one.", nameof(ValueFormat), exception);
        }
    }

    private void ValidateBreakpoints()
    {
        var culture = Context.CultureState.Culture;

        ArgumentOutOfRangeException.ThrowIfZero(Breakpoints!.Count, nameof(Breakpoints));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Breakpoints.Count, WorldMapScale.MaximumBreakpointCount, nameof(Breakpoints));

        for (var index = 0; index < Breakpoints.Count; index++)
        {
            if (!double.IsFinite(Breakpoints[index]))
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"A breakpoint is a finite number; the map's breakpoint {index + 1} is {Breakpoints[index]}."), nameof(Breakpoints));
            }

            if (index > 0 && Breakpoints[index] <= Breakpoints[index - 1])
            {
                throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"Breakpoints ascend; the map's breakpoint {index + 1}, {Breakpoints[index]}, doesn't stand above {Breakpoints[index - 1]}."), nameof(Breakpoints));
            }

            if (index > 0 && string.Equals(Breakpoints[index].ToString(Format, culture), Breakpoints[index - 1].ToString(Format, culture), StringComparison.Ordinal))
            {
                throw new ArgumentException($"Each breakpoint is written apart from the others; the map's value format writes breakpoints {index} and {index + 1} alike, as {Breakpoints[index].ToString(Format, culture)}.", nameof(Breakpoints));
            }
        }
    }

    private string FormatValue(double value)
        => value.ToString(Format, Context.CultureState.Culture);

    private void SetReadIndex(int index)
        => _readIndex = index;

    // The row's country and value, as the range control says them.
    private string GetReading(int index)
        => $"{Rows[index].Name}, {FormatValue(Rows[index].Value)}";

    private string GetValueText(string code)
        => Values.TryGetValue(code, out var value) ? FormatValue(value) : L["No data"];

    // A country's classes: the step its value takes, none for a country without a value, which draws in the land color, and
    // whether the range control reads it.
    private string GetCountryClass(string code)
        => new CssClassBuilder()
            .Add("forma-world-map-country")
            .Add(Values.TryGetValue(code, out var value) ? string.Create(CultureInfo.InvariantCulture, $"is-step-{Scale.GetStep(value)}") : null)
            .Add("is-read", code == ReadCode)
            .ToString();

    // A cluster's classes: the width it is drawn at, and whether it holds the country the range control reads.
    private string GetClusterClass(int width, WorldMapCluster cluster)
        => new CssClassBuilder()
            .Add("forma-world-map-cluster-group")
            .Add(string.Create(CultureInfo.InvariantCulture, $"is-tier-{width}"))
            .Add("is-read", ReadCode is { } readCode && cluster.Codes.Contains(readCode))
            .ToString();

    // The names of a cluster's countries, in the culture's order.
    private IEnumerable<string> GetClusterNames(WorldMapCluster cluster)
        => cluster.Codes.Select(GetCountryName).Order(NameComparer);

    private static string GetPlaceStyle(double x, double y)
        => string.Create(CultureInfo.InvariantCulture, $"--forma-world-map-x: {x * 100 / Drawing.Width:0.###}%; --forma-world-map-y: {y * 100 / Drawing.Height:0.###}%;");

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add("forma-world-map");
    }
}
