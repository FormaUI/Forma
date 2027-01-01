/**
 * TextEdits — a text field's edits, sent to its owner as they happen
 */

import { Transfer } from '../../../core/scripts/Transfer.js';
import { CharacterCount } from './CharacterCount.js';
import { SubmissionHold } from './SubmissionHold.js';
import { TextSources } from './TextSources.js';
import { UnheardChanges } from './UnheardChanges.js';

/** @typedef {(method: string, ...args: unknown[]) => Promise<unknown>} Report */
/** @typedef {{ name: string, report: Report, predecessor: TextEdits | null }} Owner */

export class TextEdits {
    /** The commands the owner runs on the field's edits. */
    static commands = new Set(['write', 'resend', 'flush']);

    #element;
    /** @type {import('./TextSources.js').TextSource} */
    #source;
    #sendsOnInput;
    #name;
    #report;
    #text;
    #revision;
    /** The owner's latest write the field took, by the number the owner gave it, with the revision the field then stood at. */
    #write = null;
    /** Whether the field has committed every edit it sent. */
    #isCommitted = true;
    /** The edits of the reader's the field has sent that changed its text. */
    #editCount = 0;
    /** @type {CharacterCount | null} */
    #count = null;
    /** The sends the owner has yet to take, each with what settles it where it never arrives. */
    #pendingSends = new Map();
    #hold;
    #controller = new AbortController();
    /** The text the field held as the edits were released. */
    #textLeft = null;
    /**
     * The selection the field held as the first input since its last edit that changed its text began, which the next edit carries, or
     * null where no input began since, as for a text of the owner's own.
     */
    #previousSelection = null;
    /** Whether an input began since the field's last edit that changed its text. */
    #hasInputBegun = false;
    /**
     * The inputs announced since the last input, the latest of each kind by its kind, each with the event that announced it, which a script
     * may make the input in place of while it is dispatched, and the selection the field held as it was announced, which becomes where the
     * input began once the input arrives, since an input announced can be cancelled.
     */
    #announcements = new Map();

