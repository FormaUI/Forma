/**
 * Dialog — opening and closing a native dialog as a modal
 *
 * The scrim is part of the dialog element itself, so a click landing on the dialog rather
 * than on its content is a scrim click. A dialog closing hands the focus back to what held it as
 * the dialog opened, as the browser does, and where that has gone with a menu that closed, to its
 * nearest ancestor that can take the focus; where both have gone with what a surface took away, as
 * a list removing the item a command confirmed in the dialog, to the heir that surface names. An owner closing the
 * dialog can name the element that takes the focus instead, which takes it as the dialog closes.
 */

import { FocusHeirs } from '../focus/FocusHeirs.js';
import { FocusSurface } from '../focus/FocusSurface.js';

/**
 * @param {HTMLDialogElement} target
 */
export function attach(target) {
    return new Dialog(target);
}

/** An element a script can move the focus to. */
const Focusable = 'button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]';

class Dialog {
    #dialog;
    #controller = null;
    /** What held the focus as the dialog opened, and its focusable ancestor, until the focus is handed back. */
    #focusReturn = null;

    constructor(dialog) {
        this.#dialog = dialog;
    }

    /**
     * @param {{ closeOnScrimClick?: boolean, focusWithin?: string }} options
     * closeOnScrimClick closes the dialog on a click landing beside its content; focusWithin selects the
     * part whose first control takes focus as the dialog opens.
     */
    open({ closeOnScrimClick = false, focusWithin = null } = {}) {
        if (this.#dialog.open) {
            return;
        }

        // Escape or a method="dialog" form closes the dialog past close(), leaving the previous listener attached.
        this.#release();

        const opener = this.#dialog.ownerDocument.activeElement;
        this.#focusReturn = { opener, focusableAncestor: Dialog.#focusableAncestorOf(opener) };
        this.#dialog.addEventListener('close', () => this.#returnFocusLater(), { once: true });
        this.#dialog.showModal();
        this.#focusWithin(focusWithin);

        if (!closeOnScrimClick) {
            return;
        }

        this.#controller = new AbortController();
        const { signal } = this.#controller;

        // A press dragged from the content onto the scrim clicks the dialog too, so the press says where the click began. A busy
        // dialog, its owner's work under way, takes no dismissal, so it stays open.
        let isPressBesideContent = false;

        this.#dialog.addEventListener('pointerdown', event => {
            isPressBesideContent = event.target === this.#dialog;
        }, { signal });

        this.#dialog.addEventListener('click', event => {
            const isBesideContent = event.target === this.#dialog && isPressBesideContent;
            isPressBesideContent = false;

            if (isBesideContent && this.#dialog.getAttribute('aria-busy') !== 'true') {
                this.#dialog.close();
            }
        }, { signal });
    }

    /**
     * @param {HTMLElement | null} focusTarget The element that takes the focus as the dialog closes, in place of what held
     * it as the dialog opened, or null to hand it back to that.
     */
    close(focusTarget = null) {
        this.#release();

        if (focusTarget instanceof Element) {
            this.#closeFocusing(focusTarget);
            return;
        }

        if (this.#dialog.open) {
            this.#dialog.close();
        }

        if (focusTarget !== null) {
            throw new TypeError(`The target a closing dialog hands the focus to isn't an element: ${String(focusTarget)}.`);
        }
    }

    // The browser's own close of a modal dialog focuses what held the focus as it opened, so the dialog leaves the top layer first,
    // by going from the document and coming back, which moves the focus nowhere, and closes as a dialog that isn't modal once the
    // target holds the focus. All of it runs in one step, so no element outside the dialog takes the focus before the target. The
    // dialog closes whatever the target does, and a target that didn't take the focus, as a disabled one, has it handed back to what
    // held it as the dialog opened, as a close naming nothing hands it.
    #closeFocusing(focusTarget) {
        const focusReturn = this.#focusReturn;
        this.#focusReturn = null;

        try {
            if (this.#dialog.open && this.#dialog.isConnected) {
                const parent = this.#dialog.parentNode;
                const nextSibling = this.#dialog.nextSibling;
                this.#dialog.remove();
                parent.insertBefore(this.#dialog, nextSibling);
            }

            focusTarget.focus();
        } finally {
            if (this.#dialog.open) {
                this.#dialog.close();
            }

            if (focusReturn && this.#dialog.ownerDocument.activeElement !== focusTarget) {
                this.#returnFocus(focusReturn);
            }
        }
    }

    // A dialog taken away while open closes without a close event, as its owner stopping drawing it does.
    dispose() {
        this.#release();
        this.#returnFocusLater();
    }

    #focusWithin(selector) {
        const part = selector ? this.#dialog.querySelector(selector) : null;
        const firstControl = part ? new FocusSurface(part).firstControl() : null;

        firstControl?.focus();
    }

    #returnFocusLater() {
        const focusReturn = this.#focusReturn;
        this.#focusReturn = null;

        if (focusReturn) {
            requestAnimationFrame(() => this.#returnFocus(focusReturn));
        }
    }

    // The browser hands the focus back to the opener itself; where the opener went, the focus falls to nothing, or stays in the closed
    // dialog until its owner takes it away, as in WebKit, and goes to the opener's focusable ancestor, else to the opener's heir.
    #returnFocus({ opener, focusableAncestor }) {
        const document = this.#dialog.ownerDocument;
        const activeElement = document.activeElement;

        if ((this.#dialog.open && this.#dialog.isConnected) || (activeElement && activeElement !== document.body && !this.#dialog.contains(activeElement))) {
            return;
        }

        const target = opener?.isConnected ? opener : focusableAncestor?.isConnected ? focusableAncestor : null;

        if (target) {
            target.focus();
        } else {
            FocusHeirs.handOn(opener);
        }
    }

    // The nearest ancestor of the opener that can take the focus and stays when a popover holding the opener closes.
    static #focusableAncestorOf(opener) {
        for (let element = opener?.parentElement; element; element = element.parentElement) {
            if (element.closest('[popover]') === null && element.matches(Focusable)) {
                return element;
            }
        }

        return null;
    }

    #release() {
        this.#controller?.abort();
        this.#controller = null;
    }
}
