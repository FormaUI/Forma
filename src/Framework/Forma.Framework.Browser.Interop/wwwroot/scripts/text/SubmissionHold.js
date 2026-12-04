/**
 * SubmissionHold — a form's submission held until the edits of the fields in it have reached their owners, and ended where the reader
 * edits one meanwhile
 */

/**
 * @typedef {object} HeldEdits
 * @property {Element} element The field the edits are of.
 * @property {boolean} isDelivering Whether an edit is still on its way to the owner.
 * @property {Promise<unknown>} deliveryCompletion Settles once every edit sent so far has reached the owner.
 * @property {number} editCount How many edits of the reader's the field has sent that changed its text.
 */

/** @type {Set<HeldEdits>} */
const trackedEdits = new Set();

/** @type {AbortController | null} */
let controller = null;

/**
 * The submissions held, each until it is made again or ended.
 * @type {Set<Promise<unknown>>}
 */
const heldSubmissions = new Set();

export class SubmissionHold {
    /** Settles once every submission held when this is read has been made again or ended. */
    static get holdCompletion() {
        return Promise.allSettled([...heldSubmissions]);
    }

    /**
     * Holds the submission of the form a field's edits are in while an edit is on its way, until the handle is disposed.
     * @param {HeldEdits} edits
     */
    static track(edits) {
        trackedEdits.add(edits);

        // Heard on the window as the submission is captured, ahead of every listener on the document, Blazor's among them.
        if (controller === null) {
            controller = new AbortController();
            globalThis.addEventListener('submit', event => SubmissionHold.#hold(event), { capture: true, signal: controller.signal });
        }

        return {
            dispose() {
                trackedEdits.delete(edits);

                if (trackedEdits.size === 0 && controller !== null) {
                    controller.abort();
                    controller = null;
                }
            },
        };
    }

    // A submission made while a field's edit is on its way is made again, by the same submitter, once the edit has arrived, so the form
    // is validated and submitted with what the reader typed. An edit the reader makes in the form meanwhile ends it, since what the reader
    // submitted is the text before that edit, and submitting again sends the newer text.
    static #hold(event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        const formEdits = [...trackedEdits].filter(edits => SubmissionHold.#isWithin(edits.element, form));
        const deliveringEdits = formEdits.filter(edits => edits.isDelivering);

        if (deliveringEdits.length === 0) {
            return;
        }

        event.preventDefault();
        event.stopImmediatePropagation();

        const submitter = event.submitter ?? null;
        const editCounts = new Map(formEdits.map(edits => [edits, edits.editCount]));

        const heldSubmission = Promise.allSettled(deliveringEdits.map(edits => edits.deliveryCompletion)).then(() => {
            const isEdited = [...editCounts].some(([edits, editCount]) => edits.editCount !== editCount);

            if (form.isConnected && !isEdited) {
                form.requestSubmit(submitter?.isConnected && submitter.form === form ? submitter : null);
            }
        }).finally(() => heldSubmissions.delete(heldSubmission));

        heldSubmissions.add(heldSubmission);
    }

    static #isWithin(element, form) {
        return element.form === form || form.contains(element);
    }
}
