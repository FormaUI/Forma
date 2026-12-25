import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { Canvas } from '#composer/RichTextEditor/Canvas.js';
import { SelectionMemory } from '#composer/RichTextEditor/SelectionMemory.js';
import { TextLabels } from '#composer/RichTextEditor/TextLabels.js';
import { cleanUp } from '#support/cleanup.js';
import { stubAnimationFrames } from '#support/platform.js';

describe('TextLabels', () => {
    /** @type {HTMLElement} */
    let element;
    /** @type {Canvas} */
    let canvas;
    /** @type {TextLabels} */
    let textLabels;
    /** Each ask the canvas made, with the answer it waits on. */
    let asks;
    let ask;
    /** The animation frames the test flushes by hand. */
    let frames;

    // An answer the test gives an ask when it chooses.
    function deferred() {
        let resolve;
        const promise = new Promise(settle => { resolve = settle; });

        return { promise, resolve };
    }

    beforeEach(() => {
        document.body.innerHTML = '<div id="canvas" contenteditable="true"></div>';
        element = document.querySelector('#canvas');
        canvas = new Canvas(element);
        asks = [];
        ask = vi.fn((plugin, texts) => {
            const answer = deferred();
            asks.push({ plugin, texts, answer });

            return answer.promise;
        });
        textLabels = new TextLabels(canvas, new SelectionMemory(canvas), ask);
        frames = stubAnimationFrames();
    });

    afterEach(() => cleanUp(() => textLabels.dispose(), () => frames.restore(), () => vi.restoreAllMocks()));

    // Answers the ask at the index with the labels, each text mapped to its label, and lets the canvas draw them.
    async function answer(index, labels) {
        asks[index].answer.resolve(Object.entries(labels).map(([text, label]) => ({ text, label })));
        await textLabels.answerTaken(asks[index].answer.promise);
    }

    // Places a collapsed caret at an offset of the canvas's text.
    function placeCaret(offset) {
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(canvas.rangeAt(offset, offset));
    }

    const caretOffset = () => canvas.offsetsOf(canvas.currentRange()).start;
    const members = { plugin: 'members', pattern: '@[\\p{L}.]+' };

    describe('the pattern', () => {
        it('matches with the flags g and u, so it reads a letter of any script by its property', () => {
            element.innerHTML = '<p>Hi @ñandú and @zoë</p>';

            textLabels.configure([members]);

            expect(asks.map(({ plugin, texts }) => [plugin, texts])).toEqual([['members', ['@ñandú', '@zoë']]]);
        });

        it('answers the plugins whose pattern won\'t compile, and labels by the rest', () => {
            element.innerHTML = '<p>Hi @ana</p>';

            const failedPlugins = textLabels.configure([{ plugin: 'broken', pattern: '(@' }, members]);

            expect({ failedPlugins, asked: asks.map(({ plugin }) => plugin) }).toEqual({ failedPlugins: ['broken'], asked: ['members'] });
        });

        it('labels nothing for a zero-length match', () => {
            element.innerHTML = '<p>Hi @ana</p>';

            textLabels.configure([{ plugin: 'empty', pattern: '(?=@)' }]);

            expect(ask).not.toHaveBeenCalled();
        });

        it.each([
            ['inline formatting', '<p>@a<b>na</b></p>'],
            ['a line break', '<p>@an<br>a</p>'],
            ['a block\'s boundary', '<p>@an</p><p>a</p>'],
            ['content that isn\'t text', '<p>@an<img src="x.png">a</p>'],
        ])('leaves a match that would span %s as text', (_, markup) => {
            element.innerHTML = markup;

            textLabels.configure([{ plugin: 'exact', pattern: '@ana' }]);

            expect(ask).not.toHaveBeenCalled();
        });

        it('leaves a match overlapping an earlier plugin\'s to the earlier one, the plugins taken in registration order', () => {
            element.innerHTML = '<p>Hi @ana.levi and ana.levi</p>';

            textLabels.configure([{ plugin: 'handles', pattern: '@ana' }, { plugin: 'names', pattern: 'ana\\.levi' }]);

            expect(asks.map(({ plugin, texts }) => [plugin, texts])).toEqual([['handles', ['@ana']], ['names', ['ana.levi']]]);
        });
    });

    describe('drawing', () => {
        it('asks a plugin once for each text it matched, draws the label it gives, and commits the text the label stands for', async () => {
            element.innerHTML = '<p>Hi @ana and @ana</p>';

            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana Levi' });

            expect(asks.map(({ texts }) => texts)).toEqual([['@ana']]);
            expect(element.innerHTML).toBe('<p>Hi '
                + '<span class="forma-text-label" contenteditable="false" data-forma-text="@ana" data-forma-text-plugin="members">Ana Levi</span>'
                + ' and '
                + '<span class="forma-text-label" contenteditable="false" data-forma-text="@ana" data-forma-text-plugin="members">Ana Levi</span>'
                + '</p>');
            expect(TextLabels.markupOf(element)).toBe('<p>Hi @ana and @ana</p>');
        });

        it('writes a label as the inline\'s text, never as markup', async () => {
            element.innerHTML = '<p>@ana</p>';

            textLabels.configure([members]);
            await answer(0, { '@ana': '<b>Ana</b>' });

            expect(element.querySelector('.forma-text-label').textContent).toBe('<b>Ana</b>');
            expect(element.querySelector('b')).toBeNull();
        });

        it('shows a text the plugin gives no label for as the text itself, and asks for it no more', async () => {
            element.innerHTML = '<p>@ana</p>';
            textLabels.configure([members]);
            await answer(0, {});

            element.querySelector('p').append(' @ana');
            textLabels.matchTouched();

            expect({ markup: element.innerHTML, asks: asks.length }).toEqual({ markup: '<p>@ana @ana</p>', asks: 1 });
        });

        it('matches only the blocks an edit touched, asking only for what it doesn\'t hold', async () => {
            element.innerHTML = '<p>@ana</p><p>Hi</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana Levi' });

            element.querySelectorAll('p')[1].firstChild.appendData(' @bo and @ana');
            textLabels.matchTouched();

            expect(asks.map(({ texts }) => texts)).toEqual([['@ana'], ['@bo']]);
            expect(element.querySelectorAll('.forma-text-label')).toHaveLength(2);
        });

        it('draws a label over the text an edit wrote and keeps the caret after it', async () => {
            element.innerHTML = '<p>Hi</p>';
            textLabels.configure([members]);
            element.querySelector('p').firstChild.appendData(' @ana there');
            placeCaret(9);

            textLabels.matchTouched();
            await answer(0, { '@ana': 'Ana Levi' });

            expect({ labels: element.querySelectorAll('.forma-text-label').length, caret: caretOffset() }).toEqual({ labels: 1, caret: 9 });
        });

        it('leaves a labeled text whose text an edit made no match for as its text, and draws a run it rejoins as one', async () => {
            element.innerHTML = '<p>@ana</p>';
            textLabels.configure([{ plugin: 'members', pattern: '@ana(?![\\p{L}])' }]);
            await answer(0, { '@ana': 'Ana Levi' });

            element.querySelector('p').append('x');
            textLabels.matchTouched();

            expect(element.innerHTML).toBe('<p>@anax</p>');
            expect(element.querySelector('p').childNodes).toHaveLength(1);
        });

        it('leaves a run holding a pending-format marker as it stands', () => {
            element.innerHTML = '<p>Hi</p>';
            textLabels.configure([members]);
            element.querySelector('p').firstChild.appendData(` @ana${Canvas.PendingMarker}`);

            textLabels.matchTouched();

            expect(ask).toHaveBeenCalledTimes(0);
        });

        it('matches in a read-only canvas, and never inside content that can\'t be edited', () => {
            element.setAttribute('contenteditable', 'false');
            element.innerHTML = '<p>@ana</p><div contenteditable="false">@bo</div>';

            textLabels.configure([members]);

            expect(asks.map(({ texts }) => texts)).toEqual([['@ana']]);
        });

        it('draws the labels of a document it loads from those it holds, asking for none again', async () => {
            element.innerHTML = '<p>@ana</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana Levi' });

            element.innerHTML = '<p>Back to @ana</p>';
            textLabels.matchAll();

            expect({ labels: element.querySelectorAll('.forma-text-label').length, asks: asks.length }).toEqual({ labels: 1, asks: 1 });
        });
    });

    describe('refreshing', () => {
        it('asks again for every text the plugin matched and draws the labels it answers, the text and the caret as they were', async () => {
            element.innerHTML = '<p>@ana and @bo here</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana', '@bo': 'Bo' });
            placeCaret(15);

            textLabels.refresh('members');
            await answer(1, { '@ana': 'Ana Levi', '@bo': 'Bo' });

            expect(asks[1].texts).toEqual(['@ana', '@bo']);
            expect([...element.querySelectorAll('.forma-text-label')].map(label => label.textContent)).toEqual(['Ana Levi', 'Bo']);
            expect({ markup: TextLabels.markupOf(element), caret: caretOffset() }).toEqual({ markup: '<p>@ana and @bo here</p>', caret: 15 });
        });

        it('leaves an earlier refresh\'s answer unused', async () => {
            element.innerHTML = '<p>@ana</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana' });

            textLabels.refresh('members');
            textLabels.refresh('members');
            await answer(2, { '@ana': 'Ana Levi' });
            await answer(1, { '@ana': 'Ana Old' });

            expect(element.querySelector('.forma-text-label').textContent).toBe('Ana Levi');
        });

        it('leaves unused an answer to an ask made before a refresh', async () => {
            element.innerHTML = '<p>@ana</p>';
            textLabels.configure([members]);

            textLabels.refresh('members');
            await answer(1, { '@ana': 'Ana Levi' });
            await answer(0, { '@ana': 'Ana Old' });
            textLabels.matchAll();

            expect(element.querySelector('.forma-text-label').textContent).toBe('Ana Levi');
        });
    });

    describe('texts written', () => {
        it('answers, for each plugin, the stretches of texts it matches whose labels it doesn\'t hold', async () => {
            element.innerHTML = '<p>@ana</p>';
            textLabels.configure([{ plugin: 'handles', pattern: '@ana' }, members]);
            await answer(0, { '@ana': 'Ana' });

            expect(textLabels.matchTexts(['@ana and @bo', '@cy'])).toEqual([{ plugin: 'members', texts: ['@bo', '@cy'] }]);
        });

        it('draws a text written after its labels are held without asking for them', () => {
            element.innerHTML = '<p>Hi</p>';
            textLabels.configure([members]);

            textLabels.hold('members', ['@ana'], [{ text: '@ana', label: 'Ana Levi' }]);
            element.querySelector('p').firstChild.appendData(' @ana');
            textLabels.matchTouched();

            expect({ label: element.querySelector('.forma-text-label')?.textContent, asks: asks.length }).toEqual({ label: 'Ana Levi', asks: 0 });
        });
    });

    describe('the selection', () => {
        it('shows the labeled text a selection covers as its text until the page paints, so a copy carries the text', async () => {
            element.innerHTML = '<p>Hi @ana there</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana Levi' });
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(canvas.rangeAt(0, 8));


            textLabels.revealSelected();
            const revealed = { text: canvas.currentRange().toString(), labels: element.querySelectorAll('.forma-text-label').length };
            frames.flush();

            expect(revealed).toEqual({ text: 'Hi @ana ', labels: 0 });
            expect(element.querySelectorAll('.forma-text-label')).toHaveLength(1);
            expect(canvas.offsetsOf(canvas.currentRange())).toEqual({ start: 0, end: 8 });
        });

        it('moves an end of the selection inside a labeled text out of it, the labeled text taken whole', async () => {
            element.innerHTML = '<p>Hi @ana there</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana Levi' });
            const label = element.querySelector('.forma-text-label');
            const range = document.createRange();
            range.setStart(label.firstChild, 2);
            range.setEnd(element.querySelector('p').lastChild, 3);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(range);

            textLabels.keepSelectionWhole();

            expect(Canvas.textOf(canvas.currentRange())).toBe('@ana th');
        });

        it('steps a caret inside a labeled text after it', async () => {
            element.innerHTML = '<p>Hi @ana there</p>';
            textLabels.configure([members]);
            await answer(0, { '@ana': 'Ana Levi' });
            const caret = document.createRange();
            caret.setStart(element.querySelector('.forma-text-label').firstChild, 3);
            caret.collapse(true);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(caret);

            textLabels.keepSelectionWhole();

            expect(caretOffset()).toBe(7);
        });
    });
});
