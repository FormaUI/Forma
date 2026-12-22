# Forma Authorize Route View Implementation Plan

This plan carries out [the authorize route view design](authorize-route-view-design.md) for `1.0.0-rc.3`, on the branch
`feature/authorize-route-view`, which lands on `dev` through an integration run, as
[the decision record](decisions.md#formas-release-candidates-add-compatibly) sets out.

## Steps

1. ✅ **The assembly.** `Forma.Blazor.Authorization`, its package `formaui-net.Blazor.Authorization`, its README, its bUnit
   test project, and its place in the solution and the repository document.
2. ✅ **The component.** `FormaAuthorizeRouteView` with its six parameters, its admission as the design's table sets out,
   its self-contained attempts, the authentication generation keying the layout's subtree, one `LayoutView` for every
   state, and the focus through `FocusOnNavigate`; its default texts in each language pack.
3. ✅ **The comparative tests.** Every check of the design's verification table, admission held to `AuthorizeRouteView`
   case by case, all but streaming rendering, which stays [open](#open).
4. ✅ **The browser check and the Showcase.** The check page with a layout counting its instances behind a gated policy,
   in every render mode, and the Showcase page beside it.
5. ✅ **The documents.** The catalog entry, the changelog item for `1.0.0-rc.3`, and request 56 in the features status, answered.

## Open

- **The streaming rendering check,** the verification table's medium row. A static render that streams writes
  `Authorizing` first and the destination once its check completes, which a check can show only by holding the
  policy across two requests, the page's and one that opens its gate. The proposal is a gate the components host keeps
  for a token the page's address names, opened by a request of the check's, with the check reading the response as
  it streams.
- **The review,** after which the catalog takes the component's entry and the roadmap gives it up.
