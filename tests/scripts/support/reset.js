/**
 * What every test leaves of the document, put back after it whether it passed or failed: the address and the history
 * entry's state, the selection, and the body, so no test reads what one before it left.
 */

import { afterEach } from 'vitest';

// The address the document starts on.
const startAddress = location.href;

// Registered before any test file's own hooks, so it runs after them, once they have disposed what they opened.
afterEach(() => {
    window.happyDOM.setURL(startAddress);
    history.replaceState(null, '');
    document.getSelection().removeAllRanges();
    document.body.replaceChildren();

    for (const name of document.body.getAttributeNames()) {
        document.body.removeAttribute(name);
    }
});
