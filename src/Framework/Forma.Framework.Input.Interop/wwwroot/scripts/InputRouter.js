/**
 * InputRouter — which component owns an input, and which must defer
 *
 * A component registers routes on a scope — the element it owns — each route naming a semantic
 * action, the bindings that raise it by default, and the handler; the host remaps bindings by
 * action. Several behaviors register on one element and share its scope, and each registration
 * is disposed on its own. The router resolves every input to one owner. Targeted input — a key,
 * a wheel turn, a press, a click, a drop — belongs to the innermost scope on the event's
 * composed path that routes it, and never crosses a boundary outward. Ambient input — Escape, a
 * press outside, a platform close request — belongs to the foremost active registration alone,
 * and to none where it is aimed at a modal dialog holding no scope, which stands above every
 * registration. The router owns the decisions; it installs whichever listener each input class
 * needs and no more. Before it routes an action or a dismissal, it commits the edit of the text
 * field holding the focus, which a field that updates on change has not yet reported, so
 * whatever the action does reads the text as it stands. From the page's start it holds each key
 * and click a text field or a scope names for its routes until its scope registers, and raises it
 * on its target once it does, and takes the host's policy and routes through the entry it
 * publishes to the page, ahead of the first render that shows a Forma component.
 */

import { hold, release } from '../../core/scripts/Attachments.js';
import { Controls } from '../../core/scripts/Controls.js';
import { Scrolling } from '../../core/scripts/Scrolling.js';

const isApplePlatform = /Mac|iPhone|iPad|iPod/.test(globalThis.navigator?.platform ?? '');

/** What a consumed input does by default, per input class. */
const ClassDefaults = {
    keydown: { preventDefault: true, propagation: 'stop' },
    keyup: { preventDefault: false, propagation: 'stop' },
    wheel: { preventDefault: true, propagation: 'stop' },
    pointerdown: { preventDefault: false, propagation: 'continue' },
    pointerup: { preventDefault: false, propagation: 'continue' },
    pointermove: { preventDefault: false, propagation: 'continue' },
    click: { preventDefault: false, propagation: 'continue' },
    dblclick: { preventDefault: false, propagation: 'continue' },
    drop: { preventDefault: true, propagation: 'continue' },
    dragover: { preventDefault: true, propagation: 'continue' },
};

/** The input family an event type belongs to, deciding how a binding is matched and how the input is described. */
const Families = {
    keydown: 'keyboard',
    keyup: 'keyboard',
    wheel: 'wheel',
    pointerdown: 'pointer',
    pointerup: 'pointer',
    pointermove: 'pointer',
    click: 'click',
    dblclick: 'click',
    drop: 'drop',
    dragover: 'drop',
    dragenter: 'drop',
    dragleave: 'drop',
};

/** The fields of a binding that narrow what it matches. */
const BindingFields = ['key', 'axis', 'button', 'buttons', 'pointerType', 'data', 'when'];

/** The modifier keys a binding's `modifiers` can state. */
const ModifierFields = ['control', 'meta', 'alt', 'shift'];

/** How long, in milliseconds, a click can follow the release of a press whose click was claimed and still be its click. */
const ClickSuppressionPeriod = 1000;

/** An action identifier: a component or application name, a dot, and the action, so host overrides key one thing. */
const ActionIdentifier = /^[a-z0-9-]+(\.[a-z0-9-]+)+$/;

/** Text-like input types, whose caret the arrow and Home/End keys move. */
const TextInputTypes = new Set(['', 'text', 'search', 'url', 'tel', 'email', 'password', 'number']);

/** Segmented date and time input types, whose segments the arrows move and change. */
const SegmentedInputTypes = new Set(['date', 'time', 'datetime-local', 'month', 'week']);

/** Shortcuts every native editing control answers itself. */
const EditingShortcuts = new Set(['a', 'c', 'v', 'x', 'z', 'y']);

/** Shortcuts an editable region answers itself, beyond those of every editing control. */
const RichEditingShortcuts = new Set(['b', 'i', 'u']);

const HorizontalKeys = new Set(['ArrowLeft', 'ArrowRight', 'Home', 'End']);
const VerticalKeys = new Set(['ArrowUp', 'ArrowDown']);
const PagingKeys = new Set(['PageUp', 'PageDown']);
const EditingKeys = new Set(['Enter', 'Backspace', 'Delete']);

/**
 * @typedef {{
 *   type: string, when?: (event: Event) => boolean,
 *   modifiers?: { control?: boolean, meta?: boolean, alt?: boolean, shift?: boolean, primary?: boolean },
 *   key?: string, axis?: 'vertical' | 'horizontal', button?: number, buttons?: number, pointerType?: 'mouse' | 'pen' | 'touch', data?: string[],
 * }} Binding
 * @typedef {{ event: Event, action: string, owner: Element, binding: Binding }} Routing
 * @typedef {{ action: string, bindings?: Binding[], handle?: (event: Event, routing: Routing) => void, priority?: number, preventDefault?: boolean, propagation?: 'stop' | 'continue' }} Route
 * @typedef {{
 *   modal?: boolean,
 *   escape?: 'dismiss' | 'cancel' | 'ignore',
 *   closeRequest?: 'dismiss' | 'cancel' | 'ignore',
 *   pressAway?: 'dismiss' | 'ignore' | 'pass-through',
 *   boundary?: string[],
 *   parent?: Element,
 *   within?: Element[],
 *   routes?: Route[],
 *   preemptiveRoutes?: Route[],
 *   onDismiss?: (action: string, reason: string) => void,
 * }} Profile
 * @typedef {{ invokeMethodAsync: (name: string, ...args: unknown[]) => Promise<unknown> }} Owner
 */

const scopes = new Map();
const activeEntries = [];
let policy = { escape: 'dismiss', closeRequest: null, pressAway: 'dismiss', bindings: new Map() };
let registrationCount = 0;
let activationCount = 0;
let documentListeners = null;
let suppressedClick = null;
let pendingPress = null;

// When a typing route last ran, the pause its binding gives a space to go on typing in, and the registration it ran
// for, whose disposal ends the typing.
let typed = null;
const dispatchedEvents = new WeakSet();

// The text fields, and the editable elements an editor's script owns, edited since they last reported a change.
const editedFields = new WeakSet();

// The text fields whose edit the router committed, whose own change the browser still raises as they lose the focus.
const committedFields = new WeakSet();

// The change events the router raised itself.
const committingChanges = new WeakSet();

// The attributes a text field or a scope names what its routes take in with, while its scope has yet to register: the keys, and
// the buttons of the clicks.
const RouteKeysAttribute = 'data-forma-route-keys';
const RouteClicksAttribute = 'data-forma-route-clicks';

// The keys and clicks held for elements whose scopes have yet to register, in the order the reader made them, the events the
// router raised again once they did, the replay of the last of them, and the listeners holding them from the page's start.
const heldInputs = [];
const replayedInputs = new WeakSet();

// The most inputs the router holds at once, far more than a reader makes as a page starts, past which an input is the target's own.
const MaximumHeldInputs = 64;

// How far a pointer travels before its press is a drag rather than a click, as the drag gesture has it.
const DragDistance = 4;

// The presses begun within an element naming its clicks while its scope had yet to register, by pointer, each until the click
// that ends it, or until the next press once its pointer is released.
const presses = new Map();
let replaying = Promise.resolve();
let holdingListener = null;

// The actions and the dismissals the router has delivered to .NET owners that have yet to answer them.
const deliveries = new Set();

