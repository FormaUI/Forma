namespace Forma.Blazor.Components.Symbols;

using System.Globalization;

using Forma.Framework.Css;
using Forma.Framework.Icons;
using Forma.Framework.Icons.Glyphs;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

/// <summary>Renders an icon as inline SVG or as a single character set by the font.</summary>
/// <param name="iconProvider">The registered icon provider, where the bundled glyphs draw an icon none is registered for.</param>
public sealed partial class FormaIcon(IIconProvider? iconProvider = null) : FormaElementBase
{
    // The scope the icon's stylesheet is compiled under, which the project names, so an icon drawn as markup without the component
    // takes the icon's style as the component's own element does.
    private const string StyleScope = "b-forma-icon";

    // The markup of an icon no provider has artwork for.
    private static readonly RenderFragment NoMarkup = static _ => { };

    private readonly IIconProvider _iconProvider = iconProvider ?? GlyphIconProvider.Instance;

    /// <summary>One vector path as the markup writes it: its data, its stroke width or null for a filled path, and its opacity.</summary>
    private readonly record struct VectorPathView(string Data, string? StrokeWidth, string? Opacity);

    private IconArtwork _artwork = default!;
    private VectorPathView[] _vectorPaths = [];
    private string? _characterText;

    /// <summary>The icon to draw.</summary>
    [Parameter, EditorRequired] public Icon Icon { get; set; } = default!;

    /// <summary>The size to draw at, which selects both the icon's box and the artwork drawn for that box.</summary>
    [Parameter] public IconSize Size { get; set; }

    /// <summary>The provider supplying this icon's artwork, where null takes the surrounding subtree's provider or the registered one.</summary>
    [Parameter] public IIconProvider? Provider { get; set; }

    /// <summary>The accessible name that makes the icon an image a reader announces, where null leaves it decorative.</summary>
    [Parameter] public string? Label { get; set; }

    [CascadingParameter] private IIconProvider? CascadingProvider { get; set; }

    // An icon is decorative unless it is named, so a reader hears the control or the text beside it once.
    private string? Role
        => Label is null ? null : "img";

    private string? AriaHidden
        => Label is null ? "true" : null;

    private string? Direction
        => GetDirection(_artwork, Icon);

    /// <summary>Draws <paramref name="icon"/> as a decorative icon without a component of its own: the element an icon draws, as markup a part writes into each of many items it shows the icon in.</summary>
    /// <param name="icon">The icon to draw.</param>
    /// <param name="size">The size to draw at, which selects both the icon's box and the artwork drawn for that box.</param>
    /// <param name="provider">The nearest provider, the part's own or its subtree's, which answers first, as an icon's own or its subtree's does.</param>
    /// <param name="registeredProvider">The registered provider, which answers what the nearest one declines, where null leaves it to the library's own artwork.</param>
    /// <param name="cssClass">The classes the part adds to the icon's element.</param>
    /// <returns>The markup, which draws nothing where no provider has artwork for the icon.</returns>
    /// <remarks>The artwork is read once, as the markup is made, so a part makes it once and writes it into every item that shows it.</remarks>
    public static RenderFragment RenderIcon(Icon icon, IconSize size, IIconProvider? provider, IIconProvider? registeredProvider, string? cssClass = null)
    {
        ArgumentNullException.ThrowIfNull(icon);

        var artwork = GetArtwork(icon, size, provider, registeredProvider ?? GlyphIconProvider.Instance);
        var classBuilder = new CssClassBuilder();
        BuildIconClass(classBuilder, artwork, icon, size);
        var className = classBuilder.Add(cssClass).ToString();
        var direction = GetDirection(artwork, icon);
        var paths = GetVectorPaths(artwork);

        // The markup is the element the component writes, its identity and its host's attributes apart.
        return artwork switch
        {
            IconVector vector => RenderVector(vector, className, direction, paths),
            IconCharacter character => RenderCharacter(character, className),
            _ => NoMarkup,
        };
    }

