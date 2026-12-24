/**
 * InlineFormatter — the inline formatting engine: tag marks, styled spans, and their removal.
 *
 * Each operation extracts the selected range, rewrites the fragment, and reinserts it.
 * Extraction splits any element the selection only partly covers.
 */

import { Canvas } from './Canvas.js';
import { Fragments } from './Fragments.js';

export class InlineFormatter {
    /** The pending-format marker, which the canvas leaves out of the offsets it counts. */
    static PendingMarker = Canvas.PendingMarker;

    /** An inline wrapper holding pending-format markers alone, as markup. */
    static #ArmedWrapper = /<(b|strong|i|em|u|s|strike|del|sub|sup|code|span)(?:\s[^>]*)?>(\uFEFF+)<\/\1>/g;

    /** Strips pending-format markers and the wrappers armed around them from outgoing HTML. */
    static stripMarkers(html) {
        let out = html ?? '';

        // A wrapper armed inside another leaves its marker to the outer one, which then holds markers alone too.
        let before;
        do {
            before = out;
            out = out.replace(InlineFormatter.#ArmedWrapper, '$2');
        } while (out !== before);

        return out.replaceAll(InlineFormatter.PendingMarker, '');
    }

    /** The tag each mark writes. */
    static #MarkTag = {
        bold: 'b',
        italic: 'i',
        underline: 'u',
        strike: 's',
        subscript: 'sub',
        superscript: 'sup',
        code: 'code',
    };

