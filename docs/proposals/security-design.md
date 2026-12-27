# Forma Security Design

What Forma accepts from the code that hosts it and from the browser, what it writes into a page from the data it's
given, and the checks that hold it to both.

## Two kinds of input

Forma takes input from two places, and treats them differently because only one of them can be trusted.

**A host's arguments** come from the code that uses Forma: a component's parameters, and the arguments of a public
member of a service or a type. A wrong one is a programming error, and it throws where it's found:

- A missing or out-of-range argument throws the `ArgumentException` the .NET throw helpers raise,
  `ArgumentNullException.ThrowIfNull`, `ArgumentException.ThrowIfNullOrWhiteSpace`,
  `ArgumentOutOfRangeException.ThrowIfNegative` and their siblings, checked in the order the arguments are declared.
- `?? throw new ArgumentNullException(nameof(x))` stands only where a check must be an expression, as a primary
  constructor's field initializer is.
- A hand-written `ArgumentException` stands only for a rule no helper states, and its message says what was expected.
- An argument that is present but can't be used, such as a relative address where an absolute one is needed, throws
  `InvalidOperationException`.
- A component checks its parameters in `OnParametersSet`, as soon as they're set.

The analyzers enforce what they can state: CA1062, CA1510, CA1511, CA1512, CA1513 and CA2208 are errors in the
`.editorconfig` severity table, so a new member is held to the standard as it's added.

**What the browser sends** is untrusted. On the Server anyone can send anything over a circuit, whatever the page's
own scripts would send. Every method a script calls back into .NET, every answer a script gives a call .NET makes,
every text an input parses, and every file a reader uploads is refused, never thrown:

- What can't be used is ignored and logged at `Debug` under the component that received it.
- Nothing a browser sends ends a circuit on the Server or the application in Blazor Hybrid.
- A value the browser sends as JSON is read through a contract of Forma's own, never by the framework as a type, and
  every number in it is a number: a browser's JSON writes no number as text, so a text such as `"Infinity"` is
  refused as one, as a number past what a double holds is.

A script trusts its C# wrapper. The wrapper checks what it hands the script before the call, so a script checks only
what it reads from the page itself: an event, an element, an attribute.

## What Forma writes into a page

Each place Forma writes markup, an address or a style from data it's given is a sink. The sinks are found from the
source, so a test fails on a new one that has no test with hostile input and takes data other than as a typed value.

- **Markup.** Markup written from data, through a `MarkupString` or a script's `innerHTML`, has passed a sanitizer
  first, or is Forma's own markup with every value in it encoded. The sanitizer is the registered one, or for a page a
  resource provider converted, such as a Markdown or an Office document, the provider's own, which keeps what its
  format renders. The rich text canvas writes the markup a paste or a drop brings only once the registered sanitizer
  has passed it, so the canvas holds what the document holds. Each surface that shows a document from data draws it
  inside its own box, `FormaFileViewer` a converted page and the composer its rich text canvas and its preview, so an
  element the document positions, fixed to the window as it may be, covers nothing of the host's. A Markdown document
  gives its elements no attribute of its own, and the one style its page keeps is a table column's alignment.
- **The sanitizer's floor.** Under any markup policy, a host's own among them, the sanitizer drops an event handler
  attribute, a frame's `srcdoc`, which carries a document of its own, and an address that can run script, in every
  attribute that holds an address, a link's `href`, a form's `action` and an object's `data` among them: `javascript:`,
  `vbscript:`, and a `data:` address of anything but a raster image, a video, audio or captions. It writes a `<` that
  opens no complete tag as text, so a tag left open at the end of the content can't take the page's markup after it as
  its end, and every tag in its output is one the sanitizer wrote. A policy narrows what's kept and never lets those
  through. The sanitizer's work grows with the content's length alone, whatever the content holds.
