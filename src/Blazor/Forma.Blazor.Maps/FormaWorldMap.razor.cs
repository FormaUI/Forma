namespace Forma.Blazor.Components.Maps;

using System.Globalization;

using Forma.Framework.Css;
using Forma.Framework.Input;
using Forma.Framework.Input.Click;
using Forma.Framework.Input.Interop;
using Forma.Framework.Input.Keyboard;
using Forma.Framework.Input.Pointer;

using Microsoft.AspNetCore.Components;

/// <summary>Renders a map of the world's countries, each shaded by the class its value falls in, with a legend and a table of the values.</summary>
/// <remarks>
/// The countries' shapes are a drawing stretched over the map's width. A country too small to see, and one without a shape, is a
/// dot placed in fractions of that width, and dots that would overlap are one cluster. The dots and clusters are formed ahead of
/// time for three widths, and a container query draws the set formed for the widest the map reaches.
/// <para>
/// Each country holds its readout beside its shape and its dots, and each cluster holds the names of its countries, so the one under
/// the pointer shows its readout by CSS alone. A range control steps through the countries holding a value in the table's order;
/// while it holds the focus, the country it reads is outlined and shows its readout. A statically rendered map, which leaves the
/// range control out, puts its table behind its toggle.
/// </para>
/// <para>
/// A click on a country, and Enter on the range control, are one route on the input router, which selects the country the click
/// landed on, by its <c>data-country</c>, or the one the control reads, and a live region announces it. The live region empties
/// once the host selects another country, so the reader hears a selection that repeats the one before. The selected country's
/// outline is a drawing of its own, raised over the neighbors and beneath the country's shape, which borders itself in the
/// surface, so the outline stands apart from every step. A cluster opens the browser's own popover from a button, so it opens
/// statically too, and only the popover's countries, which select, need a renderer. The popovers stand after the drawing, outside
/// the subtree hidden from assistive technology, and the top layer draws them at the viewport's center.
/// </para>
/// <para>
/// Each map draws one SVG pattern for each step, which the plane's style references by custom properties, since a pattern's id is
/// the map's own. Print and forced colors fill each country with its step's pattern, measured in the drawing's units so it stretches
/// with the shapes, while the dots and the legend's keys repeat it as CSS gradients.
/// </para>
/// </remarks>
public sealed partial class FormaWorldMap : FormaElementBase
{
    private const string DefaultValueFormat = "#,0.##";
    private const string SelectAction = "map.select";

    // A click on a country, or Enter on the range control, selects it, through a route on the map itself, which a host can remap.
    private static readonly InputProfile SelectProfile = new()
    {
        ItemAttribute = "data-country",
        InputRoutes = [new InputRoute(SelectAction, new KeyBinding("Enter"), new ClickBinding { Button = 0 })],
    };

    // The keys and the clicks the map's route takes in, which the router holds from the page's start until the map's registration answers.
    private static readonly string? RouteKeys = InputRegistration.GetRouteKeys(SelectProfile);
    private static readonly string? RouteClicks = InputRegistration.GetRouteClicks(SelectProfile);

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

    /// <summary>The ISO 3166-1 alpha-2 code of the selected country.</summary>
    [Parameter] public string? SelectedCountry { get; set; }

    /// <summary>The callback invoked with the selected country's code when the reader selects a country.</summary>
    [Parameter] public EventCallback<string?> SelectedCountryChanged { get; set; }

    /// <summary>The callback invoked with a country's code when the reader chooses it.</summary>
    [Parameter] public EventCallback<string> OnChoose { get; set; }

    /// <summary>The text of the button that chooses the selected country.</summary>
    [Parameter] public string? ChooseText { get; set; }

    [Inject] private InputRouter InputRouter { get; set; } = default!;

    // The classes and the rows, valid until the parameters are set again or the culture changes, and made again on the next read
    // after either.
    private WorldMapScale? _scale;
    private (string Code, string Name, double Value)[]? _rows;
    private (string Code, string Name, double Value)[]? _readRows;
    private CultureInfo? _scaleCulture;
    private bool _isScaleStale = true;

