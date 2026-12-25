/**
 * TextSuggestions — a host's suggestions, offered at the caret as the reader types one of their triggers
 *
 * The browser finds the stretch the reader types after a trigger, sends its search once it stands unchanged for a pause, shows the
 * list its owner renders for the latest search beside the trigger, moves its active option, and writes the option accepted in place
 * of the stretch, checking first that nothing changed since that search.
 */

import { register } from '../../../input/scripts/InputRouter.js';
import { attach as attachAnchoredPopover } from '../behaviors/AnchoredPopover.js';
import { ScrollContainer } from '../scrolling/ScrollContainer.js';
import { TextSources } from './TextSources.js';

/** How long, in milliseconds, a search text stands unchanged before it is searched. */
const SearchPause = 300;

/** The most characters a search text holds. */
const MaximumSearchLength = 64;

/** The attribute the listbox names the search revision it was rendered for by. */
const RevisionAttribute = 'data-forma-search-revision';

/** The attribute an option names the text it writes by. */
const TextAttribute = 'data-forma-suggestion-text';

/** The actions the open list's keys and clicks are routed as. */
const Actions = {
    next: 'suggestions.next',
    previous: 'suggestions.previous',
    accept: 'suggestions.accept',
    choose: 'suggestions.choose',
};

/** The input types a keyboard sends an Enter as where it sends no key. */
const LineBreakInputs = new Set(['insertLineBreak', 'insertParagraph']);

/** @typedef {(method: string, ...args: unknown[]) => Promise<unknown>} Report */
/** @typedef {{ name: string, report: Report, predecessor: TextSuggestions | null }} Owner */

/**
 * @typedef {object} Session
 * @property {number} number The number the browser minted for the stretch.
 * @property {number} start Where the stretch starts, at its trigger, in the text the source counts.
 * @property {number} end Where the caret ends the stretch.
 * @property {string} trigger
 * @property {string} text The search text as it stands.
 * @property {number} length The length of the text the source held as the stretch was last read.
 * @property {unknown} revision The revision the text stood at as the stretch was last read.
 * @property {number | null} searchRevision The revision of the session's latest search, or null before the first.
 * @property {string | null} searchedText The search text the latest search carried.
 * @property {unknown} searchedRevision The revision the text stood at as the latest search was sent.
 */

export class TextSuggestions {
    /** The commands the owner runs on the suggestions. */
    static commands = new Set(['dismiss']);

    #field;
    /** @type {import('./TextSources.js').TextSource} */
    #source;
    #triggers;
    #list;
    #name;
    #report;
    #popover;
    #controller = new AbortController();
    /** The sessions the browser has minted, across every registration of the field. */
    #sessionCount;
    /** The searches the browser has sent, across every registration of the field, which number each search. */
    #searchCount;
    /** @type {Session | null} */
    #session = null;
    /** Whether the list is shown for the session, which it is from the session's first search. */
    #isShown = false;
    /** Whether the field is marked as controlling the list, which it is from the first answer to the session's latest search rendered. */
    #isMarkedOpen = false;
    /** Where the stretch the reader dismissed, or the text an accepted suggestion wrote, starts, while the caret stays in it. */
    #dismissedStart = null;
    #pauseTimer = null;
    #routes = null;
    #listRegistration = null;
    #listObserver = null;
    /** The search revision the listbox was last seen rendered for. */
    #renderedRevision = null;
    /** @type {Element | null} */
    #activeOption = null;
    /** Whether an accepted suggestion is being written, whose own input finds no stretch. */
    #isAccepting = false;
    /** Whether a composition is under way in the field, which takes precedence over the list. */
    #isComposing = false;
    /** Whether an accepted suggestion is committed at once, the typing before it committed first. */
    #commitsAcceptance;
    /** Whether an Enter key is down in the field, whose line break the key's own routes decide. */
    #isEnterDown = false;
    /** The reports to the owner not yet handled: each settles once it has reached the owner, or once what its failure calls for is done. */
    #reports = new Set();

