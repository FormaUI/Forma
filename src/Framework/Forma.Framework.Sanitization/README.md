# Forma.Framework.Sanitization

An allowlist HTML sanitizer for content people author, such as a rich text editor's output or a
pasted document, so the application can render it as markup. It keeps what a markup policy
permits and removes the rest, and it depends on nothing beyond .NET itself. Beside it stands
`AddressPolicy`, the rule for the addresses written into a page, which Forma's components and the
default policy apply.

## Install and register

```pwsh
dotnet add package formaui-net.Framework.Sanitization --prerelease
```

```csharp
using Forma.Framework.Sanitization;

builder.Services.AddFormaSanitizationServices();
```

`AddFormaSanitizationServices` registers `IMarkupPolicy` as `RichContentMarkupPolicy.Default` and
`IHtmlSanitizer` as `AllowlistHtmlSanitizer`, both singletons, each with `TryAdd`, so a policy the
host registered first is the one the sanitizer applies.

| Member | What it is |
| --- | --- |
| `IHtmlSanitizer.Sanitize(html)` | The HTML with everything its policy refuses removed; an empty string for blank input, and where what it keeps is blank. |
| `IHtmlSanitizer.MarkupPolicy` | The policy the sanitizer applies. |
| `IMarkupPolicy.Allows(subject, value, owner, out canonical)` | Whether a subject is permitted, and the spelling to write it in, or `null` to keep the one given. The owner is the element an attribute or an address belongs to. |
| `HtmlSubject` | What a policy is asked about: `Element`, `ElementContent`, `Attribute`, `StyleProperty`, `StyleDeclaration` or `Url`. |
| `AddressPolicy.Allows(address, kind)` | Whether an address of an `AddressKind` may be the given address. |
| `AddressPolicy.CanRunScript(address)` | Whether an address can run script where a page writes it: `javascript:`, `vbscript:`, and `data:` of anything but a raster image, a video, audio or captions. |
| `AddressPolicy.GetScheme(address)` | The address's scheme as the browser reads it, in lowercase, or `null` for a relative address. |

`AllowlistHtmlSanitizer` can also be created directly: with no argument it applies
`RichContentMarkupPolicy.Default`, and with an `IMarkupPolicy` it applies that one.

## Sanitizing

```csharp
using Forma.Framework.Sanitization;

public sealed class ArticleService(IHtmlSanitizer sanitizer)
{
    public string Prepare(string authoredHtml)
        => sanitizer.Sanitize(authoredHtml);
}
```

```csharp
var sanitizer = new AllowlistHtmlSanitizer();

sanitizer.Sanitize("<p onclick=\"steal()\">Safe <b>text</b></p><script>alert(1)</script>");
// "<p>Safe <b>text</b></p>"

sanitizer.Sanitize("<a href=\"javascript:alert(1)\" title=\"a > b\">Click</a>");
// "<a title=\"a &gt; b\">Click</a>"

sanitizer.Sanitize("<P CLASS=\"lead\">Text<br></br></P>");
// "<p class=\"lead\">Text<br /></p>"

sanitizer.Sanitize("<p>2 < 3</p><meta http-equiv=\"refresh\"");
// "<p>2 &lt; 3</p>&lt;meta http-equiv=\"refresh\""
```

Under any policy, the sanitizer drops event handler attributes, those whose name starts with
`on`, a frame's `srcdoc`, and every address that can run script, which `AddressPolicy.CanRunScript`
tells, in every attribute that holds an address, `href`, `src`, `action`, `formaction` and `data`
among them, along with comments, doctypes and processing instructions; removes an element whose content
the policy refuses together with that content; writes void elements such as `br` and `img`
self-closed; re-escapes every attribute value it keeps; and writes a `<` that opens no complete
tag as `&lt;`, so the `<` of `2 < 3`, or a tag left open at the end of the content, stays text.
Every tag in its output is one it wrote from what the policy kept. A `style` attribute is kept
while at least one of its declarations is permitted.

The output stays inside the element it's rendered in, under any policy, and builds the same in a
static render as in an interactive one. The sanitizer writes each tag where the HTML parser builds
it as written:

- A closing tag is kept only where it closes an element the output opened, and as far as the
  parser's rules let it reach, so a stray `</div>` is dropped. A closing tag that closes an element
  also closes the elements opened after it.
- A formatting element a misnested closing tag closed stays closed, where the parser reopens it, so
  `<b><i>x</b>y</i>` gives `<b><i>x</i></b>y`, its `y` without italics. Reopening would make the
  output, and the sanitizer's work, grow quadratically with hostile input.
- What the parser closes implicitly is closed explicitly, such as a paragraph before a block, a list
  item before the next, and a table cell before the next cell or row. A table's part is kept only
  within a table, a list item only within a list the output opened, and a definition only within a
  definition list it opened, so neither closes one of the host's.
- Whatever is still open at the end is closed, the last opened first, so an unclosed `<a>` or
  `<details>` takes in nothing after the content.
- A void element is written self-closed, and any other HTML element written self-closing is opened,
  as the parser reads it.
- The content of an element the parser reads as text, such as a `textarea`, a `title` or a
  `style`, is written as text, each `<` in it escaped, so no tag stands in it. A `noscript` is
  removed with its content under any policy, since the parser reads its content as text where
  script runs and as markup where it doesn't.
- A `select` keeps only options, their groups, rules and text, which every parser builds alike.
- An `image` start tag in HTML content is written as the `img` the parser builds from it, under the
  policy's rules for an `img`; a drawing's `image` stays the drawing's own.
- The elements of a drawing or a formula, an `svg` or a `math` a policy keeps, are built in
  their own namespace, as the parser builds them: a tag it breaks out on, such as a `<p>`, closes
  the drawing first; an integration point such as `foreignObject` holds HTML; an element written
  self-closing is closed; and a closing tag matches the drawing's elements by name, never an HTML
  element's.
