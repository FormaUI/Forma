/**
 * A test's cleanup, run whole whatever throws on the way, so a step that fails leaves no later step undone for the next
 * test to meet.
 */

/**
 * Runs every step, though one throws, then throws what they threw: the one error alone, or every error together.
 * @param {...(() => void)} steps
 */
export function cleanUp(...steps) {
    const errors = [];

    for (const step of steps) {
        try {
            step();
        } catch (error) {
            errors.push(error);
        }
    }

    if (errors.length === 1) {
        throw errors[0];
    }

    if (errors.length > 1) {
        throw new AggregateError(errors, `${errors.length} cleanup steps failed.`);
    }
}

/**
 * Disposes every handle, in the order given, though one throws, then throws what they threw.
 * @param {Iterable<{ dispose(): void }>} handles
 */
export function disposeEach(handles) {
    cleanUp(...[...handles].map(handle => () => handle.dispose()));
}
