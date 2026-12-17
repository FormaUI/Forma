# Forma World Map Implementation Plan

The steps that carry out [the world map design](world-map-design.md), in order, each landing with its tests and its
gate. Each step changes the READMEs, the features status and the changelog its change reaches in the commits that make
it, and adds each term it introduces to [the vocabulary](repository-vocabulary.md) as its type lands.

`FormaWorldMap` answers a host's request 49, as [the features status](features-status.md#a-hosts-requests) records.

## Steps

1. ✅ **The countries' data.** `scripts/Update-WorldMapData.ps1` reads Natural Earth v5.1.2 and a pinned CLDR release
   and writes the countries' shapes and label points in the Equal Earth projection, the clusters for each width and the
   countries' names, as [the design](world-map-design.md#the-countries-data) sets out.
   - Gate: the script fails where its countries aren't exactly CLDR's territories, less the codes ISO reserves and
     Antarctica's; the task scripts' contract passes.
   - Landed with CLDR 49.0.0, the names in English, Hebrew and Spanish.
2. ✅ **The map drawn.** `Forma.Blazor.Maps` and `FormaWorldMap` draw the countries, dots and clusters shaded by class,
   from quantiles or the host's breakpoints, with the legend, the tokens and the table, statically and interactively.
   - Gate: bUnit tests hold the classes to the design's rules, its edges among them, and refuse the host's errors; a
     test holds every theme's scale tokens to their lightness; the locale lint passes with every country's name.
   - Landed with `ThemeContrast` measuring the map's scale, its target 6, which Forma's theme, Forma High Contrast
     and the checks' Harbor theme meet in both schemes by at least 8.5. Forma's tokens derive the scale from the first
     chart series, the paper and the ink. The table landed in the keyboard's order, ahead of step 3, and the map's
     check page landed in the render mode inventory, which holds a component in progress to one, ahead of step 6: a
     browser check in every runtime holds the shading and the table, and Tab passing over the map.
   - ✅ Departed from the design, each taken into it, as
     [the decision record](decisions.md#the-world-map-classes-equal-shares-as-written-and-dots-only-what-cant-be-seen)
     records:
     - A country takes a dot where its largest part spans fewer than 4 pixels at the tier's width, where the design
       says a 24-pixel target. A 24-pixel threshold turns most of Europe, the Caribbean and the Gulf into clusters at a
       phone's width, hiding their shades, while the table and the range control reach every country, which WCAG 2.5.8
       accepts in place of a target.
     - Each class takes an equal share of the values not yet classed, where the design places the breakpoints at the
       quantiles of all the values. A run of the class's lowest value that fills its share is a class of its own,
       ending at the value after it, and a breakpoint whose nearest rounding would leave its class empty rounds up,
       where the design drops both. Nine values of 1 and one of 100 then draw two classes where the design draws one,
       and sixty values of 1 beneath forty from 2 to 41 draw five where it draws three. No class is empty, and equal
       values still share one.
     - Values are classed as `ValueFormat` writes them, where the design compares the values themselves, so values
       written alike share a class and a value written as a breakpoint falls in the class above it. The legend and the
       table then never disagree about a country's class.
     - A single class writes its lowest and highest values beside its swatch, as "100 – 109", where the format writes
       them apart, where the design says one value beneath it.
     - `WorldMapCountries.Codes` lists the codes the map knows, so a host can check its figures before handing them
       over.
3. ✅ **Reading the values.** The hover readout, the keyboard's range control and its outline, and the table's order.
   - Gate: bUnit tests and browser checks in every render mode, the static rendering leaving the range control out.
   - Landed with each country's shape drawn in an SVG of its own over the map, beside its dots and its readout, so
     hovering any of them shows the readout by CSS alone. The range control's outline and readout show while it holds
     the focus, as the charts' scrubber's do.
4. ✅ **Selecting and choosing.** `SelectedCountry`, the card, `OnChoose` and `ChooseText`, Enter through the input
   router, the clusters' popovers and the table's buttons.
   - Gate: bUnit tests and browser checks, by pointer, touch and keyboard, in every render mode.
   - Landed with a click on a country routed through the input router beside Enter, as one route a host can remap. The
     card offers its choose button only for a country holding a value, the countries a reader reaches everywhere else,
     so a host's selection of a country without one says it has no data and offers nothing to choose. A cluster's
     popover stands at the viewport's center, where the browser places a popover, as the share menu's static sheet
     does.
5. ✅ **Forced colors and print.** The scale's patterns and the legend's.
   - Gate: browser checks under forced colors and print media.
   - Landed with five SVG patterns each map draws, sparse dots, lines, a crosshatch, a dense crosshatch and solid,
     which its plane's style references by ids minted from the runtime id, so a host's id never reaches the CSS. The
     patterns are measured in the drawing's units, so they stretch with the shapes, while the dots and the legend's keys
     repeat them as CSS gradients a few pixels apart. Forced colors draw the keyboard's outline in the highlight color. A
     browser check reads how much of each class's country its pattern paints in the text color, more for each class than
     the one before, so a pattern that fails to paint, or paints as another does, fails it.
6. ✅ **The Showcase and the record.** A Showcase page in every state the map can enter, its check page covering the
   states the browser checks reach, the README, the catalog entry and the changelog.
   - Gate: the affected browser checks, the fast gate, and an independent review.
   - Landed with a Showcase page drawing the map in every state a reader or a host puts it in, and a tab of its own
     rendering it statically. The selected country's outline stands apart from its shape by a ring in the surface, so it
     shows on every step, and the live region empties once the host selects another country, so a reader hears a
     selection repeated. The catalog entry moves from the roadmap once the maintainer approves the map, as the working
     rules set out.
   - ✅ Decided by the maintainer: in print and forced colors the two densest steps border their countries in the
     surface, so neighbors in those steps no longer draw as one shape, as
     [the decision record](decisions.md#the-world-maps-densest-classes-border-their-countries-in-the-surface-in-print-and-its-patterns-keep-their-size)
     records. A browser check reads the borders between neighbors in those steps.
