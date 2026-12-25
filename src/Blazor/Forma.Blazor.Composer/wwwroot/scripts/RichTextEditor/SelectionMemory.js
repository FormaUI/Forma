/**
 * SelectionMemory — the selection the author last made in the canvas, kept alive across
 * the focus a toolbar press or a dialog takes away.
 */

import { Canvas } from './Canvas.js';

export class SelectionMemory {
    #canvas;
    #savedRange = null;
    #frozenRange = null;

    /** Whether a range was frozen and not yet consumed or released, so its going is told apart from none frozen. */
    #isFrozen = false;

    /** The text the frozen range covered as it froze, which a range still holding covers yet. */
    #frozenText = '';

    /** The ranges held for insertions on their way, which a replacement of runs keeps by the same characters as it keeps the selections. */
    #heldRanges = new Set();

    constructor(canvas) {
        this.#canvas = canvas;
    }

    /** Remembers the current selection, when it lies inside the canvas. */
    save() {
        const range = this.#canvas.currentRange();
        if (!range) {
            return;
        }

        const anchor = window.getSelection()?.anchorNode;
        const element = anchor?.nodeType === Node.TEXT_NODE ? anchor.parentElement : anchor;

        if (element && this.#canvas.contains(element)) {
            this.#savedRange = range.cloneRange();
        }
    }

    /** Remembers a range of the canvas as the selection the next edit lands on, consuming nothing frozen. */
    remember(range) {
        this.#savedRange = range.cloneRange();
    }

    /**
     * Freezes the remembered selection for a dialog about to open. Closing a dialog returns a
     * collapsed caret to the canvas, which would overwrite the memory, so the frozen copy is
     * what the insert that follows consumes.
     */
    freeze() {
        this.#frozenRange = this.#savedRange ? this.#savedRange.cloneRange() : null;
        this.#isFrozen = this.#frozenRange !== null;
        this.#frozenText = this.#frozenRange?.toString() ?? '';

        return this.#frozenRange;
    }

    /** Holds a range for an insertion on its way, so a replacement of runs keeps it by the same characters until it is let go. */
    hold(range) {
        this.#heldRanges.add(range);
    }

    /** Lets go of a range held for an insertion. */
    letGo(range) {
        this.#heldRanges.delete(range);
    }

