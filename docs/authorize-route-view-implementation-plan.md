# Forma Authorize Route View Implementation Plan

This plan carries out [the authorize route view design](authorize-route-view-design.md) for `1.1.0`. A step starts only
once the maintainer lifts the hold on new components, as
[the decision record](decisions.md#no-new-component-starts-for-now) sets out.

## Steps

1. **The assembly.** `Forma.Blazor.Authorization`, its package `formaui-net.Blazor.Authorization`, its README, its bUnit
   test project, and its place in the solution and the repository document.
2. **The component.** `FormaAuthorizeRouteView` with its six parameters, its admission as the design's table sets out,
   its self-contained attempts, the authentication generation keying the layout's subtree, one `LayoutView` for every
   state, and the focus through `FocusOnNavigate`; its default texts in each language pack.
3. **The comparative tests.** Every check of the design's verification table, admission held to `AuthorizeRouteView`
   case by case.
4. **The browser check and the Showcase.** The check page with a layout counting its instances behind a gated policy,
   in every render mode, and the Showcase page beside it.
5. **The documents.** The catalog entry, the changelog item for `1.1.0`, and request 56 in the features status, answered.

## Open

- The hold on new components, which the maintainer lifts.
