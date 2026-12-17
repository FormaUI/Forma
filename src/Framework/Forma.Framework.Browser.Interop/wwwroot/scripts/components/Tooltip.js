/**
 * Tooltip — showing a tooltip beside the control that names it in aria-describedby
 *
 * One set of listeners on the document serves every tooltip on the page, drawn statically or interactively. A pointer
 * resting on a control shows its tooltip after a short delay, the keyboard's focus at once, and a touch's tap on it at
 * once. The tooltip stays while the pointer is over the control or the tooltip, or the control holds the keyboard's focus;
 * Escape and a press elsewhere hide it, through the input router, which takes Escape for the tooltip ahead of a dialog
 * holding it. It hangs from the control in the top layer, above it where there is room.
 *
 * A control disabled with the reason its tooltip gives does nothing when it is activated, on a page no renderer handles too,
 * and a range so disabled keeps its value under the keys and the press that would change it. Both are routes on the input
 * router, declared on the native control the pointer or the focus is on, and on the control a label under the pointer hands
 * its press to, so they are taken there, ahead of the control's own, while every other listener still hears them.
 */

import { attach as attachAnchoredPopover } from '../behaviors/AnchoredPopover.js';
import { Controls } from '../../../core/scripts/Controls.js';
import { register } from '../../../input/scripts/InputRouter.js';

/** The tooltip element a control names in its description. */
const TooltipSelector = '.forma-tooltip[role="tooltip"]';

/** How long, in milliseconds, a pointer rests on a control before its tooltip shows. */
const HoverDelay = 500;

/** The keys that change a range's value. */
const RangeKeys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'PageUp', 'PageDown', 'Home', 'End'];

/**
 * The routes a native control holds while the pointer or the focus is on it: a range disabled with its reason keeps its value under
 * the keys and the press that would change it, and a control disabled with its reason refuses its activation. Each binding asks as
 * the input arrives whether the control is disabled, since a reason can come or go while it is held, and each route's prevented
 * default is all it does.
 */
const HeldRoutes = [
    {
        action: 'tooltip.keep-value',
        bindings: [
            ...RangeKeys.map(key => ({ type: 'keydown', key, when: isOnDisabledRange })),
            { type: 'pointerdown', when: isOnDisabledRange },
        ],
        preventDefault: true,
        propagation: 'continue',
        handle: () => {},
    },
    {
        action: 'tooltip.refuse-activation',
        bindings: [{ type: 'click', when: isOnRefusingControl }],
        preventDefault: true,
        propagation: 'continue',
        handle: () => {},
    },
];

/** The listeners installed on the document, removed together as the script is uninstalled; null while it isn't installed. */
let controller = null;

/** The tooltip showing, the control it describes, and what places it and takes Escape for it. */
let shown = null;

/** The control a resting pointer will show the tooltip of once the delay passes, and the delay's timer. */
let pending = null;

/** The native controls holding the routes, each with its registration and what holds it: the pointer, the focus or both. */
const heldControls = new Map();

/** The pointers pressed, whose press keeps the controls it began on held until it ends. */
const pressedPointers = new Set();

/** Starts showing tooltips on the page, once. */
export function install() {
    if (controller !== null) {
        return;
    }

    controller = new AbortController();
    const { signal } = controller;
    document.addEventListener('pointerover', handlePointerOver, { signal });
    document.addEventListener('pointerout', handlePointerOut, { signal });
    document.addEventListener('pointerdown', handlePointerDown, { capture: true, signal });
    document.addEventListener('pointerup', event => pressedPointers.delete(event.pointerId), { capture: true, signal });
    document.addEventListener('pointercancel', event => pressedPointers.delete(event.pointerId), { capture: true, signal });
    document.addEventListener('focusin', handleFocusIn, { signal });
    document.addEventListener('focusout', handleFocusOut, { signal });

    // A control the keyboard reached before the script arrived, as on a page still loading, shows its tooltip as it arrives, and
    // one the pointer already rests on shows it once the delay passes, as one the pointer arrives on does; each holds its routes.
    const focused = document.activeElement;
    holdControls(focused, 'focus');
    holdControls([...document.querySelectorAll(':hover')].at(-1) ?? null, 'pointer');
    const found = findTooltip(focused);

    if (found !== null && found.control === focused && focused.matches(':focus-visible')) {
        show(found);
    }

    const rested = [...document.querySelectorAll('[aria-describedby]')].findLast(control => control.matches(':hover'));

    if (rested !== undefined) {
        showOnceRested(rested);
    }
}

/** Stops showing tooltips on the page, hiding the one showing, until the script is installed again. */
export function uninstall() {
    if (controller === null) {
        return;
    }

    hide();
    releaseControls('pointer');
    releaseControls('focus');
    pressedPointers.clear();
    controller.abort();
    controller = null;
}

/**
 * The control an element stands in that names a tooltip in its description, and the tooltip, or null where it names none.
 * @param {EventTarget | null} target
 * @returns {{ control: Element, tooltip: HTMLElement } | null}
 */
export function findTooltip(target) {
    const control = target instanceof Element ? target.closest('[aria-describedby]') : null;

    if (control === null) {
        return null;
    }

    for (const id of control.getAttribute('aria-describedby').split(/\s+/)) {
        const tooltip = id ? control.ownerDocument.getElementById(id) : null;

        if (tooltip?.matches(TooltipSelector)) {
            return { control, tooltip };
        }
    }

    return null;
}

