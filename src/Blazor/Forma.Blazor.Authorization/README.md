# Forma.Blazor.Authorization

`FormaAuthorizeRouteView`, the route view of the **Forma** component library that keeps the displayed page and its
layout on screen while the next page is authorized. It takes the place of Blazor's `AuthorizeRouteView`, with the same
parameters, and admits every page exactly as `AuthorizeRouteView` does. A move between two pages of one layout keeps
the layout's instance and its state, so it no longer reads as a reload while a page's policy is checked.

**.NET 11 · Blazor components.**

## Install

```pwsh
dotnet add package formaui-net.Blazor.Authorization --prerelease
```

The package depends on `formaui-net.Blazor`, and its component is in the `Forma.Blazor.Components.Authorization`
namespace. It needs no services of its own: it reads the policies and the authorization service of the host's own
`AddAuthorizationCore()`, beside Forma's services as the library's README sets out.

## The route view

`<AuthorizeRouteView …>` becomes `<FormaAuthorizeRouteView …>`, and a `<FocusOnNavigate Selector="…">` beside it
becomes its `FocusSelector`:

```razor
@using Forma.Blazor.Components.Authorization

<Router AppAssembly="typeof(Program).Assembly">
    <Found Context="routeData">
        <FormaAuthorizeRouteView RouteData="routeData"
                                 DefaultLayout="typeof(MainLayout)"
                                 FocusSelector="h1">
            <NotAuthorized>
                <h1>Sign in to see this page</h1>
            </NotAuthorized>
        </FormaAuthorizeRouteView>
    </Found>
</Router>
```

| Parameter | What it is |
| --- | --- |
| `RouteData` | The page the router found, required |
| `DefaultLayout` | The layout of a page that names none |
| `NotAuthorized` | What a refused page draws, given the authentication state, in the layout the refused page names; "Not authorized" where it is null |
| `Authorizing` | What the destination's layout draws while nothing admitted can be shown, before the first page is admitted and after a new state carrying another person or still pending; "Authorizing…" where it is null |
| `Resource` | The resource the page's policy is checked against |
| `FocusSelector` | The selector of the element the focus moves to once a destination is shown, a refusal included |

The default texts are localized in each of Forma's language packs.

## Admission

A page is admitted as `AuthorizeRouteView` admits it. A page marked `[AllowAnonymous]` is admitted. Every other
page's attributes, `[Authorize]` with its policy, roles or default policy, and any `IAuthorizationRequirementData`,
are combined into one policy and checked against `Resource`. A page without authorization attributes is checked
against the fallback policy where the host configures one, and admitted where it doesn't. A page that names an
authentication scheme throws a `NotSupportedException`, since a page the router draws has a person already.

The route view uses the authentication state that cascades to it, and supplies a `CascadingAuthenticationState` of
its own where none does, as `AuthorizeRouteView` does.

## While the next page is checked

The displayed page keeps its route values, and its layout keeps its instance, until the next page's check completes.
Only then is the next page, or its refusal, drawn, in the layout it names. A check overtaken by a later move changes
nothing, and its failure is logged at `Warning` under the route view. The current check's failure reaches the renderer,
as a page's own failure does.

The kept page still sees what Blazor gives every component: `NavigationManager` holds the new address as the move
starts, `[SupplyParameterFromQuery]` gives it the new query, and other cascading values reach it as they change.

Route admission decides which page is drawn. A page and the services it calls still authorize the resources and the
operations they protect themselves.

## When the person changes

A new authentication state carrying another person, such as a sign-out, an expiry, another person signing in or a
change of claims, withdraws the page at once. The destination's layout stands with `Authorizing` until the new state
is authorized, and the layout and the page are built anew, so no component instance built for one person is handed to
the next, even where the next is admitted to the same page at once. A state still pending withdraws the page the same
way, since its person can't be told until it completes. A permission revoked without the authentication state
provider reporting a new state stands until the next check, as it does under Blazor.

A new state that has already completed with the same person keeps the page and its layout, their instances and their
state, while the page is checked again. The same person is a principal whose identities, in order, have the same
authentication type, whether each is authenticated, the same name and role claim types, the same claims in the same
order and the same actor, as they stood when the earlier state completed. On the Server, a circuit that reconnects
after a short drop sets its user again, so what the reader typed stays where the host's authentication gives the
reconnection the same claims in the same order. A claim that differs, as a token's expiry renewed between the two
connections does, builds the layout and the page anew.

A scoped service, an application cache or anything else held outside the route view keeps its own user-specific
state, which the host clears.

A layout can stand around a page its person is refused, so a layout shows only what its person's own permissions
open, and guards its privileged content and operations itself.

## Render modes

A move keeps the layout's instance under Interactive Server, WebAssembly and Auto. A static render waits for the
check, so it writes the page committed. Under streaming rendering, `Authorizing` can stream before the page does.
The route view refuses to be drawn inside a cached view, which would show one person's admission to every other.

The [authorize route view design](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/docs/proposals/authorize-route-view-design.md)
describes the route view in full.

## License

Apache License 2.0, under the repository's [`LICENSE`](https://github.com/FormaUI/Forma/blob/v1.0.0-rc.10/LICENSE).
