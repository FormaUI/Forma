import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { TextEdits } from '#browser/text/TextEdits.js';
import { TextSources } from '#browser/text/TextSources.js';
import { UnheardChanges } from '#browser/text/UnheardChanges.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';

const edits = [];

function follow(options = {}, owner = {}, field = document.querySelector('#field')) {
    // A field shows its owner's text as its render leaves it, unless the reader typed into it first.
    if (!field.value) {
        field.value = options.text ?? '';
    }

    const textEdits = new TextEdits(field, { sendsOnInput: true, text: '', revision: 0, ...options }, {
        name: 'owner o, registration 1.1',
        report: vi.fn().mockResolvedValue(undefined),
        predecessor: null,
        ...owner,
    });
    edits.push(textEdits);

    return textEdits;
}

// A reader types into the field holding the focus.
function type(value, field = document.querySelector('#field')) {
    field.focus();
    field.value = value;
    field.dispatchEvent(new Event('input', { bubbles: true }));
}

function commit(field = document.querySelector('#field')) {
    field.dispatchEvent(new Event('change', { bubbles: true }));
}

// The edits a report carried, each as the owner reads it.
function sent(report) {
    return report.mock.calls.map(([method, revision, ...rest]) => method === 'EditAsync'
        ? { revision, start: rest[0], removed: rest[1], inserted: rest[2].value, isCommit: rest[3] }
        : { replaces: revision, text: rest[0].value });
}

// The selection each edit a report carried holds, in the order sent.
function sentSelections(report) {
    return report.mock.calls.filter(([method]) => method === 'EditAsync').map(([, , , , , , selection]) => selection);
}

// The selection each edit a report carried held as its first input began, in the order sent.
function sentPreviousSelections(report) {
    return report.mock.calls.filter(([method]) => method === 'EditAsync').map(([, , , , , , , previousSelection]) => previousSelection);
}

// A reader begins an input at the selection the field holds, then changes its text.
function typeAt(value, start, field = document.querySelector('#field')) {
    field.focus();
    field.setSelectionRange(start, start);
    field.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
    field.value = value;
    field.setSelectionRange(start + 1, start + 1);
    field.dispatchEvent(new Event('input', { bubbles: true }));
}

// Two characters past the Basic Multilingual Plane that share their low surrogate.
const grinning = String.fromCharCode(0xD83D, 0xDE00);
const sharingItsLow = String.fromCharCode(0xD83E, 0xDE00);
const grinningWithOpenMouth = String.fromCharCode(0xD83D, 0xDE03);

beforeEach(() => {
    document.body.innerHTML = '<textarea id="field"></textarea><input id="other"><bdi id="count">0</bdi>';
});

afterEach(() => cleanUp(
    () => disposeEach(edits.splice(0).reverse()),
    () => UnheardChanges.uninstall(),
    () => vi.restoreAllMocks(),
));