    // The row the range control reads, the first, the highest value, until the reader moves.
    private int _readIndex;

    // The selected country, the host's until the reader selects another, and the host's again once the host gives a different one.
    private string? _selectedCountry;
    private string? _hostSelectedCountry;

    // What the map announced of the reader's last selection, until the host selects another country.
    private string? _announcement;

    private InputRegistration _inputRegistration = default!;

    private static WorldMapDrawing Drawing
        => WorldMapDrawing.Current;

    // The selected country's shape, which its outline traces.
    private string? SelectedShape
        => _selectedCountry is { } code ? Drawing.Countries.FirstOrDefault(country => country.Code == code)?.Shape : null;

    private string TitleId
        => $"{ElementId}-title";

    private string CardNameId
        => $"{ElementId}-card-name";

    private string ChooseDescriptionId
        => $"{ElementId}-choose-description";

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
                _readRows = null;
                _scaleCulture = culture;
                _isScaleStale = false;
            }

            return _scale;
        }
    }

    private static string ViewBox
        => string.Create(CultureInfo.InvariantCulture, $"0 0 {Drawing.Width} {Drawing.Height}");

    // The plane the countries stand on, in the drawing's proportions, with the reference to each step's pattern its countries take in
    // print and forced colors.
    private string PlaneStyle
        => string.Join(' ', [
            string.Create(CultureInfo.InvariantCulture, $"aspect-ratio: {Drawing.Width} / {Drawing.Height};"),
            .. Enumerable.Range(1, WorldMapScale.StepCount).Select(step => string.Create(CultureInfo.InvariantCulture, $"--forma-world-map-pattern-{step}: url(#{GetPatternId(step)});"))]);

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
                .OrderByDescending(row => scale.RoundAsWritten(row.Value))
                .ThenBy(row => row.Name, NameComparer)];
        }
    }

    // The rows the range control reads, the countries the map draws, so a value for one it doesn't, as Antarctica's, stands in
    // the table alone.
    private (string Code, string Name, double Value)[] ReadRows
        => _readRows ??= [.. Rows.Where(row => Drawing.DrawnCodes.Contains(row.Code))];

    private StringComparer NameComparer
        => StringComparer.Create(Context.CultureState.Culture, ignoreCase: false);

    // The row the range control reads, the nearest the map has where the control names one outside its rows.
    private int ReadIndex
        => Math.Max(0, Math.Min(_readIndex, ReadRows.Length - 1));

    // The country the range control reads, which a static render, and a map without values, draws none of.
    private string? ReadCode
        => RendererInfo.IsInteractive && ReadRows.Length > 0 ? ReadRows[ReadIndex].Code : null;

    // Whether the reader can choose a country, which needs the host's callback and a renderer to raise it.
    private bool CanChoose
        => OnChoose.HasDelegate && RendererInfo.IsInteractive;

    private string ChooseLabel
        => ChooseText ?? L["Choose"];

    // Whether the table stands behind a toggle every reader opens: where the host shows it, where the reader chooses from it, and
    // where the map is rendered statically.
    private bool HasTableToggle
        => ShowTable || CanChoose || !RendererInfo.IsInteractive;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _inputRegistration = new InputRegistration(InputRouter, Context.JS, HandleActionAsync);
        base.OnInitialized();
    }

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

        if (SelectedCountry is { } selectedCountry && !WorldMapCountries.Codes.Contains(selectedCountry))
        {
            throw new ArgumentException($"The selected country is the ISO 3166-1 alpha-2 code of a country the map knows, as WorldMapCountries.Codes lists them; '{selectedCountry}' is none of them.", nameof(SelectedCountry));
        }

        _isScaleStale = true;

        if (!string.Equals(SelectedCountry, _hostSelectedCountry, StringComparison.Ordinal))
        {
            if (!string.Equals(SelectedCountry, _selectedCountry, StringComparison.Ordinal))
            {
                _announcement = null;
            }

            _selectedCountry = SelectedCountry;
            _hostSelectedCountry = SelectedCountry;
        }
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
        => _inputRegistration.SyncAsync(RootElement, SelectProfile);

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

    // A click selects the country it landed on, and Enter the one the range control reads; a route isn't an event the renderer handles,
    // so the map renders the selection itself.
    private async Task HandleActionAsync(string action, InputInfo input)
    {
        if (action == SelectAction && (input is InputPointerInfo ? input.Item : ReadCode) is { } code)
        {
            await SelectAsync(code);
            StateHasChanged();
        }
    }

    // Whether the reader can select the country: one holding a value, as the table and the range control reach only those, where a
    // renderer can.
    private bool IsSelectable(string code)
        => RendererInfo.IsInteractive && Values.ContainsKey(code);

    private async Task SelectAsync(string code)
    {
        if (!IsSelectable(code))
        {
            return;
        }

        _selectedCountry = code;
        _announcement = L["{Country}, {Value}, selected", GetCountryName(code), GetValueText(code)];
        await SelectedCountryChanged.InvokeAsync(code);
    }

    private Task ChooseAsync(string code)
        => OnChoose.InvokeAsync(code);

    // The row's country and value, as the range control says them.
    private string GetReading(int index)
        => $"{ReadRows[index].Name}, {FormatValue(ReadRows[index].Value)}";

    private string GetValueText(string code)
        => Values.TryGetValue(code, out var value) ? FormatValue(value) : L["No data"];

    // A country's classes: the step its value takes, none for a country without a value, which draws in the land color, whether
    // the range control reads it, and whether it is selected.
    private string GetCountryClass(string code)
        => new CssClassBuilder()
            .Add("forma-world-map-country")
            .Add(Values.TryGetValue(code, out var value) ? string.Create(CultureInfo.InvariantCulture, $"is-step-{Scale.GetStep(value)}") : null)
            .Add("is-read", code == ReadCode)
            .Add("is-selected", code == _selectedCountry)
            .ToString();

    // A cluster's classes: the width it is drawn at, and whether it holds the country the range control reads or the selected one.
    private string GetClusterClass(int width, WorldMapCluster cluster)
        => new CssClassBuilder()
            .Add("forma-world-map-cluster-group")
            .Add(string.Create(CultureInfo.InvariantCulture, $"is-tier-{width}"))
            .Add("is-read", ReadCode is { } readCode && cluster.Codes.Contains(readCode))
            .Add("is-selected", _selectedCountry is { } selectedCountry && cluster.Codes.Contains(selectedCountry))
            .ToString();

    // The popover listing a cluster's countries, one for each cluster of each width.
    private string GetClusterPopoverId(int width, int clusterIndex)
        => string.Create(CultureInfo.InvariantCulture, $"{ElementId}-cluster-{width}-{clusterIndex}");

    // A step's pattern, its id minted from the runtime id, so the plane's style references it by a value the map makes.
    private string GetPatternId(int step)
        => string.Create(CultureInfo.InvariantCulture, $"forma-{Context.RuntimeId:N}-pattern-{step}");

    // A cluster's countries, by name in the culture's order.
    private IEnumerable<(string Code, string Name)> GetClusterCountries(WorldMapCluster cluster)
        => cluster.Codes.Select(code => (Code: code, Name: GetCountryName(code))).OrderBy(country => country.Name, NameComparer);

    private static string GetPlaceStyle(double x, double y)
        => string.Create(CultureInfo.InvariantCulture, $"--forma-world-map-x: {x * 100 / Drawing.Width:0.###}%; --forma-world-map-y: {y * 100 / Drawing.Height:0.###}%;");

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add("forma-world-map");
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsyncCore()
    {
        await _inputRegistration.DisposeAsync();
        await base.DisposeAsyncCore();
    }
}
