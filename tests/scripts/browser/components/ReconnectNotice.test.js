import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { install, uninstall, whenSettled } from '#browser/components/ReconnectNotice.js';
import { register, uninstall as uninstallRouter } from '#input/InputRouter.js';
import { cleanUp } from '#support/cleanup.js';
import { stubModalDialogs } from '#support/platform.js';

describe('ReconnectNotice', () => {
    /** The Blazor object install takes, whose reconnect and resume each test answers. */
    let blazor;

    // The sentence of each culture the tests draw that leaves a hole for the time to the next attempt.
    const nextAttemptSentences = { es: 'Se volverá a intentar en {Time}.', he: 'ניסיון נוסף בעוד {Time}.' };

    // A reconnect notice as its component draws it, with a set of texts for each culture, the first shown and every part hidden until
    // a state is drawn, in a page whose language is the one given, the first culture's where none is.
    function drawNotice(cultures = ['en-US'], pageLanguage = cultures[0]) {
        document.documentElement.lang = pageLanguage;
        const sets = cultures.map((culture, index) => `
                <div class="forma-reconnect-notice-content" data-forma-reconnect-texts lang="${culture}" dir="${culture.startsWith('he') ? 'rtl' : 'ltr'}"${index === 0 ? '' : ' hidden'}>
                    <div class="forma-reconnect-notice-spinner" data-forma-reconnect-states="show retrying" hidden><span class="forma-spinner" role="status">Reconnecting</span></div>
                    <h2 id="components-reconnect-modal-heading-${index}" data-forma-reconnect-heading>Connection Interrupted</h2>
                    <div id="components-reconnect-modal-status-${index}" class="forma-reconnect-notice-status" role="status" data-forma-reconnect-status>
                        <p data-forma-reconnect-states="show retrying" hidden>Reconnecting to the server…</p>
                        <p data-forma-reconnect-states="failed" hidden>Couldn't reconnect to the server.</p>
                        <p data-forma-reconnect-states="paused" hidden>The server paused this session.</p>
                        <p data-forma-reconnect-states="resume-failed" hidden>Couldn't resume the session.</p>
                        <p data-forma-reconnect-states="rejected" hidden>The server couldn't restore this session.</p>
                    </div>
                    <p class="forma-reconnect-notice-time" data-forma-reconnect-states="retrying" data-forma-reconnect-time="${nextAttemptSentences[culture.split('-')[0]] ?? 'Trying again in {Time}.'}" hidden></p>
                    <div data-forma-reconnect-states="failed" hidden><button type="button" data-forma-reconnect-command="retry">Retry</button></div>
                    <div data-forma-reconnect-states="paused resume-failed" hidden><button type="button" data-forma-reconnect-command="resume">Resume</button></div>
                    <div data-forma-reconnect-states="rejected" hidden><button type="button" data-forma-reconnect-command="resume">Resume</button> <button type="button" data-forma-reconnect-command="reload">Reload</button></div>
                </div>`).join('');
        document.body.innerHTML = `
            <dialog id="components-reconnect-modal" class="forma-dialog forma-reconnect-notice" aria-labelledby="components-reconnect-modal-heading-0" aria-describedby="components-reconnect-modal-status-0">${sets}
            </dialog>`;

        return document.querySelector('#components-reconnect-modal');
    }

    // The set of texts the notice shows.
    function readShownTexts(notice) {
        return [...notice.querySelectorAll('[data-forma-reconnect-texts]')].filter(set => !set.hidden);
    }

    // Dispatches a state on the element as Blazor does: an event that doesn't bubble, carrying the state in its detail.
    function dispatchState(notice, state, detail = {}) {
        notice.dispatchEvent(new CustomEvent('components-reconnect-state-changed', { detail: { state, ...detail } }));
    }

    // The text of each part the notice shows, in order.
    function readShown(notice) {
        return [...notice.querySelectorAll('[data-forma-reconnect-states]')].filter(part => !part.hidden).map(part => part.textContent.trim());
    }

    // Stands a whole location in, so the page's reload is a spy the test reads.
    function stubReload() {
        const reload = vi.fn();
        vi.stubGlobal('location', { ...window.location, reload });

        return reload;
    }

    // The button of the command in the part the notice shows, or the first of its buttons where no part shown holds one.
    function findCommand(notice, command) {
        const buttons = [...notice.querySelectorAll(`[data-forma-reconnect-command="${command}"]`)];

        return buttons.find(button => button.closest('[hidden]') === null) ?? buttons[0];
    }

    function pressCommand(notice, command) {
        findCommand(notice, command).click();

        return whenSettled();
    }

    beforeEach(() => {
        blazor = Object.assign(new EventTarget(), { reconnect: vi.fn(() => Promise.resolve(true)), resumeCircuit: vi.fn(() => Promise.resolve(true)) });
        install(blazor);
    });

    afterEach(() => cleanUp(
        () => uninstall(),
        () => document.querySelector('dialog[open]')?.close(),
        () => document.documentElement.removeAttribute('lang'),
    ));

    describe('Cultures', () => {
        it('shows the texts of the page\'s culture alone, names the notice by their heading, describes it by their status and writes the time in their language', () => {
            // Arrange
            const notice = drawNotice(['en-US', 'es-419', 'he'], 'he');
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, 'retrying', { currentAttempt: 1, secondsToNextAttempt: 2 });

            // Assert
            const [shown] = readShownTexts(notice);
            expect(readShownTexts(notice)).toHaveLength(1);
            expect(shown.lang).toBe('he');
            expect(notice.getAttribute('aria-labelledby')).toBe('components-reconnect-modal-heading-2');
            expect(notice.getAttribute('aria-describedby')).toBe('components-reconnect-modal-status-2');
            expect(shown.querySelector('[data-forma-reconnect-time]').textContent).toBe('ניסיון נוסף בעוד שתי שניות.');
        });

        it('shows the texts of the page\'s culture before others of its language', () => {
            // Arrange
            const notice = drawNotice(['es-ES', 'es-419'], 'es-419');

            // Act
            dispatchState(notice, 'show');

            // Assert
            expect(readShownTexts(notice).map(set => set.lang)).toEqual(['es-419']);
        });

        it('shows the texts of the page\'s language where no culture is the page\'s', () => {
            // Arrange
            const notice = drawNotice(['en-US', 'es-419', 'he'], 'es');

            // Act
            dispatchState(notice, 'show');

            // Assert
            expect(readShownTexts(notice).map(set => set.lang)).toEqual(['es-419']);
        });

        it('shows the texts of the culture the page was rendered in where neither its culture nor its language is the page\'s', () => {
            // Arrange
            const notice = drawNotice(['en-US', 'he'], 'fr-FR');

            // Act
            dispatchState(notice, 'show');

            // Assert
            expect(readShownTexts(notice).map(set => set.lang)).toEqual(['en-US']);
            expect(notice.getAttribute('aria-labelledby')).toBe('components-reconnect-modal-heading-0');
        });

        it('shows the texts of the culture a page switched to in place, and moves the focus to their action', () => {
            // Arrange
            const notice = drawNotice(['en-US', 'he']);
            document.documentElement.lang = 'he';
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, 'failed');

            // Assert
            const [shown] = readShownTexts(notice);
            expect(shown.lang).toBe('he');
            expect(document.activeElement).toBe(shown.querySelector('[data-forma-reconnect-command="retry"]'));
        });
    });

    describe('States', () => {
        it('opens as a modal dialog, reconnecting, with the spinner, as Blazor shows it', () => {
            // Arrange
            const notice = drawNotice();

            const showModal = vi.spyOn(notice, 'showModal');

            // Act
            dispatchState(notice, 'show');

            // Assert
            expect(notice.open).toBe(true);
            expect(showModal).toHaveBeenCalledOnce();
            expect(notice.getAttribute('data-forma-reconnect-state')).toBe('show');
            expect(readShown(notice)).toEqual(['Reconnecting', 'Reconnecting to the server…']);
        });

        it('writes the time to the next attempt in the language of the texts shown, outside the status region', () => {
            // Arrange
            const notice = drawNotice(['es']);
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, 'retrying', { currentAttempt: 11, secondsToNextAttempt: 5 });
            const atFive = notice.querySelector('[data-forma-reconnect-time]').textContent;
            dispatchState(notice, 'retrying', { currentAttempt: 11, secondsToNextAttempt: 1 });

            // Assert
            const time = notice.querySelector('[data-forma-reconnect-time]');
            expect(atFive).toBe('Se volverá a intentar en 5 segundos.');
            expect(time.textContent).toBe('Se volverá a intentar en 1 segundo.');
            expect(time.hidden).toBe(false);
            expect(time.closest('.forma-reconnect-notice-status')).toBeNull();
        });

        it('shows no time while an attempt is under way, which Blazor counts as none to wait', () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, 'retrying', { currentAttempt: 2, secondsToNextAttempt: 0 });

            // Assert
            expect(readShown(notice)).toEqual(['Reconnecting', 'Reconnecting to the server…']);
        });

        it.each([
            ['failed', ['Couldn\'t reconnect to the server.', 'Retry'], 'retry'],
            ['paused', ['The server paused this session.', 'Resume'], 'resume'],
            ['resume-failed', ['Couldn\'t resume the session.', 'Resume'], 'resume'],
            ['rejected', ['The server couldn\'t restore this session.', 'Resume Reload'], 'resume'],
        ])('shows the %s state\'s message and actions, the first taking the focus', (state, shown, command) => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, state);

            // Assert
            expect(notice.open).toBe(true);
            expect(readShown(notice)).toEqual(shown);
            expect(document.activeElement).toBe(findCommand(notice, command));
        });

        it('closes as Blazor hides it', () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, 'hide');

            // Assert
            expect(notice.open).toBe(false);
        });

        it('keeps the page where the server rejects the circuit, and reloads it as Reload is pressed', async () => {
            // Arrange
            const reload = stubReload();
            const notice = drawNotice();
            dispatchState(notice, 'show');

            // Act
            dispatchState(notice, 'rejected');
            const reloadsBeforePress = reload.mock.calls.length;
            await pressCommand(notice, 'reload');

            // Assert
            expect(reloadsBeforePress).toBe(0);
            expect(reload).toHaveBeenCalledOnce();
            expect(blazor.reconnect).not.toHaveBeenCalled();
            expect(blazor.resumeCircuit).not.toHaveBeenCalled();
        });

        it('resumes the circuit as Resume is pressed where the server rejected it, as a pause that was still under way allows', async () => {
            // Arrange
            const reload = stubReload();
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'rejected');

            // Act
            await pressCommand(notice, 'resume');

            // Assert
            expect(blazor.resumeCircuit).toHaveBeenCalledOnce();
            expect(notice.open).toBe(false);
            expect(reload).not.toHaveBeenCalled();
        });

        it('ignores a state that arrives after the notice was hidden, until Blazor shows it again', () => {
            // Arrange — a reconnect the reader started succeeded, and Blazor's own retry loop still gives up after it
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'hide');

            // Act
            dispatchState(notice, 'failed');
            const isOpenAfterStaleState = notice.open;
            dispatchState(notice, 'show');

            // Assert
            expect(isOpenAfterStaleState).toBe(false);
            expect(notice.open).toBe(true);
            expect(readShown(notice)).toEqual(['Reconnecting', 'Reconnecting to the server…']);
        });

        it('leaves an element of the host\'s own under the id alone', () => {
            // Arrange
            document.body.innerHTML = '<dialog id="components-reconnect-modal"><p>Reconnecting…</p></dialog>';
            const element = document.querySelector('#components-reconnect-modal');

            // Act
            dispatchState(element, 'show');

            // Assert
            expect(element.open).toBe(false);
        });
    });

    describe('Retry', () => {
        it('reconnects the circuit and closes the notice', async () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');

            // Act
            await pressCommand(notice, 'retry');

            // Assert
            expect(blazor.reconnect).toHaveBeenCalledOnce();
            expect(blazor.resumeCircuit).not.toHaveBeenCalled();
            expect(notice.open).toBe(false);
        });

        it('resumes the circuit where the server no longer holds it', async () => {
            // Arrange
            blazor.reconnect.mockResolvedValue(false);
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');

            // Act
            await pressCommand(notice, 'retry');

            // Assert
            expect(blazor.resumeCircuit).toHaveBeenCalledOnce();
            expect(notice.open).toBe(false);
        });

        it('offers Reload, Resume taking the focus, and keeps the page where resuming the circuit fails too', async () => {
            // Arrange
            const reload = stubReload();
            blazor.reconnect.mockResolvedValue(false);
            blazor.resumeCircuit.mockResolvedValue(false);
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');

            // Act
            await pressCommand(notice, 'retry');

            // Assert
            expect(notice.open).toBe(true);
            expect(readShown(notice)).toEqual(['The server couldn\'t restore this session.', 'Resume Reload']);
            expect(document.activeElement).toBe(findCommand(notice, 'resume'));
            expect(reload).not.toHaveBeenCalled();
        });

        it('stays as it failed, Retry still offered, and reports why on the console\'s debug level, where the server can\'t be reached', async () => {
            // Arrange
            const unreachable = new Error('Failed to start the connection.');
            blazor.reconnect.mockRejectedValue(unreachable);
            const debug = vi.spyOn(console, 'debug').mockImplementation(() => {});
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');

            // Act
            await pressCommand(notice, 'retry');
            await pressCommand(notice, 'retry');

            // Assert
            expect(blazor.reconnect).toHaveBeenCalledTimes(2);
            expect(notice.open).toBe(true);
            expect(readShown(notice)).toEqual(['Couldn\'t reconnect to the server.', 'Retry']);
            expect(debug).toHaveBeenCalledTimes(2);
            expect(debug).toHaveBeenCalledWith('The reconnect notice\'s Retry couldn\'t reach the server.', unreachable);
        });

        it('reconnects as Retry is pressed with a pointer while a popover beneath, which a press away dismisses, stays open', async () => {
            // Arrange — a popover open as the circuit dropped, whose dismissal its .NET owner can't hear while the circuit is down
            const modalDialogs = stubModalDialogs();
            const notice = drawNotice();
            const popover = document.createElement('div');
            document.body.append(popover);
            const owner = { invokeMethodAsync: vi.fn(() => Promise.reject(new Error('The circuit is down.'))) };
            const registration = register(popover, { pressAway: 'dismiss', escape: 'dismiss' }, owner);

            try {
                registration.activate();
                dispatchState(notice, 'show');
                dispatchState(notice, 'failed');
                const retryButton = notice.querySelector('[data-forma-reconnect-command="retry"]');

                // Act
                retryButton.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, pointerId: 1, pointerType: 'mouse' }));
                retryButton.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, cancelable: true, pointerId: 1, pointerType: 'mouse' }));
                retryButton.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));
                await whenSettled();

                // Assert
                expect(blazor.reconnect).toHaveBeenCalledOnce();
                expect(owner.invokeMethodAsync).not.toHaveBeenCalled();
            } finally {
                registration.dispose();
                uninstallRouter();
                modalDialogs.restore();
            }
        });

        it('starts nothing while a retry is in flight', async () => {
            // Arrange — the first reconnect held until the second press has landed
            let answer;
            blazor.reconnect.mockReturnValue(new Promise(resolve => { answer = resolve; }));
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');
            notice.querySelector('[data-forma-reconnect-command="retry"]').click();

            // Act
            notice.querySelector('[data-forma-reconnect-command="retry"]').click();
            answer(true);
            await whenSettled();

            // Assert
            expect(blazor.reconnect).toHaveBeenCalledOnce();
        });

        it('retries once a page hidden while it failed is shown again', async () => {
            // Arrange
            let visibility = 'hidden';
            vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');

            // Act
            visibility = 'visible';
            document.dispatchEvent(new Event('visibilitychange'));
            await whenSettled();

            // Assert
            expect(blazor.reconnect).toHaveBeenCalledOnce();
            expect(notice.open).toBe(false);
        });
        it('retries nothing as a page is hidden, or shown again while it reconnects or is paused', async () => {
            // Arrange
            let visibility = 'visible';
            vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => visibility);
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');

            // Act — the page hidden while it failed, then shown again while Blazor retries and while the server pauses the circuit
            visibility = 'hidden';
            document.dispatchEvent(new Event('visibilitychange'));
            await whenSettled();

            for (const state of ['retrying', 'paused']) {
                dispatchState(notice, state, { currentAttempt: 1, secondsToNextAttempt: 2 });
                visibility = 'visible';
                document.dispatchEvent(new Event('visibilitychange'));
                await whenSettled();
            }

            // Assert
            expect(blazor.reconnect).not.toHaveBeenCalled();
            expect(blazor.resumeCircuit).not.toHaveBeenCalled();
            expect(notice.open).toBe(true);
        });
    });

    describe('Resume', () => {
        it('resumes the circuit and closes the notice', async () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'paused', { remote: true });

            // Act
            await pressCommand(notice, 'resume');

            // Assert
            expect(blazor.resumeCircuit).toHaveBeenCalledOnce();
            expect(blazor.reconnect).not.toHaveBeenCalled();
            expect(notice.open).toBe(false);
        });

        it('offers Reload, Resume taking the focus, and keeps the page where the server can\'t resume the circuit', async () => {
            // Arrange
            const reload = stubReload();
            blazor.resumeCircuit.mockResolvedValue(false);
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'paused');

            // Act
            await pressCommand(notice, 'resume');

            // Assert
            expect(notice.open).toBe(true);
            expect(readShown(notice)).toEqual(['The server couldn\'t restore this session.', 'Resume Reload']);
            expect(document.activeElement).toBe(findCommand(notice, 'resume'));
            expect(reload).not.toHaveBeenCalled();
        });

        it('resumes the circuit as Resume is pressed again, once a pause that was still under way ends', async () => {
            // Arrange — Blazor answers a resume pressed while its pause is under way as one that finds nothing
            blazor.resumeCircuit.mockResolvedValueOnce(false);
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'paused');
            await pressCommand(notice, 'resume');

            // Act
            await pressCommand(notice, 'resume');

            // Assert
            expect(blazor.resumeCircuit).toHaveBeenCalledTimes(2);
            expect(notice.open).toBe(false);
        });

        it('shows that resuming failed, Resume taking the focus, and reports why on the console\'s debug level, where the server can\'t be reached', async () => {
            // Arrange
            const unreachable = new Error('Failed to start the connection.');
            blazor.resumeCircuit.mockRejectedValue(unreachable);
            const debug = vi.spyOn(console, 'debug').mockImplementation(() => {});
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'paused');
            document.body.focus();

            // Act
            await pressCommand(notice, 'resume');

            // Assert
            expect(notice.open).toBe(true);
            expect(readShown(notice)).toEqual(['Couldn\'t resume the session.', 'Resume']);
            expect(document.activeElement).toBe(notice.querySelector('[data-forma-reconnect-command="resume"]'));
            expect(debug).toHaveBeenCalledExactlyOnceWith('The reconnect notice\'s Resume couldn\'t reach the server.', unreachable);
        });
    });

    describe('Dismissal', () => {
        it('stays open as Escape asks the dialog to cancel', () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');
            const cancel = new Event('cancel', { cancelable: true });

            // Act
            notice.dispatchEvent(cancel);

            // Assert
            expect(cancel.defaultPrevented).toBe(true);
        });

        it('opens again where the browser closes it past a refused cancel', () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'failed');
            const showModal = vi.spyOn(notice, 'showModal');

            // Act
            notice.close();

            // Assert
            expect(notice.open).toBe(true);
            expect(showModal).toHaveBeenCalledOnce();
        });

        it('lets a cancel through once the notice is closed', () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'hide');
            const cancel = new Event('cancel', { cancelable: true });

            // Act
            notice.dispatchEvent(cancel);

            // Assert
            expect(cancel.defaultPrevented).toBe(false);
        });
    });

    describe('A notice drawn anew', () => {
        it('hears the element Blazor holds once it has left the document, and draws into the notice the page holds', async () => {
            // Arrange — Blazor holds the element of the first drop, and an update draws the notice anew
            const held = drawNotice();
            dispatchState(held, 'show');
            dispatchState(held, 'hide');
            const current = drawNotice();

            // Act
            dispatchState(held, 'show');
            dispatchState(held, 'failed');
            await pressCommand(current, 'retry');

            // Assert
            expect(held.isConnected).toBe(false);
            expect(blazor.reconnect).toHaveBeenCalledOnce();
            expect(current.open).toBe(false);
            expect(current.getAttribute('data-forma-reconnect-state')).toBe('failed');
        });

        it('draws the state Blazor last dispatched into a notice an enhanced update patched', () => {
            // Arrange
            const notice = drawNotice();
            dispatchState(notice, 'show');
            dispatchState(notice, 'paused');

            // Act — the update draws the notice as the server did, closed and with every part hidden
            notice.close();
            const patched = drawNotice();
            blazor.dispatchEvent(new Event('enhancedload'));

            // Assert
            expect(patched.open).toBe(true);
            expect(readShown(patched)).toEqual(['The server paused this session.', 'Resume']);
        });
    });

    it('hands the notice nothing once uninstalled', () => {
        // Arrange
        const notice = drawNotice();
        uninstall();

        // Act
        dispatchState(notice, 'show');
        blazor.dispatchEvent(new Event('enhancedload'));

        // Assert
        expect(notice.open).toBe(false);
    });
});
