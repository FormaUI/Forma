namespace Forma.Framework.Sanitization;

using System.Buffers;
using System.Collections;
using System.Net;
using System.Text;

/// <summary>An allowlist HTML sanitizer that applies an <see cref="IMarkupPolicy"/>.</summary>
/// <remarks>
/// Scans the document as spans in a single pass: an element, attribute or CSS declaration the policy
/// refuses is dropped, an element whose content the policy refuses, such as <c>script</c> or <c>style</c>,
/// is removed together with its content, an event handler attribute, an attribute carrying a document of its own and an
/// address that can run script are always dropped, an address keeps only a URL the policy permits, a <c>&lt;</c> that opens no tag read whole is escaped as text, so every tag
/// in the output is one the sanitizer wrote, and every attribute value is read with its character references resolved,
/// as the browser reads it, judged as read and escaped once as it is kept. The output stays inside the element it's rendered in: each tag
/// is written where the HTML parser builds it as written, in the namespace it builds it in and as the element it builds, an HTML <c>image</c> as an
/// <c>img</c>, with what the parser closes implicitly closed
/// explicitly, a closing tag kept only where it closes an element the output opened, and every element still open closed at the end. The
/// content of an element the parser reads as text, such as a <c>textarea</c>, is written as text with its <c>&lt;</c> escaped, and a
/// <c>noscript</c> is removed with its content under any policy.
/// </remarks>
public sealed class AllowlistHtmlSanitizer : IHtmlSanitizer
{
    /// <summary>The HTML void elements, which the parser closes as it opens them.</summary>
    private static readonly HashSet<string> VoidTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "area", "base", "basefont", "bgsound", "br", "col", "embed", "frame", "hr", "img", "input", "keygen", "link", "meta", "param", "source",
        "track", "wbr"
    ];

    /// <summary>The elements the parser applies outside their place: to the document, the page's form or the rest of the page.</summary>
    private static readonly HashSet<string> UncontainedTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "html", "head", "body", "frameset", "frame", "form", "plaintext"
    ];

    /// <summary>The HTML elements whose content the parser reads as text up to their closing tag.</summary>
    private static readonly HashSet<string> RawTextTags =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "iframe", "noembed", "noframes", "script", "style", "textarea", "title", "xmp"
    ];

    /// <summary>
    /// The element removed with its content under any policy: the parser reads its content as text where script runs and as markup where it
    /// doesn't, so no content of it builds the same in a static render as in an interactive one.
    /// </summary>
    private const string ScriptlessTag = "noscript";

    /// <summary>The start tag the parser builds as an <c>img</c> in HTML content.</summary>
    private const string ImageAlias = "image";

    /// <summary>The HTML image element.</summary>
    private const string ImageTag = "img";

    /// <summary>Attributes whose value is an address.</summary>
    private static readonly HashSet<string> UrlAttributes =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "href", "src", "poster", "action", "formaction", "data", "xlink:href", "cite", "background", "ping", "longdesc",
        "manifest", "codebase", "classid", "archive", "usemap", "icon", "profile"
    ];

    /// <summary>The attribute whose value is a document the browser renders, which no policy judges.</summary>
    private const string DocumentAttribute = "srcdoc";

    /// <summary>The characters escaped in an attribute value.</summary>
    private static readonly SearchValues<char> EscapeTargets = SearchValues.Create("&\"<>");

    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> VoidTagLookup = VoidTags.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> RawTextTagLookup = RawTextTags.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> UncontainedTagLookup = UncontainedTags.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> UrlAttributeLookup = UrlAttributes.GetAlternateLookup<ReadOnlySpan<char>>();

    /// <inheritdoc />
    public IMarkupPolicy MarkupPolicy { get; }

    /// <summary>Creates a sanitizer applying <see cref="RichContentMarkupPolicy.Default"/>.</summary>
    public AllowlistHtmlSanitizer()
        : this(RichContentMarkupPolicy.Default)
    {
    }

    /// <summary>Creates a sanitizer applying the given markup policy.</summary>
    public AllowlistHtmlSanitizer(IMarkupPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(policy);

        MarkupPolicy = policy;
    }

    /// <inheritdoc />
    public string Sanitize(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var source = html.AsSpan();
        var output = new StringBuilder(html.Length);
        var openElements = new OpenElements();
        BitArray? unclosedTags = null;
        var index = 0;

        while (index < source.Length)
        {
            var openIndex = source[index..].IndexOf('<');

            if (openIndex < 0)
            {
                AppendText(output, openElements, source[index..]);
                break;
            }

            openIndex += index;
            AppendText(output, openElements, source[index..openIndex]);
            index = SanitizeMarkup(output, openElements, source, openIndex, ref unclosedTags);
        }

        openElements.CloseAll(output);

        // What keeps only whitespace is blank, as blank input is, so a second pass changes nothing.
        var sanitized = output.ToString();

        return string.IsNullOrWhiteSpace(sanitized) ? string.Empty : sanitized;
    }

    private static void AppendText(StringBuilder output, OpenElements openElements, ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return;
        }

        openElements.PrepareText(output, text);
        output.Append(text);
    }

    // Handles one '<' and returns where scanning resumes.
    private int SanitizeMarkup(StringBuilder output, OpenElements openElements, ReadOnlySpan<char> source, int openIndex, ref BitArray? unclosedTags)
    {
        var remainingSource = source[openIndex..];

        if (remainingSource.StartsWith("<!--", StringComparison.Ordinal))
        {
            var end = remainingSource.IndexOf("-->", StringComparison.Ordinal);
            return end < 0 ? source.Length : openIndex + end + 3;
        }

        if (remainingSource.StartsWith("<!", StringComparison.Ordinal) || remainingSource.StartsWith("<?", StringComparison.Ordinal))
        {
            var end = remainingSource.IndexOf('>');
            return end < 0 ? source.Length : openIndex + end + 1;
        }

        // A '<' that opens no tag read whole, one whose tag never closes among them, is written as text.
        if (!TryReadTag(source, openIndex, ref unclosedTags, out var tag, out var afterTag))
        {
            AppendText(output, openElements, "&lt;");
            return openIndex + 1;
        }

        var name = source[tag.Name];

        if (!tag.IsClosing
            && (name.Equals(ScriptlessTag, StringComparison.OrdinalIgnoreCase) || !MarkupPolicy.Allows(HtmlSubject.ElementContent, name, default, out _)))
        {
            return SkipElementContent(source, afterTag, name);
        }

        return AppendTag(output, openElements, source, tag, afterTag);
    }

    // Reads the tag opening at the start, where it closes.
    private static bool TryReadTag(ReadOnlySpan<char> source, int start, ref BitArray? unclosedTags, out HtmlTag tag, out int afterTag)
    {
        tag = default;
        afterTag = start;

        var position = start + 1;

        if (position >= source.Length)
        {
            return false;
        }

        var isClosing = source[position] == '/';

        if (isClosing)
        {
            position++;
        }

        var nameStart = position;

        while (position < source.Length && (char.IsAsciiLetterOrDigit(source[position]) || source[position] == '-'))
        {
            position++;
        }

        if (position == nameStart)
        {
            return false;
        }

        var nameRange = nameStart..position;
        var attributesStart = position;

        // A tag known to run to the end of the source is refused without reading it again.
        if (unclosedTags is not null && unclosedTags[attributesStart])
        {
            return false;
        }

        var quote = '\0';

        // A '>' inside a quoted value belongs to the value.
        while (position < source.Length)
        {
            var currentChar = source[position];

            if (quote != '\0')
            {
                if (currentChar == quote)
                {
                    quote = '\0';
                }
            }
            else if (currentChar is '"' or '\'')
            {
                quote = currentChar;
            }
            else if (currentChar == '>')
            {
                break;
            }

            position++;
        }

        if (position >= source.Length)
        {
            unclosedTags ??= FindUnclosedTags(source);
            return false;
        }

        var attributes = source[attributesStart..position];
        var trimmedAttributes = attributes.TrimEnd();
        var isSelfClosing = trimmedAttributes.Length > 0 && trimmedAttributes[^1] == '/';
        var attributesEnd = attributesStart + (isSelfClosing ? trimmedAttributes.Length - 1 : attributes.Length);

        tag = new HtmlTag(isClosing, isSelfClosing, nameRange, attributesStart..attributesEnd);
        afterTag = position + 1;
        return true;
    }

    // The positions a tag's attributes can start at, the end of the source among them, whose tag runs to that end without closing, found
    // in one pass from the end, so content that opens tags it never closes is read once over, however many it opens.
    private static BitArray FindUnclosedTags(ReadOnlySpan<char> source)
    {
        var unclosedTags = new BitArray(source.Length + 1);

        unclosedTags[source.Length] = true;

        // Whether reading on from the position after this one reaches the end outside a quote, inside a double one and inside a single one.
        var (reachesEnd, reachesEndInDouble, reachesEndInSingle) = (true, true, true);

        for (var position = source.Length - 1; position >= 0; position--)
        {
            (reachesEnd, reachesEndInDouble, reachesEndInSingle) = source[position] switch
            {
                '>' => (false, reachesEndInDouble, reachesEndInSingle),
                '"' => (reachesEndInDouble, reachesEnd, reachesEndInSingle),
                '\'' => (reachesEndInSingle, reachesEndInDouble, reachesEnd),
                _ => (reachesEnd, reachesEndInDouble, reachesEndInSingle),
            };

            unclosedTags[position] = reachesEnd;
        }

        return unclosedTags;
    }

    private static int SkipElementContent(ReadOnlySpan<char> source, int from, ReadOnlySpan<char> name)
    {
        var index = from;

        while (index < source.Length)
        {
            var marker = source[index..].IndexOf("</", StringComparison.Ordinal);

            if (marker < 0)
            {
                return source.Length;
            }

            var nameStart = index + marker + 2;
            var cursor = nameStart;

            while (cursor < source.Length && (char.IsAsciiLetterOrDigit(source[cursor]) || source[cursor] == '-'))
            {
                cursor++;
            }

            if (source[nameStart..cursor].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                var end = source[cursor..].IndexOf('>');
                return end < 0 ? source.Length : cursor + end + 1;
            }

            index = nameStart;
        }

        return source.Length;
    }

    // A tag is written where the parser builds it as written, and a closing tag only where it closes an element the output opened. Returns
    // where scanning resumes: after the tag, or after the content and the closing tag of an element whose content is text.
    private int AppendTag(StringBuilder output, OpenElements openElements, ReadOnlySpan<char> source, HtmlTag tag, int afterTag)
    {
        var rawName = source[tag.Name];

        // The parser builds an HTML start tag named image as an img, so it's judged and written as one; a drawing's image stays its own.
        if (!tag.IsClosing && rawName.Equals(ImageAlias, StringComparison.OrdinalIgnoreCase) && !openElements.IsReadAsForeign(rawName))
        {
            rawName = ImageTag;
        }

        if (!MarkupPolicy.Allows(HtmlSubject.Element, rawName, default, out var canonicalSpelling) || UncontainedTagLookup.Contains(rawName))
        {
            return afterTag;
        }

        var name = canonicalSpelling is null ? rawName : canonicalSpelling.AsSpan();
        var isVoid = VoidTagLookup.Contains(name);

        if (tag.IsClosing)
        {
            if (!isVoid)
            {
                openElements.Close(output, name);
            }

            return afterTag;
        }

        // A font's and a formula's annotation's attributes decide how the parser reads them, so they're written ahead and judged as written.
        string? attributes = null;

        if (name.Equals("font", StringComparison.OrdinalIgnoreCase) || name.Equals(OpenElements.MathAnnotation, StringComparison.OrdinalIgnoreCase))
        {
            var checkpoint = output.Length;

            AppendAttributes(output, name, source[tag.Attributes]);
            attributes = output.ToString(checkpoint, output.Length - checkpoint);
            output.Length = checkpoint;
        }

        var isFontBreakingOut = attributes is not null
            && name.Equals("font", StringComparison.OrdinalIgnoreCase)
            && (FindWrittenAttribute(attributes, "color") is not null || FindWrittenAttribute(attributes, "face") is not null || FindWrittenAttribute(attributes, "size") is not null);

        if (!openElements.TryPrepareStartTag(output, name, isFontBreakingOut, out var elementNamespace))
        {
            return afterTag;
        }

        output.Append('<').Append(name);

        if (attributes is null)
        {
            AppendAttributes(output, name, source[tag.Attributes]);
        }
        else
        {
            output.Append(attributes);
        }

        // The parser closes a void element as it opens it, and an element of a drawing or a formula written self-closing; it ignores the slash
        // on any other.
        if (isVoid || (tag.IsSelfClosing && elementNamespace != ElementNamespace.Html))
        {
            output.Append(" />");
            return afterTag;
        }

        output.Append('>');

        // An HTML element whose content is text holds the source's text up to its closing tag, escaped, so no tag stands in it.
        if (elementNamespace == ElementNamespace.Html && RawTextTagLookup.Contains(name))
        {
            var (contentEnd, afterContent) = FindRawTextEnd(source, afterTag, name);

            AppendRawText(output, source[afterTag..contentEnd]);
            output.Append("</").Append(name).Append('>');
            return afterContent;
        }

        var isHtmlAnnotation = elementNamespace == ElementNamespace.MathMl
            && attributes is not null
            && FindWrittenAttribute(attributes, "encoding") is { } encoding
            && (encoding.Equals("text/html", StringComparison.OrdinalIgnoreCase) || encoding.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase));

        openElements.Push(canonicalSpelling ?? rawName.ToString(), elementNamespace, isHtmlAnnotation);
        return afterTag;
    }

    // Where the text of an element whose content is text ends, at the first closing tag of its name the parser takes for one, followed by a
    // space, a slash or a '>', and where scanning resumes after that tag; both at the end of the source where none is.
    private static (int ContentEnd, int AfterContent) FindRawTextEnd(ReadOnlySpan<char> source, int from, ReadOnlySpan<char> name)
    {
        var index = from;

        while (index < source.Length)
        {
            var marker = source[index..].IndexOf("</", StringComparison.Ordinal);

            if (marker < 0)
            {
                break;
            }

            var tagStart = index + marker;
            var nameEnd = tagStart + 2 + name.Length;

            if (nameEnd < source.Length
                && source[(tagStart + 2)..nameEnd].Equals(name, StringComparison.OrdinalIgnoreCase)
                && source[nameEnd] is '\t' or '\n' or '\f' or '\r' or ' ' or '/' or '>')
            {
                var end = source[nameEnd..].IndexOf('>');
                return (tagStart, end < 0 ? source.Length : nameEnd + end + 1);
            }

            index = tagStart + 2;
        }

        return (source.Length, source.Length);
    }

    // A '<' in an element's text is escaped, so the parser reads no tag in it, whatever state it reads the text in.
    private static void AppendRawText(StringBuilder output, ReadOnlySpan<char> text)
    {
        foreach (var range in text.Split('<'))
        {
            if (range.Start.Value > 0)
            {
                output.Append("&lt;");
            }

            output.Append(text[range]);
        }
    }

    // The value of the first of the written attributes of the name, the one the parser keeps of several, or null where none is. Each attribute
    // is written as ` name="value"`, its value escaped, so a quote ends it.
    private static string? FindWrittenAttribute(string attributes, string name)
    {
        var position = 0;

        while (position < attributes.Length)
        {
            var nameStart = position + 1;
            var equals = nameStart + attributes.AsSpan(nameStart).IndexOf('=');
            var valueStart = equals + 2;
            var valueEnd = valueStart + attributes.AsSpan(valueStart).IndexOf('"');

            if (attributes.AsSpan(nameStart, equals - nameStart).Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return attributes[valueStart..valueEnd];
            }

            position = valueEnd + 1;
        }

        return null;
    }

    private void AppendAttributes(StringBuilder output, ReadOnlySpan<char> tagName, ReadOnlySpan<char> rawAttributes)
    {
        if (rawAttributes.IsWhiteSpace())
        {
            return;
        }

        var position = 0;

        while (position < rawAttributes.Length)
        {
            while (position < rawAttributes.Length && (char.IsWhiteSpace(rawAttributes[position]) || rawAttributes[position] == '/'))
            {
                position++;
            }

            var nameStart = position;

            while (position < rawAttributes.Length && (char.IsAsciiLetterOrDigit(rawAttributes[position]) || rawAttributes[position] is '-' or '_' or ':'))
            {
                position++;
            }

            if (position == nameStart)
            {
                position++;
                continue;
            }

            var name = rawAttributes[nameStart..position];

            while (position < rawAttributes.Length && char.IsWhiteSpace(rawAttributes[position]))
            {
                position++;
            }

            var value = ReadOnlySpan<char>.Empty;

            if (position < rawAttributes.Length && rawAttributes[position] == '=')
            {
                position++;

                while (position < rawAttributes.Length && char.IsWhiteSpace(rawAttributes[position]))
                {
                    position++;
                }

                if (position < rawAttributes.Length && rawAttributes[position] is '"' or '\'')
                {
                    var quote = rawAttributes[position++];
                    var valueStart = position;

                    while (position < rawAttributes.Length && rawAttributes[position] != quote)
                    {
                        position++;
                    }

                    value = rawAttributes[valueStart..position];

                    if (position < rawAttributes.Length)
                    {
                        position++;
                    }
                }
                else
                {
                    var valueStart = position;

                    while (position < rawAttributes.Length && !char.IsWhiteSpace(rawAttributes[position]))
                    {
                        position++;
                    }

                    value = rawAttributes[valueStart..position];
                }
            }

            AppendAttribute(output, tagName, name, value);
        }
    }

    private void AppendAttribute(
        StringBuilder output,
        ReadOnlySpan<char> tagName,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> value)
    {
        // An event handler attribute is dropped whatever the policy permits, and so is one whose value is a document of its own.
        if (name.StartsWith("on", StringComparison.OrdinalIgnoreCase) || name.Equals(DocumentAttribute, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!MarkupPolicy.Allows(HtmlSubject.Attribute, name, tagName, out var canonicalSpelling))
        {
            return;
        }

        // The policy judges the value the browser acts on, its character references resolved, and it is escaped once as it is kept, so
        // a second pass over what the first kept changes nothing.
        if (value.Contains('&'))
        {
            value = WebUtility.HtmlDecode(value.ToString());
        }

        if (UrlAttributeLookup.Contains(name))
        {
            // An address that can run script is dropped whatever the policy permits.
            if (AddressPolicy.CanRunScript(value) || !MarkupPolicy.Allows(HtmlSubject.Url, value, tagName, out _))
            {
                return;
            }
        }
        else if (name.Equals("style", StringComparison.OrdinalIgnoreCase))
        {
            var checkpoint = output.Length;

            output.Append(' ');
            AppendName(output, name, canonicalSpelling);
            output.Append("=\"");

            if (!TryAppendStyle(output, value))
            {
                output.Length = checkpoint;
                return;
            }

            output.Append('"');
            return;
        }

        output.Append(' ');
        AppendName(output, name, canonicalSpelling);
        output.Append("=\"");
        AppendEscaped(output, value);
        output.Append('"');
    }

    // A null canonical name keeps the document's spelling.
    private static void AppendName(StringBuilder output, ReadOnlySpan<char> name, string? canonicalSpelling)
    {
        if (canonicalSpelling is null)
        {
            output.Append(name);
        }
        else
        {
            output.Append(canonicalSpelling);
        }
    }

    private bool TryAppendStyle(StringBuilder output, ReadOnlySpan<char> style)
    {
        var hasWritten = false;

        foreach (var range in style.Split(';'))
        {
            var declaration = style[range].Trim();

            if (declaration.IsEmpty || !MarkupPolicy.Allows(HtmlSubject.StyleDeclaration, declaration, default, out _))
            {
                continue;
            }

            var colon = declaration.IndexOf(':');

            if (colon <= 0)
            {
                continue;
            }

            var property = declaration[..colon].TrimEnd();
            var value = declaration[(colon + 1)..].Trim();

            if (!MarkupPolicy.Allows(HtmlSubject.StyleProperty, property, default, out var canonicalSpelling))
            {
                continue;
            }

            if (hasWritten)
            {
                output.Append("; ");
            }

            // A property kept in the document's spelling is escaped as its value is, since a resolved reference can put a quote in it.
            if (canonicalSpelling is null)
            {
                AppendEscaped(output, property);
            }
            else
            {
                output.Append(canonicalSpelling);
            }

            output.Append(": ");
            AppendEscaped(output, value);
            hasWritten = true;
        }

        return hasWritten;
    }

    private static void AppendEscaped(StringBuilder output, ReadOnlySpan<char> value)
    {
        while (!value.IsEmpty)
        {
            var nextEscapeIndex = value.IndexOfAny(EscapeTargets);

            if (nextEscapeIndex < 0)
            {
                output.Append(value);
                return;
            }

            output.Append(value[..nextEscapeIndex]);

            output.Append(value[nextEscapeIndex] switch
            {
                '&' => "&amp;",
                '"' => "&quot;",
                '<' => "&lt;",
                _ => "&gt;"
            });

            value = value[(nextEscapeIndex + 1)..];
        }
    }

    private readonly record struct HtmlTag(bool IsClosing, bool IsSelfClosing, Range Name, Range Attributes);
}
