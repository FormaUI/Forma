import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { mute } from '#browser/operations/Playback.js';

describe('Playback', () => {
    beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));

    afterEach(() => vi.restoreAllMocks());

    // A paused media element whose play rejects as the browser rejects it.
    const pausedMediaRejecting = name => {
        const media = document.createElement('video');
        const played = Promise.reject(new DOMException('The play did not start.', name));
        media.play = vi.fn(() => played);

        return { media, played };
    };

    it('mutes the media and resumes it', () => {
        const media = document.createElement('video');
        media.play = vi.fn(() => Promise.resolve());

        mute(media);

        expect(media.muted).toBe(true);
        expect(media.play).toHaveBeenCalledOnce();
    });

    it.each(['NotAllowedError', 'AbortError'])('leaves a play the browser refuses with %s paused, as expected', async name => {
        const { media, played } = pausedMediaRejecting(name);

        mute(media);
        await played.catch(() => {});
        await Promise.resolve();

        expect(console.error).not.toHaveBeenCalled();
    });

    it('reports a play that failed', async () => {
        const { media, played } = pausedMediaRejecting('NotSupportedError');

        mute(media);
        await played.catch(() => {});
        await Promise.resolve();

        expect(console.error).toHaveBeenCalledWith('Forma couldn\'t resume the muted media.', expect.objectContaining({ name: 'NotSupportedError' }));
    });
});