- `html`, `head`, `body`, `frameset`, `frame`, `form` and `plaintext` are never written, since the
  parser applies each outside its place: to the page, to the page's own form, or to the rest of the
  page.

Markup that is already well formed is kept as written, and sanitizing the output again changes
nothing. Markup is contained where it's rendered in an element that holds flow content, such as a
`div`, and that no link, button or `nobr` of the host's encloses, as HTML's content rules require:
the parser ends an open link at the next link, a button at the next button and a `nobr` at the
next `nobr`, whatever contains them, so no output can keep a link it holds from ending the host's.

```csharp
sanitizer.Sanitize("</div><a href=\"/docs\">Docs<p>One<p>Two");
// "<a href=\"/docs\">Docs<p>One</p><p>Two</p></a>"
```

## The default policy

`RichContentMarkupPolicy` permits the markup a rich text editor produces:

- **Elements**: headings, paragraphs, quotes and code; inline formatting; line breaks and rules;
  lists; links; images, video and audio; tables; `span`, `div`, `details`, `summary`, `figure` and
  `figcaption`.
  `script`, `style`, `iframe`, `object`, `svg`, `math`, `noscript`, `template`, `applet` and
  `frameset` are removed with their content.
- **Attributes**: `class`, `id`, `style`, `dir`, `title` and `lang` on any element; the address,
  target and relation of a link; the source and dimensions of media; the span and scope of a table
  cell; a list's numbering; and any `data-` attribute.
- **Inline styles**: color, font, text alignment and decoration, line height, margin, padding,
  border and size, and any custom property starting with `--forma-`. A declaration containing a backslash,
  `url(`, `image-set(`, `javascript:`, `expression(`, `@import` or `behavior:` is dropped.
- **URLs**: what the address rule below allows for the element the address belongs to, judged as
  a link on an `a`, as an image's source on an `img`, as a video's source or its poster on a
  `video`, as an audio's source on an `audio`, and as a video's or an audio's on a `source`. The
  address also has to name something: a path within the site, rooted at `/` or relative to the
  document, whose first segment holds no colon and which holds no whitespace; a fragment past its
  `#`; or something past a scheme's colon and the slashes before its host.

Elements, attributes and style properties are written in lowercase; a `data-` attribute and a
`--forma-` property keep the spelling they were written in.

## Addresses

`AddressPolicy` decides which addresses may be written where, so that none runs script where it
stands. What an address is to its element is its `AddressKind`, and each kind allows the schemes
in its row. A relative address takes the page's own scheme, and every kind allows it.

| `AddressKind` | Written as | Allows |
| --- | --- | --- |
| `Link` | A link a reader follows, an anchor's `href` | `http`, `https`, `mailto`, `tel` |
| `DownloadLink` | A link that downloads, an anchor carrying `download` | A link's schemes, `blob:` and any `data:` |
| `ImageSource` | An image's `src`, a video's `poster` | `http`, `https`, `blob:`, and `data:` of a PNG, APNG, JPEG, GIF, WebP, AVIF, BMP or icon image |
| `VideoSource` | A video's `src` | `http`, `https`, `blob:`, and `data:` of a video |
| `AudioSource` | An audio's `src` | `http`, `https`, `blob:`, and `data:` of an audio |
| `TrackSource` | A text track's `src`, such as a video's captions | `http`, `https`, `blob:`, and `data:` of WebVTT |
| `FrameSource` | A frame's `src`, an object's `data` | `http`, `https`, `blob:` |

```csharp
using Forma.Framework.Sanitization;

AddressPolicy.Allows("https://example.com/stage-12", AddressKind.Link);        // true
AddressPolicy.Allows("JaVaScRiPt:alert(1)", AddressKind.Link);                 // false
AddressPolicy.Allows("data:image/png;base64,iVBORw0KGgo=", AddressKind.ImageSource); // true
AddressPolicy.Allows("data:image/png;base64,iVBORw0KGgo=", AddressKind.Link);  // false
AddressPolicy.GetScheme("\u0001 java\tscript:alert(1)");                       // "javascript"
```

An address is judged as the browser reads it. The browser drops the control characters and spaces
at either end of an address and every tab and line break within it, so `java&#9;script:` and a
`javascript:` behind a control character are refused as `javascript:` is. Its scheme is what stands
before the first colon where that is a letter followed by letters, digits, `+`, `-` or `.`, in any
case. A `data:` address is judged by the media type before its comma, and one without a comma
carries nothing. An SVG image is left out of the image kind, since an SVG document can carry
script.

Forma's components write an address its kind doesn't allow inert: the element keeps its text and
takes no address, and the refusal is logged at `Debug` under the component, naming the scheme
rather than the address.

## Writing a policy

A host whose documents carry different markup implements `IMarkupPolicy`. This one permits only
inline elements and defers everything else to the default policy:

```csharp
using Forma.Framework.Sanitization;

public sealed class CommentMarkupPolicy : IMarkupPolicy
{
    private static readonly HashSet<string> InlineTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "p", "b", "strong", "i", "em", "code", "a", "br"
    };

    public bool Allows(HtmlSubject subject, ReadOnlySpan<char> value, ReadOnlySpan<char> owner, out string? canonical)
    {
        if (subject == HtmlSubject.Element && !InlineTags.Contains(value.ToString()))
        {
            canonical = null;
            return false;
        }

        return RichContentMarkupPolicy.Default.Allows(subject, value, owner, out canonical);
    }
}
```

```csharp
builder.Services.AddSingleton<IMarkupPolicy, CommentMarkupPolicy>();
builder.Services.AddFormaSanitizationServices();
```

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
