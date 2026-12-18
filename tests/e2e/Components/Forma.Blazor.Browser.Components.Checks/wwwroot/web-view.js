// What a check host's web view page records for the checks, run ahead of Blazor by the page of each check host with a web view.

// What the document saw of its history, for the check to tell a traversal from a navigation the web view makes, and the theme
// and the scheme its root named as the page's first script ran, which its first paint draws.
const root = document.documentElement;
window.formaProbe = { history: [], firstPaint: `${root.getAttribute('data-forma-theme')} ${root.getAttribute('data-forma-scheme')}` };
addEventListener('popstate', () => formaProbe.history.push('popstate'));
if (window.navigation) {
    navigation.addEventListener('navigate', event => formaProbe.history.push(`navigate ${event.navigationType}`));
}

// A web view hands a link to another site to the system's browser; the check host records its address in the browser's place,
// once the page handled the click, so a check reads it and never opens the system's browser.
window.formaOpenedExternally = [];
addEventListener('click', event => {
    const link = event.target instanceof Element ? event.target.closest('a[href]') : null;

    if (link !== null && !event.defaultPrevented && new URL(link.href, location.href).origin !== location.origin) {
        event.preventDefault();
        formaOpenedExternally.push(link.href);
    }
});

// What the page's Content Security Policy blocked, every violation reaching the document, for the check to fail on as it ends. A
// violation naming no source file was raised by the page's markup or by script it was handed to evaluate, as a test's or a driver's:
// WebKit names none for either, and Chromium none for the second.
window.formaPolicyViolations = [];
document.addEventListener('securitypolicyviolation', event => {
    const sample = event.sample ? `: ${event.sample}` : '';
    formaPolicyViolations.push(`${event.effectiveDirective} blocked ${event.blockedURI || 'inline'}${sample}${event.sourceFile ? ` at ${event.sourceFile}:${event.lineNumber}` : ` on line ${event.lineNumber} of the page or of a script evaluated in it`}`);
}, true);
