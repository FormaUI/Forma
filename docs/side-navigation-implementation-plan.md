# Forma Side Navigation Implementation Plan

The steps that build [the side navigation design](side-navigation-design.md), each a commit that passes its checks.

1. ✅ **The current page's rule, shared.** The rule `FormaLinkTabs` keeps for which tab is current moves into one
   internal type, which the link tabs then use, their checks unchanged.
2. ✅ **The records.** `SideNavigationGroup` and `SideNavigationLink`, beside the component, each checking what a host
   gives it.
3. ✅ **The component.** `FormaSideNavigation`'s markup, code and stylesheet: the section's layout, the groups, the
   current link, the counts and the fold. It draws only the text its host gives it, so the navigation category's
   locale files are unchanged.
4. ✅ **Its tests and Showcase page.** bUnit tests of what it draws, and a Showcase page drawing every state it can enter:
   groups with and without titles, a current link by exact address and by prefix, none current, counts, icons, and the
   fold, statically and interactively.
5. ✅ **Its browser checks.** The four gates of `forma-checking-components`, in every render mode, in Chromium and WebKit:
   the fold by the component's width, the disclosure opening and closing without script, the links reached by the
   keyboard at both widths, the disclosure closing as an interactive page navigates, and the current link's look in
   forced colors. WebKit leaves links out of the Tab order, as Safari does unless its reader asks for them, so Chromium's
   check reaches the links, and WebKit's opens and closes the disclosure from the keyboard.

Once the maintainer approves the component, it moves from the roadmap to the catalog, and this plan is retired.
