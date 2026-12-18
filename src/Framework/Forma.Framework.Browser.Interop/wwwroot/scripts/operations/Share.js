/**
 * Share — handing a subject to the platform's own share surface
 */

/** Whether this browser offers a native share surface. */
export function isAvailable() {
    return typeof navigator.share === 'function';
}

/**
 * Offers the subject to the platform's share surface, resolving to whether it was shared.
 * @param {string} title
 * @param {string} url
 */
export function share(title, url) {
    // The reader dismissing the share surface rejects it with an AbortError, which leaves the subject unshared as the reader chose.
    return navigator.share({ title, url }).then(() => true, error => {
        if (error?.name !== 'AbortError') {
            console.error('Forma couldn\'t share the link.', error);
        }

        return false;
    });
}
