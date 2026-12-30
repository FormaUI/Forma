/**
 * AnchoredPopover — a popover in the top layer kept positioned against its anchor
 *
 * The handle measures the anchor, an element or a rectangle, applies the popover's position, and keeps
 * the two together for as long as the popover is open, within the part of the page the reader sees,
 * publishing the anchor's inline size on the popover as --forma-popover-anchor-inline-size and
 * the room on the side it takes as --forma-popover-available-block-size, which its content caps
 * its height by. The popover carries data-forma-placed while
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

/** The custom property a placement publishes the room on the side the popover takes as. */
const RoomProperty = '--forma-popover-available-block-size';

/** The attributes a placement writes on the popover. */
const PlacementAttributes = ['style', PlacedAttribute];

/**
 * @typedef {{ measure: () => DOMRectReadOnly, context: Element }} AnchorRectangle
 *   A rectangle the popover hangs from, measured in the viewport's coordinates at each placement, and the element whose direction it
 *   is read in, as a position in a field's text is in its field's.
 */

/**
 * @param {HTMLElement} target The popover.
 * @param {{
 *   anchor: Element | AnchorRectangle,
 *   keepsFocus?: boolean,
 *   side?: 'below' | 'above',
 *   align?: 'auto' | 'start' | 'end' | 'center',
 *   focusSelector?: string | null,
 *   opening?: { trigger?: Element | null, focus?: 'first' | 'last' | null } | null
 * }} options
 *   The element or the rectangle the popover hangs from, whether Tab moves between the popover's own controls, the side of the
 *   anchor the popover takes where there is room, flipping to the other where there isn't, which inline edge
 *   of the anchor the popover lines up with: its reading-start edge, its reading-end edge, the edge away from the
 *   nearer side of the viewport, or the anchor's middle, the controls an opening's focus lands on, every
 *   focusable control of the popover's where none are named, and the opening the popover shows with as it attaches, the
 *   trigger and the focus `open()` takes, so a .NET caller attaches and opens in one call.
 */
