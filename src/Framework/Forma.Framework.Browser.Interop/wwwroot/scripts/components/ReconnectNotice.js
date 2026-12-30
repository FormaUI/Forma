/**
 * ReconnectNotice — the states Blazor hands a reconnect notice while a page's circuit is down
 *
 * Blazor finds the notice's element by its id at the circuit's first drop, keeps it for the page's life, and dispatches
 * each state on it. This hears the first state at the document, in the capture phase, then listens on the element it
 * came from, so an element enhanced navigation took out of the document still hears Blazor. It draws each state into
 * the notice the id names as the state arrives, and again after each enhanced update, so a notice drawn anew shows what
 * Blazor said to the one before it: it opens the notice as a modal dialog, shows the set of texts of the page's
 * language then, whose heading names the notice and whose status describes it, shows each of the set's parts in the
 * states it names, writes the time to the next attempt in the set's language, and moves the focus to the action. Where the
 * server can't bring the circuit back, as it rejects the circuit or a resume finds nothing, the notice is drawn rejected,
 * offering Reload with Resume beside it, and the page reloads only as Reload is pressed. Retry, Resume, Reload and the
 * dialog's cancel are heard at the document, so a new element's buttons work too. A state that arrives
 * after `hide` and before the next `show` comes from a retry loop let go of, as something outside it reconnected the
 * circuit while it waited, and is ignored.
 */

const NoticeId = 'components-reconnect-modal';

const StateChangedEvent = 'components-reconnect-state-changed';

/** The class that tells a Forma notice from an element of the host's own under the same id, which this leaves alone. */
const NoticeClass = 'forma-reconnect-notice';

/** The hole the notice's sentence leaves for the time to the next attempt. */
const TimeHole = '{Time}';

/**
 * What install listens through, and the state Blazor last dispatched, which the notice the page holds now is drawn in.
 * @type {{
 *     blazor: { reconnect?: () => Promise<boolean>, resumeCircuit?: () => Promise<boolean>, addEventListener?: (name: string, listener: () => void) => void, removeEventListener?: (name: string, listener: () => void) => void } | null,
 *     controller: AbortController,
 *     drawAgain: () => void,
 *     heard: EventTarget | null,
 *     state: { name: string, secondsToNextAttempt: number } | null,
 *     isLetGo: boolean,
 *     pending: Promise<void> | null,
 * } | null}
 */
let installation = null;

/**
 * Hands the page's reconnect notice the states Blazor dispatches, and runs its Retry and Resume through the Blazor object.
 * @param {{ reconnect?: () => Promise<boolean>, resumeCircuit?: () => Promise<boolean>, addEventListener?: (name: string, listener: () => void) => void, removeEventListener?: (name: string, listener: () => void) => void } | null} blazor
 */
export function install(blazor = null) {
    if (installation !== null) {
        return;
    }

    const controller = new AbortController();
    const { signal } = controller;
    installation = { blazor, controller, drawAgain: () => drawAgain(), heard: null, state: null, isLetGo: true, pending: null };
    document.addEventListener(StateChangedEvent, hearFirst, { capture: true, signal });
    document.addEventListener('click', run, { signal });

    // Neither a cancel nor a close bubbles, so the document hears them as they go down to the dialog.
    document.addEventListener('cancel', keepOpen, { capture: true, signal });
    document.addEventListener('close', reopen, { capture: true, signal });
    document.addEventListener('visibilitychange', retryOnceShown, { signal });
    blazor?.addEventListener?.('enhancedload', installation.drawAgain);
}

/** Stops handing the page's reconnect notice Blazor's states, until the script is installed again. */
export function uninstall() {
    if (installation === null) {
        return;
    }

    const { blazor, controller, drawAgain: drawAgainListener } = installation;
    installation = null;
    blazor?.removeEventListener?.('enhancedload', drawAgainListener);
    controller.abort();
}

/**
 * The reader's Retry or Resume in flight, or the page's own retry as it's shown again.
 * @returns {Promise<void>} A promise that settles once the action's outcome is drawn, at once where none is in flight.
 */
export function whenSettled() {
    return installation?.pending ?? Promise.resolve();
}

// The first state Blazor dispatches names the element it holds, which hears every later one, in the document or out of it. The
// listener added here is the target's own, so it takes this state as the state reaches the target.
function hearFirst(event) {
    if (installation.heard !== null || !(event.target instanceof Element) || event.target.id !== NoticeId) {
        return;
    }

    installation.heard = event.target;
    event.target.addEventListener(StateChangedEvent, handleState, { signal: installation.controller.signal });
    document.removeEventListener(StateChangedEvent, hearFirst, { capture: true });
}

/** @param {CustomEvent} event */
function handleState(event) {
    const { state: name, secondsToNextAttempt = 0 } = event.detail ?? {};

    if (name === 'show') {
        installation.isLetGo = false;
    } else if (installation.isLetGo) {
        return;
    }

    switch (name) {
        case 'show':
        case 'retrying':
        case 'failed':
        case 'paused':
        case 'resume-failed':
        case 'rejected':
            installation.state = { name, secondsToNextAttempt };
            draw(true);
            break;
        case 'hide':
            letGo();
            break;
    }
}