    /** Every spelling of each mark the canvas may already hold. */
    static #MarkSelector = {
        bold: 'b, strong',
        italic: 'i, em',
        underline: 'u',
        strike: 's, strike, del',
        subscript: 'sub',
        superscript: 'sup',
        code: 'code',
    };

    static #AllMarksSelector = 'b, strong, i, em, u, s, strike, del, sub, sup, code';

    /** The style properties formatting writes, and what a format sweep therefore clears. */
    static #FormattingProperties = [
        'color', 'background-color', 'font-family', 'font-size',
        'font-weight', 'font-style', 'text-decoration', 'line-height',
    ];

    #canvas;

    constructor(canvas) {
        this.#canvas = canvas;
    }

    /** Toggles an inline mark over the selection, or arms it at a collapsed caret for the next typed text. */
    toggle(mark) {
        const tag = InlineFormatter.#MarkTag[mark];
        const selector = InlineFormatter.#MarkSelector[mark];
        const range = this.#canvas.currentRange();

        if (!tag || !range) {
            return;
        }

        if (range.collapsed) {
            this.#toggleAtCaret(range, tag, selector);
            return;
        }

        const isActive = this.#isFullyMarked(range, selector);

        if (isActive) {
            this.#isolate(range, holder => holder.matches(selector));
        }

        const fragment = range.extractContents();

        this.#unwrapIn(fragment, selector);

        if (!isActive) {
            this.#wrapRuns(fragment, () => document.createElement(tag));
        }

        this.#reinsert(range, fragment);
    }

    /** Applies one style property over the selection, or arms it at a collapsed caret; an empty value only clears. */
    applyStyle(property, value) {
        const range = this.#canvas.currentRange();
        if (!range) {
            return;
        }

        if (range.collapsed) {
            if (value) {
                const pendingSpan = document.createElement('span');
                pendingSpan.style.setProperty(property, value);
                this.#armPending(range, pendingSpan);
            }
            return;
        }

        this.#isolate(range, holder => Boolean(holder.style?.getPropertyValue(property)));

        const fragment = range.extractContents();

        for (const styledElement of fragment.querySelectorAll('[style]')) {
            styledElement.style.removeProperty(property);
            this.#dropIfBareSpan(styledElement);
        }

        if (value) {
            this.#wrapRuns(fragment, () => {
                const span = document.createElement('span');
                span.style.setProperty(property, value);
                return span;
            });
        }

        this.#reinsert(range, fragment);
    }

    /** Strips every inline mark and formatting style from the selection. */
    clearFormatting() {
        const range = this.#canvas.currentRange();
        if (!range || range.collapsed) {
            return;
        }

        this.#isolate(range, holder => holder.matches(InlineFormatter.#AllMarksSelector)
            || InlineFormatter.#FormattingProperties.some(property => Boolean(holder.style?.getPropertyValue(property))));

        const fragment = range.extractContents();

        this.#unwrapIn(fragment, InlineFormatter.#AllMarksSelector);

        for (const styledElement of fragment.querySelectorAll('[style]')) {
            for (const property of InlineFormatter.#FormattingProperties) {
                styledElement.style.removeProperty(property);
            }
            this.#dropIfBareSpan(styledElement);
        }

        this.#reinsert(range, fragment);
    }

    /** The style properties declared inline on what a range holds and on the canvas's elements around it. */
    declaredPropertiesOf(range) {
        const elements = [...range.cloneContents().querySelectorAll('[style]')];

        for (const boundary of [range.startContainer, range.endContainer]) {
            for (let element = Canvas.elementOf(boundary); element && element !== this.#canvas.element; element = element.parentElement) {
                elements.push(element);
            }
        }

        return new Set(elements.flatMap(element => InlineFormatter.#declaredPropertiesOn(element)));
    }

    /**
     * Takes out of each styled element a range touches whose style differs from the one it held before the declarations that
     * change nothing it shows, other than the properties kept, then drops a style left empty and a span left bare.
     */
    dropRedundantStyles(range, keptProperties, stylesBefore) {
        const styledElements = [...this.#canvas.element.querySelectorAll('[style]')]
            .filter(element => range.intersectsNode(element) && stylesBefore.get(element) !== element.getAttribute('style'));

        for (const styledElement of styledElements) {
            const declared = styledElement.getAttribute('style');
            let isChanged = false;

            for (const property of InlineFormatter.#declaredPropertiesOn(styledElement).filter(property => !keptProperties.has(property))) {
                const shown = getComputedStyle(styledElement).getPropertyValue(property);
                const value = styledElement.style.getPropertyValue(property);
                const priority = styledElement.style.getPropertyPriority(property);
                styledElement.style.removeProperty(property);

                if (getComputedStyle(styledElement).getPropertyValue(property) === shown) {
                    isChanged = true;
                } else {
                    styledElement.style.setProperty(property, value, priority);
                }
            }

            // An element whose every declaration shows keeps them as they were written.
            if (!isChanged) {
                styledElement.setAttribute('style', declared);
            } else if (!styledElement.getAttribute('style')?.trim()) {
                styledElement.removeAttribute('style');
            }

            this.#dropIfBareSpan(styledElement);
        }
    }

    /** Removes every pending-format marker, dissolving wrappers nothing was ever typed into. */
    clearPendingMarkers() {
        const walker = document.createTreeWalker(this.#canvas.element, NodeFilter.SHOW_TEXT);
        const carriers = [];

        while (walker.nextNode()) {
            if (walker.currentNode.data.includes(InlineFormatter.PendingMarker)) {
                carriers.push(walker.currentNode);
            }
        }

        // Each marker is deleted where it stands, so a range in the node, the selection among them, keeps its place in the text after it.
        for (const node of carriers) {
            for (let index = node.data.indexOf(InlineFormatter.PendingMarker); index !== -1; index = node.data.indexOf(InlineFormatter.PendingMarker, index)) {
                node.deleteData(index, 1);
            }

            let shell = node.parentElement;
            if (node.data === '') {
                node.remove();
            }

            while (shell && shell !== this.#canvas.element
                && shell.childNodes.length === 0
                && shell.matches(`${InlineFormatter.#AllMarksSelector}, span`)) {
                const above = shell.parentElement;
                shell.remove();
                shell = above;
            }
        }
    }

    /**
     * Splits every matching element that wholly contains the range into halves around it,
     * then widens the range to the piece left holding exactly the covered content. Extraction
     * only splits elements between its boundaries, so a container has to be split by hand.
     */
    #isolate(range, matches) {
        let holder = this.#getContainingElement(range.commonAncestorContainer, matches);

        while (holder) {
            const tail = document.createRange();
            tail.setStart(range.endContainer, range.endOffset);
            tail.setEnd(holder, holder.childNodes.length);
            const after = tail.extractContents();
            if (Fragments.hasContent(after)) {
                const tailClone = holder.cloneNode(false);
                tailClone.appendChild(after);
                holder.after(tailClone);
            }

            const head = document.createRange();
            head.setStart(holder, 0);
            head.setEnd(range.startContainer, range.startOffset);
            const before = head.extractContents();
            if (Fragments.hasContent(before)) {
                const headClone = holder.cloneNode(false);
                headClone.appendChild(before);
                holder.before(headClone);
            }

            range.selectNode(holder);
            holder = this.#getContainingElement(holder.parentNode, matches);
        }
    }

    /** The nearest matching ancestor inside the canvas. */
    #getContainingElement(node, matches) {
        for (let element = Canvas.elementOf(node); element && element !== this.#canvas.element; element = element.parentElement) {
            if (matches(element)) {
                return element;
            }
        }

        return null;
    }

    /** Whether every character the range covers already sits inside the mark. */
    #isFullyMarked(range, selector) {
        const meaningfulNodes = this.#canvas.textNodesIn(range)
            .filter(node => node.data.replaceAll(InlineFormatter.PendingMarker, '').trim() !== '');

        if (meaningfulNodes.length === 0) {
            return this.#canvas.closest(range.startContainer, selector) !== null;
        }

        return meaningfulNodes.every(node => this.#canvas.closest(node, selector) !== null);
    }

    /** At a collapsed caret: leave the mark for what is typed next, or step typing out of the one the caret is in. */
    #toggleAtCaret(range, tag, selector) {
        const inside = this.#canvas.closest(range.startContainer, selector);

        if (!inside) {
            this.#armPending(range, document.createElement(tag));
            return;
        }

        // The rest of the mark past the caret moves into a clone after it, and typing resumes between the halves.
        const tail = document.createRange();
        tail.setStart(range.startContainer, range.startOffset);
        tail.setEnd(inside, inside.childNodes.length);
        const restFragment = tail.extractContents();

        // The caret may have sat inside further marks nested in this one; those survive for the next typed text.
        const nestedWrappers = [];
        for (let node = Canvas.elementOf(range.startContainer); node && node !== inside; node = node.parentElement) {
            if (node.matches(InlineFormatter.#AllMarksSelector)) {
                nestedWrappers.push(node.cloneNode(false));
            }
        }

        const marker = document.createTextNode(InlineFormatter.PendingMarker);
        let outermostNode = marker;
        for (const wrapper of nestedWrappers) {
            wrapper.appendChild(outermostNode);
            outermostNode = wrapper;
        }

        inside.after(outermostNode);

        if (Fragments.hasContent(restFragment)) {
            const tailClone = inside.cloneNode(false);
            tailClone.appendChild(restFragment);
            outermostNode.after(tailClone);
        }

        if (inside.childNodes.length === 0) {
            inside.remove();
        }

        this.#canvas.placeCaret(marker, 1);
    }

    /** Arms a wrapper at the caret so the next typed text lands inside it. */
    #armPending(range, wrapper) {
        const marker = document.createTextNode(InlineFormatter.PendingMarker);
        wrapper.appendChild(marker);
        range.insertNode(wrapper);
        this.#canvas.placeCaret(marker, 1);
    }

    /** Unwraps every element the selector matches inside a fragment, keeping its content. */
    #unwrapIn(root, selector) {
        for (const foundElement of root.querySelectorAll(selector)) {
            foundElement.replaceWith(...foundElement.childNodes);
        }
    }

    /** The style properties an element declares inline. */
    static #declaredPropertiesOn(element) {
        return Array.from({ length: element.style.length }, (_, index) => element.style.item(index));
    }

    /** Drops a span that lost its last style and carries nothing else, keeping its content. */
    #dropIfBareSpan(element) {
        if (element.tagName === 'SPAN' && !element.getAttribute('style')?.trim() && element.attributes.length <= 1) {
            element.replaceWith(...element.childNodes);
        }
    }

    /**
     * Wraps each run of consecutive inline content in a fresh wrapper, recursing into anything
     * block-like, so a selection spanning paragraphs marks the text inside each block.
     */
    #wrapRuns(container, makeWrapper) {
        let run = [];

        const flush = () => {
            const isMeaningful = run.some(node => node.nodeType !== Node.TEXT_NODE || node.data.length > 0);
            if (run.length > 0 && isMeaningful) {
                const wrapper = makeWrapper();
                container.insertBefore(wrapper, run[0]);
                for (const node of run) {
                    wrapper.appendChild(node);
                }
            }
            run = [];
        };

        for (const child of [...container.childNodes]) {
            if (child.nodeType === Node.ELEMENT_NODE && child.matches(Canvas.BlockLikeSelector)) {
                flush();
                this.#wrapRuns(child, makeWrapper);
            } else {
                run.push(child);
            }
        }

        flush();
    }

    /** What an element with no text holds that makes it content, never a shell. */
    static #ContentSelector = 'br, img, video, audio, iframe, object, embed, hr';

    /** Puts a rewritten fragment back where it came from, selects it, and sweeps the shells extraction left empty. */
    #reinsert(range, fragment) {
        const firstChild = fragment.firstChild;
        const lastChild = fragment.lastChild;

        // Extraction leaves its shells in the element the range collapsed into, so the sweep reaches nothing outside it.
        const container = range.commonAncestorContainer;
        const splitElement = container.nodeType === Node.ELEMENT_NODE ? container : container.parentElement ?? this.#canvas.element;

        range.insertNode(fragment);

        const sweep = `${InlineFormatter.#AllMarksSelector}, span, ${Canvas.BlockSelector}`;
        for (const shell of splitElement.querySelectorAll(sweep)) {
            if (shell.textContent === '' && !shell.querySelector(InlineFormatter.#ContentSelector)) {
                shell.remove();
            }
        }

        this.#canvas.selectBetween(firstChild, lastChild);
    }
}
