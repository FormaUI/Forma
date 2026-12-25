import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { TextSuggestions } from '#browser/text/TextSuggestions.js';
import { TextSources } from '#browser/text/TextSources.js';
import { CaretGeometry } from '#browser/text/CaretGeometry.js';
import { requestDismiss } from '#input/InputRouter.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { recordMutationObservers, stubAnimationFrames, stubPopover, stubResizeObserver } from '#support/platform.js';

/** The suggestions offered in a test, disposed after it. */
const offered = [];

/** @type {HTMLTextAreaElement} */
let field;
/** @type {HTMLElement} */
let list;
/** @type {HTMLElement} */
let listbox;
let mutations;
let resizes;
let frames;

function offer(options = {}, owner = {}) {
    const suggestions = new TextSuggestions(field, { triggers: ['@'], list, ...options }, {
        name: 'owner o, registration 2.1',
        report: vi.fn().mockResolvedValue(undefined),
        predecessor: null,
        ...owner,
    });
    offered.push(suggestions);

    return suggestions;
}

/** The report the latest suggestions offered reach their owner through. */
function reportOf(suggestions, owner) {
    return owner?.report ?? suggestions;
}

// A reader types the text into the field holding the focus, the caret where it ends or at the offset given.
function type(text, caret = text.length, init = {}) {
    field.focus();
    field.value = text;
    field.setSelectionRange(caret, caret);
    field.dispatchEvent(new InputEvent('input', { bubbles: true, ...init }));
}

// The pause passes with the search text unchanged.
function pause() {
    vi.advanceTimersByTime(300);
}

/** The searches a report carried, each as the owner reads it. */
function searches(report) {
    return report.mock.calls
        .filter(([method]) => method === 'SearchSuggestionsAsync')
        .map(([, session, revision, trigger, text, length]) => ({ session, revision, trigger, text, length }));
}

/** The calls a report carried other than its searches. */
function reportsBesideSearches(report) {
    return report.mock.calls.filter(([method]) => method !== 'SearchSuggestionsAsync');
}

// The owner renders an answer for a search revision, as its list part does.
function answer(revision, texts, { disabled = [] } = {}) {
    listbox.setAttribute('data-forma-search-revision', String(revision));
    listbox.innerHTML = texts
        .map((text, index) => `<div role="option" id="option-${index}" data-forma-suggestion-text="${text}"${disabled.includes(text) ? ' aria-disabled="true"' : ''}>${text}</div>`)
        .join('');
    mutations.flush();
}

function press(key, target = field, init = {}) {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, composed: true, ...init });
    target.dispatchEvent(event);

    return event;
}

const isShown = () => list.matches(':popover-open');
const activeOptionId = () => field.getAttribute('aria-activedescendant');

beforeEach(() => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    mutations = recordMutationObservers();
    resizes = stubResizeObserver();
    frames = stubAnimationFrames();
    document.body.innerHTML = '<textarea id="field"></textarea><button id="outside">Outside</button>';
    field = document.querySelector('#field');
    list = stubPopover();
    list.innerHTML = '<div role="listbox" id="listbox"></div>';
    listbox = list.querySelector('#listbox');
});

afterEach(() => cleanUp(
    () => disposeEach(offered.splice(0).reverse()),
    () => mutations.restore(),
    () => resizes.restore(),
    () => frames.restore(),
    () => vi.useRealTimers(),
    () => vi.restoreAllMocks(),
));