    /**
     * @param {HTMLElement} field The field the reader types in, or an element whose script provides the text it holds.
     * @param {{ triggers: string[], list: HTMLElement, commitsAcceptance?: boolean }} options The characters that open the list; the list,
     *   a manual popover that is or holds the listbox its owner renders the latest answer in; and whether an accepted suggestion is
     *   committed at once, the typing before it committed first, so each is an edit of its own.
     * @param {Owner} owner The registration as messages name it, how the searches reach the owner, and the suggestions the field's
     *   previous registration offered.
     */
    constructor(field, { triggers, list, commitsAcceptance = false }, { name, report, predecessor }) {
        this.#field = field;
        this.#commitsAcceptance = commitsAcceptance;
        this.#source = TextSources.of(field);
        this.#triggers = new Set(triggers);
        this.#list = list;
        this.#name = name;
        this.#report = report;

        // Numbering goes on from the previous registration, so no answer to one of its searches reads as one to a search of this one,
        // and a stretch dismissed in the same field stays dismissed.
        this.#sessionCount = predecessor?.#sessionCount ?? 0;
        this.#searchCount = predecessor?.#searchCount ?? 0;
        this.#dismissedStart = predecessor?.#field === field ? predecessor.#dismissedStart : null;

        this.#popover = attachAnchoredPopover(list, {
            anchor: { measure: () => this.#source.measurePosition(this.#session?.start ?? 0), context: field },
            side: 'below',
            align: 'start',
        });

        const { signal } = this.#controller;

