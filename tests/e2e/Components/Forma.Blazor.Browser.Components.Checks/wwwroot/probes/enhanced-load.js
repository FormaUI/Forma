// The enhanced load probe's script, run as the page first parses: once Blazor has started, which defines the element its streamed
// updates arrive in, it records the state the page shows at each enhancedload Blazor raises, counts the enhanced navigations that
// ended, their responses read whole, and says it listens. An enhanced navigation keeps the document, and with it what the script
// records.
if (window.probeEnhancedLoad === undefined) {
    const probe = { states: [], endedNavigations: 0, isListening: false };
    window.probeEnhancedLoad = probe;
    customElements.whenDefined('blazor-ssr-end').then(() => {
        window.Blazor.addEventListener('enhancedload', () => {
            probe.states.push(document.getElementById('probe-enhanced-load-state').textContent);
        });
        window.Blazor.addEventListener('enhancednavigationend', () => {
            probe.endedNavigations += 1;
        });
        probe.isListening = true;
    });
}