export function attach(target, options) {
    const popover = new AnchoredPopover(target, options);

    if (options.opening) {
        // An opening that throws leaves nothing attached, since its caller gets no handle to release.
        try {
            popover.open(options.opening.trigger ?? null, options.opening.focus ?? null);
        } catch (error) {
            popover.dispose();
            throw error;
        }
    }

    return popover;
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
    #contentObserver = null;
    #directionObserver = null;
    #scheduler = new FrameScheduler();
    /** The size the popover was last laid out at, as its resize observation saw it. */
    #laidOutSize = null;
    /** The size the last placement measured the popover at. */
    #placedSize = null;
    /** The room the last placement published, in whole pixels. */
    #publishedRoom = null;
    /** The height of the popover's content where nothing caps it at a room. */
    #contentHeight = null;
    /** Whether the content's own height can have changed since it was last measured. */
    #isContentChanged = true;

    constructor(popover, { anchor, keepsFocus = false, side = 'below', align = 'auto', focusSelector = null }) {
        this.#popover = popover;
        this.#anchor = anchor;
        this.#keepsFocus = keepsFocus;
        this.#side = side;
        this.#align = align;
        this.#focusSelector = focusSelector;
    }

    /** Places the popover again where it is open, as an anchor that is a rectangle moves with nothing scrolled or resized. */
    place() {
        if (this.#placement) {
            this.#schedule();
        }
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

        // Shown with no room published, the content is laid out at its own height before anything in it can have scrolled.
        this.#popover.style.removeProperty(RoomProperty);

        if (this.#popover.showPopover && !this.#popover.matches(':popover-open')) {
            this.#popover.showPopover();
        }

        this.#placement = new AbortController();
        const { signal } = this.#placement;
        const place = () => this.#schedule();

        // A scroll moves the anchor and changes nothing in the content, where a resize changes the viewport height the content falls
        // back to with no room published, and a font that loads changes the content's lines.
        const measureAgainAndPlace = () => {
            this.#isContentChanged = true;
            place();
        };

        // Captured, since scroll events from the anchor's scrolling ancestors do not bubble.
        addEventListener('scroll', place, { capture: true, passive: true, signal });
        addEventListener('resize', measureAgainAndPlace, { passive: true, signal });

        // A pinch zoom pans the visual viewport, and a phone's keyboard shrinks it, with nothing else scrolled or resized.
        visualViewport.addEventListener('scroll', place, { passive: true, signal });
        visualViewport.addEventListener('resize', measureAgainAndPlace, { passive: true, signal });
        document.fonts?.addEventListener('loadingdone', measureAgainAndPlace, { signal });

        // Laid out at a size its placement didn't measure, as its content grew, the popover is placed again; the first observation, made
        // once it has first been laid out, is the one that marks it placed. The size its placement measured, as capped content takes at
        // a new room, changes nothing in the content.
        this.#resizeObserver = new ResizeObserver(() => {
            const size = this.#measureSize();
            const placed = this.#placedSize;
            this.#laidOutSize = size;

            if (placed !== null && placed.width === size.width && placed.height === size.height) {
                place();
            } else {
                measureAgainAndPlace();
            }
        });
        this.#resizeObserver.observe(this.#popover);

        // Content drawn or changed inside the popover can change its own height at its room, which leaves its size as it was, where the
        // placement's own writes to the popover can't.
        this.#contentObserver = new MutationObserver(records => {
            if (records.some(record => record.target !== this.#popover || !PlacementAttributes.includes(record.attributeName))) {
                measureAgainAndPlace();
            }
        });
        this.#contentObserver.observe(this.#popover, { attributes: true, characterData: true, childList: true, subtree: true });

        // A direction can change while the popover is open with nothing resized or scrolled, so a change to any dir attribute places it again.
        this.#directionObserver = new MutationObserver(measureAgainAndPlace);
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
        this.#contentObserver?.disconnect();
        this.#contentObserver = null;
        this.#directionObserver?.disconnect();
        this.#directionObserver = null;
        this.#laidOutSize = null;
        this.#placedSize = null;
        this.#publishedRoom = null;
        this.#contentHeight = null;
        this.#isContentChanged = true;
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

    /** The part of the layout viewport the reader sees, in the coordinates an element's bounds are measured in. */
    #measureVisibleArea() {
        const { offsetLeft: left, offsetTop: top, width, height } = visualViewport;

        return { left, top, right: left + width, bottom: top + height };
    }

    #position() {
        const anchor = this.#anchor instanceof Element ? this.#anchor.getBoundingClientRect() : this.#anchor.measure();
        const anchorContext = this.#anchor instanceof Element ? this.#anchor : this.#anchor.context;
        const visible = this.#measureVisibleArea();

        // The anchor's width, which a popover that should read as its anchor's own, such as a field's list, keeps as its least.
        this.#popover.style.setProperty('--forma-popover-anchor-inline-size', `${Math.round(anchor.width)}px`);

        // The room on each side of the anchor, clear of the anchor and of the visible area's edge.
        const roomBelow = visible.bottom - anchor.bottom - 2 * Gap;
        const roomAbove = anchor.top - visible.top - 2 * Gap;

        // The side follows the content's own height, so an earlier placement's room never decides it.
        const isBelowAsked = this.#side !== 'above';
        let isBelow = this.#takesBelow(this.#measureContentHeight(), roomBelow, roomAbove);
        let size = this.#publishRoom(isBelow ? roomBelow : roomAbove);

        // Content that doesn't cap itself at the room, as a tooltip's doesn't, keeps the side asked for where it fits on neither.
        if (isBelow !== isBelowAsked && size.height > (isBelow ? roomBelow : roomAbove)) {
            isBelow = isBelowAsked;
            size = this.#publishRoom(isBelow ? roomBelow : roomAbove);
        }

        const { width, height } = size;
        this.#placedSize = size;
        const preferredInlineStart = this.#align === 'center'
            ? anchor.left + (anchor.width - width) / 2
            : this.#hangsFromLeftEdge(anchor, visible, Direction.isRightToLeft(anchorContext)) ? anchor.left : anchor.right - width;

        // A popover the visible area holds stands inside it; a wider one keeps its place in the window, so a pan brings the rest into view.
        const area = width + 2 * Gap <= visible.right - visible.left ? visible : { left: 0, right: document.documentElement.clientWidth };
        const inlineStart = Math.max(area.left + Gap, Math.min(preferredInlineStart, area.right - width - Gap));
        const blockStart = isBelow ? anchor.bottom + Gap : anchor.top - Gap - height;

        this.#popover.style.left = `${Math.round(inlineStart)}px`;
        this.#popover.style.top = `${Math.round(blockStart)}px`;

        // Placed at the size it was last laid out at, the popover stands where it stays until its size or its surroundings change.
        const laidOut = this.#laidOutSize;
        this.#popover.toggleAttribute(PlacedAttribute, laidOut !== null && laidOut.width === width && laidOut.height === height);
    }

    /**
     * Measures the height of the popover's content where nothing caps it at a room, leaving the room unpublished where it lays the
     * content out without one. Below its room, the popover stands at that height. At its room, the content is laid out again with no
     * room published where that height can have changed since it was measured and nothing in the content stands scrolled. Otherwise
     * the height is the larger of the one the popover stands at and the one it last had: a scroll changes no content, and that layout
     * would pull a scrolled list into the shorter range it gives, which WebKit and Firefox don't scroll back.
     */
    #measureContentHeight() {
        const laidOutHeight = this.#popover.offsetHeight;

        if (this.#publishedRoom === null || laidOutHeight < this.#publishedRoom) {
            this.#contentHeight = laidOutHeight;
            this.#isContentChanged = false;
        } else if (this.#isContentChanged
            && !AnchoredPopover.#isScrolled(this.#popover)
            && !AnchoredPopover.#holdsScrolledElement(this.#popover)) {
            this.#popover.style.removeProperty(RoomProperty);
            this.#contentHeight = this.#popover.offsetHeight;
            this.#isContentChanged = false;
        } else {
            this.#contentHeight = Math.max(this.#contentHeight ?? 0, laidOutHeight);
        }

        return this.#contentHeight;
    }

    /** Whether the element stands scrolled from where its content starts, on either axis. */
    static #isScrolled(element) {
        return element.scrollTop !== 0 || element.scrollLeft !== 0;
    }

    /** Whether any element the root holds stands scrolled, the elements of an open shadow root among them. */
    static #holdsScrolledElement(root) {
        for (const element of root.querySelectorAll('*')) {
            if (AnchoredPopover.#isScrolled(element) || (element.shadowRoot && AnchoredPopover.#holdsScrolledElement(element.shadowRoot))) {
                return true;
            }
        }

        return false;
    }

    /** Publishes the room the popover's content caps its height by, and measures the size the popover is laid out at with it. */
    #publishRoom(room) {
        this.#publishedRoom = Math.floor(Math.max(0, room));
        this.#popover.style.setProperty(RoomProperty, `${this.#publishedRoom}px`);

        return this.#measureSize();
    }

    /**
     * Whether the popover takes the room below the anchor: the side asked for where the popover fits there, the other
     * where it fits there alone, and where it fits on neither, the side with more room, the side asked for on a tie.
     */
    #takesBelow(height, roomBelow, roomAbove) {
        const isBelowAsked = this.#side !== 'above';
        const [askedRoom, otherRoom] = isBelowAsked ? [roomBelow, roomAbove] : [roomAbove, roomBelow];
        const takesAsked = height <= askedRoom || (height > otherRoom && askedRoom >= otherRoom);

        return takesAsked === isBelowAsked;
    }

    /**
     * Whether the popover's left edge meets the anchor's left edge, extending rightward, or its right edge meets
     * the anchor's right edge, extending leftward. The reading-start and reading-end edges mirror in right-to-left
     * text, the anchor's computed direction read at each placement; the automatic choice extends toward the wider side
     * of the visible area, and from dead center toward the reading start.
     */
    #hangsFromLeftEdge(anchorBounds, visibleArea, isRightToLeft) {
        switch (this.#align) {
            case 'start':
                return !isRightToLeft;
            case 'end':
                return isRightToLeft;
            default: {
                const anchorCenter = (anchorBounds.left + anchorBounds.right) / 2;
                const visibleCenter = (visibleArea.left + visibleArea.right) / 2;

                return anchorCenter === visibleCenter ? isRightToLeft : anchorCenter < visibleCenter;
            }
        }
    }
}
