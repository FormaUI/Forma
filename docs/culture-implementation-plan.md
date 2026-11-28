# Forma Culture Implementation Plan

The steps that carry out [pages with a path in each culture](culture-design.md#pages-with-a-path-in-each-culture),
the part of [the culture design](culture-design.md) still to build, in order, each landing with its tests and its gate.
The router comes first, since every other reader of an address reads it; the server, the browser and the interactive
landing each follow it, and the hosts last.

Each step changes the READMEs, the features status and the changelog its change reaches in the commits that make it,
and adds each term it introduces to [the vocabulary](repository-vocabulary.md) as its type lands.

1. **The router reads and builds a page's address in each culture.** ✅ `CulturePage` and `CultureRouterOptions.Pages`,
   checked as the router is made:
   - `GetPath`, `GetUrl` and `Match` read and build a declared page's address in each culture, a fallback where a
     culture lacks it;
   - `GetDestination` names the destination and whether it's a fallback, and `GetAlternates` lists the page in each
     culture that has it;
   - a destination a host's resolver leaves unnamed is the declared page's.
   - Gate: the router's unit tests, and the switcher's.
   - Landed: one mapping in the router, which `GetPath`, `GetUrl`, `Match`, `GetDestination` and `GetAlternates` all
     read. `CultureMatch.IsFallback` tells a canonical path that is a fallback, which stands for the whole address, so
     a fallback leaves the address's query behind wherever it's built.
2. **The server redirects an address to its canonical path.** ✅ The routing middleware redirects a document request
   for another culture's path to the page's path in its own culture, or to its fallback.
   - Gate: the middleware's tests.
   - Landed: the middleware's redirect of a non-canonical document, which the router's canonical match reaches; a
     redirect to a fallback leaves the query behind.
3. **The page's coordinator builds the destinations the server builds.** ✅ The mapping the page publishes carries the
   declared pages, and the coordinator script builds a switch's destination and a web view's from them.
   - Gate: the shared cases the router writes and the script reads, and the coordinator's script tests.
   - Landed: `CultureRouteMap.Pages`, published as `data-pages` where the router declares any, and the script's
     destination taking a declared page's path by the router's rule, held to the router's own destinations by the
     shared cases, each declared page's path among them, escaped and in another case.
4. **An interactive landing replaces another culture's path.** ✅ A culture route page routed in place to another
   culture's path replaces its address with the canonical one before its lifecycle, as it replaces an alias.
   - Gate: the switcher's and the culture route page's tests.
   - Landed: the switcher matches the whole path the page was routed at, its culture segment and the rest, so another
     culture's path of a declared page is replaced as an alias is, and a page's address in a culture that lacks it by
     the page's fallback, which leaves the rest of the address and the query behind.
5. **The hosts declare their pages.** The check hosts and the Showcase declare their pages with a path in each
   culture, and the Showcase writes its alternate addresses from `GetAlternates`.
   - Gate: the culture's browser checks of a link, a switch and a request at another culture's path, interactive and
     islands, and a web view following its application, in Chromium and WebKit.