/**
 * Holds, from the page's start, each key and click a text field or a scope names for its routes while its scope has yet to
 * register, and raises it again on its target once the scope registers, so an input made as the page becomes interactive
 * reaches the route it was meant for. Publishes the host's part of the router to the page as `Forma.InputRouter`, its policy
 * and its routes, so a runtime sends them as its first interactive render begins and the router has them before the render
 * reaches the page: a call to a function the page holds runs as the runtime sends it, where one to an imported module waits
 * for the import's answer.
 */
export function install() {
    if (holdingListener) {
        return;
    }

    holdingListener = new AbortController();
    const { signal } = holdingListener;
    document.addEventListener('keydown', event => holdKey(event), { signal, capture: true });
    document.addEventListener('pointerdown', event => notePress(event), { signal, capture: true, passive: true });
    document.addEventListener('pointermove', event => notePressTravel(event), { signal, capture: true, passive: true });
    document.addEventListener('pointerup', event => notePressRelease(event), { signal, capture: true, passive: true });
    document.addEventListener('pointercancel', event => presses.delete(event.pointerId), { signal, capture: true, passive: true });
    document.addEventListener('click', event => holdClick(event), { signal, capture: true });
    // An element of the page named Forma is reachable under the same name, which only a property of the page's own replaces.
    if (!Object.hasOwn(globalThis, 'Forma')) {
        Object.defineProperty(globalThis, 'Forma', { value: {}, writable: true, configurable: true, enumerable: true });
    }

    globalThis.Forma.InputRouter = Object.freeze({ configure, registerHost: registerHostUnder });
}

// The host's routes are held under the .NET router's key, so a registration made again after a dropped connection lost its answer
// replaces the one the lost call made.
function registerHostUnder(key, generation, profile, owner) {
    release(key, generation);

    return hold(key, generation, registerHost(profile, owner));
}

/**
 * Undoes `install()`: takes the hold's listeners away, drops the inputs and presses it holds, and takes the router's entry off
 * the page.
 */
export function uninstall() {
    holdingListener?.abort();
    holdingListener = null;
    heldInputs.length = 0;
    presses.clear();
    replaying = Promise.resolve();

    if (Object.hasOwn(globalThis, 'Forma') && globalThis.Forma?.InputRouter) {
        delete globalThis.Forma.InputRouter;

        if (Object.keys(globalThis.Forma).length === 0) {
            delete globalThis.Forma;
        }
    }
}

/**
 * Settles once every input held for a scope that has since registered has been raised again on its target.
 */
export function replayed() {
    return replaying;
}

/**
 * Settles once every action and dismissal the router delivered to a .NET owner before it has been answered, whether the owner
 * performed it or refused it.
 */
export function delivered() {
    return Promise.allSettled(deliveries).then(() => {});
}

/**
 * Sets the host's policy: the ambient defaults a scope inherits, and the bindings that replace,
 * extend, or remove an action's defaults, keyed by action. A `bindings` given replaces the whole
 * set, so an action left out of it returns to its defaults.
 */
export function configure(options = {}) {
    policy = {
        escape: options.escape ?? policy.escape,
        closeRequest: options.closeRequest === undefined ? policy.closeRequest : options.closeRequest,
        pressAway: options.pressAway ?? policy.pressAway,
        bindings: options.bindings == null ? policy.bindings : new Map(Object.entries(options.bindings)),
    };

    for (const scope of scopes.values()) {
        scope.refresh();
    }
}

/**
 * Registers routes and ambient behavior on an element's scope, creating the scope on its first registration.
 * @param {Element} element The scope's root.
 * @param {Profile} profile What this registration contributes.
 * @param {Owner | null} owner
 *   A .NET reference that receives actions no route handles in script, through HandleInputActionAsync, and dismissals through HandleDismissAsync.
 * @param {{ parent?: Element | null, within?: Element[] } | null} placement
 *   The parent and the elements counted as inside, given apart from the profile when the profile is shared between instances.
 * @param {boolean} isActive
 *   Whether the registration is held active from the start, as `activate()` holds it, so a .NET caller registers and activates in one call.
 */
export function register(element, profile = {}, owner = null, placement = null, isActive = false) {
    // A reference that resolved to nothing names an element already gone, which no scope can stand on.
    if (!(element instanceof Element)) {
        return null;
    }

    // The parent and the elements counted as inside are per instance, so a .NET caller passes them beside its reusable profile.
    const contributedProfile = placement ? { ...profile, ...placement } : profile;
    let scope = scopes.get(element);
    const isFirst = !scope;

    if (!scope) {
        scope = new Scope(element);
        scope.validate(contributedProfile);
        scopes.set(element, scope);
        ensureDocumentListeners();
    }

    const registration = scope.add(contributedProfile, owner);

    if (isActive) {
        registration.activate();
    }

    if (isFirst) {
        replayHeldInputs(element);
    }

    return registration;
}

/**
 * Registers the host's own routes on the document: `routes` are resolved after every component scope
 * has declined; `preemptiveRoutes` take the input from every local claim, native controls and modal
 * boundaries included, and only ambient input is resolved before them.
 */
export function registerHost(profile = {}, owner = null) {
    return register(document.documentElement, { routes: profile.routes ?? [], preemptiveRoutes: profile.preemptiveRoutes ?? [] }, owner);
}

/** Resolves an event to its owner without dispatching it. */
export function resolve(event) {
    // A key event a browser raises for a field it fills names no key.
    if (Families[event.type] === 'keyboard' && typeof event.key !== 'string') {
        return unowned(event, 'no key');
    }

    if (event.type === 'keydown' && isComposing(event)) {
        return unowned(event, 'composition');
    }

    if (Families[event.type] === 'click' && !replayedInputs.has(event) && isAbandoned(event)) {
        return unowned(event, 'pressed scope gone');
    }

    if (event.type === 'keydown' && event.key === 'Escape' && activeEntries.length > 0 && !isAimedAboveEveryScope(event)) {
        return resolveAmbient(event, 'escape');
    }

    if (event.type === 'pointerdown' && activeEntries.length > 0 && !isAimedAboveEveryScope(event)) {
        const foremostEntry = getForemostEntry();

        if (foremostEntry && !foremostEntry.contains(event) && foremostEntry.pressAway !== 'ignore') {
            return resolveAmbient(event, 'press-away');
        }
    }

    return resolvePreemptive(event) ?? resolveStructural(event);
}

/**
 * Offers a platform close request raised at the element's active scope to the foremost active registration,
 * which is dismissed as its profile says; the decision says whether the request was forwarded past the element.
 */
export function requestDismiss(element, reason = 'close-request') {
    const scope = scopes.get(element);

    if (!scope) {
        return null;
    }

    if (!scope.isActive) {
        return { ...unowned({ type: reason }, 'source not active'), owner: element, scope };
    }

    const foremostEntry = getForemostEntry();
    const action = foremostEntry.closeRequest === 'ignore' ? null : foremostEntry.closeRequest;
    const isForwarded = foremostEntry.scope !== scope;

    if (action) {
        foremostEntry.dismiss(action, reason);
    }

    return {
        owner: foremostEntry.element,
        scope: foremostEntry.scope,
        registration: foremostEntry,
        route: null,
        input: { family: 'request', type: reason },
        action,
        handler: null,
        preventDefault: true,
        propagation: 'stop',
        precedence: 'active',
        tie: null,
        reason: isForwarded ? `${reason} forwarded to the foremost registration` : reason,
    };
}

/** Whether the element's scope is the resolved owner of the event. */
export function owns(element, event) {
    return resolve(event).owner === element;
}

/** The element whose scope owns the event. */
export function ownerOf(event) {
    return resolve(event).owner;
}

