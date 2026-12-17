/**
 * Frame — a frame's browser side: a box moved by the frame's drag region, resized at its edges,
 * stepped by the arrow keys on the focused drag region, and held within its bounds. The box is
 * the frame's own element, or the parent that presents it.
 *
 * Built on DragGesture: a press takes hold of the drag region or an edge, the resulting box is
 * applied as the pointer moves, held within its region and size limits, and where it came to
 * rest is reported once. The press that takes hold and the arrow keys on the drag region are
 * routes on the input router, declared on the frame, so a host's remapping reaches them, a frame
 * inside this one takes the presses and keys on its own drag region and edges, and a control
 * inside the region keeps its own.
 */

import { attach as attachDragGesture } from '../behaviors/DragGesture.js';
import { tell } from '../../../core/scripts/Owner.js';
import { register } from '../../../input/scripts/InputRouter.js';

/**
 * @param {HTMLElement} target The frame element.
 * @param {{
 *   owner: import('../../../core/scripts/Owner.js').Owner,
 *   box: 'self' | 'parent',
 *   dragRegionClass: string,
 *   handleClass: string,
 *   stepPixels: number,
 *   bounds: HTMLElement | null
 * }} options
 *   The .NET owner told where the box came to rest; whether the box is the frame itself or its
 *   parent; the class of the element a drag moves the box by, which takes the arrow keys while
 *   focused; the class of the elements a drag resizes it by, each naming its edge in data-edge as
 *   one of n, s, e, w, ne, nw, se, sw; how far one arrow press moves or resizes the box; the
 *   element the box is held within, or null for the viewport.
 */
export function attach(target, options) {
    return new Frame(target, options);
}

class Frame {
    /** The class the frame carries while a drag is in progress. */
    static #DraggingClass = 'is-dragging';

    /** The class the frame carries while its drag region moves it. */
    static #MovableClass = 'is-movable';

    /** The class the frame carries while it fills its bounds. */
    static #MaximizedClass = 'is-maximized';

    /** The class the frame carries while it is held where it is. */
    static #LockedClass = 'is-locked';