// Draws the state Blazor last dispatched into the notice the page holds, opening it, and moves the focus to the state's action
// where the state has just arrived.
function draw(movesFocus) {
    const notice = findNotice();
    const { name, secondsToNextAttempt } = installation.state;

    if (notice === null) {
        return;
    }

    notice.setAttribute('data-forma-reconnect-state', name);
    const texts = showTexts(notice);

    for (const part of texts.querySelectorAll('[data-forma-reconnect-states]')) {
        part.hidden = !part.dataset.formaReconnectStates.split(' ').includes(name);
    }

    const time = texts.querySelector('[data-forma-reconnect-time]');

    if (time !== null) {
        time.hidden ||= secondsToNextAttempt <= 0;
        time.textContent = secondsToNextAttempt > 0 ? time.dataset.formaReconnectTime.replace(TimeHole, formatSeconds(texts.lang, secondsToNextAttempt)) : '';
    }

    if (!notice.open && notice.isConnected) {
        notice.showModal();
    }

    if (movesFocus) {
        texts.querySelector(`[data-forma-reconnect-states~="${name}"] [data-forma-reconnect-command]`)?.focus();
    }
}

// An enhanced update patches the notice back to how the server drew it, so the state goes into it again.
function drawAgain() {
    if (!installation.isLetGo && installation.state !== null) {
        draw(false);
    }
}

// Closes the notice, and ignores what the retry loop let go of dispatches until Blazor starts the next one.
function letGo() {
    installation.isLetGo = true;
    installation.state = null;

    for (const notice of new Set([installation.heard, findNotice()])) {
        if (notice instanceof HTMLDialogElement && notice.open) {
            notice.close();
        }
    }
}

// Shows the notice's set of texts of the page's language alone, names the notice by its heading and describes it by its status, so
// the state current as the notice opens is read with its name: the set whose culture is the page's, else the one whose language is,
// else the first, the culture the page was rendered in.
function showTexts(notice) {
    const sets = [...notice.querySelectorAll('[data-forma-reconnect-texts]')];
    const culture = document.documentElement.lang.toLowerCase();
    const languageOf = name => name.toLowerCase().split('-')[0];
    const shown = sets.find(set => set.lang.toLowerCase() === culture)
        ?? sets.find(set => languageOf(set.lang) === languageOf(culture))
        ?? sets[0]
        ?? notice;

    for (const set of sets) {
        set.hidden = set !== shown;
    }

    const heading = shown === notice ? null : shown.querySelector('[data-forma-reconnect-heading]');
    const status = shown === notice ? null : shown.querySelector('[data-forma-reconnect-status]');

    if (heading !== null) {
        notice.setAttribute('aria-labelledby', heading.id);
    }

    if (status !== null) {
        notice.setAttribute('aria-describedby', status.id);
    }

    return shown;
}

// The notice the page holds now, where it is Forma's.
function findNotice() {
    const notice = document.getElementById(NoticeId);

    return notice instanceof HTMLDialogElement && notice.classList.contains(NoticeClass) ? notice : null;
}

function formatSeconds(language, seconds) {
    return new Intl.NumberFormat(language || undefined, { style: 'unit', unit: 'second', unitDisplay: 'long' }).format(seconds);
}

function run(event) {
    const button = event.target instanceof Element ? event.target.closest(`#${NoticeId}.${NoticeClass} [data-forma-reconnect-command]`) : null;

    if (button === null) {
        return;
    }

    switch (button.dataset.formaReconnectCommand) {
        case 'retry':
            perform(retry);
            break;
        case 'resume':
            perform(resume);
            break;
        case 'reload':
            location.reload();
            break;
    }
}

// Runs one action at a time, so a press while one is in flight starts nothing.
function perform(action) {
    if (installation.pending !== null) {
        return;
    }

    const current = installation;
    const running = action(current.blazor).finally(() => {
        if (current.pending === running) {
            current.pending = null;
        }
    });
    current.pending = running;
}

// Reconnects the circuit, or resumes it where the server no longer holds it, and draws the notice rejected where that fails too; where
// the server can't be reached, the notice stays as it failed, its Retry still offered.
async function retry(blazor) {
    let isUp;

    try {
        isUp = await blazor.reconnect() || await blazor.resumeCircuit();
    } catch (error) {
        console.debug('The reconnect notice\'s Retry couldn\'t reach the server.', error);

        return;
    }

    settle(isUp);
}

// Resumes the circuit, and draws the notice rejected where the server can't; where the server can't be reached, the notice shows it.
async function resume(blazor) {
    let isUp;

    try {
        isUp = await blazor.resumeCircuit();
    } catch (error) {
        console.debug('The reconnect notice\'s Resume couldn\'t reach the server.', error);

        if (installation !== null && !installation.isLetGo) {
            installation.state = { name: 'resume-failed', secondsToNextAttempt: 0 };
            draw(true);
        }

        return;
    }

    settle(isUp);
}

// A circuit that's up again closes the notice, and one the server can't take back draws it rejected. Blazor answers a resume pressed
// while its pause is still under way as one that finds nothing, so the rejected notice still offers Resume.
function settle(isUp) {
    if (installation === null || installation.isLetGo) {
        return;
    }

    if (isUp) {
        letGo();
    } else {
        installation.state = { name: 'rejected', secondsToNextAttempt: 0 };
        draw(true);
    }
}

// A page hidden while it failed retries once shown again, as a phone that slept through Blazor's last attempt wakes.
function retryOnceShown() {
    if (document.visibilityState === 'visible' && !installation.isLetGo && installation.state?.name === 'failed') {
        perform(retry);
    }
}

// The page behind doesn't respond, so Escape and a platform close request leave the notice open.
function keepOpen(event) {
    if (isOpenNotice(event.target)) {
        event.preventDefault();
    }
}

// A browser closes a dialog whose cancel it was refused twice without the reader acting between, so the notice opens again.
function reopen(event) {
    if (isOpenNotice(event.target) && event.target.isConnected) {
        event.target.showModal();
    }
}

function isOpenNotice(target) {
    return target === findNotice() && !installation.isLetGo;
}
