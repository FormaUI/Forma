/**
 * Playback — playback state a media element holds as a DOM property
 */

/** @param {HTMLMediaElement} media */
export function mute(media) {
    // The muted attribute is read only when the element is parsed.
    media.muted = true;

    if (media.paused) {
        // A play the browser refuses without the reader's leave, or one a later load or pause interrupts, leaves the media paused.
        media.play().catch(error => {
            if (error?.name !== 'NotAllowedError' && error?.name !== 'AbortError') {
                console.error('Forma couldn\'t resume the muted media.', error);
            }
        });
    }
}
