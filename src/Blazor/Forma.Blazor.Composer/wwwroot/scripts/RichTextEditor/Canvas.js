/**
 * Canvas — the editable region itself: what it contains, how its blocks are found,
 * and how a selection inside it is read and placed.
 */

export class Canvas {
    /** The elements a caret treats as its enclosing block. */
    static BlockSelector = 'p, h1, h2, h3, h4, h5, h6, blockquote, pre, li, div';

    /** The elements inline content cannot flow through, which a wrapping pass recurses into. */
    static BlockLikeSelector = `${Canvas.BlockSelector}, table, thead, tbody, tfoot, tr, td, th, caption, ul, ol, figure, figcaption, hr`;

    /** The zero-width character carrying a pending format at a collapsed caret until something is typed into it, one no text holds. */
    static PendingMarker = '\uFEFF';

    /**
     * The attribute holding the text a labeled text stands for, named afresh as the page loads the canvas, so no document's markup
     * can hold a labeled text the canvas didn't draw.
     */
    static TextLabelAttribute = `data-forma-text-${crypto.getRandomValues(new Uint32Array(1))[0].toString(36)}`;

    /** A labeled text, drawn as its label while its attribute holds the text it stands for, which the canvas counts in its place. */
    static TextLabelSelector = `[${Canvas.TextLabelAttribute}]`;

    /** The text a labeled text stands for. */
    static storedTextOf(label) {
        return label.getAttribute(Canvas.TextLabelAttribute) ?? '';
    }

    /** The text a range covers, each labeled text in it as the text it stands for. */
    static textOf(range) {
        const content = range.cloneContents();

        for (const label of content.querySelectorAll(Canvas.TextLabelSelector)) {
            label.replaceWith(Canvas.storedTextOf(label));
        }

        return content.textContent;
    }

    /** The element a node belongs to, stepping out of a text node onto its parent. */
    static elementOf(node) {
        return node?.nodeType === Node.TEXT_NODE ? node.parentElement : node;
    }

    #element;

    /** How many times the canvas was written whole, each detaching every node a range pointed into. */
    #rewriteCount = 0;

    constructor(element) {
        this.#element = element;
    }

    get element() {
        return this.#element;
    }

    get html() {
        return this.#element.innerHTML;
    }

    set html(value) {
        this.#element.innerHTML = value;
        this.#rewriteCount++;
    }

    /** How many times the canvas was written whole. */
    get rewriteCount() {
        return this.#rewriteCount;
    }

    contains(node) {
        return this.#element.contains(node);
    }

    focus() {
        this.#element.focus();
    }

    /** Merges the canvas's adjacent text nodes. */
    normalize() {
        this.#element.normalize();
    }

    /** The nearest matching ancestor inside the canvas. */
    closest(node, selector) {
        const foundElement = Canvas.elementOf(node)?.closest(selector);

        return foundElement && this.contains(foundElement) ? foundElement : null;
    }

    /** The nearest matching ancestor of the selection's anchor inside the canvas. */
    closestToSelection(selector) {
        const selection = window.getSelection();

        return selection && selection.rangeCount > 0 ? this.closest(selection.anchorNode, selector) : null;
    }

    /** The current selection's first range. */
    currentRange() {
        const selection = window.getSelection();

        return selection && selection.rangeCount > 0 ? selection.getRangeAt(0) : null;
    }

    /**
     * Where a range of the canvas starts and ends, counted in the characters of the text before each end, the pending-format markers
     * left out, so the offsets stand in the text the canvas commits.
     */
    offsetsOf(range) {
        if (!this.#element.querySelector(Canvas.TextLabelSelector)) {
            const before = document.createRange();
            before.selectNodeContents(this.#element);
            before.setEnd(range.startContainer, range.startOffset);
            const start = Canvas.#countOf(before.toString());

            return { start, end: start + Canvas.#countOf(range.toString()) };
        }

        return { start: this.#countBefore(range.startContainer, range.startOffset), end: this.#countBefore(range.endContainer, range.endOffset) };
    }

    // How many characters stand before a boundary point, a labeled text counted as the text it stands for and a point inside one at its end.
    #countBefore(container, offset) {
        const label = Canvas.elementOf(container)?.closest(Canvas.TextLabelSelector);
        const boundary = document.createRange();

        if (label && label !== this.#element && this.#element.contains(label)) {
            boundary.setStartAfter(label);
        } else {
            boundary.setStart(container, offset);
        }

        const walker = this.#walkCounted();
        let count = 0;

        for (let node = walker.nextNode(); node !== null; node = walker.nextNode()) {
            if (node === boundary.startContainer) {
                count += Canvas.#countOf(node.data.slice(0, boundary.startOffset));
                break;
            }

            if (boundary.comparePoint(node, 0) >= 0) {
                break;
            }

            count += Canvas.#countedLengthOf(node);
        }

        return count;
    }

    // Walks what the canvas counts, in document order: its texts, and each labeled text whole, the label drawn inside it passed over.
    #walkCounted() {
        return document.createTreeWalker(this.#element, NodeFilter.SHOW_TEXT | NodeFilter.SHOW_ELEMENT, {
            acceptNode: node => {
                if (node.nodeType === Node.ELEMENT_NODE) {
                    return node.matches(Canvas.TextLabelSelector) ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP;
                }

                return node.parentElement?.closest(Canvas.TextLabelSelector) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT;
            },
        });
    }