function handlePointerOver(event) {
    holdControls(event.target, 'pointer');

    if (event.pointerType !== 'touch') {
        showOnceRested(event.target);
    }
}

/** Shows the tooltip of the control the pointer rests over once the delay passes, unless the pointer is over what shows already. */
function showOnceRested(target) {
    if (isOverShown(target)) {
        return;
    }

    const found = findTooltip(target);

    if (found === null || pending?.control === found.control) {
        return;
    }

    cancelPending();
    pending = { control: found.control, timer: setTimeout(() => show(found), HoverDelay) };
}

function handlePointerOut(event) {
    if (event.pointerType === 'touch') {
        return;
    }

    // Moving between the control and its tooltip keeps it, as WCAG 1.4.13 asks of content shown on hover.
    if (pending !== null && !pending.control.contains(event.relatedTarget)) {
        cancelPending();
    }

    // A tooltip the keyboard's focus shows stays while that focus does; a control a press left focused shows its tooltip by the pointer alone.
    const focused = document.activeElement;
    const isShownByFocus = shown !== null && shown.control.contains(focused) && focused.matches(':focus-visible');

    if (shown !== null && !isOverShown(event.relatedTarget) && !isShownByFocus) {
        hide();
    }
}

// A press keeps the controls it began on held until it ends. A tap shows the tapped control's tooltip; a tap elsewhere is a press
// away, which the router hides it for.
function handlePointerDown(event) {
    pressedPointers.add(event.pointerId);

    if (event.pointerType !== 'touch') {
        return;
    }

    const found = findTooltip(event.target);

    if (found !== null && shown?.control !== found.control) {
        show(found);
    }
}

function handleFocusIn(event) {
    holdControls(event.target, 'focus');
    const found = findTooltip(event.target);

    if (found !== null && found.control === event.target && event.target.matches(':focus-visible')) {
        cancelPending();
        show(found);
    }
}

function handleFocusOut(event) {
    releaseControls('focus');

    if (shown !== null && event.target === shown.control && !shown.control.matches(':hover') && !shown.tooltip.matches(':hover')) {
        hide();
    }
}

/**
 * Holds the routes on the native controls the target stands in for the pointer or the focus, letting go of those it held before;
 * the pointer keeps every control it held while a press is under way, since the press's click can still land on one it began on.
 */
function holdControls(target, holder) {
    const controls = findHeldControls(target);

    if (holder === 'focus' || pressedPointers.size === 0) {
        releaseControls(holder, controls);
    }

    for (const control of controls) {
        let held = heldControls.get(control);

        if (held === undefined) {
            held = { registration: register(control, { routes: HeldRoutes }), holders: new Set() };
            heldControls.set(control, held);
        }

        held.holders.add(holder);
    }
}

/** Lets go of the controls the pointer or the focus holds but those kept, releasing the routes of each that nothing holds now. */
function releaseControls(holder, kept = []) {
    for (const [control, held] of heldControls) {
        if (!held.holders.has(holder) || kept.includes(control)) {
            continue;
        }

        held.holders.delete(holder);

        if (held.holders.size === 0) {
            held.registration?.dispose();
            heldControls.delete(control);
        }
    }
}

/** The native control an element stands in, and the one a label hands its press to, each where it names a tooltip. */
function findHeldControls(target) {
    const control = target instanceof Element ? target.closest(Controls.Interactive) : null;

    if (control === null) {
        return [];
    }

    const controls = control instanceof HTMLLabelElement && control.control !== null ? [control, control.control] : [control];

    return controls.filter(candidate => findTooltip(candidate) !== null);
}

/** Whether the input landed on a range disabled with the reason its tooltip gives. */
function isOnDisabledRange(event) {
    const found = findTooltip(event.target);

    return found !== null && found.control.matches('input[type="range"][aria-disabled="true"]');
}

/** Whether the input landed in a control disabled with the reason its tooltip gives. */
function isOnRefusingControl(event) {
    return findTooltip(event.target)?.control.getAttribute('aria-disabled') === 'true';
}

function isOverShown(target) {
    return shown !== null && target instanceof Node && (shown.control.contains(target) || shown.tooltip.contains(target));
}

function cancelPending() {
    if (pending !== null) {
        clearTimeout(pending.timer);
        pending = null;
    }
}

function show({ control, tooltip }) {
    pending = null;

    if (shown?.tooltip === tooltip || !control.isConnected || !tooltip.isConnected) {
        return;
    }

    hide();

    const placement = attachAnchoredPopover(tooltip, { anchor: control, side: 'above', align: 'center' });
    const registration = register(tooltip, { escape: 'dismiss', pressAway: 'pass-through', within: [control], onDismiss: () => hide() });

    // A render taking the control or the tooltip away, as a reason cleared does, takes the tooltip and its hold on Escape with it.
    const removal = new MutationObserver(() => {
        if (!control.isConnected || !tooltip.isConnected) {
            hide();
        }
    });
    removal.observe(control.ownerDocument.documentElement, { childList: true, subtree: true });

    shown = { control, tooltip, placement, registration, removal };
    placement.open();
    registration?.activate();
}

/** Hides the tooltip showing, if one is. */
export function hide() {
    cancelPending();

    if (shown === null) {
        return;
    }

    const { placement, registration, removal } = shown;
    shown = null;
    removal.disconnect();
    registration?.dispose();
    placement.dispose();
}
