namespace Forma.Framework.Sanitization;

using System.Text;

/// <summary>The elements the sanitizer's output has opened and not yet closed, as the HTML parser's stack of open elements holds them.</summary>
/// <remarks>
/// The sanitizer writes each tag where the parser builds it as written: before a start tag it closes what the parser would close implicitly,
/// it writes a closing tag only where the parser's own rules close the element it names, and every element it pops it closes explicitly,
/// so the parser never closes one of them on its own. Each element is held in the namespace the parser builds it in, so within a drawing or a
/// formula a tag is read by the parser's rules for their content: a tag breaking out of them closes them first, and a closing tag matches
/// their elements by name before the HTML rules read it. Within a select only what every parser reads alike is kept. Each element is found
/// through the position of the topmost element of its name and of each kind the rules ask about, so a tag is judged without reading back
/// through what is open, and each element is pushed and popped once.
/// </remarks>
internal sealed class OpenElements
{
    // The elements a closing tag of an element below them can't reach past, and that the default scope of the parser's rules stops at.
    private static readonly string[] ScopeBoundaries = ["applet", "caption", "html", "table", "td", "th", "marquee", "object", "template"];

    // The elements after which a start tag of a link or a formatting element no longer reaches one before it.
    private static readonly string[] FormattingMarkers = ["applet", "caption", "td", "th", "marquee", "object", "template"];

    private static readonly string[] Headings = ["h1", "h2", "h3", "h4", "h5", "h6"];

    private static readonly string[] TableSections = ["tbody", "thead", "tfoot"];

    private static readonly string[] TableCells = ["td", "th"];

    private static readonly string[] Lists = ["ul", "ol", "menu"];

