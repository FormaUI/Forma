/**
 * StateDelivery — one observation's state on its way to its owner
 */

/** @typedef {{ state: unknown, number: number }} Offer */

export class StateDelivery {
    #send;
    #report;
    #deliversEveryState;
    /** The samples waiting to be sent, in the order they were measured, each with its number among those offered. */
    #waitingOffers = [];
    /** The sample measured last, which a failed send leaves waiting. */
    #latestOffer = null;
    #isInFlight = false;
    #isOpen = false;
    #isSuspended = false;
    #isClosed = false;
    #openTimeout = null;
    #latestSendNumber = 0;
    /** The number of resumes so far; a send made before the last of them is given up on. */
    #resumeCount = 0;
    /** How many samples have been offered. */
    #offeredCount = 0;
    /** The number of the latest sample offered that the owner has answered, which answers every sample offered before it. */
    #answeredNumber = 0;
    /** The settles waiting for the owner's answer, each for the samples offered as it was asked for. */
    #waitingSettles = [];
    /** The delivery's taking of each send's answer, by the promise the send returned. */
    #answersTaken = new WeakMap();

    /**
     * @param {(state: unknown) => Promise<unknown>} send Sends a sample to the owner.
     * @param {(error: unknown) => void} report Reports a send that failed.
     * @param {{ deliversEveryState?: boolean }} options Whether every sample is sent as it is measured, ahead of anything the
     *   reader does next, rather than one in flight with only the latest waiting behind it.
     */
    constructor(send, report, { deliversEveryState = false } = {}) {
        this.#send = send;
        this.#report = report;
        this.#deliversEveryState = deliversEveryState;
    }

    /** Whether delivery is suspended. */
    get isSuspended() {
        return this.#isSuspended;
    }

    /**
     * Settles once the delivery has taken what `answer`, the promise a send returned, settled with, and done what that leads
     * to.
     * @param {Promise<unknown>} answer
     */
    answerTaken(answer) {
        return this.#answersTaken.get(answer);
    }

    /**
     * Starts delivery in the next task, sending what was measured meanwhile.
     * @param {() => void} [opened] Called in that task once what was waiting is sent, unless delivery closes first.
     */
    open(opened = () => {}) {
        if (this.#isOpen || this.#openTimeout !== null || this.#isClosed) {
            return;
        }

        this.#openTimeout = setTimeout(() => {
            this.#openTimeout = null;
            this.#isOpen = true;
            this.#flush();
            opened();
        }, 0);
    }

    /** Takes the latest sample, behind those waiting where every sample is sent, and in their place otherwise or while suspended. */
    offer(state) {
        if (this.#isClosed) {
            return;
        }

        const offer = { state, number: ++this.#offeredCount };
        this.#latestOffer = offer;

        if (this.#deliversEveryState && !this.#isSuspended) {
            this.#waitingOffers.push(offer);
        } else {
            this.#waitingOffers = [offer];
        }

        this.#flush();
    }

    /**
     * Settles once the owner has answered every sample offered before it, or once delivery stops waiting for an answer: closed, or
     * suspended until a refresh after a send failed.
     */
    delivered() {
        const number = this.#offeredCount;

        if (this.#isClosed || this.#isSuspended || this.#answeredNumber >= number) {
            return Promise.resolve();
        }

        return new Promise(resolve => this.#waitingSettles.push({ number, resolve }));
    }

    /** Resumes delivery. */
    resume() {
        this.#isSuspended = false;
        this.#isInFlight = false;
        this.#latestSendNumber++;
        this.#resumeCount++;
        this.#flush();
    }

    /** Stops delivery. */
    close() {
        this.#isClosed = true;
        this.#waitingOffers = [];

        if (this.#openTimeout !== null) {
            clearTimeout(this.#openTimeout);
            this.#openTimeout = null;
        }

        this.#settleWaiting(Infinity);
    }

    #flush() {
        while (this.#isOpen && !this.#isSuspended && !this.#isClosed && this.#waitingOffers.length > 0 && (this.#deliversEveryState || !this.#isInFlight)) {
            this.#sendNext();
        }
    }

    #sendNext() {
        const { state, number } = this.#waitingOffers.shift();
        const sendNumber = ++this.#latestSendNumber;
        const resumeCount = this.#resumeCount;
        this.#isInFlight = true;

        const answer = this.#send(state);
        this.#answersTaken.set(answer, answer.then(
            () => {
                this.#answeredNumber = Math.max(this.#answeredNumber, number);
                this.#settleWaiting(this.#answeredNumber);

                if (sendNumber !== this.#latestSendNumber) {
                    return;
                }

                this.#isInFlight = false;
                this.#flush();
            },
            error => {
                if (this.#isClosed || resumeCount !== this.#resumeCount) {
                    this.#report(error);
                    return;
                }

                // The latest sample waits for the resume, the one that failed or one measured after it.
                this.#isInFlight = false;
                this.#waitingOffers = [this.#latestOffer];
                this.#isSuspended = true;
                this.#settleWaiting(Infinity);
                this.#report(error);
            }));
    }

    // Settles each settle waiting for samples up to the number given.
    #settleWaiting(number) {
        const settled = this.#waitingSettles.filter(waiting => waiting.number <= number);
        this.#waitingSettles = this.#waitingSettles.filter(waiting => waiting.number > number);

        for (const { resolve } of settled) {
            resolve();
        }
    }
}
