// The page state synchronizer: one shared state value synchronized across the runtimes on one Blazor page, the culture's
// and the theme's among them. It holds the accepted value with its number in the document's sequence, every
// runtime state's registration, which receives each value accepted, and the order changes are accepted in, holding them
// through an enhanced navigation and setting the accepted value again after any other page update, with the runtimes
// whose states have registered where the document names them.

/** Creates a key no other document shares, from the random values a page served over plain HTTP has too. */
function createDocumentKey() {
    return Array.from(crypto.getRandomValues(new Uint8Array(16)), byte => byte.toString(16).padStart(2, '0')).join('');
}

/** One shared state value's synchronizer in the document. */
export class PageStateSynchronizer {
    #write;
    #toArguments;
    #markRegistered;
    #registrations = new Map();
    #registered = new Set();
    #queue = Promise.resolve();
    #hold = null;
    #isTracking = false;
    #isNavigationPending = false;

    /** The document's identity, which a version carries beside its number, once the synchronizer has started. */
    documentKey = null;

    /** The value accepted last, with its number in the document's sequence: the page's own, number zero, until a switch. */
    accepted = null;

    /** Blazor's API, once the synchronizer follows the page's updates. */
    blazor = null;

    /**
     * A synchronizer that sets the document's attributes for an accepted value through `write`, and hands each registration's
     * receiver the arguments `toArguments` makes of a value, before the document's identity and the value's number. Given
     * `markRegistered`, it names through it the runtimes whose states have registered, separated by spaces in the order of
     * their names, or null where none has, each time they change and after any page update.
     */
    constructor({ write, toArguments, markRegistered = null }) {
        this.#write = write;
        this.#toArguments = toArguments;
        this.#markRegistered = markRegistered;
    }

    /** Whether a navigation holds the document. */
    get isHeld() {
        return this.#hold !== null;
    }

    /** Settles once a request waits on the navigation holding the document; null while no navigation holds it. */
    get requestWaiting() {
        return this.#hold?.waiting ?? null;
    }

    /** Settles once the work of every request enqueued when this is read has settled, whatever its outcome. */
    get workCompletion() {
        return this.#queue;
    }

    /** Starts the document's sequence from the value the page started in. */
    start(value) {
        this.documentKey = createDocumentKey();
        this.accepted = { ...value, number: 0 };
    }

    /** The registration of the runtime state named `identity`, its live one where it has one, `create`d otherwise. */
    register(identity, create) {
        let registration = this.#registrations.get(identity);

        if (registration === undefined) {
            registration = create();
            this.#registrations.set(identity, registration);
        }

        return registration;
    }

    /**
     * Has `registration`'s state adopt the accepted value as it registers, completing once the state has applied it; from
     * then its runtime is among those registered, for as long as the registration is live.
     */
    async adopt(registration) {
        await this.deliver(registration, this.accepted);

        if (registration.isLive) {
            this.#registered.add(registration);
            this.#drawRegistered();
        }
    }

    /** The first registration `test` accepts, or undefined where it accepts none. */
    findRegistration(test) {
        for (const registration of this.#registrations.values()) {
            if (test(registration)) {
                return registration;
            }
        }

        return undefined;
    }

    /** Whether `registration` is the live registration of the state named `identity`. */
    isLive(identity, registration) {
        return this.#registrations.get(identity) === registration;
    }

    /** Releases `registration`, where it is the live registration of the state named `identity`. */
    release(identity, registration) {
        if (this.isLive(identity, registration)) {
            this.#registrations.delete(identity);
            this.#registered.delete(registration);
            this.#drawRegistered();
        }
    }

    /** Releases every registration of `runtime`, leaving the document on the accepted value. */
    releaseRuntime(runtime) {
        for (const [identity, registration] of this.#registrations) {
            if (registration.runtime === runtime) {
                this.#registrations.delete(identity);
                this.#registered.delete(registration);
            }
        }

        this.#drawRegistered();
    }