    /// <summary>The elements the parser's rules treat as special, which a closing tag of an ordinary element below them can't reach past.</summary>
    private static readonly HashSet<string> SpecialTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "address", "applet", "area", "article", "aside", "base", "basefont", "bgsound", "blockquote", "body", "br", "button", "caption",
        "center", "col", "colgroup", "dd", "details", "dialog", "dir", "div", "dl", "dt", "embed", "fieldset", "figcaption", "figure", "footer",
        "form", "frame", "frameset", "h1", "h2", "h3", "h4", "h5", "h6", "head", "header", "hgroup", "hr", "html", "iframe", "img", "input",
        "keygen", "li", "link", "listing", "main", "marquee", "menu", "meta", "nav", "noembed", "noframes", "noscript", "object", "ol", "p",
        "param", "plaintext", "pre", "script", "search", "section", "select", "source", "style", "summary", "table", "tbody", "td", "template",
        "textarea", "tfoot", "th", "thead", "title", "tr", "track", "ul", "wbr", "xmp"
    ];

    /// <summary>The special elements a list item's or a definition's start tag stops at as it looks for an item to close.</summary>
    private static readonly HashSet<string> ListItemStops = SpecialTags
        .Except(["address", "div", "p", "li", "dd", "dt"], StringComparer.OrdinalIgnoreCase)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The start tags that close a paragraph open in button scope.</summary>
    private static readonly HashSet<string> ParagraphClosingTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "address", "article", "aside", "blockquote", "center", "details", "dialog", "dir", "div", "dl", "fieldset", "figcaption", "figure",
        "footer", "header", "hgroup", "main", "menu", "nav", "ol", "p", "search", "section", "summary", "ul", "h1", "h2", "h3", "h4", "h5", "h6",
        "pre", "listing", "table", "hr", "xmp", "li", "dd", "dt"
    ];

    /// <summary>The elements the parser closes as it generates implied end tags.</summary>
    private static readonly HashSet<string> ImpliedEndTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "dd", "dt", "li", "optgroup", "option", "p", "rb", "rp", "rt", "rtc"
    ];

    /// <summary>The start tags that break out of a drawing or a formula: the parser closes its elements down to an HTML element or an integration point, and builds the tag as HTML.</summary>
    private static readonly HashSet<string> ForeignBreakoutTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "b", "big", "blockquote", "body", "br", "center", "code", "dd", "div", "dl", "dt", "em", "embed", "h1", "h2", "h3", "h4", "h5", "h6",
        "head", "hr", "i", "img", "li", "listing", "menu", "meta", "nobr", "ol", "p", "pre", "ruby", "s", "small", "span", "strong", "strike",
        "sub", "sup", "table", "tt", "u", "ul", "var"
    ];

    /// <summary>The elements of a formula whose content the parser reads as HTML text and start tags, except a glyph's and an alignment mark's.</summary>
    private static readonly HashSet<string> MathTextIntegrationPoints = [with(StringComparer.OrdinalIgnoreCase), "mi", "mo", "mn", "ms", "mtext"];

    /// <summary>The elements of a drawing whose content the parser reads as HTML text and start tags.</summary>
    private static readonly HashSet<string> SvgIntegrationPoints = [with(StringComparer.OrdinalIgnoreCase), "foreignObject", "desc", "title"];

    /// <summary>A formula's annotation, which the parser reads as HTML where its encoding is.</summary>
    internal const string MathAnnotation = "annotation-xml";

    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> SpecialLookup = SpecialTags.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> ParagraphClosingLookup = ParagraphClosingTags.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> ForeignBreakoutLookup = ForeignBreakoutTags.GetAlternateLookup<ReadOnlySpan<char>>();

    private readonly List<string> _names = [];

    private readonly List<ElementNamespace> _namespaces = [];

    // The positions of each name's open HTML elements, lowest first.
    private readonly Dictionary<string, List<int>> _positionsByName = [with(StringComparer.OrdinalIgnoreCase)];

    private readonly Dictionary<string, List<int>>.AlternateLookup<ReadOnlySpan<char>> _positionsLookup;

    // The positions of each name's open elements of a drawing or a formula, lowest first, which the parser matches a closing tag to by name.
    private readonly Dictionary<string, List<int>> _foreignPositionsByName = [with(StringComparer.OrdinalIgnoreCase)];

    private readonly Dictionary<string, List<int>>.AlternateLookup<ReadOnlySpan<char>> _foreignPositionsLookup;

    private readonly List<int> _htmlPositions = [];

    private readonly List<int> _specialPositions = [];

    private readonly List<int> _listItemStopPositions = [];

    // The elements of a drawing or a formula the parser treats as special, each a boundary of its scopes.
    private readonly List<int> _foreignScopeBoundaryPositions = [];

    // The elements of a drawing or a formula whose start tags the parser reads as HTML, where a start tag breaking out stops closing.
    private readonly List<int> _integrationPointPositions = [];

    public OpenElements()
    {
        _positionsLookup = _positionsByName.GetAlternateLookup<ReadOnlySpan<char>>();
        _foreignPositionsLookup = _foreignPositionsByName.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    // The current element's name where it's an HTML element, which the parser's rules about the current element ask about alone.
    private ReadOnlySpan<char> CurrentHtmlName
        => _names.Count == 0 || _namespaces[^1] != ElementNamespace.Html ? default : _names[^1];

    /// <summary>Closes what the parser would close before a run of text: a column group takes none.</summary>
    public void PrepareText(StringBuilder output, ReadOnlySpan<char> text)
    {
        if (CurrentHtmlName.Equals("colgroup", StringComparison.OrdinalIgnoreCase) && !text.IsWhiteSpace())
        {
            PopTo(output, _names.Count - 1);
        }
    }

    /// <summary>
    /// Closes what the parser closes before the start tag of <paramref name="name"/>, and tells whether the parser builds the tag where it stands
    /// and in which namespace.
    /// </summary>
    /// <param name="output">The output the closing tags are written to.</param>
    /// <param name="name">The tag's name.</param>
    /// <param name="isFontBreakingOut">Whether the tag is a <c>font</c> with a color, a face or a size, which breaks out of a drawing or a formula.</param>
    /// <param name="elementNamespace">The namespace the parser builds the element in.</param>
    public bool TryPrepareStartTag(StringBuilder output, ReadOnlySpan<char> name, bool isFontBreakingOut, out ElementNamespace elementNamespace)
    {
        if (IsReadAsForeign(name))
        {
            // Within a drawing or a formula an element is the drawing's or the formula's, unless its start tag breaks out of it.
            if (!ForeignBreakoutLookup.Contains(name) && !isFontBreakingOut)
            {
                elementNamespace = _namespaces[^1];
                return true;
            }

            PopTo(output, Math.Max(Topmost(_htmlPositions), Topmost(_integrationPointPositions)) + 1);
        }

        elementNamespace = name.Equals("svg", StringComparison.OrdinalIgnoreCase) ? ElementNamespace.Svg
            : name.Equals("math", StringComparison.OrdinalIgnoreCase) ? ElementNamespace.MathMl
            : ElementNamespace.Html;

        if (Topmost("select") is var select and >= 0)
        {
            return TryPrepareSelectContent(output, name, select);
        }

        // A column group holds columns alone, and the parser closes it before anything else.
        if (CurrentHtmlName.Equals("colgroup", StringComparison.OrdinalIgnoreCase) && !name.Equals("col", StringComparison.OrdinalIgnoreCase))
        {
            PopTo(output, _names.Count - 1);
        }

        if (IsTablePart(name))
        {
            return TryPrepareTablePart(output, name);
        }

        // A table opened directly in a table's structure, outside its cells and caption, closes that table first.
        if (name.Equals("table", StringComparison.OrdinalIgnoreCase)
            && Topmost("table") is var table and >= 0
            && Topmost(TableCells) < table
            && Topmost("caption") < table)
        {
            PopTo(output, table);
        }

        // A list item stands only within a list the output opened, and a definition within a definition list, since the parser closes the
        // list item or the definition it finds open, the host's own among them.
        if (name.Equals("li", StringComparison.OrdinalIgnoreCase))
        {
            if (Topmost(Lists) < 0)
            {
                return false;
            }

            CloseListItem(output, Topmost("li"), Math.Max(Topmost(_listItemStopPositions), Math.Max(Topmost("dd"), Topmost("dt"))));
        }
        else if (name.Equals("dd", StringComparison.OrdinalIgnoreCase) || name.Equals("dt", StringComparison.OrdinalIgnoreCase))
        {
            if (Topmost("dl") < 0)
            {
                return false;
            }

            CloseListItem(output, Math.Max(Topmost("dd"), Topmost("dt")), Math.Max(Topmost(_listItemStopPositions), Topmost("li")));
        }

        if (ParagraphClosingLookup.Contains(name))
        {
            ClosePositionInScope(output, Topmost("p"), Math.Max(DefaultScopeBoundary, Topmost("button")));
        }

        if (IsHeading(name) && IsHeading(CurrentHtmlName))
        {
            PopTo(output, _names.Count - 1);
        }
        else if (name.Equals("a", StringComparison.OrdinalIgnoreCase))
        {
            ClosePositionInScope(output, Topmost("a"), Topmost(FormattingMarkers));
        }
        else if (name.Equals("nobr", StringComparison.OrdinalIgnoreCase) || name.Equals("button", StringComparison.OrdinalIgnoreCase))
        {
            ClosePositionInScope(output, Topmost(name), DefaultScopeBoundary);
        }
        else if ((name.Equals("option", StringComparison.OrdinalIgnoreCase) || name.Equals("optgroup", StringComparison.OrdinalIgnoreCase))
            && CurrentHtmlName.Equals("option", StringComparison.OrdinalIgnoreCase))
        {
            PopTo(output, _names.Count - 1);
        }
        else if (IsRubyText(name) && Topmost("ruby") is var ruby and >= 0 && ruby > DefaultScopeBoundary)
        {
            CloseImpliedEndTags(output, keepAnnotationContainer: name.Equals("rt", StringComparison.OrdinalIgnoreCase) || name.Equals("rp", StringComparison.OrdinalIgnoreCase));
        }

        return true;
    }

    /// <summary>Writes the closing tags a closing tag of <paramref name="name"/> stands for: those of its element and of every element opened after it, or none where the parser ignores it.</summary>
    public void Close(StringBuilder output, ReadOnlySpan<char> name)
    {
        // Within a drawing or a formula the parser closes the topmost of its elements of the name, opened after every HTML element still open,
        // and reads the closing tag by its HTML rules where none is.
        if (_names.Count > 0 && _namespaces[^1] != ElementNamespace.Html
            && TopmostForeign(name) is var foreignPosition and >= 0
            && foreignPosition > Topmost(_htmlPositions))
        {
            PopTo(output, foreignPosition);
            return;
        }

        // A select closes on its own closing tag and its options' alone, which every parser reads alike.
        if (Topmost("select") >= 0
            && !name.Equals("select", StringComparison.OrdinalIgnoreCase)
            && !name.Equals("option", StringComparison.OrdinalIgnoreCase)
            && !name.Equals("optgroup", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var position = IsHeading(name) ? Topmost(Headings) : Topmost(name);

        if (position < 0)
        {
            return;
        }

        // The lowest position a closing tag of the element reaches, as the parser's scope for the element sets it.
        int reach;

        if (name.Equals("table", StringComparison.OrdinalIgnoreCase))
        {
            reach = position;
        }
        else if (IsTablePart(name))
        {
            // A table's part closes within its own table.
            reach = Topmost("table") + 1;
        }
        else if (name.Equals("p", StringComparison.OrdinalIgnoreCase))
        {
            reach = Math.Max(DefaultScopeBoundary, Topmost("button")) + 1;
        }
        else if (name.Equals("li", StringComparison.OrdinalIgnoreCase))
        {
            reach = Math.Max(DefaultScopeBoundary, Math.Max(Topmost("ol"), Topmost("ul"))) + 1;
        }
        else if (SpecialLookup.Contains(name))
        {
            reach = DefaultScopeBoundary;
        }
        else
        {
            // An ordinary element closes only where no special element was opened after it.
            reach = Topmost(_specialPositions) + 1;
        }

        if (position >= reach)
        {
            PopTo(output, position);
        }
    }

    /// <summary>Opens an element the sanitizer wrote the start tag of.</summary>
    /// <param name="name">The element's name.</param>
    /// <param name="elementNamespace">The namespace the parser builds the element in.</param>
    /// <param name="isHtmlAnnotation">Whether the element is a formula's <c>annotation-xml</c> encoded as HTML, whose content the parser reads as HTML.</param>
    public void Push(string name, ElementNamespace elementNamespace, bool isHtmlAnnotation)
    {
        var position = _names.Count;

        _names.Add(name);
        _namespaces.Add(elementNamespace);

        if (elementNamespace == ElementNamespace.Html)
        {
            AddPosition(_positionsByName, name, position);
            _htmlPositions.Add(position);

            if (SpecialTags.Contains(name))
            {
                _specialPositions.Add(position);
            }

            if (ListItemStops.Contains(name))
            {
                _listItemStopPositions.Add(position);
            }

            return;
        }

        AddPosition(_foreignPositionsByName, name, position);

        var isMathTextIntegrationPoint = elementNamespace == ElementNamespace.MathMl && MathTextIntegrationPoints.Contains(name);
        var isAnnotation = elementNamespace == ElementNamespace.MathMl && name.Equals(MathAnnotation, StringComparison.OrdinalIgnoreCase);
        var isSvgIntegrationPoint = elementNamespace == ElementNamespace.Svg && SvgIntegrationPoints.Contains(name);

        // The integration points and a formula's annotation are special, and bound the parser's scopes.
        if (isMathTextIntegrationPoint || isAnnotation || isSvgIntegrationPoint)
        {
            _specialPositions.Add(position);
            _listItemStopPositions.Add(position);
            _foreignScopeBoundaryPositions.Add(position);
        }

        if (isMathTextIntegrationPoint || (isAnnotation && isHtmlAnnotation) || isSvgIntegrationPoint)
        {
            _integrationPointPositions.Add(position);
        }
    }

    /// <summary>Closes every element still open, the last opened first.</summary>
    public void CloseAll(StringBuilder output)
    {
        if (_names.Count > 0)
        {
            PopTo(output, 0);
        }
    }

    /// <summary>
    /// Whether the parser reads a start tag of <paramref name="name"/> by its rules for a drawing's or a formula's content: where the current
    /// element is one of theirs, other than an integration point, which reads start tags as HTML, a text integration point but for a glyph or
    /// an alignment mark, and a formula's annotation for a drawing.
    /// </summary>
    public bool IsReadAsForeign(ReadOnlySpan<char> name)
    {
        if (_names.Count == 0 || _namespaces[^1] == ElementNamespace.Html)
        {
            return false;
        }

        var current = _names[^1];
        var isMath = _namespaces[^1] == ElementNamespace.MathMl;

        if (Topmost(_integrationPointPositions) == _names.Count - 1)
        {
            return isMath && MathTextIntegrationPoints.Contains(current)
                && (name.Equals("mglyph", StringComparison.OrdinalIgnoreCase) || name.Equals("malignmark", StringComparison.OrdinalIgnoreCase));
        }

        return !(isMath && current.Equals(MathAnnotation, StringComparison.OrdinalIgnoreCase) && name.Equals("svg", StringComparison.OrdinalIgnoreCase));
    }

    private int DefaultScopeBoundary
        => Math.Max(Topmost(ScopeBoundaries), Topmost(_foreignScopeBoundaryPositions));

    // A select holds options, their groups, rules and text alone, which the parser's classic rules for a select keep and the rules that let a
    // select hold any content build alike: an option closes the option open, a group closes the option and the group open, and a rule both.
    private bool TryPrepareSelectContent(StringBuilder output, ReadOnlySpan<char> name, int select)
    {
        if (name.Equals("option", StringComparison.OrdinalIgnoreCase))
        {
            ClosePositionInScope(output, Topmost("option"), select);
        }
        else if (name.Equals("optgroup", StringComparison.OrdinalIgnoreCase))
        {
            var group = Topmost("optgroup");

            ClosePositionInScope(output, group > select ? group : Topmost("option"), select);
        }
        else if (name.Equals("hr", StringComparison.OrdinalIgnoreCase))
        {
            ClosePositionInScope(output, select + 1, select);
        }
        else
        {
            return false;
        }

        return true;
    }

    // A table's part is built only within a table: its section or caption directly in it, a row in a section, and a cell in a row, each closing
    // what is open after the place it takes, which the parser's implied section and row stand in for where the content gives none.
    private bool TryPrepareTablePart(StringBuilder output, ReadOnlySpan<char> name)
    {
        var table = Topmost("table");

        if (table < 0)
        {
            return false;
        }

        var place = table;

        if (name.Equals("tr", StringComparison.OrdinalIgnoreCase))
        {
            place = Math.Max(place, Topmost(TableSections));
        }
        else if (IsTableCell(name))
        {
            place = Math.Max(place, Math.Max(Topmost(TableSections), Topmost("tr")));
        }
        else if (name.Equals("col", StringComparison.OrdinalIgnoreCase) && CurrentHtmlName.Equals("colgroup", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (place + 1 < _names.Count)
        {
            PopTo(output, place + 1);
        }

        return true;
    }

    // A list item's or a definition's start tag closes the item it finds before any special element other than an address, a division or a
    // paragraph.
    private void CloseListItem(StringBuilder output, int item, int stop)
    {
        if (item >= 0 && item > stop)
        {
            PopTo(output, item);
        }
    }

    private void ClosePositionInScope(StringBuilder output, int position, int boundary)
    {
        if (position >= 0 && position > boundary)
        {
            PopTo(output, position);
        }
    }

    // Closes the elements the parser closes as implied, down to a ruby's annotation container where a ruby text or parenthesis keeps it.
    private void CloseImpliedEndTags(StringBuilder output, bool keepAnnotationContainer)
    {
        while (_names.Count > 0
            && _namespaces[^1] == ElementNamespace.Html
            && ImpliedEndTags.Contains(_names[^1])
            && !(keepAnnotationContainer && _names[^1].Equals("rtc", StringComparison.OrdinalIgnoreCase)))
        {
            PopTo(output, _names.Count - 1);
        }
    }

    // Closes the element at the position and every element opened after it, the last opened first.
    private void PopTo(StringBuilder output, int position)
    {
        while (_names.Count > position)
        {
            var index = _names.Count - 1;
            var name = _names[index];

            output.Append("</").Append(name).Append('>');

            var positions = _namespaces[index] == ElementNamespace.Html ? _positionsByName[name] : _foreignPositionsByName[name];
            positions.RemoveAt(positions.Count - 1);

            _names.RemoveAt(index);
            _namespaces.RemoveAt(index);

            RemoveTopmost(_htmlPositions, index);
            RemoveTopmost(_specialPositions, index);
            RemoveTopmost(_listItemStopPositions, index);
            RemoveTopmost(_foreignScopeBoundaryPositions, index);
            RemoveTopmost(_integrationPointPositions, index);
        }
    }

    private static void AddPosition(Dictionary<string, List<int>> positionsByName, string name, int position)
    {
        if (!positionsByName.TryGetValue(name, out var positions))
        {
            positions = [];
            positionsByName.Add(name, positions);
        }

        positions.Add(position);
    }

    private static void RemoveTopmost(List<int> positions, int position)
    {
        if (positions.Count > 0 && positions[^1] == position)
        {
            positions.RemoveAt(positions.Count - 1);
        }
    }

    private int Topmost(ReadOnlySpan<char> name)
        => _positionsLookup.TryGetValue(name, out var positions) && positions.Count > 0 ? positions[^1] : -1;

    private int TopmostForeign(ReadOnlySpan<char> name)
        => _foreignPositionsLookup.TryGetValue(name, out var positions) && positions.Count > 0 ? positions[^1] : -1;

    private int Topmost(string[] names)
    {
        var topmost = -1;

        foreach (var name in names)
        {
            topmost = Math.Max(topmost, Topmost(name));
        }

        return topmost;
    }

    private static int Topmost(List<int> positions)
        => positions.Count > 0 ? positions[^1] : -1;

    private static bool IsTablePart(ReadOnlySpan<char> name)
        => name.Equals("caption", StringComparison.OrdinalIgnoreCase)
        || name.Equals("colgroup", StringComparison.OrdinalIgnoreCase)
        || name.Equals("col", StringComparison.OrdinalIgnoreCase)
        || name.Equals("tbody", StringComparison.OrdinalIgnoreCase)
        || name.Equals("thead", StringComparison.OrdinalIgnoreCase)
        || name.Equals("tfoot", StringComparison.OrdinalIgnoreCase)
        || name.Equals("tr", StringComparison.OrdinalIgnoreCase)
        || IsTableCell(name);

    private static bool IsTableCell(ReadOnlySpan<char> name)
        => name.Equals("td", StringComparison.OrdinalIgnoreCase) || name.Equals("th", StringComparison.OrdinalIgnoreCase);

    private static bool IsHeading(ReadOnlySpan<char> name)
        => name.Length == 2 && (name[0] | 0x20) == 'h' && name[1] is >= '1' and <= '6';

    private static bool IsRubyText(ReadOnlySpan<char> name)
        => name.Equals("rb", StringComparison.OrdinalIgnoreCase)
        || name.Equals("rtc", StringComparison.OrdinalIgnoreCase)
        || name.Equals("rt", StringComparison.OrdinalIgnoreCase)
        || name.Equals("rp", StringComparison.OrdinalIgnoreCase);
}
