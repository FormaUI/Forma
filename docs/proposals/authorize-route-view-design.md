# Forma Authorize Route View Design

## Scope

`FormaAuthorizeRouteView`, the route view a host's `Router` draws in place of Blazor's `AuthorizeRouteView`, which keeps
the page on screen, and its layout, while the next page is authorized.

## Purpose

Blazor's `AuthorizeRouteView` draws its authorizing state, and a refusal, in its `DefaultLayout`. Where a page names
another layout, as an application's frame does, a move between two pages of that layout takes the frame away while the
next page's policy is checked, draws the default layout, then builds the frame again. The frame's state is lost, and
the move reads as a reload. Every host whose layout holds state meets this once a page's policy waits, as one reading a
database does.

`FormaAuthorizeRouteView` takes `AuthorizeRouteView`'s parameters and its authorization unchanged, and changes only what
stands on screen while a page is checked and where a refusal is drawn.

## The central invariant

`FormaAuthorizeRouteView` preserves the displayed page and its layout while a subsequent navigation is authorized within
the same authentication context. It follows Blazor's authorization semantics, and commits a destination only when its
authorization completes and both the request and the authentication context are still current. A change to the
authentication context invalidates previously authorized content at once, and keeps user-specific component state from
carrying across identities.

## Where it lives

- **The assembly is `Forma.Blazor.Authorization`,** its namespace `Forma.Blazor.Components.Authorization`. It's the only
  Forma assembly that references `Microsoft.AspNetCore.Components.Authorization`, so a host that authorizes nothing
  inherits no authorization reference.
- **It has no registrar.** It resolves `IAuthorizationPolicyProvider` and `IAuthorizationService` from the host's own
  `AddAuthorizationCore()`, as Forma's rule on services another registrar supplies sets out.
- **It refuses to be drawn inside a cached view,** through `[CacheBehavior(CacheBehavior.Throw)]`, since a cached view
  would show one person's admission to every other.

## Its parameters

| Parameter | What it is |
| --- | --- |
| `RouteData` | The page the router found, required |
| `DefaultLayout` | The layout of a page that names none |
| `NotAuthorized` | What a refused page draws, given the authentication state, in the layout the refused page names; Forma's own localized text where the host gives none |
| `Authorizing` | What's drawn in the destination's layout while nothing admitted can be shown: before the first page is admitted, and after a change of the authentication context; Forma's own localized text where the host gives none |
| `Resource` | The resource the page's policy is checked against, passed to the authorization service as `AuthorizeRouteView` passes it |
| `FocusSelector` | The element the focus moves to once a destination is committed |

Every name but `FocusSelector` is `AuthorizeRouteView`'s own. `FocusSelector` takes the place of a `<FocusOnNavigate>`
beside the router, which moves the focus as the address changes, before the destination is committed.

## Admission

A page is admitted exactly as `AuthorizeRouteView` admits it, so the two answer alike for every page and policy:

| The page | Admission |
| --- | --- |
| Marked `[AllowAnonymous]` | Admitted |
| Marked `[Authorize]` | The default policy |
| Marked `[Authorize(Policy = "…")]` | The named policy |
| Carrying `IAuthorizationRequirementData` | Its requirements, combined with any policy |
| Without authorization attributes, no fallback policy configured | Admitted |
| Without authorization attributes, a fallback policy configured | The fallback policy |
| Naming an authentication scheme | `NotSupportedException`, since a page the router draws has a principal already |

The page's attributes, its `RouteAttribute` among them, are combined through `AuthorizationPolicy.CombineAsync`, which
resolves the fallback policy where no attribute contributes one, and the combined policy is checked through
`IAuthorizationService` against `Resource`.

**The authentication state cascades as `AuthorizeRouteView` cascades it:** the route view uses a cascading
authentication state where one is given, and supplies a `CascadingAuthenticationState` of its own where none is.

## The displayed page and the requested route

The route view tells two routes apart:

- **The requested route** is the one whose authorization is under way.
- **The displayed route** is the one whose authorization completed and whose content stands on screen.

The displayed page keeps the route values it was committed with until a destination is committed, and the route view
gives it nothing new meanwhile: it holds its own renders until what it shows changes, so neither the page nor its layout
receives new parameters from it while a destination is checked.

A component instance it keeps still sees what Blazor gives every component. `NavigationManager` holds the new address
as the move starts, `[SupplyParameterFromQuery]` updates the kept page with the new query directly, and other cascading
values reach it as they change. The route view can't freeze those. So the contract is:

- Forma follows Blazor's page-level authorization semantics.
- The displayed page keeps its committed route values until the destination is committed.
- The requested route is authorized with the inputs belonging to that request.
- `NavigationManager`, query parameters and other cascading values stay governed by Blazor.
- Pages and services authorize access to their protected resources and operations themselves, independently of route
  admission. The same page type and person don't always give the same result, since an authorization handler can
  depend on external services and application state.

## Authorization attempts

Each move starts one authorization attempt.

- **An attempt is self-contained.** It captures, before its first asynchronous suspension, the `RouteData`, the
  `Resource`, the authentication state task, its own request generation and the authentication generation. An earlier
  attempt never evaluates a newer request's `Resource`, and never commits against another authentication context.
- **An attempt commits only while it's current.** Its result is committed only where its request is still the latest,
  the authentication context is the one it captured, and the route view hasn't been disposed.
- **A failure belongs to its attempt.** An exception from the current attempt is handed to the renderer, as a host's
  failure is. An exception from an attempt that can no longer commit, superseded, overtaken by a change of the
  authentication context, or ended after disposal, is logged once at `Warning` under the route view, and changes
  nothing on screen.

