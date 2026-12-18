/**
 * ResizeObserverPool — the document's one resize observer
 */

/** @typedef {(entry: ResizeObserverEntry) => void} SizeListener */

/** @type {ResizeObserver | null} */
let observer = null;

/** @type {Map<Element, Set<SizeListener>>} */
const listenersByTarget = new Map();

/**
 * The latest entry the observer reported for each target, which a listener joining an observed target hears first, since the observer
 * reports nothing new until the target resizes; replaced by the target's next entry, and let go with its last listener.
 * @type {Map<Element, ResizeObserverEntry>}
 */
const latestEntryByTarget = new Map();

export class ResizeObserverPool {
    /**
     * Subscribes the listener to the target's size changes.
     * @param {Element} target
     * @param {SizeListener} listener
     */
    static observe(target, listener) {
        observer ??= new ResizeObserver(entries => ResizeObserverPool.#deliver(entries));
        let listeners = listenersByTarget.get(target);

        let isDisposed = false;

        if (!listeners) {
            listeners = new Set();
            listenersByTarget.set(target, listeners);
            observer.observe(target);
        } else {
            // Ahead of any later entry, since the observer reports in a task of its own.
            queueMicrotask(() => {
                const entry = latestEntryByTarget.get(target);

                if (!isDisposed && entry) {
                    listener(entry);
                }
            });
        }

        listeners.add(listener);

        return {
            /** Has the resize observer measure the target afresh, reporting it to every listener of the target. */
            remeasure() {
                if (!isDisposed) {
                    observer.unobserve(target);
                    observer.observe(target);
                }
            },
            dispose() {
                if (isDisposed) {
                    return;
                }

                isDisposed = true;
                ResizeObserverPool.#forget(target, listener);
            },
        };
    }

    static #deliver(entries) {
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

    static #forget(target, listener) {
        const listeners = listenersByTarget.get(target);

        if (!listeners?.delete(listener) || listeners.size > 0) {
            return;
        }

        listenersByTarget.delete(target);
        latestEntryByTarget.delete(target);
        observer?.unobserve(target);

        if (listenersByTarget.size === 0) {
            observer?.disconnect();
            observer = null;
        }
    }
}