    /** The arrow keys, the way each moves or grows the box, and the actions it is routed as: Shift resizes. */
    static #Steps = [
        { key: 'ArrowLeft', step: [-1, 0], move: 'frame.move-left', resize: 'frame.resize-left' },
        { key: 'ArrowRight', step: [1, 0], move: 'frame.move-right', resize: 'frame.resize-right' },
        { key: 'ArrowUp', step: [0, -1], move: 'frame.move-up', resize: 'frame.resize-up' },
        { key: 'ArrowDown', step: [0, 1], move: 'frame.move-down', resize: 'frame.resize-down' },
    ];

    #frame;
    #box;
    #owner;
    #dragRegionClass;
    #handleClass;
    #stepPixels;
    #bounds;
    #gesture = null;
    #registration = null;
    #observer = null;
    #listeners = new AbortController();
    #edge = null;
    #origin = null;
    #isDragging = false;

    constructor(frame, { owner, box, dragRegionClass, handleClass, stepPixels, bounds }) {
        this.#frame = frame;
        this.#box = box === 'parent' ? frame.parentElement : frame;
        this.#owner = owner;
        this.#dragRegionClass = dragRegionClass;
        this.#handleClass = handleClass;
        this.#stepPixels = stepPixels;
        this.#bounds = bounds ?? null;

        const { signal } = this.#listeners;

        this.#gesture = attachDragGesture(frame, {
            action: 'frame.drag',
            threshold: 0,
            axis: 'any',
            autoScroll: false,
            findSubject: event => this.#findSubject(event),
            onStart: () => this.#handleStart(),
            onMove: ({ clientX, clientY, startX, startY }) => this.#handleMove(clientX - startX, clientY - startY),
            onDrop: ({ clientX, clientY, startX, startY }) => this.#handleDrop(clientX - startX, clientY - startY),
            onCancel: ({ clientX, clientY, startX, startY }) => this.#handleDrop(clientX - startX, clientY - startY),
        });

        this.#registration = this.#registerKeys();
        globalThis.addEventListener('resize', () => this.fit(), { passive: true, signal });

        if (typeof ResizeObserver === 'function') {
            this.#observer = new ResizeObserver(() => this.fit());
            this.#observer.observe(frame);

            if (this.#bounds) {
                this.#observer.observe(this.#bounds);
            }
        }

        this.fit();
    }

    dispose() {
        this.#listeners.abort();
        this.#registration.dispose();
        this.#observer?.disconnect();
        this.#gesture?.dispose();
    }

    /** Tells the owner where the box stands now, or, while a drag is under way, where it comes to rest once the drag ends. */
    measure() {
        this.#report();
    }

    /** Holds a laid-out box within its bounds: a maximized one fills the region it is bound to, a placed one is shrunk and moved to fit, and a box that changed is reported. */
    fit() {
        const rect = this.#box.getBoundingClientRect();

        if (rect.width === 0 && rect.height === 0) {
            return;
        }

        const region = this.#region();

        if (this.#isMaximized) {
            if (this.#bounds) {
                this.#apply({ left: region.left, top: region.top, width: region.width, height: region.height });
            }

            return;
        }

        // An unplaced box bound to an element opens at that element's center.
        if (!this.#isPlaced) {
            if (this.#bounds) {
                this.#apply({
                    left: region.left + Math.max(0, (region.width - rect.width) / 2),
                    top: region.top + Math.max(0, (region.height - rect.height) / 2),
                    width: Math.min(rect.width, region.width),
                    height: Math.min(rect.height, region.height),
                });
                this.#report();
            }

            return;
        }

        const { minWidth, minHeight, maxWidth, maxHeight } = this.#limits();
        const width = Math.max(minWidth, Math.min(rect.width, region.width, maxWidth));
        const height = Math.max(minHeight, Math.min(rect.height, region.height, maxHeight));
        const box = {
            left: clamp(rect.left, region.left, Math.max(region.left, region.right - width)),
            top: clamp(rect.top, region.top, Math.max(region.top, region.bottom - height)),
            width,
            height,
        };

        if (box.left !== rect.left || box.top !== rect.top || box.width !== rect.width || box.height !== rect.height) {
            this.#apply(box);
            this.#report();
        }
    }

    /**
     * Moves the box by a distance, or grows it from its bottom-right corner by that distance, held within
     * its region; a drag under way keeps the box to the pointer.
     * @param {number} dx
     * @param {number} dy
     * @param {boolean} resize
     */
    nudge(dx, dy, resize) {
        if (this.#isDragging || (resize ? !this.#isResizable : !this.#isMovable)) {
            return;
        }

        this.#origin = this.#box.getBoundingClientRect();
        this.#edge = resize ? 'se' : null;
        this.#apply(this.#edge ? this.#getResizedBox(dx, dy) : this.#getMovedBox(dx, dy));
        this.#origin = null;
        this.#report();
    }

    get #isMaximized() {
        return this.#frame.classList.contains(Frame.#MaximizedClass);
    }

    /** Whether the box stays where it is: maximized or locked. */
    get #isHeld() {
        return this.#isMaximized || this.#frame.classList.contains(Frame.#LockedClass);
    }

    get #isMovable() {
        return !this.#isHeld && this.#frame.classList.contains(Frame.#MovableClass);
    }

    /** Whether the box can be resized: unheld, with resize handles. */
    get #isResizable() {
        return !this.#isHeld && this.#frame.querySelector(`.${this.#handleClass}`) !== null;
    }

    /** Whether the box has been given a position of its own. */
    get #isPlaced() {
        return this.#box.style.left !== '';
    }

    /** The region the box is held within: its bounding element's box, or the viewport. */
    #region() {
        if (this.#bounds) {
            const { left, top, width, height, right, bottom } = this.#bounds.getBoundingClientRect();
            return { left, top, width, height, right, bottom };
        }

        return { left: 0, top: 0, width: globalThis.innerWidth, height: globalThis.innerHeight, right: globalThis.innerWidth, bottom: globalThis.innerHeight };
    }

    /**
     * Routes the arrow keys pressed on the focused drag region, a control inside it keeping its own: each steps the box, and
     * with Shift resizes it.
     */
    #registerKeys() {
        // Each handler checks its binding's predicate again, since a host's remap of the action replaces the binding.
        const isOnRegion = event => event.target instanceof Element && event.target.classList.contains(this.#dragRegionClass);
        const route = (action, key, [dx, dy], resize) => ({
            action,
            bindings: [{ type: 'keydown', key, modifiers: { shift: resize }, when: isOnRegion }],
            handle: event => {
                if (isOnRegion(event)) {
                    this.nudge(dx * this.#stepPixels, dy * this.#stepPixels, resize);
                }
            },
        });

        return register(this.#frame, {
            routes: Frame.#Steps.flatMap(({ key, step, move, resize }) => [route(move, key, step, false), route(resize, key, step, true)]),
        });
    }

    /** The drag region or the handle the press landed on. */
    #findSubject(event) {
        if (this.#isHeld) {
            return null;
        }

        const handle = event.target.closest(`.${this.#handleClass}`);
        if (handle && this.#frame.contains(handle)) {
            this.#edge = handle.dataset.edge;
            return handle;
        }

        const dragRegion = event.target.closest(`.${this.#dragRegionClass}`);
        if (!dragRegion || !this.#isMovable || !this.#frame.contains(dragRegion) || event.target.closest('button, a, input, select, textarea, [role="toolbar"]')) {
            return null;
        }

        this.#edge = null;
        return dragRegion;
    }

    #handleStart() {
        this.#origin = this.#box.getBoundingClientRect();
        this.#isDragging = true;
        this.#frame.classList.add(Frame.#DraggingClass);
    }

    #handleMove(dx, dy) {
        const box = this.#edge ? this.#getResizedBox(dx, dy) : this.#getMovedBox(dx, dy);
        this.#apply(box);
    }

    /** Ends the drag with the box the pointer's whole travel gives, over a placement a render wrote onto it since the last move, and reports it. */
    #handleDrop(dx, dy) {
        this.#handleMove(dx, dy);
        this.#isDragging = false;
        this.#frame.classList.remove(Frame.#DraggingClass);
        this.#origin = null;
        this.#report();
    }

    /**
     * Tells the owner where the box stands, unless a drag is under way, whose end tells it where the box came to rest: the
     * owner's render of a box told part-way would land after later moves and pull the box back.
     */
    #report() {
        if (this.#isDragging) {
            return;
        }

        const { left, top, width, height } = this.#box.getBoundingClientRect();
        tell(this.#owner, 'ReportPlacementAsync', left, top, width, height);
    }

    /** The box moved by the pointer's travel, held so it stays within its region. */
    #getMovedBox(dx, dy) {
        const { left, top, width, height } = this.#origin;
        const region = this.#region();
        return {
            left: clamp(left + dx, region.left, Math.max(region.left, region.right - width)),
            top: clamp(top + dy, region.top, Math.max(region.top, region.bottom - height)),
            width,
            height,
        };
    }

    /**
     * The box with the held edge pulled by the pointer's travel, the opposite edge staying put and the size held
     * within its limits and within its region; the minimum wins over a region too small to hold it.
     */
    #getResizedBox(dx, dy) {
        const { left, top, width, height, right, bottom } = this.#origin;
        const { minWidth, minHeight, maxWidth, maxHeight } = this.#limits();
        const region = this.#region();
        const box = { left, top, width, height };
        const clampWidth = room => Math.max(minWidth, Math.min(maxWidth, room));
        const clampHeight = room => Math.max(minHeight, Math.min(maxHeight, room));

        if (this.#edge.includes('e')) {
            box.width = clamp(width + dx, minWidth, clampWidth(region.right - left));
        }

        if (this.#edge.includes('w')) {
            box.width = clamp(width - dx, minWidth, clampWidth(right - region.left));
            box.left = right - box.width;
        }

        if (this.#edge.includes('s')) {
            box.height = clamp(height + dy, minHeight, clampHeight(region.bottom - top));
        }

        if (this.#edge.includes('n')) {
            box.height = clamp(height - dy, minHeight, clampHeight(bottom - region.top));
            box.top = bottom - box.height;
        }

        return box;
    }

    /** The smallest and largest size the frame's and the box's styles allow. */
    #limits() {
        const styles = this.#box === this.#frame ? [getComputedStyle(this.#frame)] : [getComputedStyle(this.#frame), getComputedStyle(this.#box)];

        // A percentage is a share of the box's containing block: its offset parent, or the viewport where it has none, as a fixed box has.
        const container = this.#box.offsetParent;
        const extent = { width: container?.clientWidth ?? innerWidth, height: container?.clientHeight ?? innerHeight };
        const getSize = (value, axis) => value.endsWith('%') ? parseFloat(value) / 100 * extent[axis] : parseFloat(value);
        const getSmallestSize = (name, axis) => Math.max(...styles.map(style => getSize(style[name], axis) || 0));
        const getLargestSize = (name, axis) => Math.min(...styles.map(style => getSize(style[name], axis) || Infinity));

        return {
            minWidth: getSmallestSize('minWidth', 'width'),
            minHeight: getSmallestSize('minHeight', 'height'),
            maxWidth: getLargestSize('maxWidth', 'width'),
            maxHeight: getLargestSize('maxHeight', 'height'),
        };
    }

    #apply({ left, top, width, height }) {
        this.#box.style.left = `${left}px`;
        this.#box.style.top = `${top}px`;
        this.#box.style.width = `${width}px`;
        this.#box.style.height = `${height}px`;
    }
}

function clamp(value, min, max) {
    return Math.min(Math.max(value, min), max);
}
