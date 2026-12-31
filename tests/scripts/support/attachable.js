/**
 * A module an attach names, whose exports make an instance that counts its disposals, or make none.
 */

/**
 * Makes an instance holding what it was made of.
 * @param {...unknown} args What the instance is made of.
 * @returns {{ args: unknown[], disposals: number, dispose: () => void }} The instance.
 */
export function attach(...args) {
    const instance = {
        args,
        disposals: 0,
        dispose() {
            instance.disposals++;
        },
    };

    return instance;
}

/**
 * Makes nothing.
 * @returns {null} Nothing.
 */
export function attachNothing() {
    return null;
}
