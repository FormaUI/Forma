/**
 * TextSources — the text an element's edits and suggestions read and write
 */

import { CaretGeometry } from './CaretGeometry.js';

/**
 * @typedef {object} TextSource
 * @property {() => string} read The text the element holds.
 * @property {(text: string) => void} write Writes a text of the owner's own into the element.
 * @property {() => { start: number, end: number } | null} [selection] The selection the element holds, as offsets in the text it counts, or
 *   null where it holds none; a source whose element has no selection leaves it out.
 * @property {() => boolean} holdsFocus Whether the reader is in the element.
 * @property {(onInput: () => void, onCommit: () => void, signal: AbortSignal) => void} listen Hears each input and each commit the
 *   element makes, until the signal aborts.
 * @property {boolean} commitsUnchanged Whether a commit counts though the text stands as it was sent, as a field's change does.
 * @property {() => TextAroundCaret | null} [readAroundCaret] The text around a caret the element holds collapsed, or null where it holds
 *   a selection or none; a source whose element offers no suggestions leaves it out.
 * @property {(offset: number) => DOMRect} [measurePosition] The rectangle a position in the text is drawn at, in the viewport's
 *   coordinates, as wide as nothing.
 * @property {(start: number, end: number, text: string, revision: unknown) => boolean} [replace] Puts the text in place of the range,
 *   the caret after it, as an edit the element's edits hear as they hear typing, where the text stands at the revision, the element
 *   takes edits and the text it leaves fits the element's own maximum length, where it has one; returns whether it did.
 */

/**
 * @typedef {object} TextAroundCaret
 * @property {string} before The text before the caret, back to the nearest place a stretch can't reach past: the text's start, or in
 *   an editor a block's start or content that isn't text.
 * @property {string} after The character after the caret, or nothing where the text, a block or text ends there.
 * @property {number} caret The caret's offset in the text the source counts.
 * @property {number} length The length of the text the source holds, in UTF-16 code units.
 * @property {unknown} revision The revision the text stands at, which a replacement is checked against.
 */

/** The sources the scripts owning an element's text provide for it. */
const providedSources = new WeakMap();

export class TextSources {
    /**
     * Provides the source of an element whose script owns its text, as an editor's canvas is, until the handle is disposed.
     * @param {Element} element
     * @param {TextSource} source
     */
    static provide(element, source) {
        providedSources.set(element, source);

        return {
            dispose() {
                if (providedSources.get(element) === source) {
                    providedSources.delete(element);
                }
            },
        };
    }

    /**
     * The source of an element's text: the one its script provides, or a field's own value.
     * @param {Element} element
     * @returns {TextSource}
     */
    static of(element) {
        return providedSources.get(element) ?? new FieldSource(element);
    }
}

/** A text field's value, which it commits as it reports a change. */
class FieldSource {
    #field;

    /** @param {HTMLInputElement | HTMLTextAreaElement} field */
    constructor(field) {
        this.#field = field;
    }

    get commitsUnchanged() {
        return true;
    }

    read() {
        return this.#field.value;
    }

    write(text) {
        this.#field.value = text;
    }

    // A field of a type that has no selection, as a number field, holds none.
    selection() {
        const { selectionStart: start, selectionEnd: end } = this.#field;

        return typeof start === 'number' && typeof end === 'number' ? { start, end } : null;
    }

    holdsFocus() {
        return this.#field.ownerDocument.activeElement === this.#field;
    }

    listen(onInput, onCommit, signal) {
        this.#field.addEventListener('input', onInput, { signal });
        this.#field.addEventListener('change', onCommit, { signal });
    }

    // A field's text is its own revision, since a field numbers none of its changes.
    readAroundCaret() {
        const { selectionStart: start, selectionEnd: end, value } = this.#field;

        if (typeof start !== 'number' || start !== end) {
            return null;
        }

        const next = value.codePointAt(start);

        return { before: value.slice(0, start), after: next === undefined ? '' : String.fromCodePoint(next), caret: start, length: value.length, revision: value };
    }

    measurePosition(offset) {
        return new CaretGeometry(this.#field).measure(offset);
    }

    // A field's maximum length counts UTF-16 code units, and holds back an edit that lengthens a text past it, as the field holds back
    // typing. The edit is announced as the browser announces one, so a listener can cancel it and the field's edits take where it began.
    replace(start, end, text, revision) {
        const field = this.#field;
        const length = field.value.length - (end - start) + text.length;

        if (field.value !== revision || field.matches(':disabled') || field.readOnly || (field.maxLength >= 0 && length > field.maxLength && text.length > end - start)) {
            return false;
        }

        const init = { bubbles: true, composed: true, inputType: 'insertReplacementText', data: text };

        if (!field.dispatchEvent(new InputEvent('beforeinput', { ...init, cancelable: true }))) {
            return false;
        }

        field.setRangeText(text, start, end, 'end');
        field.dispatchEvent(new InputEvent('input', init));

        return true;
    }
}
