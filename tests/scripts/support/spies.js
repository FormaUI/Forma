/**
 * What a test waits on in place of time: the call a spy is about to take.
 */

/**
 * A promise of the arguments of the spy's next call, which still runs the spy's own implementation.
 * @param {import('vitest').Mock} spy
 * @returns {Promise<unknown[]>}
 */
export function whenCalled(spy) {
    const implementation = spy.getMockImplementation();

    return new Promise(resolve => spy.mockImplementationOnce((...args) => {
        resolve(args);

        return implementation?.(...args);
    }));
}