    /**
     * Runs `work` once every request before it has settled and no navigation holds the document, completing as `work`
     * does; the next request waits for it to settle, whatever its outcome, which reaches its own requester.
     */
    enqueue(work) {
        const pendingWork = this.#queue.then(async () => {
            await this.#hold?.wait();

            return work();
        });

        this.#queue = pendingWork.then(() => {}, () => {});

        return pendingWork;
    }

    /**
     * Accepts `value` as the next switch: it takes the next number, the document takes it unless a navigation holds it, and
     * every registration but `excludedRegistrations`, which await their own delivery, receives it. A delivery that fails is
     * recovered as its runtime registers again, which adopts the accepted value.
     */
    accept(value, excludedRegistrations = []) {
        this.accepted = { ...value, number: this.accepted.number + 1 };

        if (this.#hold === null) {
            this.#write(this.accepted);
        }

        for (const registration of this.#registrations.values()) {
            if (!excludedRegistrations.includes(registration)) {
                this.deliver(registration, this.accepted).then(() => {}, () => {});
            }
        }

        return this.accepted;
    }

    /** Delivers an accepted `value` to `registration`'s state, completing once the state has applied it. */
    deliver(registration, value) {
        return registration.receiver.invokeMethodAsync('ApplyAsync', ...this.#toArguments(value), this.documentKey, value.number);
    }

    /**
     * Follows the document's enhanced page updates: each navigation holds the document until it lands or ends, `land` reads
     * a landing from the first update after a navigation's start, `end` follows a navigation that ends without landing, and
     * the accepted value is set again after every other update.
     */
    track(blazor, { land, end }) {
        if (this.#isTracking) {
            return;
        }

        this.#isTracking = true;
        this.blazor = blazor;

        blazor.addEventListener('enhancednavigationstart', () => {
            this.#isNavigationPending = true;
            this.#hold ??= new DocumentHold();
        });

        // A navigation's response patches the whole document, its head and `<html>` among it, before its first update is
        // announced; a streaming update patches a component's region alone, so only the first update after a start is read.
        blazor.addEventListener('enhancedload', () => {
            if (this.#isNavigationPending) {
                this.#isNavigationPending = false;
                land();
                this.endHold();
            }

            if (this.#hold === null && this.accepted !== null) {
                this.#write(this.accepted);
            }

            this.#drawRegistered();
        });

        blazor.addEventListener('enhancednavigationend', () => {
            if (this.#isNavigationPending) {
                this.#isNavigationPending = false;
                this.endHold();
                end();
            }
        });
    }

    /** Ends the document's hold, setting the accepted value again, and releases what waited for it. */
    endHold() {
        const endedHold = this.#hold;
        this.#hold = null;

        if (this.accepted !== null) {
            this.#write(this.accepted);
        }

        this.#drawRegistered();
        endedHold?.end();
    }

    // The runtimes whose states have registered, named where the document names them.
    #drawRegistered() {
        this.#markRegistered?.([...new Set([...this.#registered].map(registration => registration.runtime))].sort().join(' ') || null);
    }
}

/** A runtime state's registration with a synchronizer: its receiver, and the place of each request and landing it reports. */
export class PageStateRegistration {
    #synchronizer;
    #identity;
    #runtime;
    #lastRequest = 0;
    #lastLanding = 0;
    receiver = null;

    constructor(synchronizer, identity, runtime) {
        this.#synchronizer = synchronizer;
        this.#identity = identity;
        this.#runtime = runtime;
    }

    /** The runtime the state lives in: `server` for a circuit, `webassembly` for a WebAssembly runtime. */
    get runtime() {
        return this.#runtime;
    }

    /** Whether this is its state's live registration. */
    get isLive() {
        return this.#synchronizer.isLive(this.#identity, this);
    }

    /** Takes the request at place `order` among this registration's, refusing one made before one already taken. */
    takeRequest(order) {
        if (order <= this.#lastRequest) {
            return false;
        }

        this.#lastRequest = order;

        return true;
    }

    /** Takes the landing at place `order` among this registration's reports, refusing one made before one already taken. */
    takeLanding(order) {
        if (order <= this.#lastLanding) {
            return false;
        }

        this.#lastLanding = order;

        return true;
    }

    /** Delivers an accepted value to this registration's state, completing once the state has applied it. */
    deliver(value) {
        return this.#synchronizer.deliver(this, value);
    }

    /** Releases the registration, leaving the document on the accepted value. */
    dispose() {
        this.#synchronizer.release(this.#identity, this);
    }
}

// The document held through one enhanced navigation, and what waits for the hold to end.
class DocumentHold {
    /** Settles once a request waits on the hold. */
    waiting;
    #ended;
    #end;
    #reportWaiting;

    constructor() {
        this.#ended = new Promise(resolve => this.#end = resolve);
        this.waiting = new Promise(resolve => this.#reportWaiting = resolve);
    }

    /** Waits for the hold to end. */
    wait() {
        this.#reportWaiting();

        return this.#ended;
    }

    end() {
        this.#end();
    }
}
