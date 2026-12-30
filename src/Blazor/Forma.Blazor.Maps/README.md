# Forma.Blazor.Maps

`FormaWorldMap`, the map of the **Forma** component library that shades the world's countries by a host's values.
Each country holding a value takes the shade of its class, in up to five classes of one hue, with a legend of the
classes, and assistive technology reads every value as a table. It shows any figure by country: visitors, sales,
revenue, orders or response times.

**.NET 11 · Blazor components.**

## Install

```pwsh
dotnet add package formaui-net.Blazor.Maps --prerelease
```

The package depends on `formaui-net.Blazor`, which restores beside it and carries the tokens the map draws from. Its
components are in the `Forma.Blazor.Components.Maps` namespace. The map needs no services of its own, so the host
registers Forma as the library's README sets out and nothing more.

## A map

```razor
@using Forma.Blazor.Components.Maps
@inject IVisitorStatistics Statistics

<FormaWorldMap Title="Visitors" Values="_visitors" ValueFormat="#,0" />

@code {
    private IReadOnlyDictionary<string, double> _visitors = new Dictionary<string, double>();

    protected override async Task OnInitializedAsync()
    {
        var countries = await Statistics.GetVisitorsByCountryAsync();

        _visitors = countries.ToDictionary(country => country.Code, country => (double)country.Visitors);
    }
}
```

`Values` maps a country's ISO 3166-1 alpha-2 code, such as `FR` for France, to its value. A country without an entry
has no data and is drawn in the plain land color, apart from every shade, so a zero is never mistaken for a missing
value.

`WorldMapCountries.Codes` lists every code the map knows: every code ISO 3166-1 assigns, and Kosovo's `XK`. Antarctica's
`AQ` is among them, and its value stands in the table alone, since the map doesn't draw Antarctica. The map refuses a
code it doesn't know, such as `UK` for the United Kingdom or a lowercase `fr`, and a value that isn't a finite number,
with an `ArgumentException` naming the code.

## The classes

The map classes each value as `ValueFormat` writes it, so values the format writes alike share a class, and a value
written as a breakpoint falls in the class above it.

Without `Breakpoints`, each class takes an equal share of the values not yet classed, so the classes hold about as many
countries each. Where one value fills its class's share, as a run of zeros can, its countries are a class of their own,
and the classes above it part the values left. Each breakpoint is rounded to two significant figures, and to a value
`ValueFormat` writes, so the legend reads round numbers. Where the values can't fill five classes, the map draws fewer
rather than an empty one: values all equal draw one class, and a map without values draws its no-data key alone.

A host gives `Breakpoints` to keep the classes the same from one period to the next, where equal shares would move a
country between shades though its value didn't change:

```razor
<FormaWorldMap Title="Revenue"
               Values="_revenue"
               ValueFormat="#,0' €'"
               Breakpoints="_revenueBreakpoints"
               ShowTable="true" />

@code {
    private readonly double[] _revenueBreakpoints = [1_000, 10_000, 50_000];
}
```

One to four breakpoints, in ascending order, make two to five classes, and a class of a host's breakpoints may be
empty. The map refuses breakpoints that aren't finite, aren't ascending, number more than four, or that `ValueFormat`
writes alike.

Fewer than five classes take steps spread across the scale, its first and its last always among them, and a single
class takes the last, which stands furthest from the backdrop.

## Reading the values

Hovering a country shows its name and its value in a line beneath the map, and hovering a cluster names its countries.
The readouts need no renderer, so a statically rendered map shows them too. A statically rendered map leaves the range
control out and puts its table behind its toggle whatever `ShowTable` says, so a keyboard reaches the values there.

On an interactive map, a range control steps through the countries holding a value, from the highest value to the
lowest. A screen reader hears each country's name and value as the control's value, and the country the control reads
is outlined and shows its readout while the control holds the focus.

## Selecting and choosing

A click or a tap on a country holding a value selects it, as Enter on the range control does, and assistive technology
hears it announced. A card beneath the map, named by the country, gives its name and value. `SelectedCountry` holds the
selected country's code, bindable, so a host can keep the map and another component on one country:

```razor
<FormaWorldMap Title="Visitors"
               Values="_visitors"
               @bind-SelectedCountry="_country"
               OnChoose="ShowRegionsAsync"
               ChooseText="Show Regions" />

@code {
    private string? _country;

    private Task ShowRegionsAsync(string code)
        => Regions.ShowAsync(code);
}
```

Where a host sets `OnChoose`, the card carries a button that chooses the selected country, its text `ChooseText`, and
each country in the table is a button that chooses it. The table then stands behind a toggle whatever `ShowTable` says,
so choosing never depends on reaching a shape. `OnChoose` is raised with the country's code.

A host can select a country holding no value, whose card says it has no data and offers nothing to choose. The map
refuses a `SelectedCountry` it doesn't know with an `ArgumentException`.

Selecting and choosing need a renderer, so a statically rendered map draws the selection its host gives, with its card,
and leaves out the range control and the buttons that select and choose.

## The parameters

| Parameter | What it sets |
| --- | --- |
| `Title` | The map's title, which names the figure and its table |
| `Values` | Each country's value, under its ISO 3166-1 alpha-2 code |
| `ValueFormat` | The .NET numeric format of the readouts, the card, the legend and the table, up to two decimals where it is null |
| `Breakpoints` | One to four values between the classes, ascending, in place of the equal shares |
| `ShowTable` | Whether a toggle beneath the map shows its table to every reader |
| `SelectedCountry` | The selected country's code, bindable with `SelectedCountryChanged` |
| `OnChoose` | The callback raised with the code of the country the reader chooses |
| `ChooseText` | The text of the card's button that chooses the selected country, "Choose" where it is null |

The map refuses a `ValueFormat` that isn't a .NET numeric format for a double, such as `D`, with an
`ArgumentException`.

## Small countries

A country too small to see at the map's width, and one Natural Earth draws no shape for at this scale, is a dot at its
label point, shaded by its class. Dots that would overlap are one cluster, which shows how many countries it holds. The
map forms its dots and clusters for widths of 320, 640 and 1,280 pixels, and draws the set for the widest it reaches,
so a wider map parts the clusters a narrower one needs.

A click on a cluster opens the browser's own popover, which lists its countries with their values. Each country holding
a value is a button that selects it. A statically rendered map opens the popover too, its countries listed as text.

## Culture and direction

The countries' names, the readouts, the card, the legend and the table are written in the culture Forma's culture state
holds. English names are built in, and Forma's language packs carry each country's name in their languages. The map is
geography, so its drawing isn't mirrored in a right-to-left culture, while its readouts, its card, its legend and its
table are.

## Colors and themes

The shades are tokens a theme sets, a theme with a dark scheme writing each as `light-dark(light, dark)`. Forma's
tokens derive them from the first chart series, the paper and the ink, so a theme that sets those draws a map too.
Forma's theme draws them in each of its schemes as:

| Token | Light | Dark |
| --- | --- | --- |
| `--map-land-color` | `#e1e2e5` | `#2b2e33` |
| `--map-scale-1-color` | `#acc4e3` | `#324864` |
| `--map-scale-2-color` | `#6f9fde` | `#3867a3` |
| `--map-scale-3-color` | `#2a78d6` | `#3987e5` |
| `--map-scale-4-color` | `#2a5fa3` | `#71a6ea` |
| `--map-scale-5-color` | `#274873` | `#a3c4ee` |

The land color is a step of ink into the paper. The first two steps lighten the series toward the land, and the last
two darken it toward the ink, which a dark scheme draws light. Each step stands further from the backdrop in lightness
than the one before it, so the classes read in order without color, and `Forma.Framework.Themes.Testing` holds a theme
to it. `--map-border-color` draws the lines between countries, the backdrop a map stands on by default.

In print and in forced colors, each class takes a pattern of its own in the text color on the surface, from sparse dots
to solid, so the classes read in order without color, and the legend's keys repeat the patterns. A country without a
value stays plain, and the borders take the text color, but for the two densest classes', which take the surface, so
neighbors in those classes stay apart.

The [world map design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/world-map-design.md) describes the map in full.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE). The
countries' shapes and label points come from [Natural Earth](https://www.naturalearthdata.com), in the public domain,
and their codes and English names from [Unicode CLDR](https://cldr.unicode.org), under the Unicode License, as
[`THIRD-PARTY-NOTICES.md`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Maps/THIRD-PARTY-NOTICES.md)
sets out.
