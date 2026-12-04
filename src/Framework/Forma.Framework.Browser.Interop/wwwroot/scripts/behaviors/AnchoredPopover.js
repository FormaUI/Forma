/**
 * AnchoredPopover — a popover in the top layer kept positioned against its anchor
 *
 * The handle measures the anchor, applies the popover's position, and keeps the two
 * together for as long as the popover is open, publishing the anchor's inline size on the
 * popover as --forma-popover-anchor-inline-size. The popover carries data-forma-placed while
 * it stands where its last placement put it at the size it was last laid out at, so one whose
 * size or surroundings changed loses the mark until it is placed again.
 */

import { FocusHeirs } from '../focus/FocusHeirs.js';
import { FocusSurface } from '../focus/FocusSurface.js';
import { TabOrder } from '../focus/TabOrder.js';
import { Direction } from '../../../core/scripts/Direction.js';
import { FrameScheduler } from '../../../core/scripts/FrameScheduler.js';

/** Distance between the anchor and the popover. */
const Gap = 4;

/** The attribute a popover carries while it stands where its last placement put it. */
const PlacedAttribute = 'data-forma-placed';

/**
 * @param {HTMLElement} target The popover.
 * @param {{
 *   anchor: HTMLElement,
 *   keepsFocus?: boolean,
 *   side?: 'below' | 'above',
 *   align?: 'auto' | 'start' | 'end' | 'center',
 *   focusSelector?: string | null
 * }} options
 *   The element the popover hangs from, whether Tab moves between the popover's own controls, the side of the
 *   anchor the popover takes where there is room, flipping to the other where there isn't, which inline edge
 *   of the anchor the popover lines up with: its reading-start edge, its reading-end edge, the edge away from the
 *   nearer side of the viewport, or the anchor's middle, and the controls an opening's focus lands on, every
 *   focusable control of the popover's where none are named.
 */
export function attach(target, options) {
    return new AnchoredPopover(target, options);
}

class AnchoredPopover {
    #popover;
    #anchor;
    #keepsFocus;
    #side;
    #align;
    #focusSelector;
    #trigger = null;
    #placement = null;
    #resizeObserver = null;
    #directionObserver = null;
    #scheduler = new FrameScheduler();
    /** The size the popover was last laid out at, as its resize observation saw it. */
    #laidOutSize = null;

    constructor(popover, { anchor, keepsFocus = false, side = 'below', align = 'auto', focusSelector = null }) {
        this.#popover = popover;
        this.#anchor = anchor;
        this.#keepsFocus = keepsFocus;
        this.#side = side;
        this.#align = align;
        this.#focusSelector = focusSelector;
    }

