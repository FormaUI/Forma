import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { PageStateSynchronizer, PageStateRegistration } from '#state-sync/PageStateSynchronizer.js';

// A synchronizer writing each value the document takes into `written`, its registrations' receivers recording each delivery.
function createSynchronizer() {
    const written = [];
    const synchronizer = new PageStateSynchronizer({ write: value => written.push(value.name), toArguments: value => [value.name] });
    synchronizer.start({ name: 'first' });

    return { synchronizer, written };
}

function createRegistration(synchronizer, identity = 'state', runtime = 'server') {
    const registration = synchronizer.register(identity, () => new PageStateRegistration(synchronizer, identity, runtime));
    const deliveries = [];
    registration.receiver = { invokeMethodAsync: (method, ...args) => { deliveries.push([method, ...args]); return Promise.resolve(); } };

    return { registration, deliveries };
}

// A stand-in for Blazor's API, announcing the enhanced page updates a check names.
class FakeBlazor extends EventTarget {
    announce(name) {
        this.dispatchEvent(new Event(name));
    }
}

describe('PageStateSynchronizer', () => {
    let synchronizer;
    let written;

    beforeEach(() => {
        ({ synchronizer, written } = createSynchronizer());
    });

    describe('finding', () => {
        it('should find the first registration a test accepts, and none where it accepts none', () => {
            // Arrange
            createRegistration(synchronizer, 'circuit', 'server');
            const { registration } = createRegistration(synchronizer, 'client', 'webassembly');

            // Act
            const found = synchronizer.findRegistration(candidate => candidate.runtime === 'webassembly');
            const missing = synchronizer.findRegistration(candidate => candidate.runtime === 'webview');

            // Assert
            expect(found).toBe(registration);
            expect(missing).toBeUndefined();
        });
    });

    describe('starting', () => {
        afterEach(() => {
            vi.unstubAllGlobals();
        });

        it('should give each document a key of its own on a page served over plain HTTP, which has no randomUUID', () => {
            // Arrange
            const secureCrypto = globalThis.crypto;
            vi.stubGlobal('crypto', { getRandomValues: values => secureCrypto.getRandomValues(values) });
            const { synchronizer: other } = createSynchronizer();

            // Act
            synchronizer.start({ name: 'first' });
            other.start({ name: 'first' });

            // Assert
            expect(synchronizer.documentKey).toMatch(/^[0-9a-f]{32}$/);
            expect(other.documentKey).not.toBe(synchronizer.documentKey);
        });
    });

    describe('accepting', () => {
        it('should number each accepted value after the page own, number zero', () => {
            // Act
            synchronizer.accept({ name: 'second' });
            const accepted = synchronizer.accept({ name: 'third' });

            // Assert
            expect(accepted).toEqual({ name: 'third', number: 2 });
            expect(written).toEqual(['second', 'third']);
        });

        it('should deliver each accepted value with the document and its number, but to the registrations awaiting their own', () => {
            // Arrange
            const { registration: requester, deliveries: requesterDeliveries } = createRegistration(synchronizer, 'requester');
            const { deliveries } = createRegistration(synchronizer, 'other');

            // Act
            synchronizer.accept({ name: 'second' }, [requester]);

            // Assert
            expect(deliveries).toEqual([['ApplyAsync', 'second', synchronizer.documentKey, 1]]);
            expect(requesterDeliveries).toEqual([]);
        });
    });

    describe('ordering', () => {
        it('should run each request once the one before it settled, whatever its outcome', async () => {
            // Arrange
            const order = [];
            let failFirst;
            let reportStarted;
            const started = new Promise(resolve => reportStarted = resolve);
            const first = synchronizer.enqueue(() => {
                reportStarted();
                return new Promise((_, reject) => failFirst = reject);
            });

            // Act — the second waits while the first runs
            const second = synchronizer.enqueue(() => order.push('second'));
            await started;

            order.push('first fails');
            failFirst(new Error('refused'));

            // Assert
            await expect(first).rejects.toThrow('refused');
            await second;
            expect(order).toEqual(['first fails', 'second']);
        });

        it('should refuse a request or a landing made before one its registration already took', () => {
            // Arrange
            const { registration } = createRegistration(synchronizer);

            // Act
            const taken = [registration.takeRequest(2), registration.takeRequest(1), registration.takeLanding(1), registration.takeLanding(1)];

            // Assert
            expect(taken).toEqual([true, false, true, false]);
        });
    });

    describe('page updates', () => {
        it('should hold a request and the document through a navigation until it lands, and read the landing before the hold ends', async () => {
            // Arrange
            const blazor = new FakeBlazor();
            const events = [];
            synchronizer.track(blazor, { land: () => events.push(`landed held ${synchronizer.isHeld}`), end: () => events.push('ended') });
            blazor.announce('enhancednavigationstart');

            // Act
            const request = synchronizer.enqueue(() => events.push('request ran'));
            synchronizer.accept({ name: 'during' });
            await synchronizer.requestWaiting;
            const isRequestHeld = events.length === 0;
            blazor.announce('enhancedload');
            await request;

            // Assert
            expect(isRequestHeld).toBe(true);
            expect(events).toEqual(['landed held true', 'request ran']);
            expect(written).toEqual(['during', 'during']);
        });

        it('should set the accepted value again after any other page update', () => {
            // Arrange
            const blazor = new FakeBlazor();
            synchronizer.track(blazor, { land: () => {}, end: () => {} });

            // Act
            blazor.announce('enhancedload');

            // Assert
            expect(written).toEqual(['first']);
        });

        it('should end the hold of a navigation that ends without landing, and say so', () => {
            // Arrange
            const blazor = new FakeBlazor();
            const events = [];
            synchronizer.track(blazor, { land: () => events.push('landed'), end: () => events.push('ended') });
            blazor.announce('enhancednavigationstart');

            // Act
            blazor.announce('enhancednavigationend');

            // Assert
            expect(events).toEqual(['ended']);
            expect(synchronizer.isHeld).toBe(false);
        });
    });

    describe('registrations', () => {
        it('should recover a state live registration and release every registration of a runtime the client closed', () => {
            // Arrange
            const { registration: circuit } = createRegistration(synchronizer, 'circuit', 'server');
            const { registration: client } = createRegistration(synchronizer, 'client', 'webassembly');

            // Act
            const recovered = synchronizer.register('circuit', () => { throw new Error('a new registration was made'); });
            synchronizer.releaseRuntime('server');

            // Assert
            expect(recovered).toBe(circuit);
            expect([circuit.isLive, client.isLive]).toEqual([false, true]);
        });
    });
});