        // The stretch is read from the text after each input, never from the keys that made it, and once a composition commits.
        field.addEventListener('input', event => event.isComposing || this.#follow(), { signal });
        field.addEventListener('compositionstart', () => { this.#isComposing = true; }, { signal });
        field.addEventListener('compositionend', () => {
            this.#isComposing = false;
            this.#follow();
        }, { signal });
        field.addEventListener('blur', () => this.#end(), { signal });

        // Some keyboards send an Enter as an input alone, with no key; an Enter key's line break, as Shift+Enter makes, stays the field's.
        // The window hears each key ahead of the router, which stops the keys it routes before they reach the field, and a window
        // that loses the focus hears no key's release.
        const view = field.ownerDocument.defaultView;
        view.addEventListener('keydown', event => {
            this.#isEnterDown = event.key === 'Enter' && event.composedPath().includes(field);
        }, { capture: true, signal });
        view.addEventListener('keyup', event => {
            if (event.key === 'Enter') {
                this.#isEnterDown = false;
            }
        }, { capture: true, signal });
        view.addEventListener('blur', () => { this.#isEnterDown = false; }, { signal });
        field.addEventListener('beforeinput', event => {
            if (LineBreakInputs.has(event.inputType) && !this.#isEnterDown && !event.isComposing && this.#activeOption && this.#isActionable()) {
                event.preventDefault();
                this.#accept(this.#activeOption);
            }
        }, { signal });

        // A browser that reports a field's selection on the field fires it there, and one that doesn't reports it on the document.
        field.addEventListener('selectionchange', () => this.#followCaret(), { signal });
        field.ownerDocument.addEventListener('selectionchange', () => this.#source.holdsFocus() && this.#followCaret(), { signal });

        // A press on the list leaves the focus in the field, so a phone's keyboard stays up.
        list.addEventListener('pointerdown', event => event.preventDefault(), { signal });
        list.addEventListener('mousedown', event => event.preventDefault(), { signal });

        // A stretch the reader typed before the field listened, as where its scripts loaded after typing began, opens the list now; a
        // registration replacing one whose list was closed leaves the stretch at the caret closed, as a caret moved alone does.
        if (this.#source.holdsFocus() && (!predecessor || predecessor.#session !== null)) {
            this.#follow();
        }
    }

    /**
     * The stretch a caret stands at the end of: the qualifying trigger nearest before it, with no white space between them, and the
     * search text after it, or null where none stands there, the caret stands mid-word or the search text holds more than 64
     * characters.
     * @param {{ before: string, after: string }} around The text before the caret, from where a stretch can start, and the character
     *   after it, or nothing.
     * @param {Iterable<string>} triggers
     * @returns {{ start: number, trigger: string, text: string } | null} Where the trigger stands in `before`, the trigger, and the
     *   search text.
     */
    static findStretch({ before, after }, triggers) {
        if (after !== '' && !/^[\s\p{P}]/u.test(after)) {
            return null;
        }

        const start = TextSuggestions.#findTrigger(before, new Set(triggers));

        if (start === null) {
            return null;
        }

        const trigger = String.fromCodePoint(before.codePointAt(start));

        return { start, trigger, text: before.slice(start + trigger.length) };
    }

    /**
     * Where the qualifying trigger nearest before the end of `before` stands, with no white space between them and at most 64
     * characters after it, or null.
     * @param {string} before
     * @param {Set<string>} triggers
     */
    static #findTrigger(before, triggers) {
        let index = before.length;

        // One character more than a search text holds is the farthest back a trigger can stand.
        for (let scanned = 0; index > 0 && scanned <= MaximumSearchLength; scanned++) {
            const character = TextSuggestions.#characterBefore(before, index);

            if (/\s/u.test(character)) {
                return null;
            }

            index -= character.length;

            if (triggers.has(character) && TextSuggestions.#isTriggerStart(before, index)) {
                return index;
            }
        }

        return null;
    }

    /**
     * Whether a trigger at `index` starts a stretch: at the start of the text, or after white space, an opening bracket, an initial
     * quotation mark, the quotation mark or the apostrophe.
     */
    static #isTriggerStart(before, index) {
        return index === 0 || /^[\s\p{Ps}\p{Pi}"']$/u.test(TextSuggestions.#characterBefore(before, index));
    }

    /** The character that ends at `index`, a surrogate pair kept whole. */
    static #characterBefore(text, index) {
        const low = text.charCodeAt(index - 1);
        const isPaired = index > 1 && low >= 0xDC00 && low <= 0xDFFF && text.charCodeAt(index - 2) >= 0xD800 && text.charCodeAt(index - 2) <= 0xDBFF;

        return text.slice(isPaired ? index - 2 : index - 1, index);
    }

    /** Closes the list where it is open, leaving the stretch to open it again as the reader types on. */
    dismiss() {
        this.#end({ isReported: false });
    }

    /** Settles once every report made to the owner so far has been handled. */
    reportsHandled() {
        return Promise.allSettled([...this.#reports]).then(() => {});
    }

    dispose() {
        this.#controller.abort();
        this.#end({ isReported: false });
        this.#popover.dispose();
    }

    /** The text around the caret of a field that takes edits, a field in a disabled fieldset among those that don't. */
    #readAroundCaret() {
        const field = /** @type {HTMLInputElement} */ (this.#field);

        if (field.matches(':disabled') || field.readOnly === true) {
            return null;
        }

        return this.#source.readAroundCaret?.() ?? null;
    }

    /** The stretch the caret stands at the end of, in the text the source counts, with what the text stood at as it was read. */
    #stretchOf(around) {
        const stretch = around ? TextSuggestions.findStretch(around, this.#triggers) : null;

        if (!stretch) {
            return null;
        }

        const start = TextSuggestions.#offsetOf(around, stretch.start);

        return { start, end: around.caret, trigger: stretch.trigger, text: stretch.text, length: around.length, revision: around.revision };
    }

    /** Where a place in the text before the caret stands in the text the source counts. */
    static #offsetOf(around, index) {
        return around.caret - (around.before.length - index);
    }

    // A dismissal lasts while the nearest trigger before the caret is the dismissed stretch's, whatever the caret stands before, so
    // typing within the stretch keeps it; a caret that leaves the stretch, or a trigger that starts another, ends it.
    #followDismissal(around) {
        if (this.#dismissedStart === null) {
            return;
        }

        const start = around ? TextSuggestions.#findTrigger(around.before, this.#triggers) : null;

        if (start === null || TextSuggestions.#offsetOf(around, start) !== this.#dismissedStart) {
            this.#dismissedStart = null;
        }
    }

    // A dismissed stretch stays dismissed while the reader types on in it; a new stretch ends the session before it and opens one of
    // its own, which searches once the pause passes, and a change to the search text blocks acceptance until its answer is rendered.
    #follow() {
        if (this.#isAccepting) {
            return;
        }

        const around = this.#readAroundCaret();
        this.#followDismissal(around);
        const stretch = this.#stretchOf(around);

        if (!stretch || stretch.start === this.#dismissedStart) {
            this.#end();
            return;
        }

        const session = this.#session;

        if (session && session.start === stretch.start && session.trigger === stretch.trigger) {
            const isChanged = session.text !== stretch.text;
            Object.assign(session, { end: stretch.end, text: stretch.text, length: stretch.length, revision: stretch.revision });

            if (isChanged) {
                this.#deactivate();
                this.#refresh();
                this.#schedule();
                this.#popover.place();
            }

            return;
        }

        this.#end();
        this.#session = { number: ++this.#sessionCount, ...stretch, searchRevision: null, searchedText: null, searchedRevision: null };
        this.#schedule();
    }

    // Moving the caret alone never opens the list; one that leaves the end of the stretch closes it, and one that leaves a dismissed
    // stretch ends the dismissal. A selection that moves as the text changes is the input's to follow.
    #followCaret() {
        if (this.#isAccepting) {
            return;
        }

        const around = this.#readAroundCaret();
        const session = this.#session;

        if (session && around?.revision === session.revision && around.caret === session.end) {
            return;
        }

        if (session && (around === null || around.revision === session.revision)) {
            this.#end();
        }

        this.#followDismissal(around);
    }

    #schedule() {
        clearTimeout(this.#pauseTimer);
        this.#pauseTimer = setTimeout(() => this.#search(), SearchPause);
    }

    // The list shows from the session's first search, busy, keeping the options of the search before it unactionable until the
    // answer to this one is rendered.
    #search() {
        this.#pauseTimer = null;
        const session = this.#session;

        if (!session) {
            return;
        }

        Object.assign(session, { searchRevision: ++this.#searchCount, searchedText: session.text, searchedRevision: session.revision });

        if (!this.#isShown) {
            this.#show();
        }

        this.#refresh();

        // A search that never reached the owner, as one sent while a circuit is down, is answered by nothing, so its list closes until the
        // reader types on.
        const { searchRevision } = session;
        this.#send('SearchSuggestionsAsync', [session.number, searchRevision, session.trigger, session.text, session.length], () => {
            if (this.#session === session && session.searchRevision === searchRevision) {
                this.#end();
            }
        });
    }

    #show() {
        this.#isShown = true;
        this.#renderedRevision = this.#readRenderedRevision();
        this.#popover.open();

        // Each handler checks its binding's predicate again, since a host's remap of the action replaces the binding.
        // A key with Shift stays the field's, as Shift+ArrowDown extends the selection and Shift+Enter breaks a line.
        const isOpen = () => this.#isShown;
        const route = (action, key, step) => ({
            action,
            priority: 1,
            bindings: [{ type: 'keydown', key, modifiers: { shift: false }, when: isOpen }],
            handle: () => isOpen() && this.#step(step),
        });

        this.#routes = register(this.#field, {
            routes: [
                route(Actions.next, 'ArrowDown', 1),
                route(Actions.previous, 'ArrowUp', -1),
                {
                    action: Actions.accept,
                    priority: 1,
                    bindings: [{ type: 'keydown', key: 'Enter', modifiers: { shift: false }, when: () => this.#activeOption !== null }],
                    handle: () => this.#activeOption && this.#accept(this.#activeOption),
                },
            ],
        });

        // Escape, and a press outside the list and the field, reach the list first while it is open, a dialog it stands in after it.
        this.#listRegistration = register(this.#list, {
            escape: 'dismiss',
            pressAway: 'pass-through',
            within: [this.#field],
            routes: [{
                action: Actions.choose,
                bindings: [{ type: 'click', when: event => this.#optionOf(event) !== null }],
                handle: event => this.#optionOf(event) && this.#accept(this.#optionOf(event)),
            }],
            onDismiss: (action, reason) => this.#end({ isStretchDismissed: reason !== 'press-away' }),
        });
        this.#listRegistration?.activate();

        this.#listObserver = new MutationObserver(() => this.#refresh());
        this.#listObserver.observe(this.#list, { childList: true, subtree: true, attributes: true, attributeFilter: [RevisionAttribute] });
    }

    /**
     * Ends the session, closing the list, and tells the owner where it had searched; a dismissed stretch stays dismissed while the
     * caret stays in it.
     */
    #end({ isReported = true, isStretchDismissed = false } = {}) {
        const session = this.#session;

        if (!session) {
            return;
        }

        this.#session = null;
        clearTimeout(this.#pauseTimer);
        this.#pauseTimer = null;

        if (isStretchDismissed) {
            this.#dismissedStart = session.start;
        }

        this.#hide();

        if (isReported && session.searchRevision !== null) {
            this.#send('EndSuggestionsAsync', [session.number]);
        }
    }

    #hide() {
        if (!this.#isShown) {
            return;
        }

        this.#isShown = false;
        this.#markOpen(false);
        this.#deactivate();
        this.#listObserver?.disconnect();
        this.#listObserver = null;
        this.#routes?.dispose();
        this.#routes = null;
        this.#listRegistration?.dispose();
        this.#listRegistration = null;
        this.#listbox()?.removeAttribute('aria-busy');
        this.#popover.close();
    }

    // The field names the listbox it controls once the open list holds an answer, and a combobox says whether it is expanded.
    #markOpen(isOpen) {
        this.#isMarkedOpen = isOpen;
        const listboxId = this.#listbox()?.id;

        if (isOpen && listboxId) {
            this.#field.setAttribute('aria-controls', listboxId);
        } else {
            this.#field.removeAttribute('aria-controls');
        }

        if (this.#field.getAttribute('role') === 'combobox') {
            this.#field.setAttribute('aria-expanded', String(isOpen));
        }

        this.#markActive();
    }