- **Sanitized markup is contained.** Under any markup policy, with no setting to turn it off, the sanitizer's output
  stays inside the element it's rendered in and builds the same in a static render as in an interactive one, as
  [the composer's design](composer-design.md#6-security) states. It writes each tag where the HTML parser builds it as
  written. It drops a closing tag that closes no element it opened, or that the parser's scope for the element keeps
  from reaching it; drops a list item outside a list it opened, and a definition outside a definition list it opened,
  either of which would close the host's own; closes explicitly what the parser closes implicitly; closes the elements
  still open at the end, the last opened first; leaves void elements unclosed; and never writes `html`, `head`, `body`, `frameset`, `frame`,
  `form` or `plaintext`, which the parser applies outside their place. It writes the content of an element the
  parser reads as text, `textarea`, `title`, `style`, `script`, `xmp`, `iframe`, `noembed` and `noframes`, as
  text with each `<` escaped, so no tag stands in it however the text is read, and removes a `noscript` with its
  content, which the parser reads as text where script runs and as markup where it doesn't. It keeps in a `select`
  only options, their groups, rules and text, which every parser builds alike. It builds the elements of a drawing or a
  formula in their own namespace, as the parser does: a tag the parser breaks out on closes them first, an integration
  point such as `foreignObject` holds HTML, and a closing tag matches their elements by name, never an HTML element's.
  It keeps well-formed markup as written, and a
  second pass over its output changes nothing. Unlike the parser, it doesn't reopen a formatting element a misnested
  closing tag closed, so `<b><i>x</b>y</i>` gives `y` without its italics; reopening would make the output, and the
  sanitizer's work, grow quadratically with hostile input. Each tag is judged against the topmost open element of each
  name and kind the parser's rules ask about, so its work still grows with the content's length alone. The output is
  contained where it's rendered in an element that holds flow content and that no link, button or `nobr` of the host's
  encloses, as HTML's content rules require: the parser ends an open link at the next link, a button at the next
  button and a `nobr` at the next `nobr`, whatever contains them, so no output can keep a link it holds from ending
  the host's.
- **Addresses.** Forma writes an address as one of two kinds, each allowing the schemes that can't run script where
  it's written. An address its kind doesn't allow, `javascript:` and `vbscript:` among them, is written inert: the
  element keeps its text and takes no address, and the refusal is logged at `Debug`. A component writes every address
  from data through its kind.
  - *A link* a reader follows, an `href`, is relative, or its scheme is `http`, `https`, `mailto` or `tel`. A link that
    downloads may also be a `blob:` or `data:` address, which a download saves rather than opens.
  - *A source* an element fetches, a `src` or a `poster`, is relative, or its scheme is `http`, `https` or `blob:`, or
    it's a `data:` address of the element's own kind: a raster image for an image, since an SVG document can carry
    script, a video for a video, audio for audio and captions for a track. A frame's source and an object's `data` are
    never a `data:` address.
- **Styles.** A style Forma writes from data takes it as a typed CSS value, a length, a color or a number Forma
  formats itself, so data can't add a declaration of its own. A script sets a style one property at a time through
  the element's declarations, which the browser parses for that property alone, and a style the sanitizer keeps has
  lost every rule that fetches an address or runs an expression, and every rule holding an escape, which can spell
  either. A host's own style is the host's, as its class is,
  and so is the preview style a host writes for a toolbar's option.
- **The page's own addresses.** What the host configures for the page itself, its base address and its icon, is the
  host's, and a browser runs no script from either.
- **Artwork.** An artwork pack, the sprite sheets a symbol component draws from, is trusted as a stylesheet is: the
  host chose to ship it, so its symbols are adopted as they are.

## Limits

Every size Forma accepts from the browser has a cap, and a check holds it.

- **An upload.** `FormaFileUploader` reads a file only up to its options' `MaxFileSize`, 10 MB unless a host sets
  another. A file the browser says is larger is refused as too large before any of it is read, and a read stops at the
  cap whatever size the browser claimed.
- **A value in pieces.** A value reaching .NET in pieces is read only up to the length its caller names, and holds
  memory as its pieces arrive, never by the length it declared.
- **A text field.** The text a field holds in .NET grows no longer than its `MaxLength`, and a field with none no
  longer than the largest value a transfer carries, whatever edits the browser sends. A field that reads its text as
  it's typed, a password, a number, a time, a search or a combo box's, always has a `MaxLength`, so what it reads is
  short.
- **A query.** A list ranks its items by the first sixteen words typed.
- **A typed prefix.** The characters type-ahead gathers start again past 256.
- **The framework's own limits**, such as the largest message a circuit accepts, belong to the host. The README of
  each package names those a host sets, and what Forma needs of them.

## Dependencies

A job of the full gate fails on a known vulnerability in any NuGet package the solution restores, transitive ones
included, and in any npm package of the script tests. It runs on every full run, the nightly one among them, so a
vulnerability published against a package that hasn't changed is found the next night. It stands outside the build,
so an advisory published one day doesn't fail unrelated work.

## A scan of the running Showcase

`scripts/Invoke-SecurityScan.ps1` starts the Showcase and runs OWASP ZAP against it in a container, keeping ZAP's report
and the Showcase's own log. ZAP's spider reaches every page in every culture. Requests made for the scan carry a NUL
character and a lone surrogate in a path, a query and a cookie, and a post names no form and carries no antiforgery
token. ZAP's active scan then attacks every query, form field, path segment, header and cookie it found, and its DOM
XSS rule loads every page's address in a browser, but the video player's, whose embedded players load other sites.
The DOM XSS rule runs in a pass of its own, on each page's address alone, since run on every input beside the other
rules it drove a browser on each of ZAP's threads past the machine's memory.

ZAP's spider reads a page that holds an SVG `image` element as an SVG document, and passes over the page's links and
forms. The Showcase's wordmark holds one on every page, so the scan takes that element out of each response ZAP reads
and requests the wordmark's image itself.

ZAP opens a connection for each request, and a closed connection keeps its port, for the time TCP has it wait, on the
side that closed it first. Each request of the scan asks the Showcase to close its connection, so the wait is on the
Showcase's one port and the machine's ports stay free for whatever else runs on it.

A malformed request is refused, never answered with a 500. The scan fails on an alert of Low risk or above, a response
of 500 or above, or an entry at Error or above in the Showcase's log. It also fails where ZAP didn't reach a page the
Showcase's home page links to, or where the home page links to none, since a scan that reached few pages attacked few.
An Informational alert, such as ZAP's user agent fuzzer's, reports what a response shows and fails nothing, and so does
a kind this section explains:

| Kind | Why it's no defect of Forma |
|------|-----------------------------|
| No Content Security Policy, or one without the directives ZAP asks for (ZAP's rules 10038 and 10055) | The policy is the host's to send, as [A Content Security Policy](#a-content-security-policy) sets out |
| No anti-clickjacking header on a static file (10020) | Whether a page may be framed is the host's to say |
| No `X-Content-Type-Options` header (10021) | The headers a response carries are the host server's |
| The site served over HTTP alone (10106) | Whether a site is served over HTTPS is the host's to say |
| The culture cookie without `HttpOnly` (10010) | The page's culture coordinator reads and writes it, and it holds a culture's token alone |
| A Unix timestamp disclosed (10096) | It's a number inside the Showcase's sample video |
| The antiforgery service's error for an antiforgery cookie it can't read | The framework logs it at Error and issues a new cookie |
| The developer exception page's error for a request an endpoint refuses, such as a theme switch failing antiforgery validation, as a `BadHttpRequestException` | The framework throws it into the page in Development, which answers 400, and in production answers 400 and logs at Debug; any other exception there is no explained kind |
| A Host header no address can be built from, such as an empty one or a port past 65535 | The framework builds each page's address from it and throws, so a host refuses such a request first, as the Showcase does |

## A Content Security Policy

Forma runs under a strict Content Security Policy: no inline script and no `eval`, with `wasm-unsafe-eval` where
WebAssembly runs, and the import map Blazor renders inline allowed by the request's nonce, which `FormaPageHead`
carries. Stylesheets come from the page's own origin alone. A style attribute is allowed through `style-src-attr`,
since a component writes the sizes and places it measures as one, each from a typed value, so data can't add a
declaration of its own. The check pages are served under the policy, so a script or style Forma emits that it would
block fails a check. Their policy also allows, by its hash, the empty rule Playwright adds to a page before each
screenshot in WebKit, so a check that reads a screenshot's pixels there fails only for what Forma emits. The README
states the policy a host can set and what Forma needs it to allow.

A browser may report a violation of the policy as the sanitizer parses markup that carries an inline event handler, such
as a page's content a reader pastes or drops into the composer: some versions of Chromium check the handler against
`script-src-attr` as the markup is parsed, whichever document it is parsed in. Nothing runs, and the sanitizer removes
the handler before the markup reaches the page, so a host collecting reports through `report-to` or `report-uri`
receives these as reports of what the policy blocked.
