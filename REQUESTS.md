# Requests

[Roadmap](docs/roadmap.md) · [Changelog](CHANGELOG.md) · [Decisions](DECISIONS.md)

The requests between Forma and other projects, as Dev-Workflows'
[Requests](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.6/docs/requests.md) sets out. Each says what
was needed and never which consumer asked, naming one a host.

## Answered for other projects

The requests other projects filed with Forma, newest first: each under Forma's number, one sequence for every project,
with what the code does and its state. A request answered in `1.0.0-preview.27` or earlier names no release of its own.

### 67. A plugin's dialog without the shell's Insert

*Answered · `1.0.0-rc.5`*

- **Asked by:** a second host.
- **What the code does:** `FormaComposerDialog` drew Cancel and Insert beneath every plugin's body, and `ComposerInsertionRequest` had no way to leave Insert out, so a body that confirms the item a reader picks, as a list of tags writing the one pressed, offered an Insert that could only refuse, pressed with nothing picked. A request leaves Insert out with `ShowConfirmAction` now, and the dialog offers Cancel alone, as [the composer design](docs/accepted/composer-design.md#34a-dialogs-and-insertion) sets out.
- **Answered in:** [`1.0.0-rc.5`](CHANGELOG.md#100-rc5)

### 66. A composer dialog that fills a phone's screen

*Answered · `1.0.0-rc.5`*

- **Asked by:** a second host.
- **What the code does:** `FormaComposerDialog`, the shell every dialog the composer opens is drawn in, its own link, image, table, video and embed dialogs and a plugin's alike, drew its `FormaDialog` without `FullScreenOnPhone`, so on a phone, at 390 by 844, each stood inset at 352 by 760 with its form scrolling inside it, where the host's other dialogs that hold a form fill the screen. The shell fills a phone's screen now, as [the composer design](docs/accepted/composer-design.md#34a-dialogs-and-insertion) sets out.
- **Answered in:** [`1.0.0-rc.5`](CHANGELOG.md#100-rc5)

### 65. A breadcrumb's links a touch target each way

*Answered · `1.0.0-rc.4`*

- **Asked by:** a second host.
- **What the code does:** Under a coarse pointer `FormaBreadcrumb` kept a segment it draws as a link `--target-size-md` tall, 32 pixels, and as wide as its name, so a finger climbing back up a trail had 32 pixels to press, where a segment drawn as a button, a `FormaButton`, stands a touch target's 44. Each segment stands `--target-size-touch` tall under a coarse pointer now, its line in the middle, and as wide where its name is shorter.
- **Answered in:** [`1.0.0-rc.4`](CHANGELOG.md#100-rc4)

### 64. A check box's label a touch target tall

*Answered · `1.0.0-rc.4`*

- **Asked by:** a second host.
- **What the code does:** Under a coarse pointer `FormaCheckBox` grew its box to 24 pixels and gave its label no height of its own, so the row a finger taps stood 24 pixels high, where a `FormaRadioGroup`'s option and a `FormaToggleSwitch` stand a touch target's 44. The label stands `--target-size-touch` tall under a coarse pointer now, its box in the middle.
- **Answered in:** [`1.0.0-rc.4`](CHANGELOG.md#100-rc4)

### 63. A freeze pane a finger pans along its axis

*Answered · `1.0.0-rc.4`*

- **Asked by:** a second host.
- **What the code does:** `FormaFreezePane`'s viewport took a finger's pan only across its axis: the inline pane's `touch-action: pan-y` left a sideways drag nothing to scroll, so a `FormaTabs`, `FormaLinkTabs` or `FormaCommandBar` strip too narrow for its items couldn't be scrolled under a touch screen, and the block pane's `pan-x` did the same to a drag up or down. Every pane's viewport takes `touch-action: manipulation` now, so a finger's pan along its axis scrolls it, a pan across it scrolls the page, and a pinch zooms the page; a check drags each pane, in both directions, with a touch screen's touches.
- **Answered in:** [`1.0.0-rc.4`](CHANGELOG.md#100-rc4)

### 62. A text field driven by a host's component tests

*Answered · `1.0.0-rc.6`*

- **Asked by:** a host.
- **What the code does:** A Forma text field sends what the reader types through its edits script, which a bUnit context doesn't run. The package `formaui-net.Framework.Browser.Testing` holds `TextFieldDriver`, which takes the script's place in a host's bUnit tests, as [its README](src/Framework/Forma.Framework.Browser.Testing/README.md) sets out. It sends the edits a reader's typing makes to a `FormaNumberInput`, a `FormaTextBox` or any other text field, and holds an edit on its way until the test releases it. So a test presses a form's save while an edit is unsettled and checks what `EditContext.SettleEditsAsync` holds back. The host asked for a package its component tests can type into those fields with, holding an edit unsent and then releasing it.
- **Answered in:** [`1.0.0-rc.6`](CHANGELOG.md#100-rc6)

### 61. One period where a hole's value ends in one and the text goes on with one

*Answered · `1.0.0-rc.5`*

- **Asked by:** a second host.
- **What the code does:** `LocalizedFormat` wrote each hole's value and the text after it as they stood, so `"Confirmed until {Time}."` read in Spanish "Confirmado hasta el 23 de diciembre de 2026, 5:19 a. m..", the time on a 12-hour clock ending in its designator's period and the text adding its own. Where the text a hole writes ends in a period and the text right after the hole starts with one, it now writes one period, and every other character as it stands, so "¿A las 5 p. m.?" keeps both its marks, as [the localization README](src/Framework/Forma.Framework.Localization/README.md#holes) sets out.
- **Answered in:** [`1.0.0-rc.5`](CHANGELOG.md#100-rc5)

### 60. A composer dialog that writes text and closes itself

*Answered · `1.0.0-rc.4`*

- **Asked by:** a second host.
- **What the code does:** A plugin's dialog answers a `ComposerInsertion`, and the rich text editor took a `ResourceInsertion` alone, so a body that collected a piece of text had nothing to answer; and a body's `IComposerDialogInteraction` confirmed its dialog but couldn't close it without an insertion. The host asked for a text insertion the rich text editor writes at the caret it kept as the dialog opened, and a body able to close its dialog as its own cancelling action does. Both editors take a `TextInsertion` now, written as text at the selection frozen as the dialog opened, and `CancelAsync` closes the dialog as the cancelling action does, as [the composer extensibility README](src/Framework/Forma.Framework.Composer.Extensibility/README.md) says.
- **Design:** As [the suggestions design](docs/accepted/suggestions-design.md#the-composer) sets out.
- **Answered in:** [`1.0.0-rc.4`](CHANGELOG.md#100-rc4)

### 59. Suggestions opened by a typed character

*Answered · `1.0.0-rc.5`*

- **Asked by:** a second host.
- **What the code does:** `FormaTextBox`, `FormaTextArea` and the composer's editors offer a host's suggestions as a trigger is typed, and the composer's rich text editor shows a stretch of its text a host's plugin matches by the label the plugin gives, as [the suggestions design](docs/accepted/suggestions-design.md) sets out. The host asks for a list of its own opened at the caret as a character it names is typed, narrowed by what is typed after it, each narrowing answered by the host, and the choice replacing what was typed with the text the host gives; and for the composer to show a stretch of its text the host matches by a label the host gives, the document keeping the text itself.
- **Answered in:** [`1.0.0-rc.5`](CHANGELOG.md#100-rc5)

### 58. A toast seen above an open modal dialog

*Answered · `1.0.0-rc.3`*

- **Asked by:** a second host.
- **What the code does:** A modal dialog stands in the browser's top layer, above every z-index, so a toast raised while one was open, as by a dialog's Test that keeps it open, stood under it, and on a phone, where the dialog fills the screen, couldn't be seen. `FormaToastContainer` stands in the top layer now, shown there again as each toast arrives, so the toast shows above the dialog. The dialog keeps the page outside it inert, the toast included, so the keyboard, the pointer and a screen reader can't reach that toast until the dialog closes, and one with a duration can leave before then, as [the feedback README](src/Framework/Forma.Framework.Feedback/README.md#toasts) and [the decision record](DECISIONS.md#a-toast-stands-above-a-modal-dialog-and-outside-its-boundary) say.
- **Answered in:** [`1.0.0-rc.3`](CHANGELOG.md#100-rc3)

### 57. A data view's item that a press opens shown as one

*Answered · `1.0.0-rc.3`*

- **Asked by:** a second host.
- **What the code does:** Every item of a data view kept the arrow, so a row a press opens, as a list of requests does, read as text. An item a press acts on now takes the pointer: one it selects or checks, a folder it opens, or one whose press reaches the host's `OnItemClick`, as [the data view design](docs/accepted/data-view-design.md#selection) sets out.
- **Answered in:** [`1.0.0-rc.3`](CHANGELOG.md#100-rc3)

### 56. A route view that keeps the page's layout while the next page is authorized

*Answered · `1.0.0-rc.3`*

- **Asked by:** a second host.
- **What the code does:** Blazor's `AuthorizeRouteView` draws its authorizing state and a refusal in its `DefaultLayout`, so in an interactive application whose page policies wait, as one reading a database does, each move between two pages of one layout takes the layout away and builds it again, losing its state. The host asks for a route view its `Router` draws in its place: it admits a page as ASP.NET Core authorizes the request for it, keeps the page on screen until the next is admitted, so an authorization a later one overtook changes nothing, draws a refusal in the layout the refused page names, and moves the focus once a page of another kind shows.
- **Answer:** `FormaAuthorizeRouteView`, in `formaui-net.Blazor.Authorization`, as [the authorize route view design](docs/accepted/authorize-route-view-design.md) sets out.
- **Answered in:** [`1.0.0-rc.3`](CHANGELOG.md#100-rc3)

### 55. A `.resx` locale file embedded as written

*Answered · `1.0.0-preview.32`*

- **Asked by:** [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`.
- **What the code does:** The build embedded each locale file through an item the SDK types by its extension, so it compiled a `.resx` locale file into a binary stream, and a format reading RESX's XML read binary. The build now embeds every locale file as written, as [the localization design](docs/accepted/localization-design.md#the-build-embeds-every-formats-files) sets out.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 54. The emoji picker's count in Hebrew and Spanish

*Answered · `1.0.0-preview.32`*

- **Asked by:** [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`.
- **What the code does:** The Hebrew and Spanish packs wrote `{Count} emoji found.` as an ICU plural, which the runtime doesn't read, so `FormaEmojiPicker` announced the expression as written and no count. Both write it in Forma's plural form now, `[$ [Count] plural; one: …; other: …; $]`, as every other count in the packs is written.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 53. A locale pack referenced as a project

*Answered · `1.0.0-preview.32`*

- **Asked by:** [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`.
- **What the code does:** The build recorded a pack in an application only through the build file the pack's package carries, so an application referencing the pack's project, as a host keeping a language for a library in its own solution does, recorded no pack, and its texts answered in the language their keys are written in. The localization package's build now asks each project whose assembly an application references whether it is a pack, and records and roots each one that is, before a publish that compiles nothing too, as [the localization design](docs/accepted/localization-design.md#finding-a-pack) sets out.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 52. A lookup answered from another format's locale files

*Answered · `1.0.0-preview.32`*

- **Asked by:** [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`.
- **What the code does:** `JsonStringLocaleFactory`, the one localizer that reads locale files, read through `JsonLocaleFileFormat` alone, so an application whose locale files are written in another format, which the build embeds, had every lookup answered in the source language. The runtime is a package of its own now, `formaui-net.Framework.Localization.Runtime`, registered with `AddFormaLocalization()`, which names no format, as [the localization design](docs/accepted/localization-design.md#a-format-is-a-package-of-its-own) sets out. The build of an application, and of any other executable, records each format that reaches it with `LocaleFileFormatReferenceAttribute`, naming the implementation type and the extension, and every source reads its files through every recorded format, each file through the format its extension names, with no precedence between formats. A format reaches an application through a package's build files or a project reference; a package referenced without its build assets brings none, and neither does a project referenced without its assembly. A format whose assembly the project doesn't compile against fails its build, naming the project or the package to reference, and the runtime refuses a format whose `Extension` isn't its item's. [The locale file format checks](docs/repository-structure.md#the-locale-file-format-checks), in every full run, hold a format written by a third party and packed against Forma's packages alone to be read with no line of the application naming its type: in an application referencing it directly or through another package, in a trimmed publish, a WebAssembly client and a Blazor Hybrid application, and with no JSON in an application whose files are all written in it.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 51. A count chart's whole-number steps

*Answered · `1.0.0-preview.32`*

- **Asked by:** a host.
- **What the code does:** `FormaLineChart` and `FormaBarChart` stepped their value axis by a quarter of its span, so counts drawn with `ValueFormat="#,0"` that stayed at 0 had gridlines at 0, 0.25, 0.5, 0.75 and 1, labelled `0, 0, 1, 1, 1`. A scale's step is a whole multiple of the smallest power of ten the format writes apart from zero now, as [the charts design](docs/accepted/charts-design.md#decision-summary) sets out, so a format of whole numbers steps by whole numbers: counts that stay at 0 read 0 and 1, and counts below four read 0, 1, 2 and 3.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 50. Another format's locale files embedded by the build

*Answered · `1.0.0-preview.32`*

- **Asked by:** [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`.
- **What the code does:** A format other than JSON reads its files through `ILocaleFileFormat` and names itself to a tool through `LocaleFileFormatAttribute`, but the build gathered only `*.json` files, so another format's files reached no application through the build, and no locale pack carried them. A format now declares itself once, with a `LocaleFileFormat` item in its own project file giving the extension, the marker its locale files match and its implementation type, and the library's build finds, names and embeds every format's files alike, in an assembly and in a locale pack, as [the localization design](docs/accepted/localization-design.md#a-format-declares-itself-once) sets out. The build writes the format's `LocaleFileFormatAttribute` and the item its package carries from that one declaration. Two declarations claiming the same files fail the build, and so does a declaration without an extension, a marker or a type the build reads.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 49. A world map

*Answered · `1.0.0-preview.32`*

- **Asked by:** a host.
- **What the code does:** Forma had no map. The host asks for the world's countries, each shaded by a value it gives for the country's ISO 3166-1 alpha-2 code, on a scale drawn from the theme's tokens with a legend, a country without a value drawn plain. Hovering or focusing a country shows its name and its value in the host's format, the keyboard moves through the countries that hold a value, and assistive technology reads the values as a table, as the charts give theirs. It draws as SVG without a script, fills its container's width in every theme and scheme, and raises an event when a country is chosen. `FormaWorldMap`, which [the world map design](docs/accepted/world-map-design.md) states, in [the catalog](docs/component-catalog.md), is that component.
- **Pre-test:** the host's pre-test of `1.0.0-preview.32` found that on `FormaWorldMap` a reader could take a cluster's count, "21" in the Caribbean, where no country has a value, for a value. For `1.0.0-rc.3` a cluster writes its count after a plus sign, "+21", so it reads as countries gathered, as [the world map design](docs/accepted/world-map-design.md) states.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 48. A grouped side navigation

*Answered · `1.0.0-preview.32`*

- **Asked by:** a host.
- **What the code does:** Forma had no component listing a section's pages beside the page under group headings. The host asks for one that marks the current page's link with `aria-current="page"`, draws a list without headings as one group, and can carry a short badge on an item, such as a count that needs attention. At a narrow width it folds into a menu above the page, whose button names the current page. It's a navigation landmark the host labels, it mirrors right to left, and its links are plain anchors that work in static and interactive rendering. `FormaSideNavigation`, in [the catalog](docs/component-catalog.md), is that component.
- **Answered in:** [`1.0.0-preview.32`](CHANGELOG.md#100-preview32)

### 47. A narrow item's actions reached by Tab

*Answered · `1.0.0-preview.31`*

- **Asked by:** a host.
- **What the code does:** A narrow `FormaDataGrid` row and a narrow `FormaDataList` item drew their own actions only while a swipe had shown them or the keyboard's focus was on the item, and took them out of the layout otherwise. Tab from the item gave up the item's focus before the actions could take it, so they left the layout first and the focus fell to the page's body. The actions stand out of sight now, where Tab still reaches them, and the focus they take draws them.
- **Answered in:** [`1.0.0-preview.31`](CHANGELOG.md#100-preview31)

### 46. Load More's scroll and focus

*Answered · `1.0.0-preview.31`*

- **Asked by:** a host.
- **What the code does:** A grid's Load More, pressed from the keyboard, pulled the page down by each page of rows it brought, since the freeze pane it stands in kept its focused element in view by scrolling every ancestor; the pane moves its own content alone now. The focus stayed on the action, and fell to the page's body once the last page hid it. A press hands it on now to the first item the page brought, or to the last item where the page ending the run brought none, as [the data view design](docs/accepted/data-view-design.md#sorting-paging-and-the-address) sets out.
- **Answered in:** [`1.0.0-preview.31`](CHANGELOG.md#100-preview31)

### 45. A busy button named by its label alone

*Answered · `1.0.0-preview.31`*

- **Asked by:** a host.
- **What the code does:** `FormaButton` with a `BusyText` drew both its labels in one place and hid the one not shown by its opacity alone, so both named the button, and an idle Load More was read as "Load More Loading More". The label not shown is out of the accessibility tree now, so an idle button is named by its label alone and a busy one by its busy label.
- **Answered in:** [`1.0.0-preview.31`](CHANGELOG.md#100-preview31)

### 44. A locale file inspected through the runtime's parser

*Answered · `1.0.0-preview.31`*

- **Asked by:** [Locali](https://github.com/FormaUI/Locali), whose `locali` lints Forma's locale files and builds on `Forma.Framework.Localization`.
- **What the code does:** The linter reads JSON with a parser of its own, which has passed files the runtime refuses, and can read no other format. `JsonLocaleFileFormat` now implements `ILocaleFileInspector` through the one parser its read uses, as [the localization design](docs/accepted/localization-design.md#inspecting-a-file) sets out: the file as written, every finding with an identifier a third party's format can extend, and whether the runtime accepts the file. Its assembly names it to a tool through `LocaleFileFormatAttribute`. Tests hold the inspection to the read for every kind of file the linter's reader passed and every locale file Forma ships, and the read takes the time and the memory it took before.
- **Answered in:** [`1.0.0-preview.31`](CHANGELOG.md#100-preview31)

### 43. A language picker for editors

*Answered · `1.0.0-preview.31`*

- **Asked by:** a host.
- **What the code does:** Forma had no component choosing the one language an editor shows, so an editor whose text is written in several languages drew a box for each. The host asks for a drop-down menu of languages whose button shows the chosen one, each language marked by how much of the editor's text is written in it, all, part or none, by a shape and a word as well as a color, its name drawn in its own language and direction, any language markable read-only, the languages and their fill given as data, and a callback raised with the chosen language. `FormaLanguagePicker`, in [the catalog](docs/component-catalog.md), is that component.
- **Answered in:** [`1.0.0-preview.31`](CHANGELOG.md#100-preview31)

### 42. A culture-routed static page's own address

*Answered · `1.0.0-preview.30`*

- **Asked by:** a host.
- **What the code does:** On a static page served under a language segment, such as `/es/contact`, the culture routing rewrites the request's path to the route's, so `NavigationManager.Uri` reads `/contact`: a named `EditForm` with no action posts to the primary language's page, and a page sending the browser back to `NavigationManager.Uri` lands there too. `FormaLinkTabs`, `FormaThemePicker` and `FormaDataView` read the address the reader asked for through `IRequestedAddressSource`, which a plain `EditForm` can't. `AddFormaCultureAddresses()` on `MapRazorComponents` renders each page at its culture address now: the segment joins the path base while the page renders, after routing, authentication and antiforgery read the application's, so `NavigationManager` reads `/es/contact` under `/es/`, a form posts there and a `NavLink` to it is current.
- **Answered in:** [`1.0.0-preview.30`](CHANGELOG.md#100-preview30)

### 41. Addresses on a re-executed page, and a theme switch kept on the site

*Answered · `1.0.0-preview.28`*

- **Asked by:** a host.
- **What the code does:** A page a host re-executes a request at, a status code's page from `UseStatusCodePagesWithReExecute` or a failure's from `UseExceptionHandler`, built its addresses from its own, so a language menu on a page that wasn't found led to `/he/status/404` and a statically rendered theme picker sent the reader back there. `CultureSwitcher`, `FormaThemePicker`, `FormaLinkTabs` and `FormaDataView` build them from the address the reader asked for now, which `IRequestedAddressSource` gives, and which a host's own links, a skip link among them, can read too. `MapFormaThemes()` took a return address of a slash, a tab and another host's name for a path of the application's own, and a browser, stripping the tab, went to that host; it sends a return address holding a control character to the application's root now.
- **Answered in:** [`1.0.0-preview.28`](CHANGELOG.md#100-preview28)

### 40. A multi-select's chosen values in view

*Answered · `1.0.0-preview.28`*

- **Asked by:** a host.
- **What the code does:** The host asked for `FormaMultiSelect`'s chosen values shown by their labels, each with a button removing it. The multi-select drew them so already, as tags beneath its trigger, each with a remove button named for its label, but removing one left the focus on the page's body. It hands the focus to the tag that takes the removed one's place now, else the one before it, else the trigger.
- **Answered in:** [`1.0.0-preview.28`](CHANGELOG.md#100-preview28)

### 39. Options a host finds from the typed text

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaComboBox`, `FormaSelect` and `FormaMultiSelect` took their options as one list and filtered it in memory, the typed text kept to themselves, so a choice among thousands had the host hand over every one. `FormaComboBox` and `FormaMultiSelect`, which a reader types in, take an `OptionSearch` now, asked once typing pauses, saying while it searches and where more match than it answered, an option chosen from it shown for its value and the text offered to add only where none it found is named by it; all three take a `ValueLabel` naming a value no option holds.

### 38. A time zone's offset on each day

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaDateTimePicker` gave every day it can pick the one `Offset` it takes, so in a zone that changes its clocks a day picked across the change was kept an hour off. It takes a `TimeZone` now, whose offset on the day and at the hour entered the value takes, an hour the zone skips moving past the skip and an hour it tells twice keeping the offset of a value entered in it.

### 37. A count on a link tab

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** A `LinkTab` carried a title, an address and an icon, with nothing to draw a count beside its title. It takes a `Count` now, drawn after the title, and a `CountLabel`, which a screen reader reads as the link's description.

### 36. A refusal of the host's own

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FileRefusalReason` named a file's type, its size, its width and its height, so a host refusing a file for a reason of its own, such as access taken away while the dialog stood open, threw. A store answers `Other` now, and a refusal's `Message` carries its own words, which `FormaFileUploader` shows beneath the file in the reader's language.

### 35. A catalog filter a provider reads

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `CatalogResourceFilter` answered whether it accepted a resource, and kept the globs and content types it was parsed from to itself, so a provider answering a slice from a database couldn't turn it into its query. It gives them in `Globs` and `ContentTypes` now, and `AcceptsAll` answers whether it takes every item of a `CatalogItemKind`.

### 34. A row brought back by its key

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaDataView`'s `ScrollToItemAsync` moved a paged view to an index's page and no further, and nothing brought a row on screen with the focus by its key, so a reader coming back to a list landed at its top. `FocusItemAsync` gives the item a key names the focus once the items on their way have arrived, on the page shown, among the pages appended or among the items a virtualizing view draws, and answers whether it took it.

### 33. A sortable list in another's item

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** Every `FormaSortableList` on the path of a press on a handle took it, so a press on the handle of a list nested in another's item lifted the outer list's item, and the inner list kept its order. The press is a route on the input router, as the handle's keys are, so the innermost list whose handle it is takes it alone.

### 32. The page's scroll over a data view

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaDataView`'s region, and the explorer's media and folder tree, contained their overscroll, which in Chromium ends a wheel's or a swipe's scroll at the box whether or not it has anything to scroll, so over a view growing with its page, or an explorer flowing in a phone's, the page didn't scroll. None contains it now, so a turn or a swipe the box can't take goes on to the page, as it does over the rest of the page.

### 31. A theme picker on a page kept for every reader

*Answered · `1.0.0-preview.27` or earlier, the code already meeting it*

- **Asked by:** a host.
- **What the code does:** `FormaThemePicker` drawn statically writes into each form the antiforgery token its request generates, and ASP.NET Core generates one only where the application calls `UseAntiforgery()`. In an application relying on its check of where a post comes from, by the Fetch Metadata a browser sends, the forms carry no token, so a page carrying the picker sets no cookie and can be kept for every reader, and `MapFormaThemes()` takes their posts from the application's own pages and refuses another site's. [The theme design](docs/accepted/theme-design.md#a-statically-rendered-pickers-posts) and the server half's README say so, and the picker's and the endpoint's tests hold them to it.

### 30. A theme picker at one press

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaThemePicker` drawn statically was a form of lists with an Apply button, so in a header's menu a reader chose and then applied. Its `ThemePickerLayout.Buttons` offers each theme and each scheme as a button that applies its choice as it's pressed, posted from a static page and switched in place on an interactive one, the choice in force pressed and checked.

### 29. A tag left open in sanitized markup

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `AllowlistHtmlSanitizer` copied a `<` that opened no complete tag as typed, so a rich text ending in a tag never closed, such as a `meta` refresh, reached the page whole and took the page's own markup after it as its end, keeping every attribute the policy refuses. It writes such a `<` as `&lt;` now, so the tag stays text.

### 28. A toast's action

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `IToastService.ShowAsync` took a message, a type and a duration, so a toast couldn't lead to what it announces, such as the request it says was sent. It takes a `ToastAction` now, a label with an address or a callback, drawn as a button within the toast's live region, and a toast with one stays until it's dismissed or its action is used.

### 27. The data view's Load More

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaDataViewMore`'s Load More was a ghost button, which read as text. Now it is a secondary button, drawn as one.

### 26. A line chart's axis on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** At a phone's width `FormaLineChart` drew its value axis's labels over the series they measure. Now both charts label their values in a gutter at the plot's inline start, as wide as the longest label, the marks and the time axis standing past it at every width.

### 25. The explorer on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaExplorer` was a box of `40rem` at most that scrolled inside the page. On a phone, a viewport under 40rem wide or under 40rem tall beneath a coarse pointer, it now has no height of its own, so its items are the page's own list, an infinite scroll appending each page as the page nears their end, its header staying at the top; a height the host gives it keeps it a box. The virtualizer follows what scrolls a list now, so a container that grows with its content leaves its list to the page.

### 24. Switches in a column

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaToggleSwitch` stood right after its label, so a column of switches was ragged. Now, under a coarse pointer, the switch stands at its row's end, its label at the start.

### 23. A text area's grip under touch

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaTextArea` kept `resize: vertical` under a coarse pointer, whose grip a finger can't drag. Now it draws no grip under a coarse pointer, a longer text scrolling within the area's rows.

### 22. The composer's toolbar on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** At a phone's width the composer's bars stood a row each, each scrolling with an overflow of its own. Now, under a coarse pointer, the bars stand in one row a finger swipes.

### 21. A picker's prompt under touch

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaFilePicker` and `FormaImagePicker` took one `Prompt`, "Drop files here or click to browse" unless a host gives another, so a phone was told to drop where nothing can be dropped. Now both take `TouchPrompt`, which a coarse pointer reads, speaking of choosing alone, the library's own or a host's.

### 20. One mark on a field that opens a list

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaSelect`, `FormaMultiSelect`, `FormaDateBox` and `FormaDateRangePicker` drew a `▾` character at the extra-small type size, where `FormaComboBox` draws the chevron icon in a button, so two fields side by side carried two marks. Now every field that opens a list draws the combo box's chevron icon.

### 19. Tabs on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaTabs` and `FormaLinkTabs` scrolled sideways behind arrows at every pointer, so at a phone's width a title was cut mid-word under an arrow. Now, under a coarse pointer, the freeze pane's arrow form they scroll in scrolls by a swipe, a title cut at an edge fading out, and the arrows stay with a fine pointer.

### 18. The data view on a phone

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** At a phone's width a grid keeps every column its priority holds, its check box and actions columns among them, so a cell is left a few letters wide and its text wraps a letter or two a line. Built as the maintainer set it out, as [the data view design](docs/accepted/data-view-design.md#at-a-narrow-width) holds it: at a narrow width a row is stacked into two lines, or three where its detail needs them, the item's picture at its start where it has one, its name on one line and its detail beneath, cut short rather than wrapped, and no other columns; in place of the actions column one menu of three dots offering Select and the host's commands, Edit and Delete among them, each enabled by what is selected and by the host's context, a disabled one saying why; a row's own actions from a swipe toward its inline start and from a command the keyboard and a screen reader reach; and selection on demand, from a long press or a command, a row's box appearing at its start and pushing its content toward its end, and a card's mark on its thumbnail.

### 17. A path per culture

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** The culture router gave a page one path in every culture. A host now declares [a page with a path in each culture](docs/accepted/culture-design.md#pages-with-a-path-in-each-culture), `/es/noticias` and `/en/news` one page, with a fallback where a culture lacks it, and the router's links, the alternate addresses, a switch, a web view following its application, the server's redirect and an interactive landing all read the declaration, a host's resolver still asked first.

### 16. A disabled control's reason

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** A disabled control left the tab order and the pointer's reach, so a reason attached to it was never met. [The tooltip design](docs/accepted/tooltip-design.md) adds `FormaTooltip`, and `IDisableable`, which the buttons, the inputs, the menus, the toolbars, the sortable list and the composer implement, each showing its `DisabledReason` as its tooltip; the data view's items show theirs through `ItemDisabledReason`, the explorer's catalog items among them, and a region, the frame, the chrome and the window, makes its content inert whole, its content's controls saying why.

### 15. A multi-select's search by every word, without accents

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaMultiSelect` matched the text typed by case alone. It finds an option by every word typed, ignoring case, accents and width, ranks the options as `FormaComboBox` does, and offers to add the text only where no option holds that name.

### 14. An image picker's types

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaImagePicker` set `Accept` to `image/*` whatever the host gave. It takes the image types the host names, and every image type where it names none.

### 13. A stepper's current marker apart from its marks

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaStepper` filled its current marker in the active color its completed steps' marks take, and no one shade fills the marker deep enough for its number and draws the marks light enough on a dark band. The current marker takes its fill from `--forma-stepper-current-marker-bg-color`, the active color where it's unset.

### 12. A stepper on a static page

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** A statically rendered stepper, measured by no renderer, cut each name short at a phone's width. The page's script measures it, so its steps not current show by their numbers.

### 11. A list as wide as its field

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** The combo box's, the select's and the multi-select's lists were as wide as their options, narrower than a wide field. Each is now at least as wide as its field.

### 10. The share menu's commands on a static page

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** Copy Link, Print and the device's share were drawn disabled on a page rendered statically. The page's script enables each the browser can run and runs it.

### 9. A role's color as text in a dark theme

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** A role's `-emphasis-color` was both the hover fill under white text and the role's color as text on the paper, which no one dark value serves. Each role now has an `-ink-color` for text, the emphasis in the light theme, which a dark theme sets apart.

### 8. Sharing from a static page

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaShareMenu`'s trigger was disabled on a page rendered statically. It opens the browser's own popover there, its networks, email and download links and the commands a script runs disabled.

### 7. A row removed under the focus

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** A command removing the row it was run from, as a row's menu deleting the row does, left the focus on the page's body. The data view hands it to the item after it, else the one before, else the first control of its empty state. A command that confirms first left it there too, the dialog handing it back to the row's trigger, which had gone with the row; a dialog or a popover whose opener went with an item now hands the focus to the same heir.

### 6. The explorer's toolbar in a bounded height

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** The header keeps its height in an explorer held short, but an open upload panel kept its full height and pushed the media out of the explorer. The media now give way first, and the panel then scrolls what it holds.

### 5. The canvas under a dark scale

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `--backdrop-canvas-bg-color` is a step toward ink on the gray scale, so a theme reversing the scale drew the canvas lighter than the backdrops laid on it. The theme contract, in the README and the token stylesheet, names the canvas among what a dark theme sets, since its scale holds no step below the paper, and the emphasis of each role it uses whose emphasis mixes toward black.

### 4. A badge's colors from a theme

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `StatusBadgeStyle` took its colors as `CssColor` values. It takes `CssColorValue`s, a literal color or a custom property a theme defines, rendered as `var(--name)`.

### 3. Tabs past their width

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaTabs` wrapped its tabs onto a second line once they ran out of width. Its strip keeps one line and scrolls behind an arrow at each end, and a freeze pane keeps the focused element in view as an arrow appearing narrows it.

### 2. A select option's mark

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** A `SelectOption` was a value and a label. It carries an optional `Icon`, drawn ahead of the label in the select's and the multi-select's lists, trigger and tags, and an `IconLabel` describing the option to assistive technology.

### 1. A read-only text area

*Answered · `1.0.0-preview.27` or earlier*

- **Asked by:** a host.
- **What the code does:** `FormaTextArea` had no `ReadOnly`, which the text box and the number, currency, date and time fields have. It takes one now, and every labeled field draws a read-only element with the read-only fill, its hook `--forma-input-readonly-bg-color`.

## Filed with other projects

The requests Forma filed with other projects, newest first: each under the number the project that answers it gave it,
with what Forma needed and the release that answers it. Each producer's record states the request in full.

### Dev-Workflows 37. `Measure-WorkTime` measures a piece of work from where it starts

*Open · planned for Dev-Workflows `1.0.0-rc.7`*

- **Needed:** a row of [the roadmap](docs/roadmap.md) that delegated agents built measuring their work.
  `Measure-WorkTime` counts a piece of work's first commit as 15 minutes, so an agent that works an hour and lands one
  commit measures 15 minutes, as the text field driver's row measures 0.3 h for an agent that ran about 1.3 h.
- **Asked:** a branch made within the hour before its first commit counts from the commit it was made from, a branch
  started from an older commit keeps today's rule, and branches worked side by side are summed branch by branch.
- **Meanwhile:** a row agents built gives its agents' run time beside its measured time, as
  [the decision](DECISIONS.md#a-row-agents-built-gives-their-run-time-beside-its-measured-time) records.
- **Producer's record:** [Dev-Workflows' request 37](https://github.com/AlonSoft-net/Dev-Workflows/blob/3268b89c93e72426ff434f9c61df4fd293b3a848/REQUESTS.md#37-measure-worktime-measures-a-piece-of-work-from-where-it-starts)

### Dev-Workflows 36. A stable package can pin another of its project's packages exactly

*Open · planned for Dev-Workflows `1.0.0-rc.7`*

- **Needed:** a package that depends on another of its project's packages at exactly its version, from the first
  stable release on, as `formaui-net.Framework.Browser.Testing` depends on `formaui-net.Framework.Browser.Interop`,
  whose internals it reads. In `1.0.0-rc.6`'s tooling, two parts refuse that:
  - the release check, `Test-ReleasePackage`, gives a stable NuGet dependency only as `$on` or `[$on, )`, so it reports
    the driver's `[1.0.0]`;
  - the decisions publish a package because a package it depends on is published only under a pre-release, so a
    stable release that changes Interop alone carries the driver forward pinning the earlier Interop, and a host
    restoring both fails with NU1107.
- **Asked:** the release check accepts a dependency the package declares exact, at any version, and a package that
  pins another exactly is published whenever that one is.
- **Blocks:** Forma's first stable release carrying the driver. Its pre-releases pin exactly already, which both parts
  accept.
- **Meanwhile:** the driver keeps its exact pin.
- **Producer's record:** [Dev-Workflows' request 36](https://github.com/AlonSoft-net/Dev-Workflows/blob/6b940d425bf1d166d0720ea818a1c20abcaf5cca/REQUESTS.md#36-a-stable-package-can-pin-another-of-its-projects-packages-exactly)

### Dev-Workflows 35. The documents action's metadata loads in a GitHub run

*Answered · Dev-Workflows `1.0.0-rc.6`*

- **Needed:** `actions/documents/action.yml` loading in a GitHub run. In `1.0.0-rc.5`, its description is a plain
  scalar holding a colon and a space, which YAML refuses, so the runner fails the documents job before its first step,
  as it did in [run 51784624433](https://github.com/FormaUI/Forma/actions/runs/51784624433). Every other job of that
  run passed.
- **Blocks:** every integration branch's landing, since one lands only on a passing run of `full.yml` on its tip, and
  with it the release of `1.0.0-rc.5`.
- **Answered:** Dev-Workflows `1.0.0-rc.6` writes the description as a folded block, and Forma takes it in a commit of
  its own.

### Dev-Workflows 34. A CI run caches what it downloads, keyed by what pins it

*Open · planned for Dev-Workflows `1.1.0`*

- **Needed:** a run caching what it downloads, keyed by what pins it, as the WebKit system packages a Linux browser job
  installs.
- **Producer's record:** [Dev-Workflows' request 34](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#34-a-ci-run-caches-what-it-downloads-keyed-by-what-pins-it)

### Dev-Workflows 33. A watchdog finds work that stopped progressing

*In progress · its time limit on every CI job answered in Dev-Workflows `1.0.0-rc.5`, and its watchdog planned for
`1.1.0`*

- **Needed:** a watchdog for the machine, which every five minutes or so checks that each CI run, heavy run,
  background command and agent in flight is progressing, and tells the owner and the maintainer where one stopped, and
  a time limit on every CI job as its backstop. Forma stops every job at 45 minutes and its canary at 90, as
  [the decision](DECISIONS.md#a-ci-job-stops-at-a-time-limit-and-a-watchdog-finds-a-stall) sets out.
- **Producer's record:** [Dev-Workflows' request 33](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#33-a-watchdog-finds-work-that-stopped-progressing)
- **Answered in:** its time limit, [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

### Dev-Workflows 31. A file a probe puts in place takes the current time, so an incremental build compiles it

*Answered · Dev-Workflows `1.0.0-rc.5`*

- **Producer's record:** [Dev-Workflows' request 31](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#31-a-file-a-probe-puts-in-place-takes-the-current-time-so-an-incremental-build-compiles-it)
- **Answered in:** [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

### Dev-Workflows 30. A visible run keeps the windows it opens within the screen's work area

*Answered · Dev-Workflows `1.0.0-rc.5`*

- **Producer's record:** [Dev-Workflows' request 30](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#30-a-visible-run-keeps-the-windows-it-opens-within-the-screens-work-area)
- **Answered in:** [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

### Dev-Workflows 24. A release candidate before a project's first stable release breaks wherever a better design calls for it

*Answered · Dev-Workflows `1.0.0-rc.4`*

- **Needed:** every pack validating each package against a baseline, the safeguard Dev-Workflows' packages document
  sets out, as [the decision](DECISIONS.md#every-pack-validates-each-package-against-a-baseline-or-declares-it-has-none)
  sets out.
- **Producer's record:** [Dev-Workflows' request 24](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#24-a-release-candidate-before-a-projects-first-stable-release-breaks-wherever-a-better-design-calls-for-it)
- **Answered in:** [Dev-Workflows `1.0.0-rc.4`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.4/CHANGELOG.md)

### Dev-Workflows 22. A release candidate takes compatible additions

*Answered · Dev-Workflows `1.0.0-rc.4`*

- **Producer's record:** [Dev-Workflows' request 22](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#22-a-release-candidate-takes-compatible-additions)
- **Answered in:** [Dev-Workflows `1.0.0-rc.4`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.4/CHANGELOG.md)

### Dev-Workflows 20. A follow-up goes to the agent that did the work

*Open · planned for Dev-Workflows `1.1.0`*

- **Producer's record:** [Dev-Workflows' request 20](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#20-a-follow-up-goes-to-the-agent-that-did-the-work)

### Dev-Workflows 19. A filtered check run builds once, and starts its hosts from that build

*Open · planned for Dev-Workflows `1.1.0`*

- **Producer's record:** [Dev-Workflows' request 19](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#19-a-filtered-check-run-builds-once-and-starts-its-hosts-from-that-build)

### Dev-Workflows 18. A build outside CI stamps nothing that changes with each commit

*Open · planned for Dev-Workflows `1.1.0`*

- **Producer's record:** [Dev-Workflows' request 18](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#18-a-build-outside-ci-stamps-nothing-that-changes-with-each-commit)

### Dev-Workflows 17. A batch of fixes is proven in two builds

*Open · planned for Dev-Workflows `1.1.0`*

- **Producer's record:** [Dev-Workflows' request 17](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#17-a-batch-of-fixes-is-proven-in-two-builds)

### Dev-Workflows 16. A release publishes only the packages that changed

*Answered · Dev-Workflows `1.0.0-rc.3`*

- **Needed:** each package taking the version of the release that last changed it, as
  [the decision](DECISIONS.md#formas-packages-take-the-version-of-the-release-that-last-changed-them) sets out.
- **Producer's record:** [Dev-Workflows' request 16](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#16-a-release-publishes-only-the-packages-that-changed)
- **Answered in:** [individual package versions](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.3/README.md#individual-package-versions),
  Dev-Workflows `1.0.0-rc.3`

### Dev-Workflows 14. A change set too wide for one machine lands through an integration branch

*Answered · Dev-Workflows `1.0.0-rc.5`*

- **Needed:** a wide change set landing through an integration branch whose integration run is its broad run, as
  [the decision](DECISIONS.md#a-wide-change-set-lands-through-an-integration-branch) sets out.
- **Producer's record:** [Dev-Workflows' request 14](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#14-a-change-set-too-wide-for-one-machine-lands-through-an-integration-branch)
- **Answered in:** [Dev-Workflows `1.0.0-rc.5`](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/CHANGELOG.md),
  which Forma takes in `1.0.0-rc.5`.

### Dev-Workflows 5. Each new .NET SDK patch reaches `dev` through an integration run

*Answered · Dev-Workflows `1.0.0-preview.14`*

- **Needed:** each new patch of the SDK band `global.json` names taken into `dev` through an integration run.
  `dev-workflows.json` at the root opts the repository in, and the taker's GitHub App bypasses "Pull requests" and
  "Pull requests into dev", the two rulesets that ask `dev` for a pull request.
- **Producer's record:** [Dev-Workflows' request 5](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-rc.5/REQUESTS.md#5-each-new-net-sdk-patch-reaches-dev-through-an-integration-run)
- **Answered in:** [the SDK taker](https://github.com/AlonSoft-net/Dev-Workflows/blob/v1.0.0-preview.17/README.md#the-sdk-taker),
  from Dev-Workflows `1.0.0-preview.14`

### Locali 4. A run checks each localization package it bundles, not the core alone

*Answered · Locali `1.0.0-rc.1`*

- **Needed:** Locali checking each localization package it bundles at its own version, since each of Forma's packages
  takes the version of the release that last changed it.
- **Producer's record:** [Locali's request 4](https://github.com/FormaUI/Locali/blob/v1.0.0-rc.1/docs/requests.md#4-a-run-checks-each-localization-package-it-bundles-not-the-core-alone)
- **Answered in:** Locali `1.0.0-rc.1`, which Forma takes.

## A host's integration review

Reviewing a host's integration against Forma's source turned up fifteen findings, listed here in the order they are taken, each with what the code does and its state.

| Finding | What the code does | State |
| --- | --- | --- |
| A tab submits its form | `FormaTabs` rendered its tab buttons without a type, so inside a form choosing a tab, by press, Enter or Space, submitted it. Every other button a component renders is typed, and every Enter a component consumes goes through the input router, which cancels the browser's default | Fixed |
| The explorer's asynchronous first load | `FormaExplorer` heard from its data view only after its first render, which on the Server and in a web view runs once the page has taken that render in, so a store answering within that round trip announced its answer to nobody and the explorer showed it loading until a refresh. It now hears from the data view as it captures it | Fixed |
| A menu runs its command before it closes | `FormaDropDownMenuItem` awaited its `OnClick` before it closed the menu, so a command opening a dialog kept the menu open while the dialog was up, and one removing its row left focus on a removed element. An item that doesn't keep the menu open now closes it, handing the focus back to its trigger, before its command runs; where the focus goes once a row is gone stays with the list or the host | Fixed |
| A field's description | No input carried instructions in its `aria-describedby`, and `FormaField`'s `FooterContent` served the password box alone. Every input now takes a `Description`, drawn beneath it and named after the host's own ids, its field, a checkbox's label or the composer's frame drawing it | Fixed |
| Focusing an input | No input had a focus operation, and the roots of `FormaDateTimePicker` and the composer are wrappers rather than what takes the focus. Every input now has a `FocusAsync`, which focuses the control it is worked in and answers whether it asked an element, answering false before the input is drawn, once it is disposed, under a static render and while it is disabled | Fixed |
| A paged data view's reserved height | `FormaDataView` held a full page's height whenever it paged and never let it go, a single page included, as its design's rule said. It now holds it only while another page is known to exist, by its count, its source's `HasMore` or a page before the one shown, and lets it go once the set fits one page; the design says so | Fixed |
| Upload refusals | `IFileStore.SaveAsync` refused only by throwing, and `CatalogConstraints` had no per-file ceiling. `SaveAsync` now answers with the resource it saved or a `FileRefusal`, its reason and the limit the file went past, which `FormaFileUploader` words for the reader and reports apart from a failure; `CatalogConstraints.MaxFileBytes` refuses a file in `FormaExplorer` as it is picked, and the store still keeps its own limits | Fixed |
| A link that looks like a button | `FormaButton` always rendered a `<button>`. Given an `Href`, it is now a link in the button's look, with `Target` and `Rel`; disabled or busy, it names no address and stays a link, and it neither submits nor reads a form | Fixed |
| Type-ahead in the select | `FormaSelect` and `FormaDropDownMenu` matched no typed label, and only `FormaDataTree` jumped, by one letter. All three now search with one `TypeAhead`, a prefix built within a pause, a space among it, and a repeated character cycling, in the culture in force, the select opening on the match and choosing nothing, and the menu reading each item's label as the page shows it | Fixed |
| Resetting the image picker | Neither `FormaFilePicker` nor `FormaImagePicker` could be cleared, and the file dialog couldn't choose the same file twice in a row. Each now has a `ClearAsync`, which lets go of the files, previews and refusals and empties the file input; nothing clears on its own, since a host's handling of the files doesn't show that each was taken | Fixed |
| The toast container's offsets | `FormaToastContainer` sat `--space-5` from the block-start and inline-end edges, with no hook of its own, and a toast could run past a narrow screen. It now reads `--forma-toast-container-inset-block-start` and `--forma-toast-container-inset-inline-end`, which the README shows, and keeps a toast between them | Fixed |
| The page title's actions | `FormaPageTitle`'s row didn't wrap and its heading couldn't shrink. Its actions now move beneath the heading, still at the end, where the two don't fit one line, and a long word breaks; `FormaDialog`'s title shrinks beside its close button too | Fixed |
| Localized routing | The culture router replaced the culture segment and kept the rest of the path. A host's `ICultureDestinationResolver` now names where a page leads in another culture, its own address there or a fallback, and every switch, link and web view following its application's culture goes there; publication stays the host's | Fixed |
| Localized references carried as data | No type carried a localization source, a key and arguments to resolve when displayed. `LocalizableText` now does, localized by `IStringLocaleFactory.Localize` in the cultures in force when it is shown, and the locale lint checks its keys as it checks a lookup's | Fixed |
| The composer's integration guidance | The composer's README said to sanitize on the server, but not how authoring and saving share one policy, that the selected plugins don't set the policy, or how a stored video placeholder is rendered. It now says each, with every attribute a placeholder carries, a sanitizer pass over what the composer kept changes nothing, and the icon set has a solid `Pause` beside `TriangleRight` | Fixed |
