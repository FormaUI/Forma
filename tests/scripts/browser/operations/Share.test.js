import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { share } from '#browser/operations/Share.js';
import { cleanUp } from '#support/cleanup.js';

describe('Share', () => {
    beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));

    // The navigator's own share is the one its prototype gives, once the test's is gone.
    afterEach(() => cleanUp(
        () => delete navigator.share,
        () => vi.restoreAllMocks(),
    ));

    const shareRejecting = name => Object.defineProperty(navigator, 'share', {
        value: vi.fn(() => Promise.reject(new DOMException('The share did not run.', name))),
        configurable: true,
    });

    it('resolves to whether the subject was shared', async () => {
        Object.defineProperty(navigator, 'share', { value: vi.fn(() => Promise.resolve()), configurable: true });

        expect(await share('Stage 12', 'https://example.com/stage-12')).toBe(true);
    });

    it('leaves a share the reader dismissed unreported', async () => {
        shareRejecting('AbortError');

        const shared = await share('Stage 12', 'https://example.com/stage-12');

        expect(shared).toBe(false);
        expect(console.error).not.toHaveBeenCalled();
    });

    it('reports a share the browser failed', async () => {
        shareRejecting('DataError');

        const shared = await share('Stage 12', 'https://example.com/stage-12');

        expect(shared).toBe(false);
        expect(console.error).toHaveBeenCalledWith('Forma couldn\'t share the link.', expect.objectContaining({ name: 'DataError' }));
    });
});
