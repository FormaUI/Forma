/**
 * UnheardChanges — the changes the page's fields make before any edits listen to them
 */

/** The fields that made a change no edits heard. */
let unheardFields = new WeakSet();

/** The fields edits listen to, which hear the fields' changes themselves. */
let heardFields = new WeakSet();

/** @type {AbortController | null} */
let controller = null;

export class UnheardChanges {
    /** Hears, from now on, each change a field makes before edits listen to it, an Enter's among them. */
    static install() {
        if (controller !== null) {
            return;
        }

        controller = new AbortController();
        document.addEventListener('change', event => {
            if (event.target instanceof Element && !heardFields.has(event.target)) {
                unheardFields.add(event.target);
            }
        }, { capture: true, signal: controller.signal });
    }

    /** Undoes `install()`, forgetting every change it heard. */
    static uninstall() {
        controller?.abort();
        controller = null;
        unheardFields = new WeakSet();
        heardFields = new WeakSet();
    }

    /**
     * Takes the change the field made before edits listened to it, leaving its later changes to the edits listening from now on.
     * @param {Element} field
     * @returns {boolean} Whether the field made a change no edits heard.
     */
    static take(field) {
        heardFields.add(field);

        return unheardFields.delete(field);
    }
}
