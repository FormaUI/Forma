/**
 * ContentWriter — putting new content into the canvas at the selection the author last made.
 */

import { Canvas } from './Canvas.js';

export class ContentWriter {
    #canvas;
    #memory;

    constructor(canvas, memory) {
        this.#canvas = canvas;
        this.#memory = memory;
    }

    /** Inserts markup over the remembered selection, appending at the end when none survives, and selects past it. */
    insertHtml(html) {
        if (!html) {
            return;
        }

        this.#memory.restore();
        const { caret } = this.insertHtmlAt(html, this.#usableRange());

        if (caret) {
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(caret);
        }

        this.#memory.save();
    }

    /**
     * Makes the remembered selection current, and answers a copy of it where it lies in the canvas, as the place an insertion
     * on its way goes, which moves as the canvas's edits move what it covers; null means the canvas's end.
     */
    restoreRange() {
        this.#memory.restore();

        return this.#usableRange()?.cloneRange() ?? null;
    }

    /**
     * Inserts markup over a range of the canvas, appending at the end where the range is null, leaving the selection where it stands,
     * and answers the nodes it inserted and the caret past them, the range itself collapsed there, which is null where it appended or
     * inserted nothing.
     */
    insertHtmlAt(html, range) {
        const template = document.createElement('template');
        template.innerHTML = html;
        const insertedNodes = [...template.content.childNodes];

        if (!range) {
            this.#canvas.element.appendChild(template.content);
            return { insertedNodes, caret: null };
        }

        range.deleteContents();
        const fragment = template.content;
        const lastNode = fragment.lastChild;
        const insertedCount = fragment.childNodes.length;
        const holder = ContentWriter.#holdsBlocks(fragment) ? this.#splitHolderOf(range.startContainer) : null;

        if (holder) {
            const followingHolder = this.#canvas.split(holder, range);
            holder.after(fragment);
            ContentWriter.#removeIfEmpty(holder);

            if (ContentWriter.#removeIfEmpty(followingHolder)) {
                range.setStartAfter(lastNode);
            } else {
                // A trailing spacer paragraph is dropped where the following half already stands.
                if (insertedCount > 1 && lastNode.matches?.(ContentWriter.#InlineOnlyBlockSelector)) {
                    ContentWriter.#removeIfEmpty(lastNode);
                }

                range.setStart(followingHolder, 0);
            }
        } else {
            range.insertNode(fragment);
            if (lastNode) {
                range.setStartAfter(lastNode);
            }
        }

        if (lastNode) {
            range.collapse(true);
        }

        // A trailing spacer paragraph dropped on the way is no longer what the insertion left.
        return { insertedNodes: insertedNodes.filter(node => node.isConnected), caret: lastNode ? range : null };
    }

    /** Inserts plain text over the remembered selection, appending at the end when none survives. */
    insertText(text) {
        if (!text) {
            return;
        }

        this.#memory.restore();
        const range = this.#usableRange();
        const node = document.createTextNode(text);

        if (!range) {
            this.#canvas.element.appendChild(node);
            this.#memory.save();
            return;
        }

        range.deleteContents();
        range.insertNode(node);
        range.setStartAfter(node);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);
        this.#memory.save();
    }

    /** Blocks that hold only inline content, which a block inserted into them splits. */
    static #InlineOnlyBlockSelector = 'p, h1, h2, h3, h4, h5, h6, pre';

    /** Elements that make an element worth keeping even when it holds no text. */
    static #ContentSelector = 'img, video, audio, iframe, object, embed, hr';

    static #holdsBlocks(fragment) {
        return [...fragment.children].some(child => child.matches(Canvas.BlockLikeSelector));
    }

    /**
     * The outermost element holding a node that can't hold a block, below the nearest element that can or the canvas, which a block
     * inserted at the node splits; none where the node stands directly in an element that can hold a block.
     */
    #splitHolderOf(node) {
        let holder = null;

        for (let element = Canvas.elementOf(node); element !== this.#canvas.element && this.#canvas.contains(element); element = element.parentElement) {
            if (element.matches(Canvas.BlockLikeSelector) && !element.matches(ContentWriter.#InlineOnlyBlockSelector)) {
                break;
            }

            holder = element;
        }

        return holder;
    }

    /** Removes an element that holds neither text nor media, and answers whether it did. */
    static #removeIfEmpty(element) {
        if (element.textContent.trim() !== '' || element.querySelector(ContentWriter.#ContentSelector)) {
            return false;
        }

        element.remove();
        return true;
    }

    /** The current range, when it lies inside the canvas. */
    #usableRange() {
        const range = this.#canvas.currentRange();

        return range
            && (range.commonAncestorContainer === this.#canvas.element
                || this.#canvas.contains(range.commonAncestorContainer))
            ? range
            : null;
    }
}
