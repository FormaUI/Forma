/**
 * SelectionFollower — an element kept beside the text selection inside its owner, holding focus while it shows
 *
 * While the element has focus, and only then, it is an active registration on the input router, so
 * Escape returns focus to its owner through the router's ordering: a drag of its handle in flight
 * stands above it and takes the key first, and a popup opened over it takes the key instead. The
 * press that drags its handle and the arrow keys on it are routes on the router, declared on the
 * element, so a host's remapping reaches them.
 */

import { attach as attachDragGesture } from '../../forma/browser/scripts/behaviors/DragGesture.js';
import { FocusSurface } from '../../forma/browser/scripts/focus/FocusSurface.js';
import { TabOrder } from '../../forma/browser/scripts/focus/TabOrder.js';
import { FrameScheduler } from '../../forma/core/scripts/FrameScheduler.js';
import { register } from '../../forma/input/scripts/InputRouter.js';

/** Space kept between the element and the selection, and between the element and the viewport's edge. */
const Gap = 8;

/** How far an arrow key on the handle moves the element. */
const Nudge = 8;

/** The arrow keys on the handle, the way each moves the element, and the action it is routed as. */
const Nudges = [
    { action: 'selection-bar.move-up', key: 'ArrowUp', step: { x: 0, y: -Nudge } },
    { action: 'selection-bar.move-down', key: 'ArrowDown', step: { x: 0, y: Nudge } },
    { action: 'selection-bar.move-left', key: 'ArrowLeft', step: { x: -Nudge, y: 0 } },
    { action: 'selection-bar.move-right', key: 'ArrowRight', step: { x: Nudge, y: 0 } },
];

/**
 * @param {HTMLElement} target The element that follows the selection.
 * @param {HTMLElement | null} owner The element whose selections the target follows; any selection when null.
 * @param {{
 *   activeClass?: string,
 *   placement?: 'above' | 'below',
 *   handleSelector?: string,
 *   requiresOwner?: boolean
 * }} options
 */
export function attach(target, owner = null, options = {}) {
    return new SelectionFollower(target, owner, options);
}

class SelectionFollower {
    #target;
    #owner;
    #requiresOwner;
    #activeClass;
    #placement;
    #handleSelector;
    #gesture = null;
    #registration;
    #resizeObserver = null;
    #controller = new AbortController();
    #isDisposed = false;

    /** Where the last update put the element before the offset the user gave it. */
    #base = { left: 0, top: 0 };

    /** The displacement the user dragged or keyed the element to, kept across selections. */
    #offset = { x: 0, y: 0 };

    #dragOrigin = null;
    #scheduler = new FrameScheduler();

