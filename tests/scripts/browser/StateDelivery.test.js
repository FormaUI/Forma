import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { StateDelivery } from '#browser/StateDelivery.js';

describe('StateDelivery', () => {
    /** @type {Array<{ state: unknown, resolve: () => void, reject: (error: unknown) => void, promise: Promise<void> }>} */
    let sent;
    /** @type {ReturnType<typeof vi.fn>} */
    let report;
    /** @type {StateDelivery} */
    let delivery;

    beforeEach(() => {
        vi.useFakeTimers();
        sent = [];
        report = vi.fn();
        delivery = new StateDelivery(send, report);
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    // Sends a state into `sent`, where the test settles it.
    const send = state => {
        const record = { state };
        record.promise = new Promise((resolve, reject) => Object.assign(record, { resolve, reject }));
        sent.push(record);

        return record.promise;
    };

    // Runs the task after an opening, which opens the delivery.
    const settle = () => vi.advanceTimersByTimeAsync(0);

    // Waits for what settling a send leads to, the delivery reacting to it before the wait ends.
    const waitForSettling = record => record.promise.then(() => {}, () => {});

    it('holds every sample until a task after it opens', async () => {
        delivery.offer('first');
        delivery.open();

        expect(sent).toHaveLength(0);

        await settle();

        expect(sent.map(send => send.state)).toEqual(['first']);
    });

    it('tells what waits for it once it has opened, in that task, after sending what it held', async () => {
        let sentWhenOpened = null;
        const opened = vi.fn(() => { sentWhenOpened = sent.map(send => send.state); });
        delivery.offer('first');
        delivery.open(opened);

        expect(opened).not.toHaveBeenCalled();

        await settle();

        expect(opened).toHaveBeenCalledOnce();
        expect(sentWhenOpened).toEqual(['first']);
    });

    it('tells nothing of an opening its close overtook', async () => {
        const opened = vi.fn();
        delivery.open(opened);
        delivery.close();
        await settle();

        expect(opened).not.toHaveBeenCalled();
    });

    it('folds what was measured before it opened into the latest sample', async () => {
        delivery.offer('first');
        delivery.offer('second');
        delivery.open();
        await settle();

        expect(sent.map(send => send.state)).toEqual(['second']);
    });

    it('keeps one sample in flight and only the latest waiting behind it', async () => {
        delivery.open();
        await settle();

        delivery.offer('first');
        delivery.offer('second');
        delivery.offer('third');
        expect(sent.map(send => send.state)).toEqual(['first']);

        sent[0].resolve();
        await waitForSettling(sent[0]);

        expect(sent.map(send => send.state)).toEqual(['first', 'third']);
    });

    it('reports a failed send and suspends delivery, keeping the sample', async () => {
        delivery.open();
        await settle();
        delivery.offer('first');

        const failure = new Error('The circuit dropped.');
        sent[0].reject(failure);
        await waitForSettling(sent[0]);
        delivery.offer('second');

        expect(report).toHaveBeenCalledExactlyOnceWith(failure);
        expect(delivery.isSuspended).toBe(true);
        expect(sent).toHaveLength(1);
    });

    it('sends the latest sample once resumed', async () => {
        delivery.open();
        await settle();
        delivery.offer('first');
        sent[0].reject(new Error('The circuit dropped.'));
        await waitForSettling(sent[0]);

        delivery.resume();

        expect(sent.map(send => send.state)).toEqual(['first', 'first']);
    });

    it('resumes with a sample newer than the one that failed', async () => {
        delivery.open();
        await settle();
        delivery.offer('first');
        delivery.offer('second');
        sent[0].reject(new Error('The circuit dropped.'));
        await waitForSettling(sent[0]);

        delivery.resume();

        expect(sent.map(send => send.state)).toEqual(['first', 'second']);
    });

    // A call made while the circuit was down is never answered, so resuming gives up on it.
    it('gives up on a send never answered once resumed, sending the latest sample', async () => {
        delivery.open();
        await settle();
        delivery.offer('lost');
        delivery.offer('latest');

        delivery.resume();

        expect(sent.map(send => send.state)).toEqual(['lost', 'latest']);
    });

    it('keeps the send in flight waiting when a send it gave up on is answered late', async () => {
        delivery.open();
        await settle();
        delivery.offer('lost');
        delivery.resume();
        delivery.offer('current');

        sent[0].resolve();
        await waitForSettling(sent[0]);
        delivery.offer('next');

        expect(sent.map(send => send.state)).toEqual(['lost', 'current']);
    });

    it('sends nothing once closed, the sample waiting included', async () => {
        delivery.open();
        await settle();
        delivery.offer('first');
        delivery.offer('second');

        delivery.close();
        sent[0].resolve();
        await waitForSettling(sent[0]);
        delivery.offer('third');

        expect(sent.map(send => send.state)).toEqual(['first']);
    });

    describe('delivering every state', () => {
        beforeEach(() => {
            delivery = new StateDelivery(send, report, { deliversEveryState: true });
        });

        it('sends each sample as it is measured, in order, without waiting for the one before', async () => {
            delivery.open();
            await settle();

            delivery.offer('first');
            delivery.offer('second');
            delivery.offer('third');

            expect(sent.map(send => send.state)).toEqual(['first', 'second', 'third']);
        });

        it('sends every sample measured before it opened, in order', async () => {
            delivery.offer('first');
            delivery.offer('second');
            delivery.open();
            await settle();

            expect(sent.map(send => send.state)).toEqual(['first', 'second']);
        });

        it('suspends on a failed send and resumes with the latest sample alone', async () => {
            delivery.open();
            await settle();
            delivery.offer('first');
            delivery.offer('second');

            sent[0].reject(new Error('The circuit dropped.'));
            await waitForSettling(sent[0]);
            delivery.offer('third');
            delivery.resume();

            expect(sent.map(send => send.state)).toEqual(['first', 'second', 'third']);
            expect(delivery.isSuspended).toBe(false);
        });

        it('stays open when a send made before it resumed fails late', async () => {
            delivery.open();
            await settle();
            delivery.offer('lost');
            delivery.resume();

            sent[0].reject(new Error('The circuit dropped.'));
            await waitForSettling(sent[0]);
            delivery.offer('current');

            expect(sent.map(send => send.state)).toEqual(['lost', 'current']);
            expect(delivery.isSuspended).toBe(false);
        });
    });

    it('never opens once closed before its task came', async () => {
        delivery.offer('first');
        delivery.open();

        delivery.close();
        await settle();

        expect(sent).toHaveLength(0);
    });
});
