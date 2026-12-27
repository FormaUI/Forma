// The hand-over probe's script, run as the prerendered page parses, before the runtime starts: it marks the field as a declared
// behavior would, writing an attribute and holding a listener, and keeps the elements it marked for the check to compare with what the
// first interactive render leaves. It counts its own runs, which a script element an interactive render inserts adds to, and marks
// only on its first.
window.probeHandOverRuns = (window.probeHandOverRuns ?? 0) + 1;
if (window.probeHandOver === undefined) {
    const section = document.getElementById('probe-hand-over');
    const field = document.getElementById('probe-hand-over-field');

    const probe = { section, field, heardInputs: 0 };
    field.setAttribute('data-probe-written', '');
    field.addEventListener('input', () => {
        probe.heardInputs += 1;
    });

    window.probeHandOver = probe;
}