    // The field names its active option, and the listbox while the list is marked open with none active.
    #markActive() {
        const id = !this.#isMarkedOpen ? null : this.#activeOption ? this.#activeOption.id : this.#listbox()?.id;

        if (!id) {
            this.#field.removeAttribute('aria-activedescendant');
        } else if (this.#field.getAttribute('aria-activedescendant') !== id) {
            this.#field.setAttribute('aria-activedescendant', id);
        }
    }

    // An answer that replaces another leaves no option active, and the listbox reads as busy while its options are unactionable.
    #refresh() {
        if (!this.#isShown) {
            return;
        }

        const renderedRevision = this.#readRenderedRevision();

        if (renderedRevision !== this.#renderedRevision || (this.#activeOption && !this.#activeOption.isConnected)) {
            this.#renderedRevision = renderedRevision;
            this.#deactivate();
        }

        const isActionable = this.#isActionable();
        const listbox = this.#listbox();
        const busy = String(!isActionable);

        if (listbox && listbox.getAttribute('aria-busy') !== busy) {
            listbox.setAttribute('aria-busy', busy);
        }

        if (isActionable && !this.#isMarkedOpen) {
            this.#markOpen(true);
        }
    }

    /** Whether the options are those of the session's latest search, rendered for the search text as it stands. */
    #isActionable() {
        const session = this.#session;

        return this.#isShown && session !== null && session.searchRevision !== null && session.searchedText === session.text
            && this.#readRenderedRevision() === session.searchRevision;
    }

    #readRenderedRevision() {
        const revision = this.#listbox()?.getAttribute(RevisionAttribute);

        return revision == null ? null : Number(revision);
    }

    #listbox() {
        return this.#list.matches('[role="listbox"]') ? this.#list : this.#list.querySelector('[role="listbox"]');
    }

    #options() {
        return [...(this.#listbox()?.querySelectorAll('[role="option"]') ?? [])];
    }

    #optionOf(event) {
        const option = event.target instanceof Element ? event.target.closest('[role="option"]') : null;

        return option && this.#listbox()?.contains(option) ? option : null;
    }

    // With no option active, a step down activates the first and a step up the last; otherwise a step moves one option, staying at
    // either end.
    #step(step) {
        const options = this.#options();

        if (!this.#isActionable() || options.length === 0) {
            return;
        }

        const index = options.indexOf(this.#activeOption);
        const next = index < 0 ? (step > 0 ? 0 : options.length - 1) : Math.min(Math.max(index + step, 0), options.length - 1);
        this.#activate(options[next]);
    }

    #activate(option) {
        this.#activeOption?.removeAttribute('aria-selected');
        this.#activeOption = option;
        option.setAttribute('aria-selected', 'true');
        this.#markActive();

        // The nearest container between the option and the list that scrolls keeps the option in view.
        for (let element = option.parentElement; element; element = element.parentElement) {
            const container = new ScrollContainer(element, 'block');

            if (container.isScrollable) {
                container.reveal(option);
                break;
            }

            if (element === this.#list) {
                break;
            }
        }
    }

    #deactivate() {
        this.#activeOption?.removeAttribute('aria-selected');
        this.#activeOption = null;
        this.#markActive();
    }

    /**
     * Writes the option's text in place of the stretch, once the session is open on the field the reader is in, no composition is
     * under way, the options are the answer to its latest search, and the stretch stands as that search found it, the caret at its
     * end; the text source checks the text stands at the revision searched, the field takes edits and the text fits it. A replacement
     * refused leaves the list busy until a new search is answered, or closes it where the stretch has gone.
     */
    #accept(option) {
        const session = this.#session;

        if (!session || this.#isComposing || !this.#isActionable() || !this.#source.holdsFocus() || option.getAttribute('aria-disabled') === 'true') {
            return;
        }

        const text = option.getAttribute(TextAttribute);
        const stretch = this.#stretchOf(this.#readAroundCaret());

        if (text === null || !stretch || stretch.start !== session.start || stretch.end !== session.end || stretch.text !== session.searchedText) {
            this.#follow();
            return;
        }

        let isReplaced = false;
        this.#isAccepting = true;

        try {
            // A field's edits commit on its change, as the input router commits the field holding the focus before it routes an action.
            if (this.#commitsAcceptance) {
                this.#commit();
            }

            isReplaced = this.#source.replace?.(session.start, session.end, text, session.searchedRevision) ?? false;

            if (isReplaced && this.#commitsAcceptance) {
                this.#commit();
            }
        } finally {
            this.#isAccepting = false;
        }

        if (!isReplaced) {
            session.searchedText = null;
            this.#deactivate();
            this.#refresh();
            this.#follow();
            this.#schedule();
            return;
        }

        // Typing on after the text written opens no list until a trigger starts a stretch again.
        this.#end({ isStretchDismissed: true });
    }

    /** Commits the field's edits as they stand. */
    #commit() {
        this.#field.dispatchEvent(new Event('change', { bubbles: true }));
    }

    /** Reports to the owner, logging a report that couldn't reach it and doing what its failure calls for. */
    #send(method, args, onFailed = null) {
        const sending = Promise.resolve(this.#report(method, ...args)).then(() => {}, error => {
            console.error(`Forma: the suggestions of ${this.#name} could not reach their owner.`, error);
            onFailed?.();
        });
        this.#reports.add(sending);
        sending.then(() => this.#reports.delete(sending));
    }
}
