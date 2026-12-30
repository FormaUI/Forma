# Forma.Framework.Culture.Router

Culture routing: the first segment of the URL path selects the page's culture pair, as in `/he/about`,
every page has one canonical address per route, and `CultureRouter` builds the link to any page in any
route. It suits a localized site whose addresses are shared, bookmarked and indexed per language. The
rules here hold in every runtime; a server host adds the request side from
[`formaui-net.Framework.Culture.Router.AspNetCore`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Framework/Forma.Framework.Culture.Router.AspNetCore/README.md).

## Install and register

```pwsh
dotnet add package formaui-net.Framework.Culture.Router --prerelease
dotnet add package formaui-net.Framework.Culture.Router.AspNetCore --prerelease
```

```csharp
using Forma.Blazor;
using Forma.Framework.Culture.Router;
using Forma.Framework.Culture.Router.AspNetCore;

builder.AddFormaServerIntegration();
builder.Services.AddFormaCultureRouting(new CultureRouterOptions
{
    Prefix = CulturePrefix.ExceptDefault,
    DefaultCulture = "en",
    Routes =
    [
        new() { Token = "en", UICulture = new("en") },
        new() { Token = "es", UICulture = new("es-419"), Aliases = ["es-419"] },
        new() { Token = "he", UICulture = new("he") },
        new() { Token = "he-de", Culture = new("de-DE"), UICulture = new("he"), HrefLang = "he" }
    ]
});

var app = builder.Build();

app.UseFormaCultureRouting();
app.UseRouting();

// ...

app.MapRazorComponents<App>()
    .AddFormaCultureAddresses();
```

`AddFormaCultureRouting` validates the options and registers `CultureRouter` as a singleton, the page's
culture addressing it gives, and the `CultureSwitcher` each user scope switches through, over the culture
services the product's registrar registers, so it goes before or after that registrar. Culture
addresses then decide the page's culture: the switch that
[`formaui-net.Blazor.Server`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Server/README.md)'s
`AddFormaServerIntegration()` registers navigates to the address of the pair it is asked for, and the page's
culture coordinator accepts each navigation's landing: an enhanced navigation's from the pair its
response was rendered in, and an interactive one's from the route its page was routed with. With these
options `/about` serves English, `/he/about` Hebrew, `/he-de/about` Hebrew text with German formats, and
`/es/about` Latin American Spanish.

| Option | What it is |
| --- | --- |
| `CultureRouterOptions.Routes` | Every route the application serves, in order. |
| `CultureRouterOptions.DefaultCulture` | The `Token` of the route serving a request that names none. |
| `CultureRouterOptions.Prefix` | `CulturePrefix.Always`, the default, puts a token on every route; `CulturePrefix.ExceptDefault` leaves the default route without one. |
| `CultureRouterOptions.Switch` | `CultureSwitchMode.FullLoad`, the default, loads another route's address as a new document; `CultureSwitchMode.InPlace` reaches it in the same document, as [switching in place](#switching-in-place) sets out. |
| `CultureRouterOptions.SwitchTimeout` | How long a switch in place waits for its navigation to land; 30 seconds by default. |
| `CultureRoute.Token` | The canonical first path segment selecting the route. |
| `CultureRoute.UICulture` | The culture choosing the strings and direction of a page the route selects. |
| `CultureRoute.Culture` | The culture formatting dates, numbers and collation there; the UI culture where none is named. |
| `CultureRoute.Aliases` | Further tokens that select the route and redirect to `Token`. |
| `CultureRoute.HrefLang` | The value written in `hreflang` annotations; `Token` by default. |

`CultureRouter` throws `ArgumentException` for options with no route, a `DefaultCulture` that is not a
route's `Token`, a token containing `/` or claimed by two routes, or an `HrefLang` that is not a language
with an optional script and region, such as `en`, `en-GB` or `zh-Hant-TW`. A token that is not a valid
`hreflang` value sets one, as the `he-de` route does above.

## The document's base

The document's `<base>` is in the page's route, `/he/` for a Hebrew page and `/app/he/` under the path
base `/app`, so interactive routing finds the pages of the document's route, and another route's
address, where it finds none, loads as a new document in that route. Under `CultureSwitchMode.InPlace`
it is the application's root, `/` or `/app/`.

`FormaPageHead`, from
[`formaui-net.Blazor.Server`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/src/Blazor/Forma.Blazor.Server/README.md),
writes that base where culture routing is registered, beside the address policy the page's coordinator
switches by, so `App.razor` gives it no `BaseHref`, which it refuses there:

