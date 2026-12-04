/**
 * DocumentOrder — the order elements stand in within the document
 */

import { Transfer } from '../../../core/scripts/Transfer.js';

/**
 * The keys of the elements inside `container` that `selector` matches, in the order they stand in the document: the
 * value each carries in `keyAttribute`, those carrying none left out, and none for a container no longer in the
 * document; answered through the transfer.
 * @param {Element} container
 * @param {string} selector
 * @param {string} keyAttribute
 */
export function read(container, selector, keyAttribute) {
    if (!container?.isConnected) {
        return Transfer.of([]);
    }

    return Transfer.of(Array.from(container.querySelectorAll(selector), element => element.getAttribute(keyAttribute))
        .filter(key => key !== null));
}