    constructor(target, owner = null, options = {}) {
        this.#target = target;
        this.#owner = owner;
        this.#requiresOwner = options?.requiresOwner ?? false;
        this.#activeClass = options?.activeClass ?? 'forma-selection-follower-active';
        this.#placement = options?.placement ?? 'below';
        this.#handleSelector = options?.handleSelector ?? null;

        const { signal } = this.#controller;

        const tabOrder = new TabOrder(new FocusSurface(target), { wrap: true });
        signal.addEventListener('abort', () => tabOrder.dispose(), { once: true });

        // Active from focus-in to focus-out, and only with an owner to return focus to. Each handler checks its binding's predicate
        // again, since a host's remap of the action replaces the binding.
        const isOnHandle = event => event.target.closest(this.#handleSelector) !== null;
        this.#registration = register(target, {
            escape: 'dismiss',
            pressAway: 'ignore',
            onDismiss: () => this.#owner?.focus(),
            routes: this.#handleSelector ? Nudges.map(({ action, key, step }) => ({
                action,
                bindings: [{ type: 'keydown', key, when: isOnHandle }],
                handle: event => {
                    if (isOnHandle(event)) {
                        this.#nudge(step);
                    }
                },
            })) : [],
        });
        target.addEventListener('focusin', () => {
            if (this.#owner) {
                this.#registration.activate();
            }
        }, { signal });
        target.addEventListener('focusout', event => {
            if (!(event.relatedTarget instanceof Node && target.contains(event.relatedTarget))) {
                this.#registration.release();
            }
        }, { signal });

        if (this.#handleSelector) {
            this.#gesture = attachDragGesture(target, {
                action: 'selection-bar.drag',
                axis: 'any',
                autoScroll: false,
                findSubject: event => event.target.closest(this.#handleSelector) ? target : null,
                onStart: ({ startX, startY }) => this.#beginDrag(startX, startY),
                onMove: ({ clientX, clientY }) => this.#drag(clientX, clientY),
                onDrop: ({ clientX, clientY }) => this.#endDrag(clientX, clientY),
                onCancel: () => this.#cancelDrag(),
            });
        }

        document.addEventListener('selectionchange', () => this.#schedule(), { signal });
        window.addEventListener('resize', () => this.#schedule(), { signal });
        window.addEventListener('scroll', () => this.#schedule(), { signal, capture: true, passive: true });

        // A change to the owner's box moves the selection without firing any of the events above.
        this.#resizeObserver = new ResizeObserver(() => this.#schedule());
        this.#resizeObserver.observe(target);
        if (owner) {
            this.#resizeObserver.observe(owner);
        }

        this.update();
    }

    /** Moves the element by a step from where the user put it, kept inside the viewport. */
    #nudge(step) {
        this.#offset = { x: this.#offset.x + step.x, y: this.#offset.y + step.y };
        this.#offset = this.#place();
    }

    #beginDrag(clientX, clientY) {
        this.#dragOrigin = { clientX, clientY, offset: this.#offset };
    }

    #drag(clientX, clientY) {
        if (!this.#dragOrigin) {
            return;
        }

        const { offset } = this.#dragOrigin;
        this.#offset = {
            x: offset.x + clientX - this.#dragOrigin.clientX,
            y: offset.y + clientY - this.#dragOrigin.clientY,
        };
        this.#place();
    }

    #endDrag(clientX, clientY) {
        this.#drag(clientX, clientY);
        // The offset settles at where the element actually landed, so a drag past the viewport's edge leaves no distance to drag back through.
        this.#offset = this.#place();
        this.#dragOrigin = null;
    }

    #cancelDrag() {
        if (!this.#dragOrigin) {
            return;
        }

        this.#offset = this.#dragOrigin.offset;
        this.#dragOrigin = null;
        this.#place();
    }

    dispose() {
        this.#isDisposed = true;

        this.#scheduler.cancel();
        this.#gesture?.dispose();
        this.#registration.dispose();
        this.#resizeObserver?.disconnect();
        this.#controller.abort();
        this.#hide();
    }

    // Updates are coalesced to one a frame.
    #schedule() {
        this.#scheduler.request(() => this.update());
    }

    update() {
        // A drag in flight holds the element where the pointer has it.
        if (this.#isDisposed || this.#dragOrigin) {
            return;
        }

        // A required owner that is missing, or an owner that is gone, leaves the element hidden.
        if ((this.#requiresOwner && !this.#owner) || (this.#owner && !this.#owner.isConnected)) {
            this.#hide();
            return;
        }

        const selection = window.getSelection();
        if (!selection || selection.rangeCount === 0 || selection.isCollapsed) {
            this.#hide();
            return;
        }

        const range = selection.getRangeAt(0);
        const anchor = selection.anchorNode;
        const container = anchor?.nodeType === Node.TEXT_NODE ? anchor.parentElement : anchor;

        if (this.#owner && (!container || !this.#owner.contains(container))) {
            this.#hide();
            return;
        }

        const rangeRect = range.getBoundingClientRect();
        if (rangeRect.width === 0 && rangeRect.height === 0) {
            this.#hide();
            return;
        }

        this.#show();

        const { width, height } = this.#target.getBoundingClientRect();
        const left = rangeRect.left + (rangeRect.width / 2) - (width / 2);
        const above = rangeRect.top - height - Gap;
        const below = rangeRect.bottom + Gap;

        // The preferred side gives way to the other only when the element would leave the viewport there.
        let top = this.#placement === 'above' ? above : below;
        if (this.#placement === 'above' && above < Gap) {
            top = below;
        } else if (this.#placement === 'below' && below + height > window.innerHeight - Gap) {
            top = above;
        }

        this.#base = { left, top };
        this.#place();
    }

    /** Puts the element at its base plus offset, kept inside the viewport, and returns the offset it ended up at. */
    #place() {
        const { width, height } = this.#target.getBoundingClientRect();

        // A hidden element keeps its offset for the next showing.
        if (width === 0 && height === 0) {
            return this.#offset;
        }

        const left = SelectionFollower.#clamp(this.#base.left + this.#offset.x, Gap, window.innerWidth - width - Gap);
        const top = SelectionFollower.#clamp(this.#base.top + this.#offset.y, Gap, window.innerHeight - height - Gap);

        this.#target.style.top = `${top}px`;
        this.#target.style.left = `${left}px`;

        return { x: left - this.#base.left, y: top - this.#base.top };
    }

    static #clamp(value, min, max) {
        return Math.max(min, Math.min(value, max));
    }

    #show() {
        if (this.#activeClass) {
            this.#target.classList.add(this.#activeClass);
        }
    }

    #hide() {
        if (this.#activeClass) {
            this.#target.classList.remove(this.#activeClass);
        }
    }
}
