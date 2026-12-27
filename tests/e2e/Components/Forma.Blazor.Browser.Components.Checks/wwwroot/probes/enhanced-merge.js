// The enhanced merge probe's script, run as the page first parses: it writes an attribute on the element the page renders without one,
// as a behavior writes the state it owns, and keeps the elements the check compares with what an enhanced update's merge leaves. An
// enhanced navigation keeps the document, and with it what the script kept.
if (window.probeEnhancedMerge === undefined) {
    const written = document.getElementById('probe-enhanced-merge-written');
    written.setAttribute('data-probe-written', '');
    window.probeEnhancedMerge = {
        same: document.getElementById('probe-enhanced-merge-same'),
        changed: document.getElementById('probe-enhanced-merge-changed'),
        written,
        popover: document.getElementById('probe-enhanced-merge-popover'),
        dialog: document.getElementById('probe-enhanced-merge-dialog'),
    };
}