describe('TextEdits', () => {
    describe('diff', () => {
        it('takes what two texts share at either end out of the edit', () => {
            expect(TextEdits.diff('Hello world', 'Hello brave world')).toEqual({ startIndex: 6, removedLength: 0, insertedText: 'brave ' });
        });

        it('replaces a run with what took its place', () => {
            expect(TextEdits.diff('Ada Byron', 'Ada Lovelace')).toEqual({ startIndex: 4, removedLength: 5, insertedText: 'Lovelace' });
        });

        it('takes a whole text from nothing', () => {
            expect(TextEdits.diff('', 'Notes')).toEqual({ startIndex: 0, removedLength: 0, insertedText: 'Notes' });
        });

        it('never parts a surrogate pair at the edit\'s start', () => {
            expect(TextEdits.diff(`a${grinning}`, `a${grinningWithOpenMouth}`)).toEqual({ startIndex: 1, removedLength: 2, insertedText: grinningWithOpenMouth });
        });

        it('never parts a surrogate pair at the edit\'s end', () => {
            expect(TextEdits.diff(`x${grinning}y`, `x${sharingItsLow}y`)).toEqual({ startIndex: 1, removedLength: 2, insertedText: sharingItsLow });
        });

        it('makes no edit of a text that stayed', () => {
            expect(TextEdits.diff('Same', 'Same')).toEqual({ startIndex: 4, removedLength: 0, insertedText: '' });
        });
    });

    describe('typing', () => {
        it('sends each edit as it is typed, revision by revision', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({}, { report });

            type('A');
            type('Ad');
            type('Ada');

            expect(sent(report)).toEqual([
                { revision: 1, start: 0, removed: 0, inserted: 'A', isCommit: false },
                { revision: 2, start: 1, removed: 0, inserted: 'd', isCommit: false },
                { revision: 3, start: 2, removed: 0, inserted: 'a', isCommit: false },
            ]);
        });

        it('sends the edits since its last commit as it commits, where it doesn\'t send each as it is typed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: 'Ada' }, { report });

            type('Ada L');
            type('Ada Lovelace');
            commit();

            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' Lovelace', isCommit: true }]);
        });

        it('sends the selection the field holds after each edit', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({}, { report });
            const field = document.querySelector('#field');

            type('Ada');
            field.value = 'Axda';
            field.setSelectionRange(2, 2);
            field.dispatchEvent(new Event('input', { bubbles: true }));

            expect(sentSelections(report)).toEqual([{ start: 3, end: 3 }, { start: 2, end: 2 }]);
        });

        it('sends with each edit the selection the field held as its input began', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ text: 'Ada' }, { report });

            typeAt('Adxa', 2);
            typeAt('yAdxa', 0);

            expect(sentPreviousSelections(report)).toEqual([{ start: 2, end: 2 }, { start: 0, end: 0 }]);
        });

        it('sends with the edits it commits the selection the field held as the first input since its last commit began', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: 'Ada' }, { report });

            typeAt('Adxa', 2);
            typeAt('Adxya', 3);
            commit();
            typeAt('zAdxya', 0);
            commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 2, end: 2 }, { start: 0, end: 0 }]);
        });

        it('sends no previous selection with an edit no input began', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: 'Ada' }, { report });
            const field = document.querySelector('#field');

            typeAt('Adxa', 2);
            commit();
            field.value = 'Ada';
            commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 2, end: 2 }, null]);
        });

        it('begins the next edit anew after an input that left the text as it was', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ text: 'Ada' }, { report });
            const field = document.querySelector('#field');

            field.focus();
            field.setSelectionRange(0, 1);
            field.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            field.dispatchEvent(new Event('input', { bubbles: true }));
            typeAt('Ada!', 3);

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('begins an edit where the input that arrived began, rather than where one announced and never made began', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: 'Ada' }, { report });
            const field = document.querySelector('#field');

            field.focus();
            field.setSelectionRange(0, 0);
            field.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            typeAt('Ada!', 3);
            commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('begins an edit it sends on commit at the first input that changed its text, rather than at one that changed nothing', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: 'Ada' }, { report });
            const field = document.querySelector('#field');

            field.focus();
            field.setSelectionRange(0, 1);
            field.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            field.dispatchEvent(new Event('input', { bubbles: true }));
            typeAt('Ada!', 3);
            commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('begins the typing after a paste that changed nothing where the typing began', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ text: 'Ada' }, { report });
            const field = document.querySelector('#field');

            field.focus();
            field.setSelectionRange(0, 0);
            field.dispatchEvent(new Event('paste', { bubbles: true, cancelable: true }));
            typeAt('Ada!', 3);

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('sends no selection from a field whose type has none', () => {
            document.body.insertAdjacentHTML('beforeend', '<input id="number" type="number">');
            const field = document.querySelector('#number');
            const report = vi.fn().mockResolvedValue(undefined);
            follow({}, { report }, field);

            type('42', field);

            expect(sentSelections(report)).toEqual([null]);
        });

        it('sends a commit that changed nothing as an empty edit', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ text: 'Ada' }, { report });

            commit();

            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: '', isCommit: true }]);
        });

        it('goes on from the revision its owner\'s text stands at', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ text: 'Ada', revision: 7 }, { report });

            type('Ada!');

            expect(sent(report)).toEqual([{ revision: 8, start: 3, removed: 0, inserted: '!', isCommit: false }]);
        });

        it('sends nothing once disposed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            follow({}, { report }).dispose();

            type('After');

            expect(report).not.toHaveBeenCalled();
        });

        it('reports an edit that could not be delivered, naming its registration', async () => {
            const error = vi.spyOn(console, 'error').mockImplementation(() => {});
            const textEdits = follow({}, { report: vi.fn().mockRejectedValue(new Error('The circuit is down.')) });

            type('Lost');
            await textEdits.deliveryCompletion;

            expect(error).toHaveBeenCalledExactlyOnceWith(expect.stringContaining('owner o, registration 1.1'), expect.any(Error));
        });
    });

    describe('attaching', () => {
        it('sends what the reader typed before it attached, keeping it in the field', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const field = document.querySelector('#field');
            field.value = 'Ada L';
            field.focus();

            follow({ text: 'Ada' }, { report });

            expect(field.value).toBe('Ada L');
            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' L', isCommit: false }]);
        });

        it('sends nothing for a field holding its owner\'s text with each line break as one line feed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const field = document.querySelector('#field');
            field.value = 'Ada\nLovelace\n';

            follow({ text: 'Ada\r\nLovelace\r' }, { report });

            expect(report).not.toHaveBeenCalled();
        });

        it('leaves what the reader typed before it attached to the commit, where it doesn\'t send each edit as it is typed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            document.querySelector('#field').value = 'Ada L';
            document.querySelector('#field').focus();

            follow({ sendsOnInput: false, text: 'Ada' }, { report });
            commit();

            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' L', isCommit: true }]);
        });

        it('goes on from where its predecessor left the same element, sending what was typed between them', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = follow({ text: 'Ada', revision: 4 });
            type('Ada L');
            predecessor.dispose();
            type('Ada Lo');

            follow({ text: 'Ada', revision: 4 }, { report, predecessor });

            expect(sent(report)).toEqual([{ revision: 6, start: 5, removed: 0, inserted: 'o', isCommit: false }]);
        });

        it('commits what the reader typed before it attached where the field made a change no edits heard, as an Enter does', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            UnheardChanges.install();
            type('Ada L');
            commit();

            follow({ text: 'Ada' }, { report });

            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' L', isCommit: true }]);
        });

        it('commits what the reader typed before it attached where the reader has left the field', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            document.querySelector('#field').value = 'Ada L';
            document.querySelector('#other').focus();

            follow({ sendsOnInput: false, text: 'Ada' }, { report });

            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' L', isCommit: true }]);
        });

        it('gives an element drawn in its predecessor\'s place the text the reader left there, committing it since the focus went with the old', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const predecessor = follow({ sendsOnInput: false, text: 'Ada' });
            type('Ada Lovelace');
            const replacement = document.querySelector('#other');
            replacement.focus();
            replacement.blur();

            follow({ sendsOnInput: false, text: 'Ada' }, { report, predecessor }, replacement);

            expect(replacement.value).toBe('Ada Lovelace');
            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' Lovelace', isCommit: true }]);
        });
    });

    describe('counting', () => {
        it('keeps the count of the field\'s characters as the reader types', () => {
            follow({ count: { output: 'count', maxLength: 280 } });

            type('Hello');

            expect(document.querySelector('#count').textContent).toBe('5 / 280');
        });

        it('counts a text of its owner\'s own as it writes it', () => {
            const textEdits = follow({ count: { output: 'count', maxLength: null } });
            type('Hello');

            textEdits.write('', 1);

            expect(document.querySelector('#count').textContent).toBe('0');
        });

        it('stops counting once disposed', () => {
            follow({ count: { output: 'count', maxLength: null } }).dispose();

            type('After');

            expect(document.querySelector('#count').textContent).toBe('0');
        });
    });

    describe('commands', () => {
        it('writes a text of its owner\'s own, answering the revision it then stands at', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ text: 'Ada', revision: 2 }, { report });

            const revision = textEdits.write('ADA', 1);
            type('ADA!');

            expect(revision).toBe(3);
            expect(document.querySelector('#field').value).toBe('ADA!');
            expect(sent(report)).toEqual([{ revision: 4, start: 3, removed: 0, inserted: '!', isCommit: false }]);
        });

        it('answers a write made again under its number with the revision it took it at, keeping what the reader typed since', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ text: 'Ada', revision: 2 }, { report });
            const revision = textEdits.write('ADA', 1);
            type('ADA!');

            const revisionAgain = textEdits.write('ADA', 1);

            expect(revisionAgain).toBe(revision);
            expect(document.querySelector('#field').value).toBe('ADA!');
        });

        it('answers a write its predecessor took with the revision the predecessor took it at', () => {
            const predecessor = follow({ text: 'Ada', revision: 2 });
            const revision = predecessor.write('ADA', 1);
            type('ADA!');
            predecessor.dispose();
            const textEdits = follow({ text: 'Ada', revision: 2 }, { predecessor });

            const revisionAgain = textEdits.write('ADA', 1);

            expect(revisionAgain).toBe(revision);
            expect(document.querySelector('#field').value).toBe('ADA!');
        });
        it('writes a write of another number over what the reader typed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ text: 'Ada', revision: 2 }, { report });
            textEdits.write('ADA', 1);
            type('ADA!');

            const revision = textEdits.write('Grace', 2);

            expect(revision).toBe(5);
            expect(document.querySelector('#field').value).toBe('Grace');
        });
        it('sends its whole text where its owner\'s stands at another revision', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({}, { report });
            type('Ada');

            const isSent = textEdits.resend(0);

            expect(isSent).toBe(true);
            expect(sent(report).at(-1)).toEqual({ replaces: 1, text: 'Ada' });
        });

        it('sends nothing where its owner\'s text stands at its own revision', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({}, { report });
            type('Ada');

            expect(textEdits.resend(1)).toBe(false);
            expect(report).toHaveBeenCalledOnce();
        });

        it('waits no longer for an edit lost on its way once its owner says it holds the field\'s revision', async () => {
            // An edit sent while the connection is down never answers.
            const report = vi.fn().mockReturnValue(new Promise(() => { }));
            const textEdits = follow({}, { report });
            type('Ada');
            const completion = textEdits.deliveryCompletion;

            const isSent = textEdits.resend(1);

            await completion;
            expect(isSent).toBe(false);
            expect(textEdits.isDelivering).toBe(false);
        });

        it('waits for its whole text alone once that takes the place of an edit lost on its way', async () => {
            let deliverWholeText;
            const report = vi.fn()
                .mockReturnValueOnce(new Promise(() => { }))
                .mockReturnValueOnce(new Promise(resolve => { deliverWholeText = resolve; }));
            const textEdits = follow({}, { report });
            type('Ada');
            const lostCompletion = textEdits.deliveryCompletion;

            textEdits.resend(0);

            await lostCompletion;
            expect(textEdits.isDelivering).toBe(true);
            deliverWholeText();
            await textEdits.deliveryCompletion;
            expect(textEdits.isDelivering).toBe(false);
        });

        it('commits what the field holds as its owner flushes it, answering the revision it then stands at', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ sendsOnInput: false, text: 'Ada' }, { report });
            document.querySelector('#field').value = 'Ada L';

            const revision = textEdits.flush();

            expect(revision).toBe(1);
            expect(sent(report)).toEqual([{ revision: 1, start: 3, removed: 0, inserted: ' L', isCommit: true }]);
        });

        it('commits the edits it sent as they were typed as its owner flushes it', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ text: 'Ada' }, { report });
            type('Ada L');

            textEdits.flush();

            expect(sent(report).at(-1)).toEqual({ revision: 2, start: 5, removed: 0, inserted: '', isCommit: true });
        });

        it('sends nothing as its owner flushes it with every edit committed', () => {
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ text: 'Ada' }, { report });

            expect(textEdits.flush()).toBe(0);
            expect(report).not.toHaveBeenCalled();
        });

        it('offers its owner writing, resending and flushing alone', () => {
            expect([...TextEdits.commands]).toEqual(['write', 'resend', 'flush']);
        });
    });

    describe('a source its script provides', () => {
        /** A canvas whose script owns its text, committing at its own pace. */
        const provideCanvas = () => {
            document.body.insertAdjacentHTML('beforeend', '<div id="canvas" contenteditable="true"></div>');
            const canvas = document.querySelector('#canvas');
            const source = {
                html: '',
                commit: null,
                commitsUnchanged: false,
                read() {
                    return this.html;
                },
                write(text) {
                    this.html = text;
                },
                caret: null,
                selection() {
                    return this.caret;
                },
                holdsFocus: () => false,
                listen(onInput, onCommit, signal) {
                    this.commit = onCommit;
                    signal.addEventListener('abort', () => { this.commit = null; });
                },
            };
            const handle = TextSources.provide(canvas, source);
            edits.push(handle);

            return { canvas, source, handle };
        };

        it('sends what its source commits, as edits of the text it read last', () => {
            const { canvas, source } = provideCanvas();
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false }, { report }, canvas);

            source.html = '<p>Ada</p>';
            source.commit();
            source.html = '<p>Ada Lovelace</p>';
            source.commit();

            expect(sent(report)).toEqual([
                { revision: 1, start: 0, removed: 0, inserted: '<p>Ada</p>', isCommit: true },
                { revision: 2, start: 6, removed: 0, inserted: ' Lovelace', isCommit: true },
            ]);
        });

        it('sends the selection its source holds with each commit, and none where it holds none', () => {
            const { canvas, source } = provideCanvas();
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false }, { report }, canvas);

            source.html = '<p>Ada</p>';
            source.caret = { start: 3, end: 3 };
            source.commit();
            source.html = '<p>Ada Lovelace</p>';
            source.caret = null;
            source.commit();

            expect(sentSelections(report)).toEqual([{ start: 3, end: 3 }, null]);
        });

        it('sends with each commit the selection its source held as the first input since its last commit began', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 3, end: 3 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.html = '<p>Ada!</p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.caret = { start: 4, end: 4 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.html = '<p>Ada!?</p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.caret = { start: 5, end: 5 };
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('begins an edit at the first input that changed its text, rather than at one that changed nothing', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 1 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.caret = { start: 3, end: 3 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.html = '<p>Ada!</p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('sends no start for a commit once the input announced before it was taken by an input that changed nothing', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Hello world</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Hello world</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.caret = { start: 6, end: 11 };
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.html = '<p>Hello <b>world</b></p>';
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([null]);
        });

        it('forgets where an input began once its owner writes its text', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            const textEdits = follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 3, end: 3 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            textEdits.write('<p>Alan</p>', 1);
            source.html = '<p>Alan!</p>';
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([null]);
        });

        it('forgets where an input began once a commit leaves its text as it was sent', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 3, end: 3 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.html = '<p>Ada!</p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.html = '<p>Ada</p>';
            source.commit();
            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.html = '<p>!Ada</p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.caret = { start: 1, end: 1 };
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 0, end: 0 }]);
        });

        it.each(['paste', 'drop'])('sends with a commit the selection its source held as a %s its script makes in its place began', eventType => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);
            canvas.addEventListener(eventType, () => {
                source.html = '<p>Alan Ada</p>';
                source.caret = { start: 6, end: 6 };
                source.commit();
            });

            source.caret = { start: 1, end: 1 };
            canvas.dispatchEvent(new Event(eventType, { bubbles: true, cancelable: true }));

            expect(sentPreviousSelections(report)).toEqual([{ start: 1, end: 1 }]);
        });

        it('begins the typing after a paste its script made nothing of where the typing began', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new Event('paste', { bubbles: true, cancelable: true }));
            source.caret = { start: 3, end: 3 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true }));
            source.html = '<p>Ada!</p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('sends no start for a commit its script makes after a paste it made nothing of', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new Event('paste', { bubbles: true, cancelable: true }));
            source.html = '<p><b>Ada</b></p>';
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([null]);
        });

        it('sends no start for a commit after an input nothing announced, once the beforeinput before it was cancelled', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Hello world</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Hello world</p>' }, { report }, canvas);
            const announcement = new InputEvent('beforeinput', { bubbles: true, cancelable: true });

            source.caret = { start: 0, end: 0 };
            canvas.addEventListener('beforeinput', event => event.preventDefault(), { once: true });
            canvas.dispatchEvent(announcement);
            source.caret = { start: 6, end: 11 };
            source.html = '<p>Hello <b>world</b></p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.commit();

            expect(announcement.defaultPrevented).toBe(true);
            expect(sentPreviousSelections(report)).toEqual([null]);
        });

        it('sends no start for a commit after an input nothing announced, once the beforeinput before it led to no input', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Hello world</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Hello world</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'deleteContentBackward' }));
            source.caret = { start: 6, end: 11 };
            source.html = '<p>Hello <b>world</b></p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([null]);
        });

        it('sends with a commit the selection its source held as the beforeinput of its input\'s own type began', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Ada</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Ada</p>' }, { report }, canvas);

            source.caret = { start: 3, end: 3 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertText', data: '!' }));
            source.html = '<p>Ada!</p>';
            canvas.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: '!' }));
            source.caret = { start: 4, end: 4 };
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 3, end: 3 }]);
        });

        it('sends with a commit the selection a drag within the field began at, where both its inputs are announced before either arrives', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>alpha beta</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>alpha beta</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 5 };
            canvas.dispatchEvent(new Event('drop', { bubbles: true, cancelable: true }));
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'deleteByDrag' }));
            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new InputEvent('beforeinput', { bubbles: true, cancelable: true, inputType: 'insertFromDrop' }));
            source.html = '<p> beta</p>';
            canvas.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'deleteByDrag' }));
            source.html = '<p> betaalpha</p>';
            canvas.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromDrop' }));
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([{ start: 0, end: 5 }]);
        });

        it('sends no start for a commit after an input nothing announced, once a paste before it made nothing', () => {
            const { canvas, source } = provideCanvas();
            source.html = '<p>Hello world</p>';
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false, text: '<p>Hello world</p>' }, { report }, canvas);

            source.caret = { start: 0, end: 0 };
            canvas.dispatchEvent(new Event('paste', { bubbles: true, cancelable: true }));
            source.caret = { start: 6, end: 11 };
            source.html = '<p>Hello <b>world</b></p>';
            canvas.dispatchEvent(new Event('input', { bubbles: true }));
            source.commit();

            expect(sentPreviousSelections(report)).toEqual([null]);
        });

        it('sends no selection from a source that has none', () => {
            const { canvas, source } = provideCanvas();
            delete source.selection;
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false }, { report }, canvas);

            source.html = '<p>Ada</p>';
            source.commit();

            expect(sentSelections(report)).toEqual([null]);
        });

        it('sends nothing for a commit that left its source as it was sent', () => {
            const { canvas, source } = provideCanvas();
            const report = vi.fn().mockResolvedValue(undefined);
            follow({ sendsOnInput: false }, { report }, canvas);

            source.html = '<p>Ada</p>';
            source.commit();
            source.commit();

            expect(report).toHaveBeenCalledOnce();
        });

        it('writes a text of the owner through its source', () => {
            const { canvas, source } = provideCanvas();
            const textEdits = follow({ sendsOnInput: false }, {}, canvas);

            textEdits.write('<p>Notes</p>', 1);

            expect(source.html).toBe('<p>Notes</p>');
        });

        it('hears nothing from its source once disposed', () => {
            const { canvas, source } = provideCanvas();
            follow({ sendsOnInput: false }, {}, canvas).dispose();

            expect(source.commit).toBeNull();
        });

        it('reads the value of a field once the source provided for the element is disposed', () => {
            const { handle } = provideCanvas();
            const field = document.querySelector('#field');
            const report = vi.fn().mockResolvedValue(undefined);
            handle.dispose();
            follow({}, { report }, field);

            type('Ada', field);

            expect(sent(report)).toEqual([{ revision: 1, start: 0, removed: 0, inserted: 'Ada', isCommit: false }]);
        });
    });
});
