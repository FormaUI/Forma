/**
 * TopLayer — an element shown in the browser's top layer, above the page and every modal dialog shown before it
 */

/** @typedef {{ predecessor: TopLayer | null }} Owner */

export class TopLayer {
    #element;
    #listeners = new AbortController();
    /** Whether a later interaction shows the element, so this one's release leaves it shown. */
    #isSuperseded = false;
    #isPressed = false;
    #showsAfterRelease = false;

    /**
     * @param {HTMLElement} element The element, a manual popover.
     * @param {{}} options The top layer takes no options.
     * @param {Owner} owner The interaction the element's registration last held, which this one takes over from.
     */
    constructor(element, options, { predecessor }) {
        this.#element = element;

        if (predecessor) {
            predecessor.#isSuperseded = true;
            this.#isPressed = predecessor.#isPressed;
        }

        // A press inside is observed, neither prevented nor stopped, and stays with what owns it.
        const { signal } = this.#listeners;
        element.addEventListener('pointerdown', () => {
            this.#isPressed = true;
        }, { signal });
        globalThis.addEventListener('pointerup', () => this.#release(), { capture: true, signal });
        globalThis.addEventListener('pointercancel', () => this.#release(), { capture: true, signal });
        globalThis.addEventListener('blur', () => this.#release(), { signal });

        this.#show();
    }

    dispose() {
        this.#listeners.abort();

        if (!this.#isSuperseded && this.#element.matches(':popover-open')) {
            this.#element.hidePopover();
        }
    }

    /**
     * Shows the element in the top layer, or shows it there again so it stands above everything shown into it since, a modal
     * dialog among them; an element pressed inside is shown again once the press ends, since hiding it would end the press's
     * pointer capture.
     */
    #show() {
        if (!this.#element.matches(':popover-open')) {
            this.#element.showPopover();
            return;
        }

        if (this.#isPressed) {
            this.#showsAfterRelease = true;
            return;
        }

        this.#element.hidePopover();
        this.#element.showPopover();
    }

    #release() {
        this.#isPressed = false;

        if (this.#showsAfterRelease) {
            this.#showsAfterRelease = false;
            this.#show();
        }
    }
}
