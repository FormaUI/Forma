/**
 * CaretText — the canvas's text around its caret, where a position in that text is drawn, and a range of it written over, in the
 * offsets the canvas reports its selection in
 */

import { Canvas } from './Canvas.js';

export class CaretText {
    /** The content a stretch of text can't reach across, beside a block's boundary: a line break, content that isn't text, and a labeled text. */
    static BreakSelector = `br, img, video, audio, iframe, object, embed, svg, canvas, hr, input, textarea, select, button, ${Canvas.TextLabelSelector}`;

    #canvas;
    #readMarkup;

    /**
     * @param {Canvas} canvas
     * @param {() => string} readMarkup Reads the markup the canvas commits.
     */
    constructor(canvas, readMarkup) {
        this.#canvas = canvas;
        this.#readMarkup = readMarkup;
    }

    /** The markup the canvas commits, the revision a replacement is checked against. */
    get revision() {
        return this.#readMarkup();
    }

    /**
     * The text around a caret the canvas holds collapsed, or null where it holds a selection or none: the text before the caret back to
     * its block's start, a line break or content that isn't text, read across inline formatting, and the character after it in its block.
     * @returns {import('../../../forma/browser/scripts/text/TextSources.js').TextAroundCaret | null}
     */
    readAroundCaret() {
        const range = this.#canvas.currentRange();

        if (!range?.collapsed || !this.#canvas.contains(range.startContainer)) {
            return null;
        }

        const block = this.#blockOf(range.startContainer);
        const before = document.createRange();
        before.setStart(block, 0);
        before.setEnd(range.startContainer, range.startOffset);
        const after = document.createRange();
        after.setStart(range.startContainer, range.startOffset);
        after.setEnd(block, block.childNodes.length);

        // The markup is serialized only once its length or revision is asked for, as it is inside a stretch alone, and read once.
        let revision = null;
        const readRevision = () => (revision ??= this.revision);

        return {
            before: CaretText.#textAfterLastBreak(before.cloneContents()),
            after: CaretText.#firstCharacterOf(after.cloneContents()),
            caret: this.#canvas.offsetsOf(range).start,
            get length() {
                return readRevision().length;
            },
            get revision() {
                return readRevision();
            },
        };
    }

    /**
     * The rectangle of the position at the offset, in the viewport's coordinates: as wide as nothing, at the reading-start edge of the
     * character after it, and as tall as that character's line.
     * @param {number} offset
     * @returns {DOMRect}
     */
    measurePosition(offset) {
        const range = this.#canvas.rangeOver(offset, offset + 1);
        const box = range.getClientRects()[0] ?? range.getBoundingClientRect();
        const element = Canvas.elementOf(range.startContainer) ?? this.#canvas.element;
        const edge = getComputedStyle(element).direction === 'rtl' ? box.right : box.left;

        return new DOMRect(edge, box.top, 0, box.height);
    }

    /**
     * Writes the text in place of the range between the offsets, in the formatting at the range's start, and leaves the caret after it;
     * an inline element the range emptied goes with what it held.
     * @param {number} start
     * @param {number} end
     * @param {string} text
     */
    write(start, end, text) {
        const range = this.#canvas.rangeOver(start, end);
        const emptiedCandidates = this.#endAncestorsOf(range);

        range.deleteContents();
        range.insertNode(document.createTextNode(text));

        for (const element of emptiedCandidates) {
            if (element.isConnected && element.textContent === '' && !element.querySelector(CaretText.BreakSelector)) {
                element.remove();
            }
        }

        this.#blockOf(range.startContainer).normalize();

        const selection = window.getSelection();
        const caret = start + text.length;
        selection.removeAllRanges();
        selection.addRange(this.#canvas.rangeAt(caret, caret));
    }

    /** The innermost block holding the node, or the canvas where no block of its own holds it. */
    #blockOf(node) {
        const block = Canvas.elementOf(node)?.closest(Canvas.BlockLikeSelector);

        return block && block !== this.#canvas.element && this.#canvas.contains(block) ? block : this.#canvas.element;
    }

    // The inline elements holding the range's end and not its start, innermost first, which a deletion can leave empty.
    #endAncestorsOf(range) {
        const elements = [];

        for (let element = Canvas.elementOf(range.endContainer); element && element !== range.commonAncestorContainer && element !== this.#canvas.element; element = element.parentElement) {
            if (!element.matches(Canvas.BlockLikeSelector)) {
                elements.push(element);
            }
        }

        return elements;
    }

    // The text of the content after its last break: a line break, content that isn't text, or a block standing wholly before the caret.
    static #textAfterLastBreak(content) {
        let text = '';

        const read = parent => {
            for (const node of parent.childNodes) {
                if (node.nodeType === Node.TEXT_NODE) {
                    text += node.data;
                } else if (node.nodeType === Node.ELEMENT_NODE) {
                    if (node.matches(CaretText.BreakSelector) || node.matches(Canvas.BlockLikeSelector)) {
                        text = '';
                    } else {
                        read(node);
                    }
                }
            }
        };

        read(content);

        return text.replaceAll(Canvas.PendingMarker, '');
    }

    // The first character of the content, or nothing where a break or a block comes first or the content holds no text.
    static #firstCharacterOf(content) {
        const find = parent => {
            for (const node of parent.childNodes) {
                if (node.nodeType === Node.TEXT_NODE) {
                    const text = node.data.replaceAll(Canvas.PendingMarker, '');

                    if (text) {
                        return String.fromCodePoint(text.codePointAt(0));
                    }
                } else if (node.nodeType === Node.ELEMENT_NODE) {
                    if (node.matches(CaretText.BreakSelector) || node.matches(Canvas.BlockLikeSelector)) {
                        return '';
                    }

                    const character = find(node);

                    if (character !== null) {
                        return character;
                    }
                }
            }

            return null;
        };

        return find(content) ?? '';
    }
}