    // A glyph's strokes and fills, or a brand mark's one solid shape.
    private static RenderFragment RenderVector(IconVector vector, string className, string? direction, VectorPathView[] paths)
        => builder =>
        {
            var isBrand = vector is BrandIconArtwork;

            builder.OpenElement(0, "svg");
            builder.AddAttribute(1, "class", className);
            builder.AddAttribute(2, "width", "1em");
            builder.AddAttribute(3, "height", "1em");
            builder.AddAttribute(4, "viewBox", vector.ViewBox);
            builder.AddAttribute(5, "fill", "currentColor");
            builder.AddAttribute(6, "data-direction", direction);
            builder.AddAttribute(7, "aria-hidden", "true");
            builder.AddAttribute(8, "focusable", "false");
            builder.AddAttribute(9, StyleScope);

            foreach (var path in paths)
            {
                var isStroked = !isBrand && path.StrokeWidth is not null;
                var isFilled = !isBrand && path.StrokeWidth is null;

                builder.OpenElement(10, "path");
                builder.AddAttribute(11, "d", path.Data);
                builder.AddAttribute(12, "fill", isStroked ? "none" : null);
                builder.AddAttribute(13, "fill-rule", isFilled ? "evenodd" : null);
                builder.AddAttribute(14, "stroke", isStroked ? "currentColor" : null);
                builder.AddAttribute(15, "stroke-width", isStroked ? path.StrokeWidth : null);
                builder.AddAttribute(16, "stroke-linecap", isStroked ? "round" : null);
                builder.AddAttribute(17, "stroke-linejoin", isStroked ? "round" : null);
                builder.AddAttribute(18, "opacity", isBrand ? null : path.Opacity);
                builder.AddAttribute(19, StyleScope);
                builder.CloseElement();
            }

            builder.CloseElement();
        };

    // A character the font draws.
    private static RenderFragment RenderCharacter(IconCharacter character, string className)
    {
        var text = character.Value.ToString();

        return builder =>
        {
            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", className);
            builder.AddAttribute(2, "aria-hidden", "true");
            builder.AddAttribute(3, StyleScope);
            builder.AddContent(4, text);
            builder.CloseElement();
        };
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Icon);

        if (Label is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(Label);
        }

        // Nearest wins: this icon's own provider, then the surrounding subtree's; the registered one answers what those decline.
        _artwork = GetArtwork(Icon, Size, Provider ?? CascadingProvider, _iconProvider);
        _vectorPaths = GetVectorPaths(_artwork);
        _characterText = _artwork is IconCharacter character ? character.Value.ToString() : null;
    }

    private static IconArtwork GetArtwork(Icon icon, IconSize size, IIconProvider? provider, IIconProvider registeredProvider)
        => provider is not null && provider.TryGetArtwork(icon, size, out var suppliedArtwork)
            ? suppliedArtwork
            : registeredProvider.TryGetArtwork(icon, size, out var registeredArtwork) ? registeredArtwork : IconArtwork.None;

    private static VectorPathView[] GetVectorPaths(IconArtwork artwork)
        => artwork is IconVector vector
            ? [.. vector.Paths.Select(path => new VectorPathView(path.Data, path.StrokeWidth > 0 ? GetWidth(path) : null, GetFade(path)))]
            : [];

    // Only a glyph drawn as geometry turns; the browser mirrors a character itself, and a brand mark never turns.
    private static string? GetDirection(IconArtwork artwork, Icon icon)
        => artwork is IconVector and not BrandIconArtwork && icon is GlyphIcon glyph ? glyph.Glyph.GetDirectionSensitivity() : null;

    private static string? GetSizeClass(IconSize size)
        => size switch
        {
            IconSize.Small => "forma-icon-sm",
            IconSize.Medium => "forma-icon-md",
            IconSize.Large => "forma-icon-lg",
            IconSize.Display => "forma-icon-display",
            _ => null,
        };

    private static string GetWidth(IconPath path)
        => path.StrokeWidth.ToString("0.###", CultureInfo.InvariantCulture);

    private static string? GetFade(IconPath path)
        => path.Opacity < 1 ? path.Opacity.ToString("0.###", CultureInfo.InvariantCulture) : null;

    private static void BuildIconClass(CssClassBuilder builder, IconArtwork artwork, Icon icon, IconSize size)
        => builder
            .Add("forma-icon")
            .Add(GetSizeClass(size))
            .Add("forma-icon-character", artwork is IconCharacter)
            .Add("forma-icon-logical-direction", GetDirection(artwork, icon) is not null);

    /// <inheritdoc />
    protected override void BuildRootClass(CssClassBuilder builder)
        => BuildIconClass(builder, _artwork, Icon, Size);
}