/** A scope's routes with their effective bindings, its active registrations, and its place in the active ordering. */
export function describe(element) {
    const scope = scopes.get(element);

    if (!scope) {
        return null;
    }

    const orderedEntries = getOrderedActiveEntries();
    const foremostEntry = orderedEntries.at(-1) ?? null;
    const layers = orderedEntries.map(entry => entry.scope);

    return {
        boundary: [...scope.boundary],
        parent: scope.parent?.element ?? null,
        registrations: scope.registrations.length,
        routes: scope.routes.map(describeRoute),
        preemptiveRoutes: scope.preemptiveRoutes.map(describeRoute),
        conflicts: scope.conflicts(),
        active: scope.isActive,
        layer: layers.includes(scope) ? layers.lastIndexOf(scope) + 1 : null,
        foremost: foremostEntry?.scope === scope,
        entries: scope.registrations.filter(entry => entry.activation !== null).map(entry => ({
            activation: entry.activation,
            modal: entry.modal,
            escape: { value: entry.escape, source: entry.profile.escape != null ? 'registration' : 'host' },
            closeRequest: { value: entry.closeRequest, source: entry.profile.closeRequest != null ? 'registration' : policy.closeRequest != null ? 'host' : 'escape' },
            pressAway: { value: entry.pressAway, source: entry.profile.pressAway != null ? 'registration' : 'host' },
            parent: entry.parentScope?.element ?? null,
            foremost: entry === foremostEntry,
        })),
    };
}

/**
 * The keys each action is bound to on the element's scope, the host's bindings in force, written as `aria-keyshortcuts` writes them:
 * the modifiers a binding requires before its key, the platform's shortcut key as Meta on Apple platforms and Control elsewhere,
 * one binding apart from the next by a space, and an empty text for an action no key raises there.
 * @param {Element} element The scope's root.
 * @param {string[]} actions The actions asked about.
 * @returns {string[]} The keys of each action, in the order asked.
 */
export function keyShortcuts(element, actions) {
    const routes = scopes.get(element)?.routes ?? [];

    return actions.map(action => [...new Set(routes
        .filter(route => route.action === action)
        .flatMap(route => route.bindings)
        .filter(binding => binding.type === 'keydown' && binding.typing !== true && typeof binding.key === 'string')
        .map(writeKeys))].join(' '));
}

/** The keys a key binding requires, as `aria-keyshortcuts` writes one shortcut. */
function writeKeys(binding) {
    const modifiers = binding.modifiers ?? {};
    const isPrimary = modifiers.primary === true;
    const names = [
        (modifiers.control === true || (isPrimary && !isApplePlatform)) && 'Control',
        modifiers.alt === true && 'Alt',
        modifiers.shift === true && 'Shift',
        (modifiers.meta === true || (isPrimary && isApplePlatform)) && 'Meta',
    ].filter(Boolean);

    // A key of one character is written in capitals, as a shortcut is named.
    const key = binding.key === ' ' ? 'Space' : binding.key.length === 1 ? binding.key.toUpperCase() : binding.key;

    return [...names, key].join('+');
}

/** The active ordering, foremost last, with the rule that placed each registration above the one before. */
export function stack() {
    const orderedEntries = getOrderedActiveEntries();
    const chains = ancestorChains(orderedEntries);
    const barrier = activeEntries.filter(entry => entry.modal).at(-1) ?? null;

    return orderedEntries.map((entry, index) => ({
        element: entry.element,
        layer: index + 1,
        modal: entry.modal,
        parent: entry.parentScope?.element ?? null,
        activation: entry.activation,
        reason: placement(entry, orderedEntries[index - 1], barrier, orderedEntries, chains),
    }));
}

function placement(entry, below, barrier, orderedEntries, chains) {
    if (!below) {
        return entry === barrier ? 'modal barrier' : 'first eligible';
    }

    if (depthOf(entry, orderedEntries, chains) > depthOf(below, orderedEntries, chains)) {
        return 'inside its parent';
    }

    return entry.activation > below.activation ? 'activated later' : 'registered later';
}

function describeRoute(route) {
    return {
        action: route.action,
        bindings: route.bindings,
        defaultBindings: route.defaultBindings,
        source: route.source,
        priority: route.priority,
        bindingsSuppression: route.bindings.map(binding => ({ type: binding.type, ...suppressionOf(route, binding) })),
    };
}

class Registration {
    #scope;
    #isDisposed = false;
    profile;
    owner;
    order;
    activation = null;

    constructor(scope, profile, owner, order) {
        this.#scope = scope;
        this.profile = profile;
        this.owner = owner;
        this.order = order;
    }

    get isDisposed() {
        return this.#isDisposed;
    }

    get scope() {
        return this.#scope;
    }

    get element() {
        return this.#scope.element;
    }

    get isActive() {
        return this.activation !== null;
    }

    get modal() {
        return this.profile.modal === true;
    }

    get escape() {
        return this.profile.escape ?? policy.escape;
    }

    /** What a platform close request does; unstated, it does what Escape does. */
    get closeRequest() {
        return this.profile.closeRequest ?? policy.closeRequest ?? this.escape;
    }

    get pressAway() {
        return this.profile.pressAway ?? policy.pressAway;
    }

    /** The scope this registration stands inside: the parent it declares, else its scope's. */
    get parentScope() {
        return this.profile.parent != null ? scopes.get(this.profile.parent) ?? null : this.#scope.parent;
    }

    ancestors() {
        const chain = [];

        for (let currentScope = this.parentScope; currentScope && !chain.includes(currentScope); currentScope = currentScope.parent) {
            chain.push(currentScope);
        }

        return chain;
    }

    contains(event) {
        const path = event.composedPath();

        return path.includes(this.element) || (this.profile.within ?? []).some(inside => inside && path.includes(inside));
    }

    // A disposed registration answers no call; it is gone from its scope and cannot come back.
    activate() {
        if (this.activation === null && !this.#isDisposed) {
            this.activation = activationCount++;
            activeEntries.push(this);
            refreshLayers();
        }
    }

    release() {
        if (this.activation !== null) {
            this.activation = null;
            activeEntries.splice(activeEntries.indexOf(this), 1);
            refreshLayers();
        }
    }

    update(profile) {
        if (this.#isDisposed) {
            return;
        }

        const nextProfile = { ...this.profile, ...profile };
        this.#scope.validate(nextProfile);
        this.profile = nextProfile;
        this.#scope.refresh();
    }

    dispose() {
        if (this.#isDisposed) {
            return;
        }

        this.#isDisposed = true;
        this.release();
        this.#scope.remove(this);

        if (typed?.registration === this) {
            typed = null;
        }
    }

    dismiss(action, reason) {
        if (this.profile.onDismiss) {
            this.profile.onDismiss(action, reason);
        } else {
            observe(this.owner?.invokeMethodAsync('HandleDismissAsync', action, reason));
        }
    }

    /** Claims the gesture a press began, so the click it ends in is swallowed rather than routed; a drag under way claims its press. */
    claimClick(pointerId, pressedElement) {
        if (!this.#isDisposed && pressedElement instanceof Element) {
            suppressedClick = { pointerId, target: pressedElement, time: performance.now() };
        }
    }

    // The handler runs from whichever listener resolved the event, so the owner is passed rather than read from the event.
    run(route, binding, event) {
        if (route.handle) {
            route.handle(event, { event, action: route.action, owner: this.element, binding });
        } else {
            const input = describeInput(event);
            const item = this.#itemAt(event);
            observe(this.owner?.invokeMethodAsync('HandleInputActionAsync', route.action, item === null ? input : { ...input, item }));
        }
    }