```razor
<head>
    <FormaPageHead Title="My App" />
</head>
```

The application's root is the base without its culture segment, so a path base doesn't end in a segment
that is a route's token.

## Switching

A page or component switches through `ICultureSwitch`, as every Forma host does, or through
`CultureSwitcher.SwitchToAsync` with a route. Under culture routing a switch is a navigation to the
page the current one leads to in the route carrying the pair, its own address there unless
[the host names another](#addresses-of-their-own-in-each-culture): by default it loads the address as a new
document, which starts in the pair its address names; under `CultureSwitchMode.InPlace` it stays in the
document, completing once its navigation's landing was accepted, as canceled where the navigation was
canceled or replaced by another, and with `TimeoutException` where it didn't land within `SwitchTimeout`, as a
navigation a handler refused doesn't. A newer switch takes the place of one still waiting, a switch that reaches
the page after a newer one from the same runtime completes as canceled, and the page follows a navigation that lands
after its switch timed out. A pair no route carries throws `InvalidOperationException` before
anything changes.

| Member | What it does |
| --- | --- |
| `CurrentRoute` | The route carrying the culture state's pair, or the default route. |
| `GetUri(route)` | The current page's address in a route, query string included. |
| `GetUri(route, relativeAddress)` | An address relative to the application's root, such as `about?tab=2`, in a route. |
| `GetDestinationAsync(route)` | The `CultureDestination` the current page leads to in a route. |
| `GetDestinationUriAsync(route)` | The destination's address, query string included. |
| `SwitchToAsync(route)` | Switches to a route's pair, navigating to the page the current one leads to in it. |

```razor
@using Forma.Framework.Culture.Router
@inject CultureRouter Router
@inject CultureSwitcher Switcher

@foreach (var route in Router.Routes)
{
    <a href="@Switcher.GetUri(route)" aria-current="@(route == Switcher.CurrentRoute ? "true" : null)">@route.Token</a>
}
```

The current page's address is the one the browser shows. On a server registered through
`AddFormaServerIntegration()`, a page drawn for a request the server re-executed, a status code's page from
`UseStatusCodePagesWithReExecute` or a failure's from `UseExceptionHandler`, is at the address the reader asked
for, so the menu above on a page that wasn't found leads to that address in each route, never to the status
page's own.

## Switching in place

`CultureSwitchMode.InPlace` keeps the document and its circuits through a switch, so the user's work stays
where it was. Under an interactive router, interactive routing reaches every route's address, and the
culture state follows the page it routes to. Three things make it so:

- `Switch = CultureSwitchMode.InPlace` in the options, under which [the document's base](#the-documents-base)
  is the application's root, so every route's address lies within it.
- `CultureRouteScope` around the `Router`, inside the host's `Routes` component, so it renders in the
  router's own tree:

  ```razor
  @using Forma.Framework.Culture.Router

  <CultureRouteScope>
      <Router AppAssembly="typeof(Program).Assembly" NotFoundPage="typeof(Pages.NotFound)">
          <Found Context="routeData">
              <RouteView RouteData="routeData" DefaultLayout="typeof(Layout.MainLayout)" />
          </Found>
      </Router>
  </CultureRouteScope>
  ```

- Every page carrying its culture route beside its plain one, and deriving `CultureRoutePage`:

  ```razor
  @page "/about"
  @page "/{culture}/about"
  @inherits CultureRoutePage
  ```

`CultureRoutePage` supplies the `Culture` parameter and acts on it before the page's lifecycle runs:

- a segment that isn't a route's token renders the `Router`'s `NotFoundPage`, and a full request answers
  `404 Not Found` with it;
- an alias, a token in another case, the default route's token under `ExceptDefault`, or a plain address
  under `Always` is replaced by the canonical address, as another culture's path of a declared page is, where
  the page then renders at once, since its segment is the same;
- otherwise, where an interactive router renders the page within `CultureRouteScope`, the page reports its
  landing to the page's coordinator, which accepts the route's pair and writes the `forma-culture-route`
  cookie from the browser, since no request carries it, and the page's `OnInitialized` and
  `OnParametersSet` run once its culture state holds the pair, in the state and as the ambient culture.
  The layout and other components render again as each is notified; a notification that fails is
  logged at `Error` under `CultureCoordinatorRegistration`, and a landing the coordinator couldn't take
  under `CultureSwitcher`, the page rendering in the culture state as it stands.

Where the router moves a page it keeps to another culture's path of it, as the page's own link there does,
`CultureRouteScope` replaces that address too, since the router hands the page no parameters to act on.

A page that is an island of its own never receives `CultureRouteScope`, and its circuit follows the
address an enhanced navigation lands at instead, as it does without `InPlace`. Nothing reports a missing
`CultureRouteScope`, since an island's absence of it is expected: without it no page follows its route,
and a navigation within one route looks the same either way, so check a switch.

A page that doesn't derive `CultureRoutePage` follows nothing. One that carries only its plain route has
no page at another route's address: Blazor's router loads the address as a new document for a link, which
starts in the pair its address names, and renders its not-found page for `NavigateTo`.

### Where the pages are islands

A host whose pages each carry their own interactive render mode, under a static router, needs only
`Switch = CultureSwitchMode.InPlace`, under which [the document's base](#the-documents-base) is the
application's root. A switch or a link to another route's address is then an enhanced navigation: the
server renders the page in that route, each island the page already holds keeps its state, and every
circuit's culture state follows the pair the navigation landed at. The pages keep their plain routes.

An island keeps the markup it rendered before the switch until it renders again, so a component of the
host's own that shows text in the culture follows as Forma's components do. It renders again on each
change of `ICultureState`, and reads its strings through a locale bound to the state, which
`Forma.Framework.Localization` creates, so a render that work begun before the switch asks for is in the
new culture too:

```razor
@implements IDisposable
@inject ICultureState CultureState
@inject IStringLocaleFactory LocaleFactory

<p>@(_isSaved ? L["Saved."] : L["Not saved yet."])</p>

@code {
    private IStringLocale? _locale;
    private bool _isSaved;

    private IStringLocale L
        => _locale ??= LocaleFactory.Create(GetType(), CultureState);

    protected override void OnInitialized()
        => CultureState.Subscribe(RenderAgainAsync);

    public void Dispose()
        => CultureState.Unsubscribe(RenderAgainAsync);

    private Task RenderAgainAsync()
        => InvokeAsync(StateHasChanged);
}
```

Text that presents the component's current state, as `_isSaved` does here, is looked up as the component
renders, and a label it builds once, such as an option it offers, it builds again before it renders
again, keeping the reader's choices among them. Text an event produced, an announcement or a validation
message, keeps the language it was produced in until the next such event.

## Building links

A link in markup takes its address from `CultureSwitcher.GetUri`, which knows the application's root under
any path base and document base. `CultureRouter` builds the paths beneath it, reading a path unescaped, as
a request does, and a relative URL escaped, as a link writes it:

| Member | What it does |
| --- | --- |
| `Routes` | Every route, in registration order. |
| `DefaultRoute` | The route serving a request that names none. |
| `FindRoute(culture, uiCulture)` | The route carrying a pair, or `null`. |
| `FindRoute(token)` | The route a token or alias selects, in any case, or `null`. |
| `GetPath(route, path)` | A path in a route, replacing any culture segment it carries, a declared page's path in the route's culture. |
| `GetUrl(route, relativeUrl)` | A URL relative to the application's root in a route, from that root, query string included, a declared page's path in the route's culture. |
| `GetDestination(route, relativeUrl)` | Where a page leads in a route, a declared page's path there or its fallback, and whether it is one. |
| `GetAlternates(relativeUrl)` | A page's address in each route that has it, leaving out a route a declared page leads to its fallback in. |
| `Match(path)` | The `CultureMatch` of a path: its `Route`, its `Path` without the culture segment, its `CanonicalPath` and whether it `IsCanonical`. |
| `HasConsecutiveCultures(path)` | Whether a path names cultures in two consecutive segments. |

```razor
@using Forma.Framework.Culture.Router
@inject CultureRouter Router
@inject CultureSwitcher Switcher
@inject NavigationManager Navigation

<a href="@Switcher.GetUri(Switcher.CurrentRoute, "about")">About</a>

@foreach (var alternate in Router.GetAlternates(Navigation.ToBaseRelativePath(Navigation.Uri)))
{
    <link rel="alternate" hreflang="@alternate.Route.HrefLang" href="@Switcher.GetUri(alternate.Route, alternate.Address)" />
}
```

`GetUri` over the current route keeps a link in the reader's route, and over another route links the
same page there, in the route's own path where it's a page with a path in each culture.

## Pages with a path in each culture

A page whose path differs by culture, `/en/news` and `/es/noticias`, is declared beside the routes, with its path in
each culture that has it and the address a reader is led to in a culture without it, the culture's home page where it
names none:

```csharp
builder.Services.AddFormaCultureRouting(new CultureRouterOptions
{
    DefaultCulture = "en",
    Routes = [new() { Token = "en", UICulture = new("en") }, new() { Token = "es", UICulture = new("es") }, new() { Token = "fr", UICulture = new("fr") }],
    Pages =
    [
        new CulturePage { Name = "news", Paths = new Dictionary<string, string> { ["en"] = "news", ["es"] = "noticias" }, Fallback = "about" },
    ],
});
```

An address after its culture segment that opens with a declared path is that page's, compared without regard to case,
the longest path where two match, and what follows the path is kept: `/en/news/the-final?page=2` is
`/es/noticias/the-final?page=2` in Spanish, and `/fr/about` in French, which lacks the page. Every reader of an address
takes the page's path:

- a link, from `GetUri`, `GetPath`, `GetUrl` and `ICultureAddressing.GetAddress`;
- the alternate addresses, from `GetAlternates`, which leaves French out;
- a switch by address, and a web view following its application's culture, whose coordinator builds the destination
  from the pages the page publishes;
- `GetDestinationAsync`, whose `IsFallback` says French leads elsewhere.

A request at another culture's path, `/es/news`, is redirected to `/es/noticias`, and one at a path its culture lacks,
`/fr/news`, to `/fr/about`. The page declares each path as a route, `@page "/news"` and `@page "/noticias"`, and under
culture-bearing interactive routes `@page "/{culture}/news"` and `@page "/{culture}/noticias"` too. A path opens with
no culture's token, and two pages never declare the same one, which the router refuses as it's made; one page keeps a
path in several cultures where they share it. A host's `ICultureDestinationResolver`, where it registers one, is asked
first, and the declared page decides where it names nothing.

## Addresses of their own in each culture

A page may have an address of its own in each culture, `/news/the-final` in English and
`/he/hadashot/hagmar` in Hebrew, and a page one culture has may be missing from another. The host says
where each page leads through an `ICultureDestinationResolver`, which hands it the route the page is
shown in, the route the reader is going to, and the page's address relative to the application's root,
without its culture segment and with its query. It answers `CultureDestination.Localized(address)` with
the page's address in the other culture, `CultureDestination.Fallback(address)` with the address it sends
the reader to in its place, such as the section's index, or `null` for the same address in that culture.
Whether a page exists in another culture, or is published, is the host's to decide; the router knows only addresses.

```csharp
using Forma.Framework.Culture.Router;

public sealed class StoryDestinations(IStoryCatalog stories) : ICultureDestinationResolver
{
    public async ValueTask<CultureDestination?> ResolveAsync(CultureRoute from, CultureRoute to, string relativeAddress, CancellationToken cancellationToken)
    {
        if (await stories.FindAsync(from.UICulture, relativeAddress, cancellationToken) is not { } story)
        {
            return null;
        }

        return await stories.FindLocalizedAsync(story, to.UICulture, cancellationToken) is { } localized
            ? CultureDestination.Localized(localized.Address)
            : CultureDestination.Fallback(stories.GetSectionAddress(story.Section, to.UICulture));
    }
}
```

```csharp
builder.Services.AddFormaCultureRouting(options);
builder.Services.AddScoped<ICultureDestinationResolver, StoryDestinations>();
```

Every switch by address goes where the resolver says, through `CultureSwitcher.SwitchToAsync`, through
`ICultureSwitch` and as a web view follows its application's culture, and a link takes its address from
`GetDestinationUriAsync`, which a static render reaches too. `IsFallback` tells a language menu which
routes lead elsewhere than the page:

```razor
@using Forma.Framework.Culture.Router
@inject CultureRouter Router
@inject CultureSwitcher Switcher

@foreach (var (route, destination) in _destinations)
{
    <a href="@Switcher.GetUri(route, destination.RelativeAddress)" title="@(destination.IsFallback ? "Not localized yet" : null)">@route.Token</a>
}

@code {
    private List<(CultureRoute Route, CultureDestination Destination)> _destinations = [];

    protected override async Task OnInitializedAsync()
    {
        foreach (var route in Router.Routes)
        {
            _destinations.Add((route, await Switcher.GetDestinationAsync(route)));
        }
    }
}
```

The pages declare each of their addresses, `@page "/news/{slug}"` and `@page "/hadashot/{slug}"`, and under
culture-bearing interactive routes `@page "/{culture}/news/{slug}"` and `@page "/{culture}/hadashot/{slug}"`
too. Register the resolver in every runtime that switches: a WebAssembly runtime's culture belongs to the
application, so it reaches the resolver from the application's services, where it is a singleton. A
resolver that throws is logged, and the switch goes to the page's own address in the other culture.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