    /**
     * Shows the popover and keeps it positioned against its anchor until closed, holding the trigger focus returns to, and
     * lands the focus on the first or the last of the controls it lands on where `focus` names one.
     * @param {Element | null} trigger
     * @param {'first' | 'last' | null} focus
     */
    open(trigger = null, focus = null) {
        this.close();
        this.#trigger = trigger;

        if (this.#popover.showPopover && !this.#popover.matches(':popover-open')) {
            this.#popover.showPopover();
        }

        this.#placement = new AbortController();
        const { signal } = this.#placement;
        const place = () => this.#schedule();

        // Captured, since scroll events from the anchor's scrolling ancestors do not bubble.
        addEventListener('scroll', place, { capture: true, passive: true, signal });
        addEventListener('resize', place, { passive: true, signal });

        // Laid out at a size its placement didn't measure, as its content grew, the popover is placed again; the first observation, made
        // once it has first been laid out, is the one that marks it placed.
        this.#resizeObserver = new ResizeObserver(() => {
            this.#laidOutSize = this.#measureSize();
            place();
        });
        this.#resizeObserver.observe(this.#popover);

        // A direction can change while the popover is open with nothing resized or scrolled, so a change to any dir attribute places it again.
        this.#directionObserver = new MutationObserver(place);
        this.#directionObserver.observe(document.documentElement, { attributes: true, attributeFilter: ['dir'], subtree: true });

        if (this.#keepsFocus) {
            const tabOrder = new TabOrder(new FocusSurface(this.#popover), { wrap: true });
            signal.addEventListener('abort', () => tabOrder.dispose(), { once: true });
        }

        this.#position();

        // In the same task as the popover shows, so no key the reader presses next can come before the focus lands.
        if (focus !== null) {
            const surface = new FocusSurface(this.#popover);
            const selector = this.#focusSelector ?? undefined;
            (focus === 'last' ? surface.lastControl(selector) : surface.firstControl(selector))?.focus({ preventScroll: true });
        }
    }

    /** Hides the popover and releases the listeners held for it, first returning to the trigger, when asked, a focus inside it or one fallen to the page. */
    close(returnsFocus = false) {
        // WebKit focuses no button it presses, so a press inside leaves the focus on the page, which returns as a focus inside does.
        const focused = document.activeElement;

        if (returnsFocus && this.#trigger && (focused === null || focused === document.body || this.#popover.contains(focused))) {
            // Focused where it stands, so a trigger in a sticky part leaves its scroller in place; a trigger a surface took away
            // meanwhile, as a list removing the item a command in the popover ran on, hands it to the heir that surface names.
            if (this.#trigger.isConnected) {
                this.#trigger.focus({ preventScroll: true });
            } else {
                FocusHeirs.handOn(this.#trigger);
            }
        }

        this.#scheduler.cancel();
        this.#placement?.abort();
        this.#placement = null;
        this.#resizeObserver?.disconnect();
        this.#resizeObserver = null;
        this.#directionObserver?.disconnect();
        this.#directionObserver = null;
        this.#laidOutSize = null;
        this.#popover.removeAttribute(PlacedAttribute);

        if (this.#popover.hidePopover && this.#popover.matches(':popover-open')) {
            this.#popover.hidePopover();
        }
    }

    dispose() {
        this.close();
    }

    // A placement waiting for the next frame leaves the popover where it no longer belongs until it runs.
    #schedule() {
        this.#popover.removeAttribute(PlacedAttribute);
        this.#scheduler.request(() => this.#position());
    }

    #measureSize() {
        return { width: this.#popover.offsetWidth, height: this.#popover.offsetHeight };
    }

    #position() {
        const anchor = this.#anchor.getBoundingClientRect();
        const { width, height } = this.#measureSize();

        const preferredInlineStart = this.#align === 'center'
            ? anchor.left + (anchor.width - width) / 2
            : this.#hangsFromLeftEdge(anchor, Direction.isRightToLeft(this.#anchor)) ? anchor.left : anchor.right - width;
        const inlineStart = Math.max(Gap, Math.min(preferredInlineStart, innerWidth - width - Gap));

        const below = anchor.bottom + Gap;
        const above = anchor.top - height - Gap;
        const fitsBelow = below + height <= innerHeight;
        const fitsAbove = above >= Gap;
        const blockStart = this.#side === 'above'
            ? fitsAbove || !fitsBelow ? above : below
            : fitsBelow || !fitsAbove ? below : above;

        this.#popover.style.left = `${Math.round(inlineStart)}px`;
        this.#popover.style.top = `${Math.round(blockStart)}px`;

        // The anchor's width, which a popover that should read as its anchor's own, such as a field's list, keeps as its least.
        this.#popover.style.setProperty('--forma-popover-anchor-inline-size', `${Math.round(anchor.width)}px`);

        // Placed at the size it was last laid out at, the popover stands where it stays until its size or its surroundings change.
        const laidOut = this.#laidOutSize;
        this.#popover.toggleAttribute(PlacedAttribute, laidOut !== null && laidOut.width === width && laidOut.height === height);
    }

    /**
     * Whether the popover's left edge meets the anchor's left edge, extending rightward, or its right edge meets
     * the anchor's right edge, extending leftward. The reading-start and reading-end edges mirror in right-to-left
     * text, the anchor's computed direction read at each placement; the automatic choice extends toward the wider side
     * of the viewport, and from dead center toward the reading start.
     */
    #hangsFromLeftEdge(anchorBounds, isRightToLeft) {
        switch (this.#align) {
            case 'start':
                return !isRightToLeft;
            case 'end':
                return isRightToLeft;
            default: {
                const anchorCenter = (anchorBounds.left + anchorBounds.right) / 2;
                const viewportCenter = innerWidth / 2;

                return anchorCenter === viewportCenter ? isRightToLeft : anchorCenter < viewportCenter;
            }
        }
    }
}