    /** The item the input landed on: the attribute the profile names, read from the nearest element at its target that carries it. */
    #itemAt(event) {
        const attribute = this.profile.itemAttribute;

        if (!attribute || !(event.target instanceof Element)) {
            return null;
        }

        const holder = event.target.closest(`[${CSS.escape(attribute)}]`);

        return holder && this.element.contains(holder) ? holder.getAttribute(attribute) : null;
    }
}

class Scope {
    element;
    registrations = [];
    #controller = new AbortController();
    #routes = [];
    #preemptiveRoutes = [];
    #boundary = new Set();

    constructor(element) {
        this.element = element;
    }

    /** Rejects a profile with an unqualified action, an impossible binding, itself as parent, or a parent that would close a cycle through it. */
    validate(profile) {
        for (const route of [...(profile.routes ?? []), ...(profile.preemptiveRoutes ?? [])]) {
            normalizeRoute(route, null);
        }

        if (profile.parent == null) {
            return;
        }

        if (profile.parent === this.element) {
            throw new Error('An input scope cannot be its own parent.');
        }

        for (let currentScope = scopes.get(profile.parent); currentScope; currentScope = currentScope.parent) {
            if (currentScope === this) {
                throw new Error('An input scope cannot be inside a scope that is inside it.');
            }
        }
    }

    get isActive() {
        return this.registrations.some(registration => registration.activation !== null);
    }

    get isModal() {
        return this.registrations.some(registration => registration.modal);
    }

    /** The input types this scope is a boundary for, gathered from every registration. */
    get boundary() {
        return this.#boundary;
    }

    /** The parent a registration declares, else the nearest registered scope containing this one. */
    get parent() {
        const declaredParent = this.registrations.find(registration => registration.profile.parent != null)?.profile.parent;

        if (declaredParent) {
            return scopes.get(declaredParent) ?? null;
        }

        let nearestScope = null;

        for (const candidate of scopes.values()) {
            if (candidate !== this && candidate.element.contains(this.element) && (!nearestScope || nearestScope.element.contains(candidate.element))) {
                nearestScope = candidate;
            }
        }

        return nearestScope;
    }

    get routes() {
        return this.#routes;
    }

    get preemptiveRoutes() {
        return this.#preemptiveRoutes;
    }

