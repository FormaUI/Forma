# Forma Verification Implementation Plan

The steps that carry out [the verification design's early runs](verification-design.md#early-runs), in order, each
landing with its tests and its gate. They close one family of defect, a component losing or misreading what the reader
did before its script listened, in the gate rather than one instance at a time after a release.

## Steps

1. ✅ **The early runs.** The `server-early` and `webassembly-early` runtimes beside the component checks' others, the
   scripts held and released as the design sets out, the waits for a component's script returning at once while they're
   held, `browser.ps1 -Early` running them, and a job of the full gate running them for every component. The job is
   reported and holds nothing until step 3.
2. ✅ **The sweep.** Every component's early runs, each failure fixed in its component as the design says, with a component
   test holding the same script, one commit for each fix. No release is cut until the sweep is done, unless a host is
   blocked on a fix.
   - The first sweep ran 520 early checks and failed 107. Most are a key or a press a component took before its script
     registered with the input router: the data view's selection and focus, the tree's keys, the sortable list's arrow
     key and the toolbar's shortcuts. The rest are the composer's typing, dialogs and transfers, and gestures begun
     before the script listened: drags, drops and wheel turns.
   - Two checks read the input router through a wait an early run skips. They now wait through helpers that load it.
   - A component draws a control whose script hasn't attached as a static render draws it, as [render
     modes](component-foundations-design.md#render-modes) sets out, in place of an input router holding what the reader
     did for a scope still to register: the sortable list's handles, the data view's busy region, the tree, the rich
     text canvas and a toolbar action whose shortcut isn't registered yet. Their checks wait for what a reader sees,
     and a check of a drag, a drop or a wheel turn skips its early runs.
   - The hold stops routing a page's scripts once it releases them. Routed through the check, a released page's modules
     loaded one import after another seconds late under a full run's load, past a check's own waits.
   - The last sweep ran the 520 early checks clean, the 24 a gesture or an autofill's stand-in drives skipping.
3. **The early runs required.** Once a candidate's full run passes them clean, the full gate's early job is required, so
   promotion waits for it as for every other required job, and the nightly report files its failures as it files the
   other jobs'.
   - The candidate of `1.0.0-preview.24` failed one early check once on Linux, `Should_save_a_text_of_megabytes_through_a_form_of_forma_own`
     in the Server's: a form saving two megabytes typed before its field's edits attached never ran its save within half
     a minute, where the like checks took four seconds, and the page reported nothing going wrong. No local run
     reproduces it, alone or under load, so the job stays reported until it's found and a candidate passes clean.
   - The hold now lets every script it held go on before it takes its route away, which its release didn't wait for, so
     a held script could be left unanswered. A form's save that fails now says what each field holds in the browser and
     whether its edits listen, and every early run writes the hold's timeline, so the next failure says where it stopped.