describe('TextSuggestions', () => {
    describe('findStretch', () => {
        const find = (text, triggers = ['@']) => {
            const caret = text.indexOf('|');
            const before = text.slice(0, caret);
            const rest = text.slice(caret + 1);
            const next = rest.codePointAt(0);

            return TextSuggestions.findStretch({ before, after: next === undefined ? '' : String.fromCodePoint(next) }, triggers);
        };

        it.each([
            ['a trigger after white space', 'Hi @an|', { start: 3, trigger: '@', text: 'an' }],
            ['a trigger after a letter, as in an email address', 'ana@exam|', null],
            ['a trigger after an opening bracket, the caret before punctuation', '(@an|)', { start: 1, trigger: '@', text: 'an' }],
            ['a trigger after a backslash', '\\@an|', null],
            ['a trigger after a trigger, the first starting the stretch', '@@an|', { start: 0, trigger: '@', text: '@an' }],
            ['punctuation as search text', '@now:ye|', { start: 0, trigger: '@', text: 'now:ye' }],
            ['a caret mid-word', '@an|a', null],
            ['a combining mark as a character of its own', '@e\u0301|', { start: 0, trigger: '@', text: 'e\u0301' }],
            ['right-to-left text', 'שלום @אנ|', { start: 5, trigger: '@', text: 'אנ' }],
        ])('finds %s', (_, text, stretch) => {
            expect(find(text)).toEqual(stretch);
        });

        it.each([
            ['an initial quotation mark', '\u201C@an|', 1],
            ['the quotation mark', '"@an|', 1],
            ['the apostrophe', '\'@an|', 1],
            ['a line break', 'Hi\n@an|', 3],
        ])('starts a stretch after %s', (_, text, start) => {
            expect(find(text)?.start).toBe(start);
        });

        it('ends the search text at white space', () => {
            expect(find('@ana levi|')).toBeNull();
        });

        it('takes the qualifying trigger nearest the caret', () => {
            expect(find('@ana (@le|')).toEqual({ start: 6, trigger: '@', text: 'le' });
        });

        it('counts a trigger past the Basic Multilingual Plane as one character', () => {
            const tag = String.fromCodePoint(0x1F3F7);

            expect(find(`Hi ${tag}ti|`, [tag])).toEqual({ start: 3, trigger: tag, text: 'ti' });
        });

        it('holds a search text of 64 characters, and none longer', () => {
            expect(find(`@${'a'.repeat(64)}|`)?.text).toHaveLength(64);
            expect(find(`@${'a'.repeat(65)}|`)).toBeNull();
        });

        it('counts the 64 characters by code points', () => {
            const grinning = String.fromCodePoint(0x1F600);

            expect(find(`@${grinning.repeat(64)}|`)?.text).toBe(grinning.repeat(64));
            expect(find(`@${grinning.repeat(65)}|`)).toBeNull();
        });

        it('opens where the caret stands before white space, punctuation or the end', () => {
            expect(find('@an| x')).not.toBeNull();
            expect(find('@an|, x')).not.toBeNull();
            expect(find('@an|')).not.toBeNull();
            expect(find('@an|5')).toBeNull();
        });
    });

    describe('the search', () => {
        it('sends nothing and shows nothing until the search text stands unchanged for the pause', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @a');
            vi.advanceTimersByTime(299);

            expect(searches(report)).toEqual([]);
            expect(isShown()).toBe(false);
        });

        it('sends the session, the revision, the trigger, the search text and the field\'s length once the pause passes', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @a');
            vi.advanceTimersByTime(200);
            type('Hi @an');
            vi.advanceTimersByTime(299);

            expect(searches(report)).toEqual([]);

            vi.advanceTimersByTime(1);

            expect(searches(report)).toEqual([{ session: 1, revision: 1, trigger: '@', text: 'an', length: 6 }]);
        });

        it('shows the list busy from the first search', () => {
            offer();
            type('Hi @an');
            pause();

            expect(isShown()).toBe(true);
            expect(listbox.getAttribute('aria-busy')).toBe('true');
        });

        it('takes the options as actionable once the answer to the latest search is rendered', () => {
            offer();
            type('Hi @an');
            pause();
            answer(1, ['@ana', '@anabel']);

            expect(listbox.getAttribute('aria-busy')).toBe('false');
        });

        it('opens a session of its own for each stretch, numbering the searches on', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('@an');
            pause();
            type('@an @b');
            pause();

            expect(searches(report)).toEqual([
                { session: 1, revision: 1, trigger: '@', text: 'an', length: 3 },
                { session: 2, revision: 2, trigger: '@', text: 'b', length: 6 },
            ]);
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('searches a trigger alone', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @');
            pause();

            expect(searches(report)).toEqual([{ session: 1, revision: 1, trigger: '@', text: '', length: 4 }]);
        });

        it('closes the list as the search text grows past 64 characters, and opens it again as the reader shortens it', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type(`@${'a'.repeat(64)}`);
            pause();
            type(`@${'a'.repeat(65)}`);

            expect(isShown()).toBe(false);

            type(`@${'a'.repeat(64)}`);
            pause();

            expect(isShown()).toBe(true);
            expect(searches(report).map(search => search.session)).toEqual([1, 2]);
        });

        it('opens nothing where the caret stands mid-word', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('@ana', 3);
            pause();

            expect(searches(report)).toEqual([]);
        });

        it('opens nothing for a character that isn\'t one of the triggers', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({ triggers: ['#'] }, { report });
            type('Hi @an');
            pause();

            expect(searches(report)).toEqual([]);
        });

        it('opens nothing in a field that is read-only or disabled', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            field.readOnly = true;
            type('@an');
            pause();
            field.readOnly = false;
            field.disabled = true;
            type('@an');
            pause();

            expect(searches(report)).toEqual([]);
        });
    });

    describe('the active option', () => {
        beforeEach(() => {
            offer();
            type('Hi @an');
            pause();
        });

        it('stays unset as the list opens, the field naming the listbox in its place', () => {
            answer(1, ['@ana', '@anabel']);

            expect(activeOptionId()).toBe('listbox');
            expect(listbox.querySelector('[aria-selected]')).toBeNull();
        });

        it('steps down from the first option and up from the last, staying at either end', () => {
            answer(1, ['@ana', '@anabel', '@andrea']);

            press('ArrowDown');
            expect(activeOptionId()).toBe('option-0');
            press('ArrowDown');
            press('ArrowDown');
            press('ArrowDown');
            expect(activeOptionId()).toBe('option-2');
            expect(listbox.querySelector('#option-2').getAttribute('aria-selected')).toBe('true');
            expect(listbox.querySelector('#option-1').hasAttribute('aria-selected')).toBe(false);
        });

        it('steps up to the last option where none is active', () => {
            answer(1, ['@ana', '@anabel', '@andrea']);

            press('ArrowUp');
            expect(activeOptionId()).toBe('option-2');
            press('ArrowUp');
            press('ArrowUp');
            press('ArrowUp');
            expect(activeOptionId()).toBe('option-0');
        });

        it('leaves an arrow with Shift to the field, which extends its selection', () => {
            answer(1, ['@ana', '@anabel']);

            expect(press('ArrowDown', field, { shiftKey: true }).defaultPrevented).toBe(false);
            expect(press('ArrowUp', field, { shiftKey: true }).defaultPrevented).toBe(false);
            expect(activeOptionId()).toBe('listbox');
        });

        it('takes the arrows while the list is busy, moving nothing', () => {
            const event = press('ArrowDown');

            expect(event.defaultPrevented).toBe(true);
            expect(activeOptionId()).toBeNull();
        });

        it('ignores an answer to an earlier search', () => {
            type('Hi @ana');
            pause();
            answer(1, ['@ana', '@anabel']);
            press('ArrowDown');

            expect(listbox.getAttribute('aria-busy')).toBe('true');
            expect(activeOptionId()).toBeNull();
        });

        it('is cleared by a change to the search text, which blocks acceptance until its answer is rendered', () => {
            answer(1, ['@ana', '@anabel']);
            press('ArrowDown');
            type('Hi @ana');

            expect(activeOptionId()).toBe('listbox');
            expect(listbox.querySelector('[aria-selected]')).toBeNull();
            expect(listbox.getAttribute('aria-busy')).toBe('true');
            expect(press('Enter').defaultPrevented).toBe(false);
        });

        it('is cleared as an answer replaces another', () => {
            answer(1, ['@ana', '@anabel']);
            press('ArrowDown');
            type('Hi @ana');
            pause();
            answer(2, ['@ana']);

            expect(activeOptionId()).toBe('listbox');
            expect(listbox.querySelector('[aria-selected]')).toBeNull();
        });

        it('is cleared where a render takes its option away', () => {
            answer(1, ['@ana', '@anabel']);
            press('ArrowDown');
            listbox.innerHTML = '';
            mutations.flush();

            expect(activeOptionId()).toBe('listbox');
        });

        it('leaves Enter to the field where no option is active', () => {
            answer(1, ['@ana']);

            expect(press('Enter').defaultPrevented).toBe(false);
        });
    });

    describe('accepting a suggestion', () => {
        let report;

        beforeEach(() => {
            report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @an, then');
            field.setSelectionRange(6, 6);
            type('Hi @an, then', 6);
            pause();
            answer(1, ['@ana', '@ana.levi']);
        });

        // The test DOM leaves an 'end' selection at the end of the field's text rather than of the text written, so the call is read in its place.
        it('writes the active option\'s text in place of the stretch on Enter, the caret after it', () => {
            const setRangeText = vi.spyOn(field, 'setRangeText');
            press('ArrowDown');
            press('ArrowDown');
            const event = press('Enter');

            expect(event.defaultPrevented).toBe(true);
            expect(field.value).toBe('Hi @ana.levi, then');
            expect(setRangeText).toHaveBeenCalledWith('@ana.levi', 3, 6, 'end');
        });

        it('writes it as an input the field\'s edits hear, announced first', () => {
            const heard = [];
            field.addEventListener('beforeinput', event => heard.push(`${event.type} ${event.inputType} ${event.data}`));
            field.addEventListener('input', event => heard.push(`${event.type} ${event.inputType} ${event.data}`));
            press('ArrowDown');
            press('Enter');

            expect(heard).toEqual(['beforeinput insertReplacementText @ana', 'input insertReplacementText @ana']);
        });

        it('tells the owner the session ended after the edit, and closes the list', () => {
            press('ArrowDown');
            press('ArrowDown');
            press('Enter');

            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
            expect(isShown()).toBe(false);
            expect(activeOptionId()).toBeNull();
        });

        it('accepts an option clicked', () => {
            listbox.querySelector('#option-1').dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

            expect(field.value).toBe('Hi @ana.levi, then');
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('keeps the focus in the field as the list is pressed', () => {
            const pointerDown = new Event('pointerdown', { bubbles: true, cancelable: true });
            const mouseDown = new MouseEvent('mousedown', { bubbles: true, cancelable: true });
            listbox.querySelector('#option-0').dispatchEvent(pointerDown);
            listbox.querySelector('#option-0').dispatchEvent(mouseDown);

            expect(pointerDown.defaultPrevented).toBe(true);
            expect(mouseDown.defaultPrevented).toBe(true);
        });

        it('accepts the active option on an Enter a keyboard sends as an input alone', () => {
            press('ArrowDown');
            const lineBreak = new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertLineBreak' });
            field.dispatchEvent(lineBreak);

            expect(lineBreak.defaultPrevented).toBe(true);
            expect(field.value).toBe('Hi @ana, then');
        });

        it('leaves Shift+Enter, and the line break it makes, to the field', () => {
            press('ArrowDown');
            const enter = press('Enter', field, { shiftKey: true });
            const lineBreak = new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertLineBreak' });
            field.dispatchEvent(lineBreak);

            expect(enter.defaultPrevented).toBe(false);
            expect(lineBreak.defaultPrevented).toBe(false);
            expect(field.value).toBe('Hi @an, then');
            expect(reportsBesideSearches(report)).toEqual([]);
        });

        it('accepts the active option on a keyless Enter after an Enter key that made no line break', () => {
            field.addEventListener('keydown', event => event.key === 'Enter' && event.preventDefault());
            press('Enter');
            press('ArrowDown');
            const lineBreak = new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertLineBreak' });
            field.dispatchEvent(lineBreak);

            expect(lineBreak.defaultPrevented).toBe(true);
            expect(field.value).toBe('Hi @ana, then');
        });

        it('accepts the active option on a keyless Enter once an Enter key is released', () => {
            press('ArrowDown');
            press('Enter', field, { shiftKey: true });
            field.dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
            const lineBreak = new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertLineBreak' });
            field.dispatchEvent(lineBreak);

            expect(lineBreak.defaultPrevented).toBe(true);
            expect(field.value).toBe('Hi @ana, then');
        });

        it('accepts the active option on a keyless Enter once the window loses the focus with an Enter key down', () => {
            press('ArrowDown');
            press('Enter', field, { shiftKey: true });
            window.dispatchEvent(new Event('blur'));
            const lineBreak = new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertLineBreak' });
            field.dispatchEvent(lineBreak);

            expect(lineBreak.defaultPrevented).toBe(true);
        });

        it('accepts nothing while a composition is under way, which takes precedence', () => {
            field.dispatchEvent(new CompositionEvent('compositionstart', { bubbles: true }));
            listbox.querySelector('#option-1').dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));

            expect(field.value).toBe('Hi @an, then');
            expect(reportsBesideSearches(report)).toEqual([]);
        });

        it('leaves an Enter sent as an input alone to the field where no option is active', () => {
            const paragraph = new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertParagraph' });
            field.dispatchEvent(paragraph);

            expect(paragraph.defaultPrevented).toBe(false);
        });

        it('opens no list as the reader types on after the text written, until a trigger starts a stretch again', () => {
            press('ArrowDown');
            press('Enter');
            type('Hi @ana., then', 8);
            pause();

            expect(searches(report)).toHaveLength(1);

            type('Hi @ana. @b, then', 11);
            pause();

            expect(searches(report).at(-1)).toMatchObject({ session: 2, text: 'b' });
        });

        it('tells the owner of the session\'s end once where the text written holds no trigger', () => {
            answer(1, ['Ana Levi']);
            press('ArrowDown');
            press('Enter');

            expect(field.value).toBe('Hi Ana Levi, then');
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('refuses an option drawn unavailable', () => {
            answer(1, ['@ana', '@ana.levi'], { disabled: ['@ana.levi'] });
            press('ArrowDown');
            press('ArrowDown');
            press('Enter');

            expect(field.value).toBe('Hi @an, then');
            expect(isShown()).toBe(true);
        });
    });

    describe('an acceptance committed at once', () => {
        /** The events the field heard, each as its type and its input type. */
        let heard;

        function offerTyped(options) {
            offer(options);
            type('Hi @an');
            pause();
            answer(1, ['@ana']);
            heard = [];

            for (const type of ['beforeinput', 'input', 'change']) {
                field.addEventListener(type, event => heard.push(event.inputType ? `${event.type} ${event.inputType}` : event.type));
            }
        }

        it('commits the typing before the suggestion, then the suggestion, where it commits acceptances', () => {
            offerTyped({ commitsAcceptance: true });
            press('ArrowDown');
            press('Enter');

            expect(heard).toEqual(['change', 'beforeinput insertReplacementText', 'input insertReplacementText', 'change']);
        });

        it('commits no suggestion the field refused', () => {
            offerTyped({ commitsAcceptance: true });
            field.maxLength = 6;
            press('ArrowDown');
            press('Enter');

            expect(heard).toEqual(['change']);
            expect(field.value).toBe('Hi @an');
        });

        it('leaves the commit to the field\'s own update mode by default', () => {
            offerTyped({});
            press('ArrowDown');
            press('Enter');

            expect(heard).toEqual(['beforeinput insertReplacementText', 'input insertReplacementText']);
        });
    });

    describe('the checks before writing', () => {
        let report;

        beforeEach(() => {
            report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @an');
            pause();
            answer(1, ['@ana']);
            press('ArrowDown');
        });

        it('writes nothing for an option clicked once the reader has left the field', () => {
            document.querySelector('#outside').focus();
            listbox.querySelector('#option-0').dispatchEvent(new MouseEvent('click', { bubbles: true }));

            expect(field.value).toBe('Hi @an');
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('rejects options rendered for a search before the latest', () => {
            type('Hi @ana');
            pause();
            listbox.querySelector('#option-0').dispatchEvent(new MouseEvent('click', { bubbles: true }));

            expect(field.value).toBe('Hi @ana');
            expect(reportsBesideSearches(report)).toEqual([]);
        });

        it('rejects a replacement where the text no longer stands at the revision searched, searching again', () => {
            field.value = 'Yo @an';
            field.setSelectionRange(6, 6);
            press('Enter');

            expect(field.value).toBe('Yo @an');
            expect(isShown()).toBe(true);
            expect(listbox.getAttribute('aria-busy')).toBe('true');

            pause();

            expect(searches(report).at(-1)).toEqual({ session: 1, revision: 2, trigger: '@', text: 'an', length: 6 });
        });

        it('rejects a replacement where the stretch no longer holds the text searched', () => {
            field.value = 'Hi @ax';
            field.setSelectionRange(6, 6);
            press('Enter');

            expect(field.value).toBe('Hi @ax');
            expect(listbox.getAttribute('aria-busy')).toBe('true');
        });

        it('closes the list where the stretch has gone', () => {
            field.value = 'Hi an';
            field.setSelectionRange(5, 5);
            press('Enter');

            expect(field.value).toBe('Hi an');
            expect(isShown()).toBe(false);
        });

        it.each([
            ['read-only', () => { field.readOnly = true; }],
            ['disabled', () => { field.disabled = true; }],
        ])('rejects a replacement in a field made %s, closing the list', (_, disable) => {
            disable();
            press('Enter');

            expect(field.value).toBe('Hi @an');
            expect(isShown()).toBe(false);
        });

        it('rejects a replacement the field hasn\'t room for, whole', () => {
            field.maxLength = 6;
            press('Enter');

            expect(field.value).toBe('Hi @an');
            expect(listbox.getAttribute('aria-busy')).toBe('true');
        });

        it('rejects a replacement a listener cancels as it is announced', () => {
            field.addEventListener('beforeinput', event => event.preventDefault(), { once: true });
            press('Enter');

            expect(field.value).toBe('Hi @an');
        });
    });

    describe('a provided source', () => {
        function provideSource(overrides = {}) {
            const editor = document.createElement('div');
            document.body.append(editor);
            const source = {
                read: () => 'Hi @an',
                write: vi.fn(),
                holdsFocus: () => true,
                listen: vi.fn(),
                commitsUnchanged: false,
                readAroundCaret: () => ({ before: '@an', after: '', caret: 10, length: 40, revision: 7 }),
                measurePosition: () => new DOMRect(10, 20, 0, 16),
                replace: vi.fn(() => true),
                ...overrides,
            };
            const provision = TextSources.provide(editor, source);
            const report = vi.fn().mockResolvedValue(undefined);
            offered.push(provision, new TextSuggestions(editor, { triggers: ['@'], list }, { name: 'owner o, registration 3.1', report, predecessor: null }));

            return { editor, source, report };
        }

        it('rejects a replacement where the reader isn\'t in the element', () => {
            const { editor, source } = provideSource({ holdsFocus: () => false });
            editor.dispatchEvent(new InputEvent('input', { bubbles: true }));
            pause();
            answer(1, ['@ana']);
            editor.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true }));
            editor.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));

            expect(isShown()).toBe(true);
            expect(source.replace).not.toHaveBeenCalled();
        });

        it('replaces through the source the element\'s script provides, handing it the revision the search was sent at, not a later one', () => {
            let revision = 7;
            const { editor, source, report } = provideSource({ readAroundCaret: () => ({ before: '@an', after: '', caret: 10, length: 40, revision }) });
            editor.dispatchEvent(new InputEvent('input', { bubbles: true }));
            pause();
            answer(1, ['@ana']);

            // An edit elsewhere in the element leaves the stretch as it was searched.
            revision = 8;
            editor.dispatchEvent(new InputEvent('input', { bubbles: true }));
            editor.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true }));
            editor.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));

            expect(searches(report)).toEqual([{ session: 1, revision: 1, trigger: '@', text: 'an', length: 40 }]);
            expect(source.replace).toHaveBeenCalledWith(7, 10, '@ana', 7);
        });
    });

    describe('dismissal', () => {
        let report;

        beforeEach(() => {
            report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @an');
            pause();
            answer(1, ['@ana']);
        });

        it('closes the list on Escape and tells the owner', () => {
            const event = press('Escape');

            expect(event.defaultPrevented).toBe(true);
            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('leaves the next Escape to the field', () => {
            press('Escape');

            expect(press('Escape').defaultPrevented).toBe(false);
        });

        it('keeps a dismissed stretch dismissed as the reader types on in it, until the caret leaves it', () => {
            press('Escape');
            type('Hi @ana');
            pause();

            expect(searches(report)).toHaveLength(1);

            field.setSelectionRange(5, 5);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));
            type('Hi @anax');
            pause();

            expect(searches(report)).toHaveLength(1);

            field.setSelectionRange(1, 1);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));
            type('Hi @anab');
            pause();

            expect(searches(report).at(-1)).toMatchObject({ session: 2, text: 'anab' });
        });

        it('keeps a dismissed stretch dismissed as the reader types within it', () => {
            press('Escape');
            field.setSelectionRange(5, 5);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));
            type('Hi @axn', 6);
            field.setSelectionRange(7, 7);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));
            type('Hi @axny');
            pause();

            expect(searches(report)).toHaveLength(1);
        });

        it('dismisses the stretch on a close request, as a phone\'s back gesture makes', () => {
            requestDismiss(list);
            type('Hi @ana');
            pause();

            expect(isShown()).toBe(false);
            expect(searches(report)).toHaveLength(1);
        });

        it('opens a list again for a trigger that starts a new stretch after a dismissed one', () => {
            press('Escape');
            type('Hi @an @b');
            pause();

            expect(searches(report).at(-1)).toMatchObject({ text: 'b' });
        });

        it('closes the list as the field loses the focus', () => {
            document.querySelector('#outside').focus();

            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('closes the list as the caret leaves the end of the stretch', () => {
            field.setSelectionRange(4, 4);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));

            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('opens nothing as the caret alone moves back to a stretch', () => {
            field.setSelectionRange(4, 4);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));
            field.setSelectionRange(6, 6);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));
            pause();

            expect(isShown()).toBe(false);
            expect(searches(report)).toHaveLength(1);
        });

        it('leaves a selection that moves as the text changes to the input that follows it', () => {
            field.value = 'Hi @ana';
            field.setSelectionRange(7, 7);
            field.dispatchEvent(new Event('selectionchange', { bubbles: true }));

            expect(isShown()).toBe(true);
        });

        it('closes the list as white space ends the search', () => {
            type('Hi @an ');

            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });

        it('closes the list on its owner\'s command, telling it nothing', () => {
            offered.at(-1).dismiss();

            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([]);
        });

        it('does nothing on its owner\'s command where no list is open', () => {
            offered.at(-1).dismiss();
            offered.at(-1).dismiss();

            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([]);
        });

        it('closes the list on a press outside it and the field, the press going on', () => {
            const press = new Event('pointerdown', { bubbles: true, cancelable: true, composed: true });
            document.querySelector('#outside').dispatchEvent(press);

            expect(isShown()).toBe(false);
            expect(press.defaultPrevented).toBe(false);
        });

        it('tells the owner nothing of a session it never searched', () => {
            type('Hi @an @b');
            type('Hi @an @b ');
            pause();

            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);
        });
    });

    describe('composition', () => {
        it('sends nothing for an input made while composing, reading the stretch again as the composition ends', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            offer({}, { report });
            type('Hi @か', 5, { isComposing: true });
            pause();

            expect(searches(report)).toEqual([]);

            field.dispatchEvent(new CompositionEvent('compositionend', { bubbles: true, data: 'か' }));
            pause();

            expect(searches(report)).toEqual([{ session: 1, revision: 1, trigger: '@', text: 'か', length: 5 }]);
        });
    });

    describe('attaching', () => {
        // The reader typed the text before the suggestions listened, so no input reached them.
        function typeUnheard(text) {
            field.focus();
            field.value = text;
            field.setSelectionRange(text.length, text.length);
        }

        it('opens a list for a stretch the reader typed before it attached to the field holding the focus', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            typeUnheard('Hi @an');
            offer({}, { report });
            pause();

            expect(searches(report)).toEqual([{ session: 1, revision: 1, trigger: '@', text: 'an', length: 6 }]);
            expect(isShown()).toBe(true);
        });

        it('opens nothing for a stretch in a field that doesn\'t hold the focus as it attaches', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            typeUnheard('@an');
            field.blur();
            offer({}, { report });
            pause();

            expect(searches(report)).toEqual([]);
            expect(isShown()).toBe(false);
        });

        it('leaves the stretch at the caret closed as it replaces a registration whose list was closed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = offer({}, { report });
            typeUnheard('@an');
            offer({}, { report, predecessor });
            predecessor.dispose();
            pause();

            expect(searches(report)).toEqual([]);
            expect(isShown()).toBe(false);
        });

        it('carries an open list on as it replaces the registration that showed it', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = offer({}, { report });
            type('@an');
            pause();
            offer({}, { report, predecessor });
            predecessor.dispose();
            pause();

            expect(searches(report).map(({ session, revision, text }) => ({ session, revision, text }))).toEqual([{ session: 1, revision: 1, text: 'an' }, { session: 2, revision: 2, text: 'an' }]);
            expect(isShown()).toBe(true);
        });
    });

    describe('a registration replacing another', () => {
        it('numbers its sessions and searches on from the one it replaces', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = offer({}, { report });
            type('@an');
            pause();
            const successor = offer({}, { report, predecessor });
            predecessor.dispose();
            type('@ana');
            pause();

            expect(searches(report).map(({ session, revision }) => ({ session, revision }))).toEqual([{ session: 1, revision: 1 }, { session: 2, revision: 2 }]);
            expect(successor).toBeInstanceOf(TextSuggestions);
        });

        it('keeps a stretch dismissed in its field dismissed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = offer({}, { report });
            type('@an');
            pause();
            press('Escape');
            offer({}, { report, predecessor });
            predecessor.dispose();
            type('@ana');
            pause();

            expect(searches(report)).toHaveLength(1);
        });

        it('opens a list for a stretch in another field, whatever was dismissed in the field before it', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = offer({}, { report });
            type('@an');
            pause();
            press('Escape');
            predecessor.dispose();
            const other = document.createElement('textarea');
            document.body.append(other);
            offered.push(new TextSuggestions(other, { triggers: ['@'], list }, { name: 'owner o, registration 2.2', report, predecessor }));
            other.focus();
            other.value = '@ana';
            other.setSelectionRange(4, 4);
            other.dispatchEvent(new InputEvent('input', { bubbles: true }));
            pause();

            expect(searches(report).at(-1)).toMatchObject({ session: 2, text: 'ana' });
        });
    });

    describe('placing the list', () => {
        let left;
        let measure;

        beforeEach(() => {
            left = 360;
            measure = vi.spyOn(CaretGeometry.prototype, 'measure').mockImplementation(() => new DOMRect(left, 100, 0, 30));
            Object.defineProperty(list, 'offsetWidth', { value: 200, configurable: true });
            Object.defineProperty(list, 'offsetHeight', { value: 150, configurable: true });
        });

        it('hangs the list from the stretch\'s trigger, placing it again as the search text changes', () => {
            offer();
            type('Hi @an');
            pause();

            expect(measure).toHaveBeenLastCalledWith(3);
            expect(list.style.left).toBe('360px');

            // The search text grows past the line's end, and the trigger wraps with it.
            left = 120;
            type('Hi @anabel');
            frames.flush();

            expect(measure).toHaveBeenLastCalledWith(3);
            expect(list.style.left).toBe('120px');
        });

        it('hangs it from the trigger\'s right in a right-to-left field', () => {
            field.style.direction = 'rtl';
            offer();
            type('שלום @אנ');
            pause();

            expect(list.style.left).toBe('160px');
        });
    });

    describe('the field\'s state', () => {
        it('names the listbox the field controls once the open list holds its first answer, until it closes', () => {
            offer();
            type('Hi @an');
            pause();

            expect(isShown()).toBe(true);
            expect(field.hasAttribute('aria-controls')).toBe(false);
            expect(field.hasAttribute('aria-activedescendant')).toBe(false);

            answer(1, ['@ana', '@anabel']);

            expect(field.getAttribute('aria-controls')).toBe('listbox');
            expect(field.getAttribute('aria-activedescendant')).toBe('listbox');

            press('Escape');

            expect(field.hasAttribute('aria-controls')).toBe(false);
            expect(field.hasAttribute('aria-activedescendant')).toBe(false);
        });

        it('holds the field unmarked while the list holds only an answer to an earlier search', () => {
            offer();
            type('Hi @an');
            pause();
            type('Hi @ana');
            pause();
            answer(1, ['@ana', '@anabel']);

            expect(field.hasAttribute('aria-controls')).toBe(false);

            answer(2, ['@ana']);

            expect(field.getAttribute('aria-controls')).toBe('listbox');
        });

        it('keeps the field marked while a later search is under way', () => {
            offer();
            type('Hi @an');
            pause();
            answer(1, ['@ana', '@anabel']);
            type('Hi @ana');
            pause();

            expect(listbox.getAttribute('aria-busy')).toBe('true');
            expect(field.getAttribute('aria-controls')).toBe('listbox');
            expect(field.getAttribute('aria-activedescendant')).toBe('listbox');
        });

        it('says a combobox is expanded once the open list holds its first answer, and collapsed as it closes', () => {
            field.setAttribute('role', 'combobox');
            field.setAttribute('aria-expanded', 'false');
            offer();
            type('Hi @an');
            pause();

            expect(field.getAttribute('aria-expanded')).toBe('false');

            answer(1, ['@ana', '@anabel']);

            expect(field.getAttribute('aria-expanded')).toBe('true');

            type('Hi @an ');

            expect(field.getAttribute('aria-expanded')).toBe('false');
        });

        it('leaves a text box\'s expanded state alone, which its role doesn\'t take', () => {
            offer();
            type('Hi @an');
            pause();
            answer(1, ['@ana', '@anabel']);

            expect(field.hasAttribute('aria-expanded')).toBe(false);
        });

        it('closes a combobox as it is disposed', () => {
            field.setAttribute('role', 'combobox');
            const suggestions = offer();
            type('Hi @an');
            pause();
            answer(1, ['@ana', '@anabel']);
            press('ArrowDown');
            suggestions.dispose();

            expect(field.getAttribute('aria-expanded')).toBe('false');
            expect(field.hasAttribute('aria-controls')).toBe(false);
            expect(field.hasAttribute('aria-activedescendant')).toBe(false);
        });
    });

    describe('dispose', () => {
        it('closes the list and hears no more of the field', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const suggestions = offer({}, { report });
            type('@an');
            pause();
            suggestions.dispose();
            type('@ana');
            pause();

            expect(isShown()).toBe(false);
            expect(searches(report)).toHaveLength(1);
            expect(press('ArrowDown').defaultPrevented).toBe(false);
        });
    });

    describe('a report that fails', () => {
        it('is reported where it fails, under the registration', async () => {
            const failure = new Error('The circuit is gone.');
            const report = vi.fn().mockRejectedValue(failure);
            const errors = vi.spyOn(console, 'error').mockImplementation(() => {});
            const suggestions = offer({}, { report });
            type('@an');
            pause();
            await suggestions.reportsHandled();

            expect(errors).toHaveBeenCalledWith('Forma: the suggestions of owner o, registration 2.1 could not reach their owner.', failure);
        });

        it('closes the list of a search that never reached its owner until the reader types on', async () => {
            const report = vi.fn().mockRejectedValueOnce(new Error('The circuit is down.')).mockResolvedValue(undefined);
            vi.spyOn(console, 'error').mockImplementation(() => {});
            const suggestions = offer({}, { report });
            type('@an');
            pause();
            await suggestions.reportsHandled();

            expect(isShown()).toBe(false);
            expect(reportsBesideSearches(report)).toEqual([['EndSuggestionsAsync', 1]]);

            type('@ana');
            pause();

            expect(isShown()).toBe(true);
            expect(searches(report).at(-1)).toEqual({ session: 2, revision: 2, trigger: '@', text: 'ana', length: 4 });
        });

        it('keeps the list open for a later search of its session', async () => {
            const report = vi.fn().mockRejectedValueOnce(new Error('The circuit is down.')).mockResolvedValue(undefined);
            vi.spyOn(console, 'error').mockImplementation(() => {});
            const suggestions = offer({}, { report });
            type('@an');
            pause();
            type('@ana');
            pause();
            await suggestions.reportsHandled();

            expect(isShown()).toBe(true);
            expect(reportsBesideSearches(report)).toEqual([]);
        });
    });
});
