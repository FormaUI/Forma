# Forma World Map Design

## Scope

`FormaWorldMap`, in `Forma.Blazor.Maps`, which shades the world's countries by values a host gives; the data it draws
the countries from; and the script that generates that data.

## Purpose

Figures by country: a site's visitors, a shop's sales, orders, registrations or a service's response times. A map
answers "where", its legend "how much", and its table answers both for a reader who can't see it. Visitor analytics
is the first use, and nothing in the map is particular to it.

## The assembly

- **Its own assembly.** The map ships as `Forma.Blazor.Maps`, a product assembly built on `Forma.Blazor` that borrows
  its namespace, `Forma.Blazor.Components.Maps`, as the charts do. The countries' shapes are an asset a chart has no
  use for, so a host that draws no map carries none of them.
- **No services.** The map draws from data its assembly carries, so the assembly has no registrar.

## The countries

- **Every country.** The map draws every code ISO 3166-1 assigns but Antarctica's, `AQ`, and Kosovo's `XK`, a
  user-assigned code that CLDR and Natural Earth both use. A value for `AQ` stands in the table alone.
- **From Natural Earth.** The shapes and positions come from [Natural Earth](https://www.naturalearthdata.com/), which
  is in the public domain, at a pinned release:
  - a country its 1:110m map units draw is drawn as its shape;
  - every other country is drawn as a dot at the label point Natural Earth's 1:10m countries give it, or failing them
    its 1:10m map units, such as Réunion, which the countries draw within France.
- **One geography.** The map draws Natural Earth's default view, which shows each border as it stands on the ground.
  Natural Earth's two units without an ISO code are drawn as part of the country whose code their values arrive under:
  Northern Cyprus within Cyprus, Somaliland within Somalia. The map offers no national points of view.
- **Equal Earth.** The map is drawn in the Equal Earth projection, centered on Greenwich. It keeps the countries'
  areas in proportion, so a country's share of the map is its share of the land, and the shading of countries far from
  the equator isn't magnified.
- **Names from CLDR.** A country is named by its standard name in CLDR, in the culture the map renders in. The
  English names are the keys of the map's locale section, and each language pack carries CLDR's names in its language.

## The values

- **Values are data.** `Values` maps a country's ISO 3166-1 alpha-2 code to its value. A country without an entry has
  no data, which is never a zero.
- **The host's errors are refused.** A code that isn't a country the map knows, such as `UK` for the United Kingdom,
  and a value that isn't a finite number are errors in the host's figures. The map refuses them, as the charts refuse
  `NaN`. `WorldMapCountries.Codes` lists the codes the map knows, so a host can check its figures before handing them
  over.
- **`ValueFormat`**, a .NET numeric format string, writes the values in the readout, the legend and the table in the
  culture, up to two decimals where it is null.

## The scale

- **Five classes of one hue.** Each country holding a value is shaded by its class, from the first step of the scale,
  nearest the land color, for the lowest class to the fifth, furthest from it, for the highest.
- **Classed as written.** A value is classed as `ValueFormat` writes it. Values written alike share a class, and a value
  written as a breakpoint falls in the class above it, so the legend and the table never disagree about a country's
  class.
- **Equal shares by default.** Without `Breakpoints`, the map parts the values into classes from the lowest, each class
  taking an equal share of the values not yet classed, so each holds about as many countries:
  - A class's breakpoint is the value at its share, rounded to two significant figures and to a value `ValueFormat`
    writes, and rounded up where the nearest rounding would leave the class empty.
  - Where the class's lowest value runs as far as its share, the run is a class of its own, and its breakpoint is the
    value after it. Nine values of 1 and one of 100 draw two classes, and sixty values of 1 beneath forty from 2 to 41
    draw five.
  - A breakpoint written as the one before it is dropped, and the classes end where no value stands at or above the
    next breakpoint, so the map draws fewer classes rather than an empty one.
- **Breakpoints a host gives.** `Breakpoints` takes one to four values in ascending order, which make two to five
  classes. A host gives them to keep the classes the same from one period to the next, where equal shares would move a
  country between shades though its value didn't change. A class of a host's breakpoints may be empty. The map refuses
  breakpoints that aren't finite, aren't ascending, number more than four, or that `ValueFormat` writes alike.
- **Fewer classes spread across the scale.** Fewer than five classes take steps spread across it, the first and the
  fifth always among them, and a single class takes the fifth.
- **Edges.** A map without values draws every country plain and its legend's no-data key alone. A map whose values
  are all equal draws one class.
- **Zero isn't missing.** A zero is a value and takes its class's shade. A country without a value is drawn in the
  plain land color, apart from every step of the scale.
- **Drawn from tokens.** The steps are tokens, `--map-scale-1-color` to `--map-scale-5-color`, beside
  `--map-land-color` for a country without a value and `--map-border-color` for the lines between countries. In every
  theme and scheme, each step's lightness in OKLab moves further from the surface's than the step before it, by at
  least a set distance, and the first step stands that far from the land color too, so the classes read in order
  without color. A test holds every theme's tokens to it.

## The legend

- **A key per class.** The legend draws one swatch per class, in order from the inline start, and writes each
  breakpoint between the two swatches it parts, by `ValueFormat`. A single class writes its lowest and highest values
  beside its swatch, as "100 – 109", or its one value where the format writes them alike.
- **No data apart.** A separate key names the land color as having no data.

## Reading the values

Hovering, the keyboard's place and the selection are three states, each drawn its own way, and any of them can stand
on a different country than the others.

- **The readout.** Hovering a country, or reaching it from the keyboard, shows its readout in a line beneath the map:
  its name and its value, or no data. Hovering a cluster names its countries. The hover readout is drawn by CSS alone,
  so a statically rendered map shows it too.
- **The keyboard.** One native range control moves through the countries holding a value, from the highest value to
  the lowest and, among equal values, by name in the culture's order. The arrows, Home and End move between them, a
  screen reader hears each country's name and value as the control's value, and the country the control stands on is
  outlined on the map and shows its readout while the control holds the focus.
- **The table.** The figure's table holds a row for each country holding a value, in the keyboard's order, and is what
  assistive technology reads; the drawing is hidden from it. `ShowTable` puts the table behind a toggle beneath the map,
  for every reader to open, and a statically rendered map puts it there whatever `ShowTable` says, since without the
  range control the table is where a keyboard reaches the values.

## Selecting and choosing

- **Selecting.** A click or a tap on a country selects it, as Enter on the range control does. `SelectedCountry`
  holds the selected country's code, bindable with `SelectedCountryChanged`, so a host can keep the map and another
  component on one country. The selected country is outlined apart from the keyboard's outline, and a card beneath the
  readout gives its name and value. A tap inspects a country this way without acting on it.
- **Announcing a selection.** The map announces the selected country's name and value to assistive technology, and
  announces a country again where a reader selects it after the host selected another.
- **The same countries everywhere.** A reader selects only a country holding a value, by pointer, keyboard or table
  alike. A host can select any country the map draws, and its card then says it has no data and offers nothing to
  choose.
- **Choosing.** Where a host sets `OnChoose`, the selected country's card carries a button that chooses it, its text
  `ChooseText`, and each country in the table is a button that chooses it. `OnChoose` is raised with the country's
  code. A map a reader can choose from shows its table's toggle whatever `ShowTable` says, so choosing never depends on
  reaching a shape.
- **Enter and a click** reach the map as routes on the input router, as every key and press a component acts on does.

## Small countries

- **A dot where a shape is too small to see.** A country drawn as a dot, and a country whose largest part spans fewer
  than 4 pixels at the map's width, takes a dot at its label point, shaded by its class. The dot's target is 24 pixels
  across, wider than the dot.
- **Shapes smaller than a target.** A shape that spans 4 pixels or more stays a shape, though it is smaller than a
  target. Drawing every country smaller than a target as a dot would turn most of Europe, the Caribbean and the Gulf
  into clusters at a phone's width, hiding their shades. The table and the range control reach every country, which
  WCAG 2.5.8 accepts in place of a target.
- **Clusters where dots would overlap.** Dots whose targets would overlap at the map's width are drawn as one cluster,
  which shows how many countries it holds after a plus sign, as "+21", so on a map of counts the cluster never reads
  as a value. Activating a cluster opens a native popover listing its countries, each with
  its value, and each a button that selects it. The popover stands at the viewport's center, where the browser places
  one.
- **Clusters for each width.** The clusters are formed ahead of time for maps 320, 640 and 1,280 pixels wide, and a
  container query draws the set formed for the widest of those the map reaches, as the charts choose their time labels.
  A wider map parts the clusters a narrower one needs.

## Rendering

- **Fits the width it's given.** The map fills its container's width, and its height follows the drawing's proportions.
  It is laid out in fractions of its width, so it fits a phone's column, a dialog or a dashboard's tile without
  measuring it, and renders the same statically.
- **Static rendering.** A statically rendered map draws the same figure, its hover readouts, its clusters' popovers,
  the selection the host gives and its table, behind its toggle. The range control, selecting and choosing need a
  renderer, so they are left out.
- **Direction.** The map is geography, so it isn't mirrored in a right-to-left culture. The legend, the readout, the
  card and the table are laid out by logical properties.
- **Forced colors and print.** Forced colors and print give each step of the scale a pattern of its own, from sparse
  dots through lines, a crosshatch and a dense crosshatch to solid, drawn in the text color on the surface, as the
  charts give their bars textures. The patterns are measured in the drawing's units, so they stretch with the shapes,
  and the dots and the legend's swatches repeat them. A country without a value stays plain.
- **Borders in forced colors and print.** The borders take the text color, but for the two densest steps', which take
  the surface, so neighbors in those steps stay apart.

## The countries' data

- **Generated ahead of time.** `scripts/Update-WorldMapData.ps1` reads a pinned Natural Earth release and a pinned
  CLDR release and writes the data the assembly carries: each country's shape or label point, projected; the clusters
  for each width; the English names as the component's locale call sites; and the Hebrew and Spanish names into their
  language packs. Each file it reads is pinned by its SHA-256, since a release's tag can move, and it reads a
  territory's code only as two letters from A to Z, since the codes are written into the component's source. Nothing
  is fetched at run time.
- **Coverage is checked.** The script fails unless the countries it writes are exactly CLDR's territories, less the
  codes ISO reserves rather than assigns and Antarctica's, so a later release can't drop a country unnoticed.

## The parts of a map

| Part | What it is |
| --- | --- |
| Caption | The map's `Title`, which names the figure and its table |
| Legend | One key per class with the breakpoints between them, and the no-data key |
| Map | The countries' shapes, their dots and the clusters |
| Readout | The hovered country's, or the keyboard's, name and value, in a line beneath the map |
| Card | The selected country's name and value, and the choose button where the host chooses |
| Table | A row per country holding a value, visually hidden or behind a toggle |

## Marks

| Mark | Spec |
| --- | --- |
| Shape | Its class's step, or the land color, its border a hairline in the border color, unscaled as the map stretches |
| Dot | 8px, its class's step or the land color, ringed in the surface color, its target 24px |
| Cluster | 16px, ringed in the text color on the surface, its count inside |
| Keyboard outline | The focus ring's color and width, around the country the range control stands on, in the highlight color in forced colors |
| Selection outline | 2px in the text color, apart from the country's shape by a ring in the surface, so it shows on every step, and apart from the keyboard outline |
