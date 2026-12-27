// The popover hand-over probe's script, run as the prerendered page parses, before the runtime starts: it keeps the popover and its
// trigger the prerender drew, for the check to compare with what the first interactive render leaves, and counts its own runs, which
// a script element an interactive render inserts would add to.
window.probePopoverHandOverRuns = (window.probePopoverHandOverRuns ?? 0) + 1;
window.probePopoverHandOver ??= {
    popover: document.getElementById('probe-popover'),
    trigger: document.getElementById('probe-popover-trigger'),
};
