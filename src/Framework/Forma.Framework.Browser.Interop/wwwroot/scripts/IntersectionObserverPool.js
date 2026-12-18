/**
 * IntersectionObserverPool — the document's intersection observers, one for each root, margin and threshold
 */

/** @typedef {(entry: IntersectionObserverEntry) => void} IntersectionListener */
/**
 * An observer, the listeners of each target it observes, and the latest entry it reported for each target, which a listener joining an
 * observed target hears first, since the observer reports nothing new until the target crosses a threshold; replaced by the target's next
 * entry, and let go with its last listener.
 * @typedef {{ observer: IntersectionObserver, listenersByTarget: Map<Element, Set<IntersectionListener>>, latestEntryByTarget: Map<Element, IntersectionObserverEntry> }} Pool
 */

/** @type {Map<Element | null, Map<string, Pool>>} */
const poolsByRoot = new Map();

export class IntersectionObserverPool {
    /**
     * Subscribes the listener to the target's intersection changes against the root.
     * @param {Element} target
     * @param {{ root?: Element | null, rootMargin?: number, threshold?: number }} options The root, null for the viewport; the margin around it in pixels; and the threshold.
     * @param {IntersectionListener} listener
     */
    static observe(target, { root = null, rootMargin = 0, threshold = 0 }, listener) {
        const key = `${rootMargin}|${threshold}`;
        let pools = poolsByRoot.get(root);

        if (!pools) {
            pools = new Map();
            poolsByRoot.set(root, pools);
        }

        let pool = pools.get(key);

        if (!pool) {
            const listenersByTarget = new Map();
            const latestEntryByTarget = new Map();
            const observer = new IntersectionObserver(
                entries => IntersectionObserverPool.#deliver(listenersByTarget, latestEntryByTarget, entries),
                { root, rootMargin: `${rootMargin}px`, threshold });
            pool = { observer, listenersByTarget, latestEntryByTarget };
            pools.set(key, pool);
        }

        let listeners = pool.listenersByTarget.get(target);
        let isDisposed = false;

        if (!listeners) {
            listeners = new Set();
            pool.listenersByTarget.set(target, listeners);
            pool.observer.observe(target);
        } else {
            // Ahead of any later entry, since the observer reports in a task of its own.
            queueMicrotask(() => {
                const entry = pool.latestEntryByTarget.get(target);

                if (!isDisposed && entry) {
                    listener(entry);
                }
            });
        }

        listeners.add(listener);

        return {
            /** Has the observer report the target afresh. */
            remeasure() {
                if (!isDisposed) {
                    pool.observer.unobserve(target);
                    pool.observer.observe(target);
                }
            },
            dispose() {
                if (isDisposed) {
                    return;
                }

                isDisposed = true;
                IntersectionObserverPool.#forget(root, key, pool, target, listener);
            },
        };
    }

    static #deliver(listenersByTarget, latestEntryByTarget, entries) {
        for (const entry of entries) {
            if (listenersByTarget.has(entry.target)) {
                latestEntryByTarget.set(entry.target, entry);
            }

            // A listener can dispose another.
            for (const listener of [...(listenersByTarget.get(entry.target) ?? [])]) {
                listener(entry);
            }
        }
    }

    static #forget(root, key, pool, target, listener) {
        const listeners = pool.listenersByTarget.get(target);

        if (!listeners?.delete(listener) || listeners.size > 0) {
            return;
        }

        pool.listenersByTarget.delete(target);
        pool.latestEntryByTarget.delete(target);
        pool.observer.unobserve(target);

        if (pool.listenersByTarget.size > 0) {
            return;
        }

        pool.observer.disconnect();
        const pools = poolsByRoot.get(root);
        pools.delete(key);

        if (pools.size === 0) {
            poolsByRoot.delete(root);
        }
    }
}
