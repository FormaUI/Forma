/**
 * ScrollContainer — a scroll container along one axis: where its content stands, and moving it
 */

import { Direction } from '../../../core/scripts/Direction.js';

/**
 * @typedef {{
 *   canScrollBack: boolean, canScrollForward: boolean,
 *   frozenExtent: number, cornerExtent: number, viewportExtent: number | null,
 * }} ScrollState
 */

export class ScrollContainer {
    #element;
    #isBlock;

    /**
     * @param {HTMLElement} element The scroll container.
     * @param {'inline' | 'block'} axis The axis its content moves along.
     */
    constructor(element, axis = 'inline') {
        this.#element = element;
        this.#isBlock = axis === 'block';
    }

    /** Whether the content overflows the container along its axis. */
    get isScrollable() {
        return this.#slack() > 1;
    }

    /** How far the content stands from its start along the axis. */
    get offset() {
        return this.#isBlock ? this.#element.scrollTop : Math.abs(this.#element.scrollLeft);
    }

    /**
     * Measures where the content stands.
     * @param {{ frozenSelector?: string | null, viewportExtent?: boolean }} options
     * @returns {ScrollState}
     */
    measure({ frozenSelector = null, viewportExtent = false } = {}) {
        const offset = this.offset;
        const slack = this.#slack();
        const region = frozenSelector ? this.#frozenRegion(frozenSelector) : { extent: 0, corner: 0 };

        return {
            canScrollBack: slack > 1 && offset > 1,
            canScrollForward: slack > 1 && offset < slack - 1,
            frozenExtent: region.extent,
            cornerExtent: region.corner,
            viewportExtent: viewportExtent ? (this.#isBlock ? this.#element.clientHeight : this.#element.clientWidth) : null,
        };
    }

    /**
     * Moves the content one step in the direction and returns whether it started moving.
     * @param {-1 | 1} direction -1 toward the start, 1 toward the end.
     * @param {{ stops?: string | null, frozenSelector?: string | null }} options The selectors of the stops and of the frozen parts.
     */
    step(direction, { stops = null, frozenSelector = null } = {}) {
        const positions = stops ? this.#stopPositions(stops) : [];

        if (positions.length === 0) {
            this.#moveByPage(direction);
            return true;
        }

        const inset = frozenSelector ? this.#frozenRegion(frozenSelector).extent : 0;
        const offset = this.offset;
        const target = direction > 0
            ? positions.find(position => position - inset > offset + 1)
            : positions.findLast(position => position - inset < offset - 1);
        const destination = target === undefined
            ? (direction > 0 ? this.#slack() : 0)
            : Math.min(this.#slack(), Math.max(0, target - inset));

        if (Math.abs(destination - offset) < 1) {
            return false;
        }

        this.#scrollTo(destination, 'smooth');

        return true;
    }

    /**
     * Moves the content by the distance and returns whether it moved.
     * @param {number} distance Pixels toward the end, or toward the start where negative.
     */
    moveBy(distance) {
        const offset = this.offset;
        const nextOffset = Math.max(0, Math.min(this.#slack(), offset + distance));

        if (Math.abs(nextOffset - offset) < 1) {
            return false;
        }

        this.#scrollTo(nextOffset, 'instant');

        return true;
    }

    /**
     * Moves the content the least distance that brings the element into view along the axis, past the frozen parts, its start
     * first where it is longer than the view, and returns whether it moved.
     * @param {Element} element An element of the content.
     * @param {{ frozenSelector?: string | null }} options The selector of the frozen parts.
     */
    reveal(element, { frozenSelector = null } = {}) {
        const box = this.#element.getBoundingClientRect();
        const rect = element.getBoundingClientRect();
        const inset = frozenSelector ? this.#frozenRegion(frozenSelector).extent : 0;
        const isMirrored = this.#isMirrored();
        const start = this.#isBlock ? rect.top - box.top : isMirrored ? box.right - rect.right : rect.left - box.left;
        const end = this.#isBlock ? rect.bottom - box.top : isMirrored ? box.right - rect.left : rect.right - box.left;
        const viewEnd = this.#isBlock ? this.#element.clientHeight : this.#element.clientWidth;
        const offset = this.offset;
        const startDistance = start - inset;
        const endDistance = end - viewEnd;

        // An offset aligning one of the element's edges is rounded so that edge lands inside the view, since a browser may keep
        // the offset in whole pixels.
        const target = startDistance < 0 || (endDistance > 0 && startDistance < endDistance)
            ? Math.floor(offset + startDistance)
            : endDistance > 0 ? Math.ceil(offset + endDistance) : offset;
        const nextOffset = Math.max(0, Math.min(this.#slack(), target));

        if (nextOffset === offset) {
            return false;
        }

        this.#scrollTo(nextOffset, 'instant');

        return true;
    }

    #isMirrored() {
        return !this.#isBlock && Direction.isRightToLeft(this.#element);
    }

    #slack() {
        return this.#isBlock
            ? this.#element.scrollHeight - this.#element.clientHeight
            : this.#element.scrollWidth - this.#element.clientWidth;
    }

    #scrollTo(position, behavior) {
        if (this.#isBlock) {
            this.#element.scrollTo({ top: position, behavior });
        } else {
            this.#element.scrollTo({ left: this.#isMirrored() ? -position : position, behavior });
        }
    }

    #moveByPage(direction) {
        if (this.#isBlock) {
            this.#element.scrollBy({ top: this.#element.clientHeight * 0.8 * direction, behavior: 'smooth' });
            return;
        }

        const distance = this.#element.clientWidth * 0.8 * direction;

        this.#element.scrollBy({ left: this.#isMirrored() ? -distance : distance, behavior: 'smooth' });
    }

    /** The distinct starts of the stops along the axis, sorted. */
    #stopPositions(selector) {
        const box = this.#element.getBoundingClientRect();
        const offset = this.offset;
        const isMirrored = this.#isMirrored();
        const starts = new Set();

        for (const stop of this.#element.querySelectorAll(selector)) {
            const rect = stop.getBoundingClientRect();
            const start = this.#isBlock ? rect.top - box.top : isMirrored ? box.right - rect.right : rect.left - box.left;
            starts.add(Math.round(start + offset));
        }

        return [...starts].sort((first, second) => first - second);
    }

    /** How far the frozen parts reach along the axis and across it. */
    #frozenRegion(selector) {
        const box = this.#element.getBoundingClientRect();
        const isRightToLeft = Direction.isRightToLeft(this.#element);
        const inlineEnd = rect => isRightToLeft ? box.right - rect.left : rect.right - box.left;
        const blockEnd = rect => rect.bottom - box.top;
        const along = this.#isBlock ? blockEnd : inlineEnd;
        const across = this.#isBlock ? inlineEnd : blockEnd;
        let extent = 0;
        let corner = Infinity;

        for (const part of this.#element.querySelectorAll(selector)) {
            const rect = part.getBoundingClientRect();
            extent = Math.max(extent, along(rect));
            corner = Math.min(corner, across(rect));
        }

        return { extent: Math.round(extent), corner: extent > 0 ? Math.round(corner) : 0 };
    }
}