    /** The ranges held for other insertions that start where a range stands, at either of its ends or between them. */
    heldWithin(range) {
        return [...this.#heldRanges].filter(held => held !== range && range.comparePoint(held.startContainer, held.startOffset) === 0);
    }

    /** Releases the frozen selection unconsumed, so the next edit lands on the remembered one again. */
    release() {
        this.#frozenRange = null;
        this.#isFrozen = false;
    }

    /**
     * Whether a frozen selection has gone before it was consumed: forgotten as the canvas was rewritten, its ends
     * taken out of the canvas, or the text it covered changed, as the browser moves a range whose text is removed.
     */
    get isFrozenLost() {
        if (!this.#isFrozen) {
            return false;
        }

        const range = this.#frozenRange;

        return !range
            || !this.#canvas.contains(range.startContainer)
            || !this.#canvas.contains(range.endContainer)
            || range.toString() !== this.#frozenText;
    }

    /** The range the next edit will land on, without consuming it. */
    peek() {
        return this.#frozenRange ?? this.#savedRange;
    }

    /**
     * Makes the range the next edit lands on the current selection, a copy of it, so the selection moving after leaves the range
     * where it stands, and consumes nothing frozen.
     */
    show() {
        const range = this.peek();
        const selection = window.getSelection();

        if (range && selection) {
            selection.removeAllRanges();
            selection.addRange(range.cloneRange());
        }
    }

    /** Makes the remembered selection current again, consuming any frozen copy. */
    restore() {
        const range = this.#frozenRange ?? this.#savedRange;
        this.#frozenRange = null;
        this.#isFrozen = false;

        if (!range) {
            return;
        }

        const selection = window.getSelection();
        if (selection) {
            selection.removeAllRanges();
            selection.addRange(range);
        }
    }

    /**
     * Replaces runs of adjacent nodes of the canvas, each by nodes holding the same text, a labeled text counted as the text it stands
     * for. An end of the current, remembered or frozen selection, or of a range held for an insertion, inside a run stays by the same
     * character of its text, every other end stays where it stands, and the current selection keeps its direction.
     * @param {Array<{ run: Node[], nodes: Node[] }>} replacements
     */
    replaceRuns(replacements) {
        const locate = (container, offset) => SelectionMemory.#locate(replacements, container, offset);
        const selection = window.getSelection();
        const hasSelection = selection !== null && selection.rangeCount > 0;
        const anchor = hasSelection ? locate(selection.anchorNode, selection.anchorOffset) : null;
        const focus = hasSelection ? locate(selection.focusNode, selection.focusOffset) : null;
        const rangeEnds = [this.#savedRange, this.#frozenRange, ...this.#heldRanges]
            .filter(range => range !== null)
            .map(range => ({ range, start: locate(range.startContainer, range.startOffset), end: locate(range.endContainer, range.endOffset) }));
        const isFrozenHeld = this.#isFrozen && !this.isFrozenLost;

        for (const { run, nodes } of replacements) {
            run[0].before(...nodes);

            for (const node of run) {
                node.remove();
            }
        }

        // An end outside every run is a live boundary the replacement left where it stands.
        const place = (located, container, offset) => (located ? SelectionMemory.#boundIn(replacements[located.index].nodes, located.count) : null)
            ?? [container, offset];

        if (anchor || focus) {
            selection.setBaseAndExtent(
                ...place(anchor, selection.anchorNode, selection.anchorOffset),
                ...place(focus, selection.focusNode, selection.focusOffset));
        }

        for (const { range, start, end } of rangeEnds) {
            if (start || end) {
                const [startContainer, startOffset] = place(start, range.startContainer, range.startOffset);
                const [endContainer, endOffset] = place(end, range.endContainer, range.endOffset);
                range.setStart(startContainer, startOffset);
                range.setEnd(endContainer, endOffset);
            }
        }

        // The text the frozen range covers may be drawn anew, so a range still holding covers what it covers now.
        if (isFrozenHeld) {
            this.#frozenText = this.#frozenRange.toString();
        }
    }

    // Which run a boundary point falls inside, and how many characters of its text stand before the point, or null outside every run.
    static #locate(replacements, container, offset) {
        for (const [index, { run }] of replacements.entries()) {
            const count = SelectionMemory.#countInRun(run, container, offset);

            if (count !== null) {
                return { index, count };
            }
        }

        return null;
    }

    // A point at either edge of a run stands outside it, and a point inside a labeled text at its end.
    static #countInRun(run, container, offset) {
        const parent = run[0].parentNode;

        if (container === parent) {
            const first = Array.prototype.indexOf.call(parent.childNodes, run[0]);

            return offset > first && offset < first + run.length
                ? run.slice(0, offset - first).reduce((count, node) => count + SelectionMemory.#lengthOf(node), 0)
                : null;
        }

        let passed = 0;

        for (const node of run) {
            if (node === container && node.nodeType === Node.TEXT_NODE) {
                return passed + offset;
            }

            if (node.contains(container)) {
                return passed + SelectionMemory.#lengthOf(node);
            }

            passed += SelectionMemory.#lengthOf(node);
        }

        return null;
    }

    // Where a count of characters into the nodes replacing a run stands: in a text, or before or after a labeled text, never inside one.
    static #boundIn(nodes, count) {
        let passed = 0;

        for (const node of nodes) {
            const length = SelectionMemory.#lengthOf(node);

            if (count <= passed + length) {
                if (node.nodeType === Node.TEXT_NODE) {
                    return [node, count - passed];
                }

                const index = Array.prototype.indexOf.call(node.parentNode.childNodes, node);

                return [node.parentNode, count === passed ? index : index + 1];
            }

            passed += length;
        }

        const last = nodes.at(-1);

        return last ? [last.parentNode, Array.prototype.indexOf.call(last.parentNode.childNodes, last) + 1] : null;
    }

    static #lengthOf(node) {
        return node.nodeType === Node.TEXT_NODE ? node.data.length : Canvas.storedTextOf(node).length;
    }

    /** Forgets the remembered and frozen selections; a frozen one counts as lost until it is released. */
    forget() {
        this.#savedRange = null;
        this.#frozenRange = null;
    }
}
