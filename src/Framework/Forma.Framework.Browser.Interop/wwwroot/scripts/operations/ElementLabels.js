/**
 * ElementLabels — the labels elements are read by
 */

import { Transfer } from '../../../core/scripts/Transfer.js';

/**
 * The label each element inside `container` that `selector` matches is read by, in the order they stand in the
 * document, beside the key it carries in `keyAttribute`: its own `aria-label`, or its text without what is hidden from
 * assistive technology, its white space collapsed; those carrying no key are left out, and a container no longer in the
 * document holds none. Answered through the transfer.
 * @param {Element} container
 * @param {string} selector
 * @param {string} keyAttribute
 */
export function read(container, selector, keyAttribute) {
    if (!container?.isConnected) {
        return Transfer.of([]);
    }

    return Transfer.of(Array.from(container.querySelectorAll(selector))
        .filter(element => element.hasAttribute(keyAttribute))
        .map(element => ({ key: element.getAttribute(keyAttribute), label: labelOf(element) })));
}

function labelOf(element) {
    const label = element.getAttribute('aria-label')?.trim();

    return label || textOf(element).replace(/\s+/g, ' ').trim();
}

function textOf(node) {
    if (node.nodeType === Node.TEXT_NODE) {
        return node.textContent;
    }

    if (node.nodeType !== Node.ELEMENT_NODE || node.getAttribute('aria-hidden') === 'true') {
        return '';
    }

    return Array.from(node.childNodes, textOf).join('');
}
