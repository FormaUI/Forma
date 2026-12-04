import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach, delivered, describe as describeElement, detach, refresh, refreshAll, release } from '#browser/DomWatcher.js';
import { fakeOwner } from '#support/owner.js';
import { sizeScroller, stubAnimationFrames, stubIntersectionObserver, stubMutationObserver, stubResizeObserver } from '#support/platform.js';
import { whenCalled } from '#support/spies.js';

describe('DomWatcher', () => {
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;
    /** @type {ReturnType<typeof stubMutationObserver>} */
    let mutations;
    /** @type {HTMLElement} */
    let track;
    /** @type {ReturnType<typeof fakeOwner>} */
    let receiver;
    /** @type {ReturnType<typeof vi.spyOn>} */
    let reported;

    const runtimeKey = 'owner-1';

    beforeEach(() => {
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
        frames = stubAnimationFrames();
        resizes = stubResizeObserver();
        mutations = stubMutationObserver();
        reported = vi.spyOn(console, 'error').mockImplementation(() => {});
        document.body.innerHTML = '<div id="track"><span>One</span></div>';
        track = document.querySelector('#track');
        sizeScroller(track, { scrollLeft: 0, scrollWidth: 900, clientWidth: 300 });
        receiver = fakeOwner();
    });

    afterEach(() => {
        release(runtimeKey);
        release('owner-2');
        reported.mockRestore();
        frames.restore();
        resizes.restore();
        mutations.restore();
        vi.useRealTimers();
    });

    const request = (generation = 1, options = {}, target = track) => ({ token: '1', generation, capability: 'scroll', target, options });

    // Lets the task after an attach run, which opens its delivery.
    const nextTask = () => vi.advanceTimersByTimeAsync(0);

    // The elements the resize observers watch.
    const watchedSizes = () => resizes.instances.filter(observer => observer.isConnected).flatMap(observer => observer.targets);

    const scrollTo = offset => {
        track.scrollLeft = offset;
        track.dispatchEvent(new Event('scroll'));
        frames.flush();
    };

    it('returns the first state from the attach that starts the observation', async () => {
        const baseline = await attach(runtimeKey, receiver, request());

        expect(baseline).toEqual({ canScrollBack: false, canScrollForward: true, frozenExtent: 0, cornerExtent: 0, viewportExtent: null });
        expect(receiver.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it('sends each later state to the receiver under the token and generation', async () => {
        await attach(runtimeKey, receiver, request(4));
        await nextTask();

        scrollTo(300);

        expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '1', 4, { value: expect.objectContaining({ canScrollBack: true, canScrollForward: true }) });
    });

    it('holds a state measured before the task after its attach, sending only the latest', async () => {
        await attach(runtimeKey, receiver, request());

        scrollTo(300);
        scrollTo(600);
        expect(receiver.invokeMethodAsync).not.toHaveBeenCalled();

        await nextTask();

        expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '1', 1, { value: expect.objectContaining({ canScrollBack: true, canScrollForward: false }) });
    });

    it('waits for the receiver to take a state before sending the next', async () => {
        let take;
        receiver.invokeMethodAsync.mockImplementationOnce(() => new Promise(resolve => { take = resolve; }));
        await attach(runtimeKey, receiver, request());
        await nextTask();

        scrollTo(300);
        scrollTo(600);
        expect(receiver.invokeMethodAsync).toHaveBeenCalledOnce();

        const sentNext = whenCalled(receiver.invokeMethodAsync);
        take();
        await sentNext;

        expect(receiver.invokeMethodAsync).toHaveBeenCalledTimes(2);
        expect(receiver.invokeMethodAsync).toHaveBeenLastCalledWith('NotifyAsync', '1', 1, { value: expect.objectContaining({ canScrollForward: false }) });
    });

    it('settles once every owner has answered the states measured before it, the one waiting behind another in flight among them', async () => {
        const answers = [];
        receiver.invokeMethodAsync.mockImplementation(() => new Promise(resolve => answers.push(resolve)));
        const otherReceiver = fakeOwner();
        otherReceiver.invokeMethodAsync.mockImplementation(() => new Promise(resolve => answers.push(resolve)));
        document.body.insertAdjacentHTML('beforeend', '<div id="other"></div>');
        const other = document.querySelector('#other');
        sizeScroller(other, { scrollLeft: 0, scrollWidth: 900, clientWidth: 300 });
        await attach(runtimeKey, receiver, request());
        await attach('owner-2', otherReceiver, request(1, {}, other));
        await nextTask();
        scrollTo(300);
        scrollTo(600);
        other.scrollLeft = 300;
        other.dispatchEvent(new Event('scroll'));
        frames.flush();
        let isSettled = false;
        const settled = delivered().then(() => { isSettled = true; });

        answers[0]();
        answers[1]();
        await otherReceiver.invokeMethodAsync.mock.results[0].value;
        expect(isSettled).toBe(false);
        expect(receiver.invokeMethodAsync).toHaveBeenCalledTimes(2);
        answers[2]();

        await settled;
        expect(isSettled).toBe(true);
    });

    it('settles at once where a failed send left an observation waiting for a refresh', async () => {
        receiver.invokeMethodAsync.mockRejectedValueOnce(new Error('The circuit dropped.'));
        await attach(runtimeKey, receiver, request());
        await nextTask();
        const failed = whenCalled(reported);
        scrollTo(300);
        await failed;

        scrollTo(600);

        await delivered();
        expect(receiver.invokeMethodAsync).toHaveBeenCalledOnce();
    });

    it('reports a state the receiver failed to take under the owner, the capability and the registration', async () => {
        const failure = new Error('The circuit dropped.');
        receiver.invokeMethodAsync.mockRejectedValueOnce(failure);
        await attach(runtimeKey, receiver, request(2));
        await nextTask();
        const failed = whenCalled(reported);

        scrollTo(300);
        await failed;

        expect(reported).toHaveBeenCalledExactlyOnceWith(expect.stringContaining(`scroll state of owner ${runtimeKey}, registration 1.2`), failure);
    });

    it('sends the state that failed again once refreshed', async () => {
        receiver.invokeMethodAsync.mockRejectedValueOnce(new Error('The circuit dropped.'));
        await attach(runtimeKey, receiver, request());
        await nextTask();
        const failed = whenCalled(reported);
        scrollTo(300);
        await failed;

        const isRefreshed = refresh(runtimeKey, '1', 1);

        expect(isRefreshed).toBe(true);
        expect(receiver.invokeMethodAsync).toHaveBeenCalledTimes(2);
        expect(receiver.invokeMethodAsync).toHaveBeenLastCalledWith('NotifyAsync', '1', 1, { value: expect.objectContaining({ canScrollBack: true }) });
    });

    it('measures afresh once refreshed, sending the state unchanged or not', async () => {
        await attach(runtimeKey, receiver, request());
        await nextTask();

        refresh(runtimeKey, '1', 1);
        frames.flush();

        expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '1', 1, { value: expect.objectContaining({ canScrollForward: true }) });
    });

    it('refreshes the observations named for each owner after a reconnection, sending their state unchanged or not', async () => {
        const other = fakeOwner();
        await attach(runtimeKey, receiver, request());
        await attach('owner-2', other, request());
        await nextTask();

        refreshAll([{ runtimeKey, registrations: [{ token: '1', generation: 1 }] }, { runtimeKey: 'owner-2', registrations: [{ token: '1', generation: 1 }] }]);
        frames.flush();

        expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '1', 1, { value: expect.objectContaining({ canScrollForward: true }) });
        expect(other.invokeMethodAsync).toHaveBeenCalledOnce();
    });

    it('leaves alone an observation named under a generation it no longer holds, and an owner it does not know', async () => {
        await attach(runtimeKey, receiver, request(2));
        await nextTask();

        refreshAll([{ runtimeKey, registrations: [{ token: '1', generation: 1 }] }, { runtimeKey: 'owner-gone', registrations: [{ token: '1', generation: 1 }] }]);
        frames.flush();

        expect(receiver.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it('refreshes nothing for a generation it no longer holds', async () => {
        await attach(runtimeKey, receiver, request(1));

        expect(refresh(runtimeKey, '1', 2)).toBe(false);
    });

    it('replaces the observation the token holds with a later generation', async () => {
        await attach(runtimeKey, receiver, request(1));
        await attach(runtimeKey, receiver, request(2, { viewportExtent: true }));
        await nextTask();

        scrollTo(300);

        expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '1', 2, { value: expect.objectContaining({ viewportExtent: 300 }) });
    });

    it('drops an attach that a later generation overtook while its capability loaded', async () => {
        const overtaken = attach(runtimeKey, receiver, request(1));
        const latest = attach(runtimeKey, receiver, request(2));

        expect(await overtaken).toBeNull();
        expect(await latest).not.toBeNull();
        expect(refresh(runtimeKey, '1', 1)).toBe(false);
        expect(refresh(runtimeKey, '1', 2)).toBe(true);
    });

    it('drops an attach that a detach overtook while its capability loaded', async () => {
        const overtaken = attach(runtimeKey, receiver, request(1));

        detach(runtimeKey, '1', 2);

        expect(await overtaken).toBeNull();
        expect(refresh(runtimeKey, '1', 1)).toBe(false);
        expect(watchedSizes()).toEqual([]);
    });

    it('drops an attach that the owner\'s release overtook while its capability loaded', async () => {
        const overtaken = attach(runtimeKey, receiver, request(1));

        release(runtimeKey);

        expect(await overtaken).toBeNull();
        expect(watchedSizes()).toEqual([]);
    });

    it('describes the observations made of an element by capability, once they deliver and until they are released', async () => {
        const inside = document.createElement('button');
        track.appendChild(inside);
        const before = describeElement(track).capabilities;

        await attach(runtimeKey, receiver, { token: '2', generation: 1, capability: 'focus', target: track, options: {} });
        const attached = describeElement(track).capabilities;
        await nextTask();
        const delivering = describeElement(track).capabilities;
        inside.focus();
        const sentOnceDescribed = receiver.invokeMethodAsync.mock.calls.map(([, , , state]) => state.value);
        detach(runtimeKey, '2', 1);

        expect(before).toEqual([]);
        expect(attached).toEqual([]);
        expect(delivering).toEqual(['focus']);
        expect(sentOnceDescribed).toEqual([{ isWithin: true }]);
        expect(describeElement(track).capabilities).toEqual([]);
        expect(describeElement(null).capabilities).toEqual([]);
    });

    it('describes the state each observation last measured of an element, one its owner failed to take among them, until it is released', async () => {
        receiver.invokeMethodAsync.mockRejectedValue(new Error('The circuit dropped.'));
        await attach(runtimeKey, receiver, request());
        const attached = describeElement(track).states;
        await nextTask();
        const delivering = describeElement(track).states;

        scrollTo(300);
        const scrolled = describeElement(track).states;
        detach(runtimeKey, '1', 1);

        expect(attached).toEqual({});
        expect(delivering).toEqual({ scroll: expect.objectContaining({ canScrollBack: false }) });
        expect(scrolled).toEqual({ scroll: expect.objectContaining({ canScrollBack: true }) });
        expect(describeElement(track).states).toEqual({});
        expect(describeElement(null).states).toEqual({});
    });

    it('describes an observation while any owner still makes it', async () => {
        await attach(runtimeKey, receiver, request());
        await attach('owner-2', fakeOwner(), request());
        await nextTask();

        release('owner-2');

        expect(describeElement(track).capabilities).toEqual(['scroll']);
    });

    it('takes back nothing another owner\'s observation is described by when one is released before it delivers', async () => {
        await attach(runtimeKey, receiver, request());
        await nextTask();
        await attach('owner-2', fakeOwner(), request());

        release('owner-2');
        await nextTask();

        expect(describeElement(track).capabilities).toEqual(['scroll']);
    });

    it('describes nothing for an attach a later generation overtook', async () => {
        const overtaken = attach(runtimeKey, receiver, request(1));

        detach(runtimeKey, '1', 2);
        await overtaken;
        await nextTask();

        expect(describeElement(track).capabilities).toEqual([]);
    });

    it('observes whether the reader is within a target, sending each change', async () => {
        const inside = document.createElement('button');
        track.appendChild(inside);
        const after = document.createElement('button');
        document.body.appendChild(after);
        inside.focus();

        const baseline = await attach(runtimeKey, receiver, { token: '2', generation: 1, capability: 'focus', target: track, options: {} });
        await nextTask();
        after.focus();

        expect(baseline).toEqual({ isWithin: true });
        expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '2', 1, { value: { isWithin: false } });
    });

    it('sends each change of the focus as it comes, without waiting for the receiver to take the one before', async () => {
        receiver.invokeMethodAsync.mockImplementation(() => new Promise(() => {}));
        const first = document.createElement('button');
        const second = document.createElement('button');
        track.append(first, second);
        const after = document.createElement('button');
        document.body.appendChild(after);
        await attach(runtimeKey, receiver, { token: '2', generation: 1, capability: 'focus', target: track, options: {} });
        await nextTask();

        first.focus();
        after.focus();
        second.focus();

        expect(receiver.invokeMethodAsync.mock.calls.map(([, , , state]) => state.value)).toEqual([{ isWithin: true }, { isWithin: false }, { isWithin: true }]);
    });

    it('observes whether a target is in view of its root, sending each change the native observer reports', async () => {
        const intersections = stubIntersectionObserver();

        try {
            track.getBoundingClientRect = () => ({ top: 0, bottom: 300, left: 0, right: 300 });
            const sentinel = document.createElement('div');
            track.appendChild(sentinel);
            sentinel.getBoundingClientRect = () => ({ top: 500, bottom: 510, left: 0, right: 300 });
            sentinel.getClientRects = () => [{}];

            const baseline = await attach(runtimeKey, receiver, { token: '2', generation: 1, capability: 'intersection', target: sentinel, options: { root: track, rootMargin: 0 } });
            await nextTask();
            intersections.latest().deliver([{ target: sentinel, isIntersecting: true }]);

            expect(baseline).toEqual({ isIntersecting: false });
            expect(receiver.invokeMethodAsync).toHaveBeenCalledExactlyOnceWith('NotifyAsync', '2', 1, { value: { isIntersecting: true } });
        } finally {
            release(runtimeKey);
            intersections.restore();
        }
    });

    it('answers a target that has gone with no state', async () => {
        expect(await attach(runtimeKey, receiver, request(1, {}, null))).toBeNull();
    });

    it('refuses a capability it cannot observe', async () => {
        await expect(attach(runtimeKey, receiver, { ...request(), capability: 'weather' })).rejects.toThrow("The capability 'weather' cannot be observed.");
    });

    it('stops observing once detached', async () => {
        await attach(runtimeKey, receiver, request(1));
        await nextTask();

        detach(runtimeKey, '1', 2);
        scrollTo(300);

        expect(receiver.invokeMethodAsync).not.toHaveBeenCalled();
        expect(watchedSizes()).toEqual([]);
    });

    it('releases an observation whose target left the document', async () => {
        await attach(runtimeKey, receiver, request());

        track.remove();
        resizes.latest().deliver([{ target: track }]);
        frames.flush();

        expect(refresh(runtimeKey, '1', 1)).toBe(false);
        expect(watchedSizes()).toEqual([]);
    });

    it('keeps each owner\'s observations apart', async () => {
        const other = fakeOwner();
        await attach(runtimeKey, receiver, request());
        await attach('owner-2', other, request());
        await nextTask();

        release('owner-2');
        scrollTo(300);

        expect(receiver.invokeMethodAsync).toHaveBeenCalledOnce();
        expect(other.invokeMethodAsync).not.toHaveBeenCalled();
    });

    it('releases everything the owner holds in one call', async () => {
        await attach(runtimeKey, receiver, request());
        await attach(runtimeKey, receiver, { ...request(), token: '2' });

        release(runtimeKey);

        expect(refresh(runtimeKey, '1', 1)).toBe(false);
        expect(refresh(runtimeKey, '2', 1)).toBe(false);
        expect(watchedSizes()).toEqual([]);
        expect(mutations.instances.every(instance => !instance.isConnected)).toBe(true);
    });
});
