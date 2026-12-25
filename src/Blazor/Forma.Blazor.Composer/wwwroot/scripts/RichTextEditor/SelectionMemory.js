/**
 * SelectionMemory — the selection the author last made in the canvas, kept alive across
 * the focus a toolbar press or a dialog takes away.
 */

export class SelectionMemory {
    #canvas;
    #savedRange = null;
    #frozenRange = null;

    /** Whether a range was frozen and not yet consumed or released, so its going is told apart from none frozen. */
    #isFrozen = false;

    /** The text the frozen range covered as it froze, which a range still holding covers yet. */
    #frozenText = '';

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
     * Makes a change that rebuilds nodes of the canvas and leaves its text as it was, keeping the current selection, where it lies in the
     * canvas, and the remembered and frozen ones over the same text.
     */
    keepAcross(change) {
        const offsetsOf = range => (range && this.#canvas.contains(range.startContainer) && this.#canvas.contains(range.endContainer)
            ? this.#canvas.offsetsOf(range)
            : null);
        const rangeAt = offsets => this.#canvas.rangeAt(offsets.start, offsets.end);
        const currentOffsets = offsetsOf(this.#canvas.currentRange());
        const savedOffsets = offsetsOf(this.#savedRange);
        const frozenOffsets = offsetsOf(this.#frozenRange);
        const isFrozenHeld = this.#isFrozen && !this.isFrozenLost;

        change();

        if (currentOffsets) {
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(rangeAt(currentOffsets));
        }

        if (savedOffsets) {
            this.#savedRange = rangeAt(savedOffsets);
        }

        if (frozenOffsets) {
            this.#frozenRange = rangeAt(frozenOffsets);

            // The text the frozen range covers is drawn anew, so a range still holding covers what it covers now.
            if (isFrozenHeld) {
                this.#frozenText = this.#frozenRange.toString();
            }
        }
    }

    /** Forgets the remembered and frozen selections; a frozen one counts as lost until it is released. */
    forget() {
        this.#savedRange = null;
        this.#frozenRange = null;
    }
}
