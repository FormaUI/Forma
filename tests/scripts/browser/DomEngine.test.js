import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach, delivered, describe as describeElement, detach, invoke, release, releaseEngine, run } from '#browser/DomEngine.js';
import { attach as watch, detach as unwatch, refresh } from '#browser/DomWatcher.js';
import { describe as describeScope } from '#input/InputRouter.js';
import { fakeOwner } from '#support/owner.js';
import { sizeScroller, stubAnimationFrames, stubMutationObserver, stubPopover, stubResizeObserver } from '#support/platform.js';
import { whenCalled } from '#support/spies.js';

describe('DomEngine', () => {
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;
    /** @type {ReturnType<typeof stubMutationObserver>} */
    let mutations;
    /** @type {HTMLElement} */
    let pane;
    /** @type {HTMLElement} */
    let viewport;

    const runtimeKey = 'owner-1';

    beforeEach(() => {
        // An observation opens its delivery in the task after it attaches, which these tests leave unopened.
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
        frames = stubAnimationFrames();
        resizes = stubResizeObserver();
        mutations = stubMutationObserver();
        document.body.innerHTML = '<div id="pane"><button class="back"></button><div id="viewport"></div><button class="forward"></button></div>';
        pane = document.querySelector('#pane');
        viewport = document.querySelector('#viewport');
        viewport.scrollBy = vi.fn();
        sizeScroller(viewport, { scrollLeft: 0, scrollWidth: 900, clientWidth: 300 });
    });

    afterEach(() => {
        release(runtimeKey);
        frames.restore();
        resizes.restore();
        mutations.restore();
        vi.useRealTimers();
    });

    const buttons = () => ({ container: pane, backButtonSelector: '.back', forwardButtonSelector: '.forward', backAction: 'pane.scroll-back', forwardAction: 'pane.scroll-forward' });
    const request = (generation = 1, options = { wheel: 'pane.scroll', buttons: buttons() }, target = viewport) => ({ token: '1', generation, capability: 'scroll', target, options });
    const observation = () => ({ token: '2', generation: 1, capability: 'scroll', target: viewport, options: {} });

    const leave = () => {
        pane.remove();
        resizes.latest().deliver([{ target: viewport }]);
        frames.flush();
    };

    it('attaches the interaction the request names', async () => {
        const isAttached = await attach(runtimeKey, null, request());

        expect(isAttached).toBe(true);
        expect(describeScope(viewport).routes.map(route => route.action)).toEqual(['pane.scroll']);
        expect(describeScope(pane.querySelector('.forward')).routes.map(route => route.action)).toEqual(['pane.scroll-forward']);
    });

    it('attaches a focus interaction the request names', async () => {
        const isAttached = await attach(runtimeKey, null, { token: '2', generation: 1, capability: 'focus', target: pane, options: { rovingOrientation: 'horizontal' } });

        expect(isAttached).toBe(true);
        expect(describeScope(pane).routes.map(route => route.action)).toEqual(['focus.next', 'focus.previous', 'focus.first', 'focus.last']);
    });

    it('describes the interactions installed on an element by capability, once they listen and until they are released', async () => {
        pane.insertAdjacentHTML('beforeend', '<textarea id="field"></textarea>');
        const field = pane.querySelector('#field');
        const before = describeElement(field).capabilities;

        await attach(runtimeKey, fakeOwner(), { token: '3', generation: 1, capability: 'edits', target: field, options: { sendsOnInput: true, text: '', revision: 0 } });
        const attached = describeElement(field).capabilities;
        detach(runtimeKey, '3', 1);

        expect(before).toEqual([]);
        expect(attached).toEqual(['edits']);
        expect(describeElement(field).capabilities).toEqual([]);
        expect(describeElement(null).capabilities).toEqual([]);
    });

    it('describes nothing for an attach a later generation overtook', async () => {
        pane.insertAdjacentHTML('beforeend', '<textarea id="field"></textarea>');
        const field = pane.querySelector('#field');

        const overtaken = attach(runtimeKey, fakeOwner(), { token: '3', generation: 1, capability: 'edits', target: field, options: { sendsOnInput: true, text: '', revision: 0 } });
        detach(runtimeKey, '3', 2);
        await overtaken;

        expect(describeElement(field).capabilities).toEqual([]);
    });

    it('attaches a field\'s edits with the character count the request names', async () => {
        pane.insertAdjacentHTML('beforeend', '<textarea id="field"></textarea><bdi id="count">0</bdi>');
        const field = pane.querySelector('#field');

        const isAttached = await attach(runtimeKey, fakeOwner(), { token: '3', generation: 1, capability: 'edits', target: field, options: { sendsOnInput: true, count: { output: 'count', maxLength: 10 }, text: '', revision: 0 } });
        field.value = 'abc';
        field.dispatchEvent(new Event('input', { bubbles: true }));

        expect(isAttached).toBe(true);
        expect(pane.querySelector('#count').textContent).toBe('3 / 10');
    });

    it('steps the target from its button with no call to its owner', async () => {
        await attach(runtimeKey, null, request());

        pane.querySelector('.forward').dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 1 }));

        expect(viewport.scrollBy).toHaveBeenCalledExactlyOnceWith({ left: 240, behavior: 'smooth' });
    });

    it('replaces the interaction the token holds with a later generation', async () => {
        await attach(runtimeKey, null, request(1));

        await attach(runtimeKey, null, request(2, { buttons: buttons() }));

        expect(describeScope(viewport)).toBeNull();
        expect(describeScope(pane.querySelector('.back'))).not.toBeNull();
    });

    it('drops an attach that a detach overtook while its capability loaded', async () => {
        const overtaken = attach(runtimeKey, null, request(1));

        detach(runtimeKey, '1', 2);

        expect(await overtaken).toBe(false);
        expect(describeScope(viewport)).toBeNull();
    });

    it('answers a target that has gone with no interaction', async () => {
        expect(await attach(runtimeKey, null, request(1, {}, null))).toBe(false);
    });

    it('refuses a capability it has no interaction for', async () => {
        await expect(attach(runtimeKey, null, { ...request(), capability: 'weather' })).rejects.toThrow("The capability 'weather' has no interaction.");
    });

    it('releases the interaction once detached', async () => {
        await attach(runtimeKey, null, request());

        detach(runtimeKey, '1', 2);

        expect(describeScope(viewport)).toBeNull();
        expect(describeScope(pane.querySelector('.forward'))).toBeNull();
    });

    it('releases an interaction whose target left the document', async () => {
        await attach(runtimeKey, null, request());

        leave();

        expect(describeScope(viewport)).toBeNull();
    });

    it('keeps an interaction running, and its target\'s leaving noticed, once an observation of the same target is released', async () => {
        await watch(runtimeKey, fakeOwner(), observation());
        await attach(runtimeKey, null, request());

        unwatch(runtimeKey, '2', 1);
        expect(describeScope(viewport).routes.map(route => route.action)).toEqual(['pane.scroll']);

        leave();
        expect(describeScope(viewport)).toBeNull();
    });

    it('releases its engine alone, leaving the owner\'s observations, and their target\'s leaving noticed', async () => {
        await watch(runtimeKey, fakeOwner(), observation());
        await attach(runtimeKey, null, request());

        releaseEngine(runtimeKey);
        expect(describeScope(viewport)).toBeNull();
        expect(refresh(runtimeKey, '2', 1)).toBe(true);

        leave();
        expect(refresh(runtimeKey, '2', 1)).toBe(false);
    });

    it('releases the engine and the watcher together for the owner\'s release', async () => {
        await watch(runtimeKey, fakeOwner(), observation());
        await attach(runtimeKey, null, request());

        release(runtimeKey);

        expect(describeScope(viewport)).toBeNull();
        expect(refresh(runtimeKey, '2', 1)).toBe(false);
        expect(resizes.latest().isConnected).toBe(false);
    });

    describe('topLayer', () => {
        const show = (generation, target) => attach(runtimeKey, null, { token: '5', generation, capability: 'topLayer', target, options: {} });

        it('keeps the element shown while a later generation takes it over, showing it again above what was shown since', async () => {
            const popover = stubPopover();
            const shownAfterHiding = [];
            const hide = popover.hidePopover;
            popover.hidePopover = () => {
                hide();
                // Waits on time: whether the element is shown again once the run hiding it ends is what the test checks.
                queueMicrotask(() => shownAfterHiding.push(popover.matches(':popover-open')));
            };
            await show(1, popover);

            await show(2, popover);

            expect(popover.calls).toEqual(['show', 'hide', 'show']);
            expect(shownAfterHiding).toEqual([true]);
        });

        it('leaves an element pressed inside shown as a later generation takes it over, showing it again once the press ends', async () => {
            const popover = stubPopover();
            await show(1, popover);
            popover.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));

            await show(2, popover);
            const callsWhilePressed = [...popover.calls];
            globalThis.dispatchEvent(new PointerEvent('pointerup'));

            expect(callsWhilePressed).toEqual(['show']);
            expect(popover.calls).toEqual(['show', 'hide', 'show']);
        });

        it('hides the element a later generation moves from, showing the one it moves to', async () => {
            const first = stubPopover();
            const second = stubPopover();
            await show(1, first);

            await show(2, second);

            expect(first.matches(':popover-open')).toBe(false);
            expect(second.matches(':popover-open')).toBe(true);
        });

        it('hides the element for a later generation whose target has gone', async () => {
            const popover = stubPopover();
            await show(1, popover);

            expect(await show(2, null)).toBe(false);
            expect(popover.matches(':popover-open')).toBe(false);
        });

        it('hides the element once detached', async () => {
            const popover = stubPopover();
            await show(1, popover);

            detach(runtimeKey, '5', 1);

            expect(popover.matches(':popover-open')).toBe(false);
        });
    });

    describe('edits', () => {
        const edits = (generation = 1, target = document.querySelector('#notes')) => ({ token: '4', generation, capability: 'edits', target, options: { sendsOnInput: true, text: 'Ada', revision: 0 } });

        // A reader types into the field holding the focus.
        const type = (value, field = document.querySelector('#notes')) => {
            field.focus();
            field.value = value;
            field.dispatchEvent(new Event('input', { bubbles: true }));
        };

        beforeEach(() => {
            // The field shows its owner's text, as its render leaves it.
            pane.insertAdjacentHTML('beforeend', '<textarea id="notes">Ada</textarea><textarea id="redrawn"></textarea>');
        });

        it('reports each edit through the owner\'s receiver under the registration\'s token', async () => {
            const receiver = fakeOwner();
            await attach(runtimeKey, receiver, edits());

            type('Ada L');

            expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('EditAsync', '4', 1, 3, 0, { value: ' L' }, false, { start: 5, end: 5 }, null);
        });

        it('goes on from the generation it replaces, revision by revision', async () => {
            const receiver = fakeOwner();
            await attach(runtimeKey, receiver, edits(1));
            type('Ada L');

            await attach(runtimeKey, receiver, edits(2, document.querySelector('#redrawn')));
            type('Ada Lo', document.querySelector('#redrawn'));

            expect(document.querySelector('#redrawn').value).toBe('Ada Lo');
            expect(receiver.invokeMethodAsync).toHaveBeenLastCalledWith('EditAsync', '4', 2, 5, 0, { value: 'o' }, false, { start: 6, end: 6 }, null);
        });

        it('goes on from the registration its owner detached, sending what the field holds beyond it', async () => {
            const receiver = fakeOwner();
            await attach(runtimeKey, receiver, edits(1));
            type('Ada L');
            detach(runtimeKey, '4', 1);
            type('Ada Lo');
            receiver.invokeMethodAsync.mockClear();

            await attach(runtimeKey, receiver, edits(2));

            expect(document.querySelector('#notes').value).toBe('Ada Lo');
            expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('EditAsync', '4', 2, 5, 0, { value: 'o' }, false, { start: 6, end: 6 }, null);
        });

        it('goes on from a registration whose field left the document, taking the text the reader left there', async () => {
            const receiver = fakeOwner();
            const notes = document.querySelector('#notes');
            const redrawn = document.querySelector('#redrawn');
            await attach(runtimeKey, receiver, edits(1));
            type('Ada L');
            notes.remove();
            resizes.latest().deliver([{ target: notes }]);
            frames.flush();

            await attach(runtimeKey, receiver, edits(2, redrawn));
            type('Ada Lo', redrawn);

            expect(redrawn.value).toBe('Ada Lo');
            expect(receiver.invokeMethodAsync).toHaveBeenLastCalledWith('EditAsync', '4', 2, 5, 0, { value: 'o' }, false, { start: 6, end: 6 }, null);
        });

        it('runs a command the interaction offers, answering its result', async () => {
            await attach(runtimeKey, fakeOwner(), edits());

            const revision = invoke(runtimeKey, '4', 1, 'write', 'ADA');

            expect(revision).toBe(1);
            expect(document.querySelector('#notes').value).toBe('ADA');
        });

        it('answers nothing for a generation no longer the token\'s', async () => {
            await attach(runtimeKey, fakeOwner(), edits(1));
            await attach(runtimeKey, fakeOwner(), edits(2));

            expect(invoke(runtimeKey, '4', 1, 'write', 'ADA')).toBeNull();
        });

        it('refuses a command the interaction doesn\'t offer', async () => {
            await attach(runtimeKey, fakeOwner(), edits());

            expect(() => invoke(runtimeKey, '4', 1, 'dispose')).toThrow("The interaction of registration 4 has no command 'dispose'.");
        });

        it('settles once every edit reported before it has been answered, without waiting for one reported after it', async () => {
            const answers = [];
            const receiver = { invokeMethodAsync: vi.fn(() => new Promise(resolve => answers.push(resolve))) };
            await attach(runtimeKey, receiver, edits());
            type('Ada L');
            let isSettled = false;
            const settled = delivered().then(() => { isSettled = true; });
            type('Ada Lo');

            answers[1]();
            await receiver.invokeMethodAsync.mock.results[1].value;
            expect(isSettled).toBe(false);
            answers[0]();

            await settled;
            expect(isSettled).toBe(true);
        });

        it('settles once a report the owner failed has been answered', async () => {
            vi.spyOn(console, 'error').mockImplementation(() => {});
            let fail;
            const receiver = { invokeMethodAsync: vi.fn(() => new Promise((_, reject) => { fail = reject; })) };
            await attach(runtimeKey, receiver, edits());
            type('Ada L');
            const settled = delivered();

            fail(new Error('The circuit dropped.'));

            await settled;
        });

        it('rejects a report where the owner attached no receiver, rather than throwing into the field', async () => {
            const error = vi.spyOn(console, 'error').mockImplementation(() => {});
            const reported = whenCalled(error);
            await attach(runtimeKey, null, edits());

            type('Ada L');
            await reported;

            expect(error).toHaveBeenCalledExactlyOnceWith(expect.stringContaining(`owner ${runtimeKey}, registration 4.1`), expect.any(Error));
        });
    });

    describe('suggestions', () => {
        beforeEach(() => {
            pane.insertAdjacentHTML('beforeend', '<textarea id="mention"></textarea>');
        });

        it('sends each search through the owner\'s receiver under the registration\'s token, and closes its list on the owner\'s command', async () => {
            const field = document.querySelector('#mention');
            const list = stubPopover();
            list.innerHTML = '<div role="listbox" id="mentions"></div>';
            const receiver = fakeOwner();
            await attach(runtimeKey, receiver, { token: '6', generation: 1, capability: 'suggestions', target: field, options: { triggers: ['@'], list } });

            field.focus();
            field.value = 'Hi @an';
            field.setSelectionRange(6, 6);
            field.dispatchEvent(new InputEvent('input', { bubbles: true }));
            vi.advanceTimersByTime(300);
            const wasShown = list.matches(':popover-open');

            expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('SearchSuggestionsAsync', '6', 1, 1, '@', 'an', 6);
            expect(wasShown).toBe(true);
            expect(invoke(runtimeKey, '6', 1, 'dismiss')).toBe(true);
            expect(list.matches(':popover-open')).toBe(false);
        });
    });

    describe('run', () => {
        it('runs a capability\'s command on the target with no interaction attached first', async () => {
            const isMoving = await run('scroll', 'step', viewport, 1, { axis: 'inline' });

            expect(isMoving).toBe(true);
            expect(viewport.scrollBy).toHaveBeenCalledExactlyOnceWith({ left: 240, behavior: 'smooth' });
        });

        it('answers a target that has gone with nothing done', async () => {
            expect(await run('scroll', 'step', null, 1)).toBe(false);
        });

        it('refuses a command the capability lacks', async () => {
            await expect(run('scroll', 'explode', viewport)).rejects.toThrow("The capability 'scroll' has no command 'explode'.");
        });

        it('refuses what every class inherits as a command', async () => {
            await expect(run('scroll', 'call', viewport)).rejects.toThrow("The capability 'scroll' has no command 'call'.");
        });
    });
});