    // How many characters a text or a labeled text counts for.
    static #countedLengthOf(node) {
        return node.nodeType === Node.TEXT_NODE ? Canvas.#countOf(node.data) : Canvas.storedTextOf(node).length;
    }

    /** The range between two offsets counted as offsetsOf counts them, an offset past the text standing at its end. */
    rangeAt(start, end) {
        return this.#rangeBetween(start, end, false);
    }

    /**
     * The range over the characters between two offsets counted as offsetsOf counts them, starting in the text holding the first of them,
     * so it reaches back past nothing before them: a block's boundary, a line break or content that isn't text.
     */
    rangeOver(start, end) {
        return this.#rangeBetween(start, end, start < end);
    }

    // An offset where one text ends and the next begins stands at the end of the first, or at the start of the next where startsInNext.
    #rangeBetween(start, end, startsInNext) {
        const range = document.createRange();
        range.selectNodeContents(this.#element);
        range.collapse(false);

        const ends = [[start, startsInNext, bound => range.setStart(...bound)], [end, false, bound => range.setEnd(...bound)]];
        const walker = this.#walkCounted();
        let passed = 0;

        while (ends.length > 0 && walker.nextNode()) {
            const node = walker.currentNode;
            const count = Canvas.#countedLengthOf(node);

            while (ends.length > 0 && (ends[0][1] ? ends[0][0] < passed + count : ends[0][0] <= passed + count)) {
                const [offset, , place] = ends.shift();
                place(Canvas.#boundIn(node, Math.max(0, offset - passed)));
            }

            passed += count;
        }

        return range;
    }

    // Where a count of characters into a text or a labeled text stands: in the text, or before or after the labeled text, which no
    // boundary falls inside.
    static #boundIn(node, count) {
        if (node.nodeType === Node.TEXT_NODE) {
            return [node, Canvas.#indexAfter(node.data, count)];
        }

        const index = Array.prototype.indexOf.call(node.parentNode.childNodes, node);

        return [node.parentNode, count === 0 ? index : index + 1];
    }

    /** How many characters of a text the canvas counts, its pending-format markers left out. */
    static #countOf(text) {
        return text.replaceAll(Canvas.PendingMarker, '').length;
    }

    /** The index in a text just after the first characters the canvas counts in it, as many as given. */
    static #indexAfter(text, count) {
        let index = 0;

        for (let counted = 0; counted < count && index < text.length; index++) {
            if (text[index] !== Canvas.PendingMarker) {
                counted++;
            }
        }

        return index;
    }

    /** The innermost block holding the selection's anchor, falling back to the canvas's first block. */
    closestBlock() {
        this.#holdLooseContent();

        const selection = window.getSelection();
        const node = Canvas.elementOf((selection && selection.rangeCount > 0) ? selection.anchorNode : null);

        if (node && this.contains(node) && node !== this.#element) {
            const foundBlock = node.closest(Canvas.BlockSelector);
            // The canvas root can itself match the selector; it is the canvas, never a block.
            return foundBlock && foundBlock !== this.#element ? foundBlock : node;
        }

        return this.#element.querySelector(Canvas.BlockSelector) ?? this.#element;
    }

    /** The innermost blocks the selection touches. */
    selectedBlocks() {
        this.#holdLooseContent();

        const range = this.currentRange();
        if (!range) {
            return [];
        }

        if (range.collapsed) {
            const block = this.closestBlock();
            return block && block !== this.#element && block.matches?.(Canvas.BlockSelector) ? [block] : [];
        }

        const touchedBlocks = [...this.#element.querySelectorAll(Canvas.BlockSelector)]
            .filter(block => range.intersectsNode(block));

        return touchedBlocks.filter(block => !touchedBlocks.some(other => other !== block && block.contains(other)));
    }

    /**
     * Puts content standing loose at the canvas's top level, as typing into an empty canvas leaves it, into a paragraph
     * of its own wherever the selection touches it, so a command acting on blocks finds one there.
     * Each run of loose siblings becomes one paragraph, from the last to the first so the earlier runs keep their
     * places, and the selection is placed back over the same content.
     */
    #holdLooseContent() {
        const range = this.currentRange();

        if (!range || !this.contains(range.commonAncestorContainer)) {
            return;
        }

        const runs = this.#looseRuns().filter(run => run.some(node => range.intersectsNode(node)));

        if (runs.length === 0) {
            return;
        }

        const bounds = [[range.startContainer, range.startOffset], [range.endContainer, range.endOffset]];

        for (const run of runs.reverse()) {
            const index = [...this.#element.childNodes].indexOf(run[0]);
            const paragraph = document.createElement('p');
            run[0].before(paragraph);
            paragraph.append(...run);

            // A boundary on the canvas itself counts children, which the run now stands in one paragraph for.
            for (const bound of bounds) {
                const [container, offset] = bound;

                if (container === this.#element && offset > index) {
                    bound.splice(0, 2, ...(offset <= index + run.length ? [paragraph, offset - index] : [container, offset - run.length + 1]));
                }
            }
        }

        const restoredRange = document.createRange();
        restoredRange.setStart(...bounds[0]);
        restoredRange.setEnd(...bounds[1]);

        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(restoredRange);
    }

    /** The runs of adjacent top-level children no block holds, each with content beyond whitespace. */
    #looseRuns() {
        const runs = [];
        let run = [];

        for (const child of this.#element.childNodes) {
            if (child.nodeType === Node.TEXT_NODE || (child.nodeType === Node.ELEMENT_NODE && !child.matches(Canvas.BlockLikeSelector))) {
                run.push(child);
            } else if (run.length > 0) {
                runs.push(run);
                run = [];
            }
        }

        if (run.length > 0) {
            runs.push(run);
        }

        return runs.filter(found => found.some(node => node.nodeType !== Node.TEXT_NODE || node.textContent.trim() !== ''));
    }

    /** Moves what follows the range's start out of an element into a copy standing after it, and returns that copy. */
    split(element, range) {
        const tail = document.createRange();
        tail.setStart(range.startContainer, range.startOffset);
        tail.setEnd(element, element.childNodes.length);

        const followingElement = element.cloneNode(false);
        followingElement.removeAttribute('id');
        followingElement.append(tail.extractContents());
        element.after(followingElement);

        return followingElement;
    }

    /** Every text node the range covers at least partially, in document order. */
    textNodesIn(range) {
        const root = range.commonAncestorContainer;

        if (root.nodeType === Node.TEXT_NODE) {
            return [root];
        }

        const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
        const nodes = [];

        while (walker.nextNode()) {
            if (range.intersectsNode(walker.currentNode)) {
                nodes.push(walker.currentNode);
            }
        }

        return nodes;
    }

    /** Places the selection so it covers everything between two sibling nodes, inclusive. */
    selectBetween(firstNode, lastNode) {
        if (!firstNode || !lastNode) {
            return;
        }

        const selection = window.getSelection();
        if (!selection) {
            return;
        }

        const range = document.createRange();
        range.setStartBefore(firstNode);
        range.setEndAfter(lastNode);
        selection.removeAllRanges();
        selection.addRange(range);
    }

    /** Places a collapsed caret inside a node, right after the given offset. */
    placeCaret(node, offset) {
        const selection = window.getSelection();
        if (!selection) {
            return;
        }

        const range = document.createRange();
        range.setStart(node, offset);
        range.collapse(true);
        selection.removeAllRanges();
        selection.addRange(range);
    }

    /** The top-level block at a zero-based index. */
    blockAt(index) {
        return this.#element.children[index] ?? null;
    }

    /** Collapses the caret to the start of an element's content. */
    placeCaretAtStart(element) {
        const selection = window.getSelection();
        if (!selection) {
            return;
        }

        const caret = document.createRange();
        caret.selectNodeContents(element);
        caret.collapse(true);
        selection.removeAllRanges();
        selection.addRange(caret);
    }

    /** Collapses the caret to the end of an element's content. */
    placeCaretAtEnd(element) {
        const selection = window.getSelection();
        if (!selection) {
            return;
        }

        const caret = document.createRange();
        caret.selectNodeContents(element);
        caret.collapse(false);
        selection.removeAllRanges();
        selection.addRange(caret);
    }

    /** Selects a whole node inside the canvas. */
    selectNode(node) {
        const selection = window.getSelection();
        if (!selection || !this.contains(node)) {
            return;
        }

        const range = document.createRange();
        range.selectNode(node);
        selection.removeAllRanges();
        selection.addRange(range);
    }

    /** Selects the whole canvas. */
    selectAll() {
        const selection = window.getSelection();
        if (!selection) {
            return;
        }

        const everything = document.createRange();
        everything.selectNodeContents(this.#element);
        selection.removeAllRanges();
        selection.addRange(everything);
    }
}
