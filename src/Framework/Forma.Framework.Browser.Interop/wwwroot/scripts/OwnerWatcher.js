/**
 * OwnerWatcher — what an owner observes of its elements
 */

import { Transfer } from '../../core/scripts/Transfer.js';
import { CapabilityCounts } from './CapabilityCounts.js';
import { RegistrationTable } from './RegistrationTable.js';
import { StateDelivery } from './StateDelivery.js';

/** @typedef {import('./DomElements.js').DomElements} DomElements */
/** @typedef {{ invokeMethodAsync: (name: string, ...args: unknown[]) => Promise<unknown> }} Receiver */
/** @typedef {{ token: string, generation: number, capability: string, target: Element, options: object }} Request */

// The capabilities observed on each element, across every owner.
const observedCapabilities = new CapabilityCounts();

// The deliveries of every observation installed, across every owner.
const deliveries = new Set();

/** @type {WeakMap<Element, Map<string, unknown>>} The state each capability last measured of each element, across every owner. */
const measuredStates = new WeakMap();

/**
 * The capabilities observed on `target`, their observers in place and delivering.
 * @param {Element | null} target
 */
export function describeObserved(target) {
    return observedCapabilities.capabilitiesOf(target);
}

/**
 * The state each capability observed on `target` last measured of it, by capability, whether or not its owner has taken it.
 * @param {Element | null} target
 */
export function describeMeasured(target) {
    const states = target instanceof Element ? measuredStates.get(target) : undefined;

    return Object.fromEntries(describeObserved(target).filter(capability => states?.has(capability)).map(capability => [capability, states.get(capability)]));
}

// Notes the state a capability measured of an element.
function noteMeasured(target, capability, state) {
    const states = measuredStates.get(target) ?? new Map();
    states.set(capability, state);
    measuredStates.set(target, states);
}

/** Settles once every state an observation offered its owner before it, across every owner, has been answered. */
export function statesAnswered() {
    return Promise.all([...deliveries].map(delivery => delivery.delivered())).then(() => {});
}

/** The observer each capability observes through. */
const Observers = {
    scroll: () => import('./scrolling/ScrollStateObserver.js').then(module => module.ScrollStateObserver),
    intersection: () => import('./scrolling/IntersectionStateObserver.js').then(module => module.IntersectionStateObserver),
    size: () => import('./geometry/SizeObserver.js').then(module => module.SizeObserver),
    focus: () => import('./focus/FocusStateObserver.js').then(module => module.FocusStateObserver),
    selection: () => import('./text/TextSelectionObserver.js').then(module => module.TextSelectionObserver),
    autofill: () => import('./text/AutofillObserver.js').then(module => module.AutofillObserver),
};

export class OwnerWatcher {
    #runtimeKey;
    #elements;
    #registrations = new RegistrationTable();

    /**
     * @param {string} runtimeKey The owner's runtime key.
     * @param {DomElements} elements The owner's DomElements.
     */
    constructor(runtimeKey, elements) {
        this.#runtimeKey = runtimeKey;
        this.#elements = elements;
    }

    /**
     * Starts the observation the request names and returns its first state.
     * @param {Request} request
     * @param {Receiver} receiver The owner's receiver.
     */
    async watch({ token, generation, capability, target, options }, receiver) {
        const load = Observers[capability];

        if (!load) {
            throw new Error(`The capability '${capability}' cannot be observed.`);
        }

        if (!this.#registrations.begin(token, generation)) {
            return null;
        }

        const Observer = await load();

        if (!(target instanceof Element) || !this.#registrations.isCurrent(token, generation)) {
            return null;
        }

        const delivery = new StateDelivery(
            state => receiver.invokeMethodAsync('NotifyAsync', token, generation, Transfer.of(state)),
            error => console.error(`Forma: the ${capability} state of owner ${this.#runtimeKey}, registration ${token}.${generation}, could not be delivered; delivery waits for a refresh.`, error),
            { deliversEveryState: Observer.deliversEveryState === true });
        const observer = new Observer(target, options, state => {
            noteMeasured(target, capability, state);
            delivery.offer(state);
        });
        const hold = this.#elements.get(target).hold(() => this.#registrations.remove(token, generation));
        let isCounted = false;
        deliveries.add(delivery);

        this.#registrations.install(token, generation, {
            observer,
            delivery,
            dispose() {
                hold.dispose();
                observer.dispose();
                delivery.close();
                deliveries.delete(delivery);

                if (isCounted) {
                    observedCapabilities.remove(target, capability);
                }
            },
        });

        const baseline = observer.read();
        noteMeasured(target, capability, baseline);

        // Counted once its delivery opens, so whatever acts on the description finds each later state sent as it is measured; a release
        // before then, a refused install's among them, closes the delivery and has no count to take back.
        delivery.open(() => {
            isCounted = true;
            observedCapabilities.add(target, capability);
        });

        return baseline;
    }

    /** Releases the observation the token holds. */
    unwatch(token, generation) {
        this.#registrations.remove(token, generation);
    }

    /** Resumes and measures afresh the observation the token holds, returning whether it holds one. */
    refresh(token, generation) {
        const observation = this.#registrations.isCurrent(token, generation) ? this.#registrations.get(token) : null;

        if (!observation) {
            return false;
        }

        observation.observer.refresh();
        observation.delivery.resume();

        return true;
    }

    dispose() {
        this.#registrations.dispose();
    }
}