    /**
     * @param {HTMLElement} field The field edited, or an element whose script provides the text its edits read and write.
     * @param {{ sendsOnInput: boolean, count?: { output: string, maxLength?: number | null } | null, text: string, revision: number }} options
     * Whether the field sends each edit as it is typed, the running count of its characters it shows, and the text its owner holds with
     * the revision it stands at.
     * @param {Owner} owner The registration as messages name it, how the edits reach the owner, and the edits the field's previous
     * registration sent.
     */
    constructor(field, { sendsOnInput, count = null, text, revision }, { name, report, predecessor }) {
        this.#element = field;
        this.#source = TextSources.of(field);
        this.#sendsOnInput = sendsOnInput;
        this.#name = name;
        this.#report = report;

        // The edits go on from where the previous registration left them, and an element drawn in place of its predecessor's takes the
        // text the reader left there. A field holding other than its owner's text holds what the reader typed before the edits attached.
        if (predecessor) {
            this.#text = predecessor.#text;
            this.#revision = predecessor.#revision;
            this.#write = predecessor.#write;

            if (predecessor.#element !== field) {
                this.#source.write(predecessor.#textLeft ?? predecessor.#source.read());
            }
        } else {
            this.#text = text;
            this.#revision = revision;
        }

        if (count) {
            this.#count = new CharacterCount(field, count);
        }

        // A submission of the form the field is in waits while an edit of it is on its way.
        this.#hold = SubmissionHold.track(this);

        this.#source.listen(() => this.#sendsOnInput && this.#send(false), () => this.#send(true), this.#controller.signal);

        // The selection an edit's first input began at is read as the input is announced, before it changes the text: by the browser's
        // `beforeinput`, or by a paste or a drop, which a script owning the text may make in the browser's place. The next `input`
        // takes it, ahead of the source's own listener, where the input changed the text and the announcement stands, and drops it
        // otherwise; a send the script makes while the announcing event is dispatched takes it too.
        const { signal } = this.#controller;
        field.addEventListener('beforeinput', event => this.#announceInput(event), { capture: true, signal });
        field.addEventListener('paste', event => this.#announceInput(event), { capture: true, signal });
        field.addEventListener('drop', event => this.#announceInput(event), { capture: true, signal });
        field.addEventListener('input', event => this.#takeAnnouncedInput(event), { capture: true, signal });

        // What the reader typed before the edits listened is sent at once, as a commit where the field made a change no edits heard, as an
        // Enter does, or the reader has left it; a field still holding the focus updating on change commits as it is left.
        const heldText = this.#source.read();
        const hasUnheardChange = UnheardChanges.take(field);

        // A field holds each line break as one line feed, however the text it was given wrote it.
        if (heldText !== this.#text && heldText !== this.#text.replace(/\r\n?/g, '\n')) {
            const isCommit = hasUnheardChange || !this.#source.holdsFocus();

            if (isCommit || this.#sendsOnInput) {
                this.#send(isCommit);
            }
        }
    }

    /**
     * The edit that turns `before` into `after`: where it starts, the length it removes and the text it inserts, never parting a surrogate
     * pair, which the inserted text could not otherwise carry.
     * @param {string} before
     * @param {string} after
     */
    static diff(before, after) {
        const shortestLength = Math.min(before.length, after.length);
        let start = 0;

        while (start < shortestLength && before.charCodeAt(start) === after.charCodeAt(start)) {
            start++;
        }

        if (start > 0 && isHighSurrogate(before.charCodeAt(start - 1))) {
            start--;
        }

        let end = 0;

        while (end < shortestLength - start && before.charCodeAt(before.length - 1 - end) === after.charCodeAt(after.length - 1 - end)) {
            end++;
        }

        if (end > 0 && isLowSurrogate(before.charCodeAt(before.length - end))) {
            end--;
        }

        return { startIndex: start, removedLength: before.length - start - end, insertedText: after.slice(start, after.length - end) };
    }

    /** The field the edits are of. */
    get element() {
        return this.#element;
    }

    /** Whether an edit is still on its way to the owner. */
    get isDelivering() {
        return this.#pendingSends.size > 0;
    }

    /** How many edits of the reader's the field has sent that changed its text; a text of the owner's own written into it counts none. */
    get editCount() {
        return this.#editCount;
    }

    /** Settles once every edit on its way when this is read has reached the owner, or failed on its way. */
    get deliveryCompletion() {
        return Promise.allSettled([...this.#pendingSends.keys()]);
    }

    /**
     * Writes a text of the owner's own into the field, returning the revision it stands at.
     * @param {string} text
     * @param {number} number The number the owner gave the write.
     */
    write(text, number) {
        // A write made again, as one whose answer a dropped connection lost, was taken once, so what the reader typed since stays.
        if (this.#write !== null && this.#write.number === number) {
            return this.#write.revision;
        }

        this.#source.write(text);
        this.#forgetInputBegun();
        this.#text = text;
        this.#count?.show();
        this.#write = { number, revision: ++this.#revision };

        return this.#revision;
    }

    /**
     * Sends the owner the field's whole text at the revision it stands at, in place of the edits that led to it, where the owner's text
     * stands at another revision; returns whether it sent it.
     * @param {number} revision The revision the owner's text stands at.
     */
    resend(revision) {
        // A send the owner never took, as one made while the connection was down, answers nothing, and the owner asking where the
        // field stands holds every earlier send or takes the whole text in their place, so none of them is waited for any longer.
        for (const settle of this.#pendingSends.values()) {
            settle();
        }

        this.#pendingSends.clear();

        if (revision === this.#revision) {
            return false;
        }

        this.#deliver(this.#report('ReplaceAsync', this.#revision, Transfer.of(this.#text)));

        return true;
    }

    /** Commits what the field holds where it holds an edit not yet committed, returning the revision it then stands at. */
    flush() {
        if (this.#source.read() !== this.#text || !this.#isCommitted) {
            this.#send(true);
        }

        return this.#revision;
    }

    dispose() {
        this.#textLeft ??= this.#source.read();
        this.#controller.abort();
        this.#count?.dispose();
        this.#hold.dispose();
    }

    #send(isCommit) {
        const text = this.#source.read();

        if (text === this.#text && (!isCommit || !this.#source.commitsUnchanged)) {
            // An input that left the text as it was sent changed nothing, so the next one that changes it begins anew.
            this.#forgetInputBegun();

            return;
        }

        const { startIndex, removedLength, insertedText } = TextEdits.diff(this.#text, text);

        // A commit of the text as it was sent began no input of its own, and one a script makes in place of an input announced begins there.
        const previousSelection = text === this.#text ? null : this.#hasInputBegun ? this.#previousSelection : this.#takeScriptedInput();
        this.#forgetInputBegun();

        if (text !== this.#text) {
            this.#editCount++;
        }

        this.#text = text;
        this.#isCommitted = isCommit;

        this.#deliver(this.#report(
            'EditAsync', ++this.#revision, startIndex, removedLength, Transfer.of(insertedText), isCommit, this.#readSelection(), previousSelection));
    }

    // An input of a kind announced again before it arrived replaces the one of that kind that never came.
    #announceInput(event) {
        if (!this.#hasInputBegun) {
            const kind = TextEdits.#kindOf(event);
            this.#announcements.delete(kind);
            this.#announcements.set(kind, { event, selection: this.#readSelection() });
        }
    }

    // The inputs announced are good until the next input, which begins the edit where it changed the text since the last edit.
    #takeAnnouncedInput(input) {
        const announcement = this.#announcementOf(input);

        if (!this.#hasInputBegun && announcement && this.#source.read() !== this.#text) {
            this.#hasInputBegun = true;
            this.#previousSelection = announcement.selection;
        }

        this.#forgetAnnouncedInput();
    }

    // The announcement an input takes: the latest whose event is still dispatched, which a script may make the input in place of, or the
    // latest `beforeinput` of the input's own type that nothing cancelled, which the browser's input follows, whatever other `beforeinput`
    // came between them, as WebKit announces both inputs of a drag within the field before either arrives. The browser announces a paste or
    // a drop it makes by a `beforeinput` of its own.
    #announcementOf(input) {
        const announcement = this.#announcements.get(TextEdits.#kindOf(input));

        return this.#dispatchedAnnouncement() ?? (announcement && !announcement.event.defaultPrevented ? announcement : null);
    }

    #dispatchedAnnouncement() {
        return [...this.#announcements.values()].findLast(({ event }) => event.eventPhase !== Event.NONE) ?? null;
    }

    // The selection of the input announced, where a script makes it as the announcing event is dispatched, or null.
    #takeScriptedInput() {
        return this.#dispatchedAnnouncement()?.selection ?? null;
    }

    #forgetAnnouncedInput() {
        this.#announcements.clear();
    }

    // An input announcement's kind: a `beforeinput` and an input of the same input type are of one kind, and a paste or a drop of its own.
    static #kindOf(event) {
        return event.type === 'beforeinput' || event.type === 'input' ? `input ${event.inputType ?? ''}` : event.type;
    }

    #forgetInputBegun() {
        this.#hasInputBegun = false;
        this.#previousSelection = null;
        this.#forgetAnnouncedInput();
    }

    // A source whose element has no selection leaves its member out.
    #readSelection() {
        return this.#source.selection?.() ?? null;
    }

    // A send is on its way until the owner has taken it or it failed, which is reported.
    #deliver(send) {
        let settle;
        const delivery = Promise.race([send.catch(error => this.#fail(error)), new Promise(resolve => settle = resolve)]);
        this.#pendingSends.set(delivery, settle);
        delivery.finally(() => this.#pendingSends.delete(delivery));
    }

    #fail(error) {
        console.error(`Forma: an edit of ${this.#name} could not be delivered; its owner has the field send its whole text once the connection is back.`, error);
    }
}

function isHighSurrogate(code) {
    return code >= 0xD800 && code <= 0xDBFF;
}

function isLowSurrogate(code) {
    return code >= 0xDC00 && code <= 0xDFFF;
}