## Authentication changes

The authentication context is the person the cascaded authentication state carries. A new authentication state
carrying another person, such as a sign-out, an expiry, another person signing in or a change of claims, invalidates
it.

- **The same person again keeps the context.** A new state that has already completed, carrying the person the
  current state carried, stays in the current context. The displayed destination is checked again under it, and the
  page and its layout keep their instances and their state. A circuit that reconnects after a short drop sets its user
  again this way, where the host's authentication gives the reconnection the same claims in the same order.
- **A person is what the state carried as it completed.** The route view reads it as the state completes:
  - each identity, in order;
  - its authentication type, and whether it is authenticated;
  - its name and role claim types;
  - its claims in order, each by type, value, value type, issuer and original issuer;
  - its actor, read the same way.

  What was read stays as it was read, so the same principal given a role in place and reported again carries another
  person.
- **A state still pending is a new context.** Its person can't be told until it completes, so it invalidates the
  context as another person does.
- **What was admitted is withdrawn at once.** The displayed page leaves, and the destination's layout stands with
  `Authorizing` until the new state is authorized.
- **No component instance carries across identities.** An authentication generation, stable through ordinary
  navigation and advanced by each new authentication context, keys the layout's subtree, so a page and a layout built
  for one identity are never handed to the next, even where the new person is admitted at once to the same page, in
  the same layout, at the same route values.
- **State outside the subtree is the host's.** Scoped services, application caches and anything else a host keeps
  outside the route view's subtree hold their own user-specific state, which the host clears.
- **A revocation nothing reports goes unnoticed.** The route view reacts to a new authentication state alone. A
  permission revoked without the authentication state provider signaling it stands until the next check, as it does
  under Blazor.

## Layouts

- **The layout instance survives ordinary navigation.** Within one authentication context, a move between two pages of
  one layout keeps the layout's instance, and a move to another layout replaces it once the destination is committed.
  The guarantee is about instance preservation: a layout still renders again where its parameters change.
- **One layout view draws every state.** The route view draws a single `LayoutView` whose content is `Authorizing`, the
  admitted page or the refusal, so no branch between the states removes and rebuilds the layout.
- **A refusal is drawn in the layout the refused page names.**
- **A layout can be built for a person it then refuses.** The destination's layout stands while its page is checked, and
  holds a refusal, so a layout shows only what the person's own permissions open, and guards its privileged content and
  operations itself. The route view takes no parameter for this.

## Focus

The route view draws Blazor's `FocusOnNavigate`, given the committed `RouteData` and `FocusSelector`, so the focus moves
under Blazor's own rules for page types, interactivity and static rendering:

- no focus moves while a destination is checked;
- an attempt that can no longer commit moves no focus;
- the focus moves once a committed destination is rendered, a refusal included, so `FocusSelector` names an element the
  refusal draws too;
- a move that changes only a page's parameters, its page type unchanged, moves no focus.

## Render modes

- **The instance guarantee holds within one interactive renderer.** A move between pages under Interactive Server,
  WebAssembly or Auto keeps the layout as this design sets out.
- **A static render waits for the check** before it writes the page, so its output holds the committed destination.
  Under streaming rendering, `Authorizing` can stream before the destination does.
- **Middleware can refuse first.** Where the host's endpoint authorization refuses the request, the route view is never
  drawn.

## What a host changes

`<AuthorizeRouteView …>` becomes `<FormaAuthorizeRouteView …>`, with the same parameters. A `<FocusOnNavigate
Selector="…">` beside it becomes its `FocusSelector`. The host references `formaui-net.Blazor.Authorization`.

## Verification

Comparative tests hold `FormaAuthorizeRouteView` to `AuthorizeRouteView`: for each case of admission, both are drawn
with the same pages, policies and principal, and admit or refuse alike.

| Check | Priority |
| --- | --- |
| Admission alike to `AuthorizeRouteView` for each row of the admission table | Critical |
| A configured fallback policy | Critical |
| A custom `IAuthorizationRequirementData` | Critical |
| The authentication state changing while a destination is checked | Critical |
| Another person admitted after a change of the authentication context, synchronously and asynchronously, holding no instance built for the first | Critical |
| The same person in a new completed state, a principal built anew from the same identities, keeping the page's and the layout's instances, its destination checked again, a refusal and a move checked meanwhile committed in the kept layout; the same person in a pending state, and each respect a person is read by changed alone, in place among them, building them anew | Critical |
| The same page type with a different protected resource | Critical |
| Route A's check suspended, route B arriving with another `Resource`, route A resuming: the resource each attempt evaluated, and the destination committed | Critical |
| Three overlapping checks completing out of order | High |
| A superseded attempt throwing, logged and changing nothing; the current attempt throwing, handed to the renderer | High |
| The route view disposed while a check is under way | High |
| Nested layouts keeping their shared ancestors | High |
| A query parameter changing while a destination is checked | High |
| An existing and an implicit authentication cascade | High |
| A move following a refusal | High |
| The layout receiving nothing while a destination is checked | High |
| Streaming rendering | Medium |
| The default `Authorizing` and `NotAuthorized` texts in each language pack | Medium |

A browser check in every render mode draws a check page whose layout counts its own instances and whose policy waits on
a gate. Its layout's count stays at one across moves between two of its pages, the focus lands once the destination is
shown, and a static render writes the committed page. The Showcase shows two pages behind a slow policy, with the
layout's instance count visible.
