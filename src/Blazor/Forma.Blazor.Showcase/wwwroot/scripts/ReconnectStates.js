/**
 * ReconnectStates — the states of a circuit that's down, rehearsed on the page's reconnect notice
 *
 * The Showcase's circuit stays up, so a button marked with a state hands the page's reconnect notice that state as Blazor
 * would, dispatched on the notice's element. Reconnecting counts down to an attempt that succeeds, and closes; Couldn't
 * Reconnect waits for Retry, which reconnects the circuit already up. The paused states come from Blazor itself, which
 * pauses the circuit, so Resume resumes it; and a rejected circuit reloads the page. The buttons are heard at the document,
 * so a page an update draws again rehearses too.
 */

const NoticeId = 'components-reconnect-modal';

const StateChangedEvent = 'components-reconnect-state-changed';

const ButtonSelector = 'button[data-showcase-reconnect-state]';

/** The seconds the rehearsal of Reconnecting counts down before its attempt succeeds. */
const CountdownSeconds = 5;

document.addEventListener('click', event => {
    const button = event.target instanceof Element ? event.target.closest(ButtonSelector) : null;

    if (button !== null) {
        rehearse(button.dataset.showcaseReconnectState);
    }
});

function rehearse(state) {
    switch (state) {
        case 'retrying':
            dispatch('show');
            countDown(CountdownSeconds);
            break;
        case 'failed':
            dispatch('show');
            dispatch('failed');
            break;
        case 'paused':
            Blazor.pauseCircuit();
            break;
        case 'resume-failed':
            Blazor.pauseCircuit().then(isPaused => {
                if (isPaused) {
                    dispatch('resume-failed');
                }
            });
            break;
        case 'rejected':
            dispatch('show');
            dispatch('rejected');
            break;
        default:
            throw new RangeError(`The Showcase rehearses no reconnect state named "${state}".`);
    }
}

// Counts down a second at a time to an attempt that succeeds, as Blazor counts down between its attempts.
function countDown(seconds) {
    dispatch('retrying', { currentAttempt: 2, secondsToNextAttempt: seconds });

    if (seconds > 0) {
        setTimeout(() => countDown(seconds - 1), 1000);
    } else {
        dispatch('hide');
    }
}

function dispatch(state, detail = {}) {
    const notice = document.getElementById(NoticeId);

    if (notice === null) {
        throw new Error(`The page renders no reconnect notice, the element #${NoticeId}, to rehearse "${state}" on.`);
    }

    notice.dispatchEvent(new CustomEvent(StateChangedEvent, { detail: { state, ...detail } }));
}