    /** Bindings two routes of this scope both match, which registration order alone would decide between. */
    conflicts() {
        const seenBindings = [];
        const conflicts = [];

        for (const route of [...this.#routes, ...this.#preemptiveRoutes]) {
            for (const binding of route.bindings) {
                const rival = seenBindings.find(candidate => sameBinding(candidate.binding, binding) && candidate.route.priority === route.priority);

                if (rival) {
                    conflicts.push({ binding, actions: [rival.route.action, route.action] });
                } else {
                    seenBindings.push({ route, binding });
                }
            }
        }

        return conflicts;
    }

    add(profile, owner) {
        this.validate(profile);
        const registration = new Registration(this, profile, owner, registrationCount++);
        this.registrations.push(registration);
        this.refresh();

        return registration;
    }

    remove(registration) {
        const position = this.registrations.indexOf(registration);

        if (position < 0) {
            return;
        }

        this.registrations.splice(position, 1);

        if (this.registrations.length > 0) {
            this.refresh();
            return;
        }

        this.#controller.abort();
        scopes.delete(this.element);
        refreshLayers();

        // With the last scope gone, no press, claimed click or typing the router remembers has a scope left to belong to.
        if (scopes.size === 0) {
            documentListeners?.abort();
            documentListeners = null;
            pendingPress = null;
            suppressedClick = null;
            typed = null;
        }
    }

    // Keys ride the one document listener; the classes whose default must be prevented at the
    // element, or that must not be passive, listen on the scope itself.
    refresh() {
        this.#routes = this.registrations.flatMap(registration => (registration.profile.routes ?? []).map(route => normalizeRoute(route, registration)));
        this.#preemptiveRoutes = this.registrations.flatMap(registration => (registration.profile.preemptiveRoutes ?? []).map(route => normalizeRoute(route, registration)));
        this.#boundary = new Set(this.registrations.flatMap(registration => registration.profile.boundary ?? []));

        this.#controller.abort();
        this.#controller = new AbortController();
        const { signal } = this.#controller;
        const types = new Set([...this.#routes, ...this.#preemptiveRoutes].flatMap(route => route.bindings.map(binding => binding.type)).filter(type => Families[type] !== 'keyboard'));

        for (const type of types) {
            this.element.addEventListener(type, event => dispatch(event), { signal, capture: true, passive: false });
        }

        refreshLayers();
    }

    /** The best route for the event among the given ones, and the rule that decided between rivals. */
    match(event, routes = this.#routes) {
        const candidates = routes
            .flatMap(route => route.bindings.filter(binding => matches(binding, event)).map(binding => ({ route, binding, specificity: specificity(binding) })))
            .sort((left, right) => right.specificity - left.specificity || right.route.priority - left.route.priority || left.route.registration.order - right.route.registration.order);

        if (candidates.length === 0) {
            return null;
        }

        const [bestCandidate, rival] = candidates;
        const tie = !rival ? null
            : bestCandidate.specificity !== rival.specificity ? 'specificity'
            : bestCandidate.route.priority !== rival.route.priority ? 'priority'
            : 'registration-order';

        return { route: bestCandidate.route, binding: bestCandidate.binding, tie };
    }
}

// A route's effective bindings are the host's override for its action when one exists, else its own.
function normalizeRoute(route, registration) {
    if (!ActionIdentifier.test(route.action ?? '')) {
        throw new Error(`The action '${route.action}' must be named '{owner}.{action}', such as 'composer.bold', so a host override keys one thing.`);
    }

    const defaults = route.bindings ?? [];
    const override = policy.bindings.get(route.action);
    const bindings = override === undefined ? defaults : applyOverride(defaults, override);

    for (const binding of bindings) {
        validateModifiers(binding);
    }

    return {
        action: route.action,
        handle: route.handle ?? null,
        registration,
        defaultBindings: defaults,
        bindings,
        source: override === undefined ? 'default' : 'host',
        priority: route.priority ?? 0,
        preventDefault: route.preventDefault ?? null,
        propagation: route.propagation ?? null,
    };
}

// What a route leaves unsaid comes from the class of the binding that matched.
function suppressionOf(route, binding) {
    return {
        preventDefault: route.preventDefault ?? ClassDefaults[binding.type]?.preventDefault ?? false,
        propagation: route.propagation ?? ClassDefaults[binding.type]?.propagation ?? 'continue',
    };
}

function applyOverride(defaults, override) {
    if (override === null) {
        return [];
    }

    if (Array.isArray(override)) {
        return override;
    }

    if (override.replace != null) {
        return override.replace;
    }

    const removedBindings = override.remove ?? [];

    return [...defaults.filter(binding => !removedBindings.some(removed => describesBinding(removed, binding))), ...(override.add ?? [])];
}

// A host removes each default its binding describes: every field the removal states agrees with the default's, its type always,
// its key compared as a key is matched, and a field it leaves unstated agrees with any. A stated modifier agrees with a default that
// requires the same, as a key binding requires Control, Alt and Meta up unless it states them, or that matches either way, as a key
// binding's Shift does unless stated; the platform's shortcut key is stated only by requiring it. A predicate a script gives its
// default is no part of what a host names.
function describesBinding(removed, binding) {
    const isStated = value => value !== null && value !== undefined;
    const isKeyboard = Families[binding.type] === 'keyboard';
    const requirementOf = field => binding.modifiers?.[field] ?? (isKeyboard && field !== 'shift' ? false : null);

    return removed.type === binding.type
        && (removed.typing !== true || binding.typing === true)
        && (!isStated(removed.key) || (isStated(binding.key) && removed.key.toLowerCase() === binding.key.toLowerCase()))
        && ['axis', 'button', 'buttons', 'pointerType'].every(field => !isStated(removed[field]) || removed[field] === (binding[field] ?? null))
        && (!isStated(removed.data) || JSON.stringify(removed.data) === JSON.stringify(binding.data ?? null))
        && ModifierFields.every(field => !isStated(removed.modifiers?.[field]) || [removed.modifiers[field], null].includes(requirementOf(field)))
        && (removed.modifiers?.primary !== true || binding.modifiers?.primary === true);
}

// `primary` names the platform's shortcut key, so a binding cannot also require that key absent.
function validateModifiers(binding) {
    const modifiers = binding.modifiers ?? {};

    if (modifiers.primary === true && (isApplePlatform ? modifiers.meta === false : modifiers.control === false)) {
        throw new Error('A binding cannot require the primary modifier and require it absent.');
    }
}

function sameBinding(left, right) {
    return left.type === right.type
        && BindingFields.every(field => (left[field] ?? null) === (right[field] ?? null) || (Array.isArray(left[field]) && JSON.stringify(left[field]) === JSON.stringify(right[field])))
        && [...ModifierFields, 'primary'].every(field => (left.modifiers?.[field] ?? null) === (right.modifiers?.[field] ?? null));
}

// A key a field or a scope names for its routes, pressed before its scope registers, is kept from the target and every listener
// until it does.
function holdKey(event) {
    if (replayedInputs.has(event) || !(event.target instanceof Element)) {
        return;
    }

    const element = event.target.closest(`[${RouteKeysAttribute}]`);

    if (element && namesInput(element, RouteKeysAttribute, event.key) && isHeldFor(element, event)) {
        holdInput(element, event, KeyboardEvent, { key: event.key, code: event.code, location: event.location, shiftKey: event.shiftKey, repeat: event.repeat });
    }
}

// A press begun within an element that names its clicks, while its scope has yet to register, is followed to its click, so a click
// is held only as the end of a press that stayed where it began; a released press whose click never came goes at the next press.
function notePress(event) {
    for (const [pointerId, press] of presses) {
        if (press.isReleased) {
            presses.delete(pointerId);
        }
    }

    const element = event.target instanceof Element ? event.target.closest(`[${RouteClicksAttribute}]`) : null;

    if (element && !scopes.has(element)) {
        presses.set(event.pointerId, { element, clientX: event.clientX, clientY: event.clientY, isDrag: false, isReleased: false });
    }
}

function notePressTravel(event) {
    const press = presses.get(event.pointerId);

    if (press && Math.hypot(event.clientX - press.clientX, event.clientY - press.clientY) >= DragDistance) {
        press.isDrag = true;
    }
}

function notePressRelease(event) {
    const press = presses.get(event.pointerId);

    if (press) {
        notePressTravel(event);
        press.isReleased = true;
    }
}

// A click that ends a press followed from before its element's scope registered is kept from the target and every listener until
// the scope does; one ending a press that travelled as a drag is kept from them whether or not the scope has since registered, so a
// drag never becomes a click. A click raised from the keyboard or by a script ends no press, and is the target's own.
function holdClick(event) {
    if (replayedInputs.has(event) || event.detail === 0 || !(event.target instanceof Element)) {
        return;
    }

    // A click the browser raises for a press names its pointer; one that names none ends the latest press.
    const pointerId = event.pointerId ?? [...presses.keys()].at(-1);
    const press = presses.get(pointerId);
    presses.delete(pointerId);

    if (!press?.element.contains(event.target) || !namesInput(press.element, RouteClicksAttribute, String(event.button)) || isResolvedWithin(press.element, event)) {
        return;
    }

    if (press.isDrag) {
        event.preventDefault();
        event.stopImmediatePropagation();
    } else if (isHeldFor(press.element, event)) {
        holdInput(press.element, event, globalThis.PointerEvent && event instanceof PointerEvent ? PointerEvent : MouseEvent, {
            detail: event.detail,
            button: event.button,
            buttons: event.buttons,
            clientX: event.clientX,
            clientY: event.clientY,
            screenX: event.screenX,
            screenY: event.screenY,
            shiftKey: event.shiftKey,
            pointerId: event.pointerId,
            pointerType: event.pointerType,
            isPrimary: event.isPrimary,
        });
    }
}

// Whether the element names the input among those its routes take in.
function namesInput(element, attribute, input) {
    return element.getAttribute(attribute)?.split(' ').includes(input) === true;
}

// Whether an input made within the element is held for it: made with no modifier other than Shift, while the element has yet to
// register, and with nothing between the target and the element taking it first, as a native control or a registered scope would
// once the element's scope registers.
function isHeldFor(element, event) {
    return !event.ctrlKey && !event.metaKey && !event.altKey && !scopes.has(element) && !isResolvedWithin(element, event);
}

// Keeps the input from its target and every listener, with what raising it again takes and what it was made on; an input no longer
// held gives its place up to the next first.
function holdInput(element, event, EventType, init) {
    heldInputs.splice(0, heldInputs.length, ...heldInputs.filter(isStillHeld));

    if (heldInputs.length >= MaximumHeldInputs) {
        return;
    }

    event.preventDefault();
    event.stopImmediatePropagation();
    heldInputs.push({ element, target: event.target, owner: element.getAttribute('data-rid'), chain: chainOf(event.target, element), EventType, type: event.type, init });
}

// The elements from the target out to the element naming the input, each with the attributes it carried.
function chainOf(target, element) {
    const chain = [];

    for (let node = target; node; node = node.parentElement) {
        chain.push({ node, attributes: new Map([...node.attributes].map(attribute => [attribute.name, attribute.value])) });

        if (node === element) {
            break;
        }
    }

    return chain;
}

// Whether what an input was made on is still what it was: the target inside the element through the same elements, and the element
// on the page as the same component's.
function isStillHeld({ element, target, owner, chain }) {
    if (!element.isConnected || element.getAttribute('data-rid') !== owner) {
        return false;
    }

    let node = target;

    for (const link of chain) {
        if (node !== link.node) {
            return false;
        }

        node = node.parentElement;
    }

    return chain.at(-1).node === element;
}

// Whether a held input is raised again: still held, its element's scope registered, and every item the scope's registrations read
// at the target, by the attribute each names, the item the input landed on.
function isDeliverable(held) {
    const scope = scopes.get(held.element);

    return isStillHeld(held) && scope !== undefined && scope.registrations.every(registration => isSameItem(held.chain, registration.profile.itemAttribute));
}

// Whether the nearest element out from the target carrying the attribute, then or now, carries the value it carried then.
function isSameItem(chain, attribute) {
    const holder = attribute ? chain.find(link => link.attributes.has(attribute) || link.node.hasAttribute(attribute)) : null;

    return !holder || holder.attributes.get(attribute) === holder.node.getAttribute(attribute);
}

// Whether the input's resolution ends before it reaches the element: at a scope that routes it or bounds it, or at a native
// control that takes it, between the target and the element.
function isResolvedWithin(element, event) {
    for (const node of event.composedPath()) {
        if (node === element) {
            return false;
        }

        if (!(node instanceof Element)) {
            continue;
        }

        const scope = scopes.get(node);

        if (scope?.match(event) || nativeClaims(node, event) || scope?.isActive || scope?.isModal || scope?.boundary.has(event.type)) {
            return true;
        }
    }

    return false;
}

// Raises again, in the order the reader made them, the keys and clicks held for an element whose scope has just registered, once
// the registration has returned and every replay before it has run; a finished event has no path left to resolve, so each is an
// event of its own, raised once, on what it was made on.
function replayHeldInputs(element) {
    const replayed = heldInputs.filter(held => held.element === element);

    if (replayed.length === 0) {
        return;
    }

    heldInputs.splice(0, heldInputs.length, ...heldInputs.filter(held => held.element !== element));

    replaying = replaying.then(() => {
        for (const held of replayed) {
            if (!isDeliverable(held)) {
                continue;
            }

            const event = new held.EventType(held.type, { ...held.init, bubbles: true, cancelable: true, composed: true });
            replayedInputs.add(event);
            held.target.dispatchEvent(event);
        }
    });
}

function ensureDocumentListeners() {
    if (documentListeners) {
        return;
    }

    documentListeners = new AbortController();
    const { signal } = documentListeners;

    document.addEventListener('keydown', event => dispatch(event), { signal, capture: true });
    document.addEventListener('keyup', event => dispatch(event), { signal, capture: true });
    document.addEventListener('pointerdown', event => dispatch(event), { signal, capture: true });
    document.addEventListener('pointerup', event => stampRelease(event), { signal, capture: true });
    document.addEventListener('pointercancel', event => forgetSuppressedClick(event.pointerId), { signal, capture: true });
    document.addEventListener('click', event => swallowSuppressedClick(event), { signal, capture: true });
    document.addEventListener('cancel', event => offerCloseRequest(event), { signal, capture: true });
    document.addEventListener('input', event => noteEdit(event.target), { signal, capture: true });

    // Heard on the window, ahead of every listener on the document, Blazor's among them, so a change held back reaches none of them.
    globalThis.addEventListener('change', event => noteChange(event), { signal, capture: true });
}

function noteEdit(field) {
    if (field instanceof HTMLInputElement || field instanceof HTMLTextAreaElement || (field instanceof HTMLElement && field.isContentEditable)) {
        editedFields.add(field);
        committedFields.delete(field);
    }
}

// A text field's own change for an edit the router already committed reports nothing new, so it is held back from every listener.
function noteChange(event) {
    const field = event.target;
    editedFields.delete(field);

    if (!committingChanges.has(event) && committedFields.has(field)) {
        committedFields.delete(field);
        event.stopImmediatePropagation();
    }
}

// The browser reports a text field's change as it loses the focus, and an editable's script commits at its own pace; an action routed
// while it holds the focus would run first.
function commitEdit() {
    const field = document.activeElement;

    if (field !== null && editedFields.has(field)) {
        const change = new Event('change', { bubbles: true });
        editedFields.delete(field);
        committingChanges.add(change);

        if (field instanceof HTMLInputElement || field instanceof HTMLTextAreaElement) {
            committedFields.add(field);
        }

        field.dispatchEvent(change);
    }
}

// A platform close request does not bubble, so it is heard in the capture phase and offered from the element it was raised at.
function offerCloseRequest(event) {
    const decision = event.target instanceof Element ? requestDismiss(event.target) : null;

    if (decision?.preventDefault) {
        event.preventDefault();
    }
}

// An event reaches the router through more than one listener; the first decides for all of them.
function dispatch(event) {
    if (dispatchedEvents.has(event)) {
        return;
    }

    dispatchedEvents.add(event);

    if (event.type === 'pointerdown') {
        suppressedClick = null;
        pendingPress = { pointerId: event.pointerId, claimant: clickClaimant(event) };
    }

    const resolution = resolve(event);
    apply(event, resolution);

    // A click ends the press it followed; one raised from the keyboard followed none, and one held and raised again followed a
    // press the router never saw.
    if (event.type === 'click' && event.detail > 0 && !replayedInputs.has(event)) {
        pendingPress = null;
    }

    // A press passed through dismisses the foremost registration and then belongs to whatever was pressed.
    if (resolution.reason === 'press-away' && resolution.registration.pressAway === 'pass-through') {
        apply(event, resolvePreemptive(event) ?? resolveStructural(event));
    }
}

function apply(event, resolution) {
    if (resolution.action === null || resolution.precedence === 'native') {
        return;
    }

    if (resolution.preventDefault) {
        event.preventDefault();
    }

    if (resolution.propagation === 'stop') {
        event.stopPropagation();
    }

    commitEdit();

    if (resolution.route) {
        if (resolution.binding.typing === true) {
            typed = { at: event.timeStamp, pause: resolution.binding.pause, registration: resolution.registration };
        }

        resolution.registration.run(resolution.route, resolution.binding, event);
        return;
    }

    if (resolution.reason === 'press-away' && resolution.registration.pressAway === 'dismiss' && event.target instanceof Element) {
        suppressedClick = { pointerId: event.pointerId, target: event.target, time: performance.now() };
    }

    resolution.registration.dismiss(resolution.action, resolution.reason);
}

// The click that follows the press is the one from the same pointer, on what was pressed or on what captured it, within
// the period after release; any other click from a pointer ends the suppression without being swallowed, and a click raised
// from the keyboard, or held and raised again, follows no press the suppression knows, so it is never swallowed and leaves the
// suppression as it was.
function swallowSuppressedClick(event) {
    if (!suppressedClick || event.detail === 0 || replayedInputs.has(event)) {
        return;
    }

    const { pointerId, target, time } = suppressedClick;
    suppressedClick = null;
    const samePointer = event.pointerId === undefined || event.pointerId === pointerId;
    const isRelated = event.target instanceof Node && (target.contains(event.target) || event.target.contains(target));

    if (samePointer && isRelated && performance.now() - time <= ClickSuppressionPeriod) {
        event.stopPropagation();
        event.preventDefault();
    }
}

// The period a suppressed click has runs from the release, since a drag lasts as long as the pointer is held.
function stampRelease(event) {
    if (suppressedClick?.pointerId === event.pointerId) {
        suppressedClick.time = performance.now();
    }
}

function forgetSuppressedClick(pointerId) {
    if (suppressedClick?.pointerId === pointerId) {
        suppressedClick = null;
    }

    if (pendingPress?.pointerId === pointerId) {
        pendingPress = null;
    }
}

/** The innermost scope on the press's path with a click route, and whether it was active, so its click is never another scope's. */
function clickClaimant(event) {
    for (const node of event.composedPath()) {
        const scope = node instanceof Element ? scopes.get(node) : null;

        if (scope?.routes.some(route => route.bindings.some(binding => Families[binding.type] === 'click'))) {
            return { scope, wasActive: scope.isActive };
        }
    }

    return null;
}

// A click from the pointer whose press stood in a scope that has since gone, or turned inactive, belongs to nothing,
// rather than falling to the scope beneath.
function isAbandoned(event) {
    const claimant = pendingPress?.claimant;

    if (!claimant || event.detail === 0 || (event.pointerId !== undefined && event.pointerId !== pendingPress.pointerId)) {
        return false;
    }

    return scopes.get(claimant.scope.element) !== claimant.scope || (claimant.wasActive && !claimant.scope.isActive);
}

function resolvePreemptive(event) {
    const host = scopes.get(document.documentElement);
    const match = host?.match(event, host.preemptiveRoutes);

    return match ? routed(event, host, match, 'preemptive') : null;
}

// The walk ends at the first route that matches, at a native control that consumes the input,
// or at a scope that is a boundary for the input's class; only a matching route yields an action.
// A shadow root on the path is stepped over, so the walk goes on to the host and its scopes.
function resolveStructural(event) {
    for (const node of event.composedPath()) {
        if (!(node instanceof Element)) {
            continue;
        }

        const scope = scopes.get(node);
        const match = scope?.match(event);

        if (match) {
            return routed(event, scope, match, 'structural');
        }

        if (nativeClaims(node, event)) {
            return { ...unowned(event, 'native control'), owner: node, precedence: 'native' };
        }

        if (scope && (scope.isActive || scope.isModal)) {
            return { ...unowned(event, 'active boundary'), owner: node, scope };
        }

        if (scope?.boundary.has(event.type)) {
            return { ...unowned(event, `boundary for ${event.type}`), owner: node, scope };
        }
    }

    return unowned(event, 'no scope routes it');
}

function routed(event, scope, { route, binding, tie }, precedence) {
    return {
        owner: scope.element,
        scope,
        registration: route.registration,
        route,
        binding,
        input: describeInput(event),
        action: route.action,
        handler: route.handle,
        ...suppressionOf(route, binding),
        precedence,
        source: route.source,
        tie,
        reason: tie ? `route ${route.action}, chosen by ${tie}` : `route ${route.action}`,
    };
}

function resolveAmbient(event, reason) {
    const entry = getForemostEntry();
    const behavior = reason === 'escape' ? entry.escape : entry.pressAway;
    const action = behavior === 'ignore' ? null : reason === 'escape' ? behavior : 'dismiss';
    const consumes = action !== null && behavior !== 'pass-through';

    return {
        owner: entry.element,
        scope: entry.scope,
        registration: entry,
        route: null,
        binding: null,
        input: describeInput(event),
        action,
        handler: null,
        preventDefault: consumes,
        propagation: consumes ? 'stop' : 'continue',
        precedence: 'active',
        tie: null,
        reason,
    };
}

// A modal dialog that holds no scope stands above every registration, the page beneath it inert, so the input aimed at it is no
// registration's Escape or press away: a registration beneath it, which it covers, is never dismissed by it.
function isAimedAboveEveryScope(event) {
    const dialog = event.composedPath().find(node => node instanceof HTMLDialogElement && node.matches(':modal'));

    return dialog !== undefined && ![...scopes.keys()].some(element => isWithin(element, dialog));
}

// Whether the node stands inside the container, across the shadow roots between them.
function isWithin(node, container) {
    for (let current = node; current; current = current.parentNode ?? (current instanceof ShadowRoot ? current.host : null)) {
        if (current === container) {
            return true;
        }
    }

    return false;
}

function unowned(event, reason) {
    return { owner: null, scope: null, registration: null, route: null, binding: null, input: describeInput(event), action: null, handler: null, preventDefault: false, propagation: 'continue', precedence: 'none', tie: null, reason };
}

/**
 * Foremost is decided by the modal barrier, then parentage, then activation order, then
 * registration order. A later rule never overrides an earlier one.
 */
function getForemostEntry() {
    return getOrderedActiveEntries().at(-1) ?? null;
}

// Beneath the topmost modal registration, only that registration, the others on its scope, and
// the registrations whose parent chain reaches its scope are eligible.
function getOrderedActiveEntries() {
    const barrier = activeEntries.filter(entry => entry.modal).at(-1) ?? null;
    const chains = ancestorChains(activeEntries);
    const eligibleEntries = barrier
        ? activeEntries.filter(entry => entry.scope === barrier.scope || chains.get(entry).includes(barrier.scope))
        : [...activeEntries];

    return eligibleEntries.sort((left, right) =>
        rankOf(left, eligibleEntries, chains) - rankOf(right, eligibleEntries, chains)
        || depthOf(left, eligibleEntries, chains) - depthOf(right, eligibleEntries, chains)
        || left.activation - right.activation
        || left.order - right.order);
}

/** Each registration's ancestor scopes, walked once for a whole ordering. */
function ancestorChains(entries) {
    return new Map(entries.map(entry => [entry, entry.ancestors()]));
}

// A registration stands no lower than the ancestors it is inside, so a child outranks its own
// parent and nothing else that was activated after it.
function rankOf(entry, among, chains) {
    const ancestors = chains.get(entry);

    return Math.max(entry.activation, ...among.filter(other => ancestors.includes(other.scope)).map(other => other.activation));
}

function depthOf(entry, among, chains) {
    return chains.get(entry).filter(ancestor => among.some(other => other.scope === ancestor)).length;
}

// The elements the last refresh stamped, so one that is released or no longer active loses its layer.
let layeredElements = new Set();

function refreshLayers() {
    const orderedEntries = getOrderedActiveEntries();
    const stampedElements = new Set(orderedEntries.map(entry => entry.element));

    for (const element of layeredElements) {
        if (!stampedElements.has(element)) {
            element.removeAttribute('data-forma-layer');
        }
    }

    orderedEntries.forEach((entry, index) => entry.element.setAttribute('data-forma-layer', String(index + 1)));
    layeredElements = stampedElements;
}

function specificity(binding) {
    const modifiers = binding.modifiers ?? {};

    return BindingFields.filter(field => binding[field] != null).length
        + ModifierFields.filter(field => modifiers[field] != null).length
        + (modifiers.primary === true ? 1 : 0);
}

/** Whether a binding matches the event, by the rules of the event's family; its predicate is asked last, once the vocabulary has agreed. */
function matches(binding, event) {
    return binding.type === event.type && matchesFamily(binding, event) && (!binding.when || binding.when(event));
}

function matchesFamily(binding, event) {
    switch (Families[event.type]) {
        case 'keyboard':
            // A typing binding matches any printable character, whatever modifiers composing it took, and a space only
            // where it goes on typing, so any other space keeps its own default where nothing else routes it.
            if (binding.typing === true) {
                return isTyping(event) && (event.key.trim() !== '' || continuesTyping(event));
            }

            return (binding.key == null || binding.key.toLowerCase() === shortcutKeyOf(event)) && modifiersMatch(binding, event, true);
        case 'wheel':
            return axisMatches(binding.axis, event) && modifiersMatch(binding, event, false);
        case 'pointer':
            return (binding.button == null || binding.button === event.button)
                && (binding.buttons == null || (event.buttons & binding.buttons) === binding.buttons)
                && (binding.pointerType == null || binding.pointerType === event.pointerType)
                && modifiersMatch(binding, event, false);
        case 'click':
            return (binding.button == null || binding.button === event.button) && modifiersMatch(binding, event, false);
        case 'drop':
            return binding.data == null || binding.data.some(kind => event.dataTransfer?.types?.includes(kind));
        default:
            return true;
    }
}

// A key binding requires Control, Meta and Alt absent unless stated, and Shift either way unless stated;
// a pointer or wheel binding cares only about the modifiers it states. `primary` stands for Meta on
// Apple platforms and Control elsewhere.
function modifiersMatch(binding, event, isStrict) {
    const modifiers = binding.modifiers ?? {};
    const isPrimaryRequired = modifiers.primary === true;
    const expectedModifiers = {
        control: modifiers.control ?? (isPrimaryRequired && !isApplePlatform ? true : isStrict ? false : null),
        meta: modifiers.meta ?? (isPrimaryRequired && isApplePlatform ? true : isStrict ? false : null),
        alt: modifiers.alt ?? (isStrict ? false : null),
        shift: modifiers.shift ?? null,
    };

    return (expectedModifiers.control === null || expectedModifiers.control === event.ctrlKey)
        && (expectedModifiers.meta === null || expectedModifiers.meta === event.metaKey)
        && (expectedModifiers.alt === null || expectedModifiers.alt === event.altKey)
        && (expectedModifiers.shift === null || expectedModifiers.shift === event.shiftKey);
}

function axisMatches(axis, event) {
    switch (axis) {
        case 'vertical':
            return Math.abs(event.deltaY) >= Math.abs(event.deltaX);
        case 'horizontal':
            return Math.abs(event.deltaX) > Math.abs(event.deltaY);
        default:
            return true;
    }
}

function isComposing(event) {
    return event.isComposing === true || event.key === 'Process' || event.key === 'Dead';
}

/** Whether a native control consumes the input itself, per element and per input. */
function nativeClaims(element, event) {
    if (element.matches(':disabled')) {
        return false;
    }

    // A click on a native control is the control's own activation.
    if (Families[event.type] === 'click') {
        return element.matches(Controls.Interactive);
    }

    if (element.matches('[contenteditable]:not([contenteditable="false"])')) {
        return event.type === 'keydown' ? editsText(event, { claimsVerticalKeys: true, claimsPagingKeys: true, claimsRichShortcuts: true }) : event.type === 'wheel' && scrolls(element);
    }

    if (element instanceof HTMLTextAreaElement) {
        return event.type === 'keydown' ? editsText(event, { claimsVerticalKeys: true, claimsPagingKeys: true }) : event.type === 'wheel' && scrolls(element);
    }

    if (element instanceof HTMLSelectElement) {
        return event.type === 'keydown' && (HorizontalKeys.has(event.key) || VerticalKeys.has(event.key) || PagingKeys.has(event.key) || event.key === 'Enter' || event.key === ' ' || isTyping(event));
    }

    if (element instanceof HTMLInputElement) {
        return inputClaims(element, event);
    }

    // A space that goes on typing is left to the scope typing reaches, so a typed label can hold one.
    if (event.type === 'keydown' && (element instanceof HTMLButtonElement || element.matches('a[href], summary, [role="button"], [role="link"]'))) {
        return event.key === 'Enter' || (event.key === ' ' && !continuesTyping(event));
    }

    // The browser's own transport: arrows seek and set the volume, Home and End jump, Enter and Space play and pause.
    if (event.type === 'keydown' && element.matches('video[controls], audio[controls]')) {
        return HorizontalKeys.has(event.key) || VerticalKeys.has(event.key) || event.key === 'Enter' || event.key === ' ';
    }

    // Anything that scrolls on its own takes the turn along the axis it scrolls, as the browser would scroll it.
    return event.type === 'wheel' && scrollsAlong(element, event);
}

function scrollsAlong(element, event) {
    const style = getComputedStyle(element);

    if (axisMatches('vertical', event)) {
        return Scrolling.isScroller(element, style);
    }

    const { overflowX } = style;

    return (overflowX === 'auto' || overflowX === 'scroll' || overflowX === 'overlay') && element.scrollWidth > element.clientWidth;
}

function inputClaims(input, event) {
    const { type } = input;

    if (TextInputTypes.has(type)) {
        const claimsVerticalKeys = type === 'number';

        return event.type === 'keydown' ? editsText(event, { claimsVerticalKeys }) : event.type === 'wheel' && claimsVerticalKeys && document.activeElement === input;
    }

    if (event.type !== 'keydown') {
        return false;
    }

    if (SegmentedInputTypes.has(type)) {
        return HorizontalKeys.has(event.key) || VerticalKeys.has(event.key) || EditingKeys.has(event.key) || isTyping(event);
    }

    if (type === 'range') {
        return HorizontalKeys.has(event.key) || VerticalKeys.has(event.key) || PagingKeys.has(event.key);
    }

    if (type === 'radio') {
        return event.key.startsWith('Arrow') || event.key === ' ';
    }

    if (type === 'checkbox') {
        return event.key === ' ';
    }

    if (type === 'button' || type === 'submit' || type === 'reset' || type === 'file' || type === 'color' || type === 'image') {
        return event.key === 'Enter' || event.key === ' ';
    }

    return false;
}

function editsText(event, { claimsVerticalKeys = false, claimsPagingKeys = false, claimsRichShortcuts = false }) {
    if (isTyping(event) || HorizontalKeys.has(event.key) || EditingKeys.has(event.key)) {
        return true;
    }

    if ((claimsVerticalKeys && VerticalKeys.has(event.key)) || (claimsPagingKeys && PagingKeys.has(event.key))) {
        return true;
    }

    const key = shortcutKeyOf(event);

    return (event.ctrlKey || event.metaKey) && (EditingShortcuts.has(key) || (claimsRichShortcuts && RichEditingShortcuts.has(key)));
}

// The key a binding is compared with: the key the event names, in lower case, or the Latin letter or digit in the key's place
// where a layout of another script names a letter of its own under a held modifier, as a browser reads its own shortcuts.
function shortcutKeyOf(event) {
    const key = event.key.toLowerCase();
    const isOtherScript = event.key.length === 1 && event.key.charCodeAt(0) > 0x7F;

    if (!isOtherScript || !(event.ctrlKey || event.metaKey || event.altKey) || event.getModifierState?.('AltGraph')) {
        return key;
    }

    const placed = /^(?:Key([A-Z])|Digit([0-9]))$/.exec(event.code ?? '');

    return placed ? (placed[1] ?? placed[2]).toLowerCase() : key;
}

// A space typed within the pause of the last character a typing route took goes on typing.
function continuesTyping(event) {
    return event.key === ' ' && typed !== null && event.timeStamp - typed.at <= typed.pause;
}

// A character typed through AltGr arrives with Control and Alt both held.
function isTyping(event) {
    if (event.key.length !== 1) {
        return false;
    }

    if (event.getModifierState?.('AltGraph')) {
        return true;
    }

    return !event.ctrlKey && !event.metaKey && !event.altKey;
}

function scrolls(element) {
    return element.scrollHeight > element.clientHeight;
}

// A call to a .NET owner is delivered until the owner answers it, and a rejection is reported.
function observe(promise) {
    if (!promise) {
        return;
    }

    const delivery = promise.catch(error => console.error('InputRouter: the .NET owner rejected the call.', error));
    deliveries.add(delivery);
    delivery.finally(() => deliveries.delete(delivery));
}

/** The input as its family describes it, `family` first so a .NET owner can read it as the matching record. */
function describeInput(event) {
    const family = Families[event.type] ?? 'other';

    switch (family) {
        case 'keyboard':
            return { family, type: event.type, key: event.key, code: event.code, modifiers: describeModifiers(event), timestamp: event.timeStamp };
        case 'wheel':
            return { family, type: event.type, deltaX: event.deltaX, deltaY: event.deltaY, deltaMode: event.deltaMode, modifiers: describeModifiers(event) };
        case 'pointer':
        case 'click':
            // A click is a pointer's, described as one so a .NET owner reads it as a pointer input.
            return { family: 'pointer', type: event.type, pointerId: event.pointerId, pointerType: event.pointerType || 'unknown', button: event.button, buttons: event.buttons, clientX: event.clientX, clientY: event.clientY, modifiers: describeModifiers(event) };
        case 'drop':
            return { family, type: event.type, data: [...(event.dataTransfer?.types ?? [])], clientX: event.clientX, clientY: event.clientY };
        default:
            return { family, type: event.type };
    }
}

function describeModifiers(event) {
    return { control: event.ctrlKey === true, meta: event.metaKey === true, alt: event.altKey === true, shift: event.shiftKey === true, primary: (isApplePlatform ? event.metaKey : event.ctrlKey) === true };
}
