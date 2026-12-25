import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { Canvas } from '#composer/RichTextEditor/Canvas.js';
import { CaretText } from '#composer/RichTextEditor/CaretText.js';
import { cleanUp } from '#support/cleanup.js';

describe('CaretText', () => {
    /** @type {HTMLElement} */
    let element;
    /** @type {Canvas} */
    let canvas;
    /** @type {CaretText} */
    let caretText;
    /** The markup the canvas commits, as the editor reads it. */
    let readMarkup;

    // Lays the markup in the canvas, a `|` in its text standing for the caret.
    function layOut(markup) {
        element.innerHTML = markup.replace('|', '<span id="caret"></span>');
        const marker = element.querySelector('#caret');
        const range = document.createRange();
        range.setStartBefore(marker);
        range.collapse(true);
        const parent = marker.parentNode;
        marker.remove();
        parent.normalize();
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(rangeAtCaret(range, parent));
    }

    // A range collapsed where the removed marker stood, in the text it merged into where there is one.
    function rangeAtCaret(range, parent) {
        const { startContainer, startOffset } = range;

        if (startContainer.isConnected) {
            return range;
        }

        const caret = document.createRange();
        caret.setStart(parent, Math.min(startOffset, parent.childNodes.length));
        caret.collapse(true);

        return caret;
    }

    beforeEach(() => {
        document.body.innerHTML = '<div id="canvas" contenteditable="true"></div>';
        element = document.querySelector('#canvas');
        canvas = new Canvas(element);
        readMarkup = vi.fn(() => element.innerHTML);
        caretText = new CaretText(canvas, readMarkup);
    });

    afterEach(() => cleanUp(() => vi.restoreAllMocks()));

    describe('readAroundCaret', () => {
        it('reads the text before the caret across inline formatting, as `@a<b>na</b>` reads `@ana`', () => {
            layOut('<p>Hi @a<b>na|</b></p>');

            expect(caretText.readAroundCaret()).toMatchObject({ before: 'Hi @ana', after: '', caret: 7 });
        });

        it.each([
            ['a block\'s start', '<p>First</p><p>@an|</p>'],
            ['a line break', '<p>First<br>@an|</p>'],
            ['content that isn\'t text', '<p>First <img src="x">@an|</p>'],
            ['a block nested before the caret', '<li>First<ul><li>Second</li></ul>@an|</li>'],
        ])('ends the text before the caret at %s', (_, markup) => {
            layOut(markup);

            expect(caretText.readAroundCaret().before).toBe('@an');
        });

        it.each([
            ['the character after the caret, read across inline formatting', '<p>@an|<i>a</i> too</p>', 'a'],
            ['nothing at its block\'s end', '<p>@an|</p><p>Next</p>', ''],
            ['nothing before a line break', '<p>@an|<br>Next</p>', ''],
            ['nothing before content that isn\'t text', '<p>@an|<img src="x">Next</p>', ''],
        ])('reads %s', (_, markup, after) => {
            layOut(markup);

            expect(caretText.readAroundCaret().after).toBe(after);
        });

        it('leaves out the markers carrying a pending format', () => {
            layOut(`<p>Hi @an<b>${Canvas.PendingMarker}|</b></p>`);

            expect(caretText.readAroundCaret()).toMatchObject({ before: 'Hi @an', caret: 6 });
        });

        it('counts the caret in the canvas\'s text, and the length and revision in the markup it commits', () => {
            layOut('<p>One</p><p>Hi @an|</p>');

            expect(caretText.readAroundCaret()).toMatchObject({ caret: 9, length: '<p>One</p><p>Hi @an</p>'.length, revision: '<p>One</p><p>Hi @an</p>' });
        });

        it('serializes the markup only as its length or revision is asked for, and once', () => {
            layOut('<p>Hi @an|</p>');

            const around = caretText.readAroundCaret();
            const readsBeforeAsking = readMarkup.mock.calls.length;
            const asked = [around.length, around.revision, around.length];

            expect({ readsBeforeAsking, reads: readMarkup.mock.calls.length, asked }).toEqual({
                readsBeforeAsking: 0,
                reads: 1,
                asked: ['<p>Hi @an</p>'.length, '<p>Hi @an</p>', '<p>Hi @an</p>'.length],
            });
        });

        it('reads nothing where the canvas holds a selection', () => {
            layOut('<p>Hi @an|</p>');
            window.getSelection().getRangeAt(0).setStart(element.querySelector('p').firstChild, 0);

            expect(caretText.readAroundCaret()).toBeNull();
        });

        it('reads nothing where the caret stands outside the canvas', () => {
            document.body.insertAdjacentHTML('beforeend', '<p id="outside">Outside</p>');
            const range = document.createRange();
            range.setStart(document.querySelector('#outside').firstChild, 3);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(range);

            expect(caretText.readAroundCaret()).toBeNull();
        });
    });

    describe('write', () => {
        it('writes the text in place of the range, the caret after it', () => {
            layOut('<p>Hi @an| there</p>');

            caretText.write(3, 6, '@ana.levi');

            expect(element.innerHTML).toBe('<p>Hi @ana.levi there</p>');
            expect(canvas.offsetsOf(window.getSelection().getRangeAt(0))).toEqual({ start: 12, end: 12 });
        });

        it('writes in the formatting at the range\'s start, and takes away an inline element the range emptied', () => {
            layOut('<p>Hi @a<b>na|</b> there</p>');

            caretText.write(3, 7, '@ana');

            expect(element.innerHTML).toBe('<p>Hi @ana there</p>');
        });

        it.each([
            ['another block', '<p>Hello</p><p>@an|</p>', 5, '<p>Hello</p><p>@ana</p>'],
            ['a line break', '<p>Hello<br>@an|</p>', 5, '<p>Hello<br>@ana</p>'],
            ['a picture', '<p>Hello <img src="x.png">@an|</p>', 6, '<p>Hello <img src="x.png">@ana</p>'],
            ['another list item', '<ul><li>One</li><li>@an|</li></ul>', 3, '<ul><li>One</li><li>@ana</li></ul>'],
            ['another cell', '<table><tbody><tr><td>A</td><td>@an|</td></tr></tbody></table>', 1, '<table><tbody><tr><td>A</td><td>@ana</td></tr></tbody></table>'],
            ['plain text, in its formatting', '<p>Hi <b>@an|</b></p>', 3, '<p>Hi <b>@ana</b></p>'],
        ])('writes a range that follows %s over its own characters alone, the caret after it', (_, markup, start, expected) => {
            layOut(markup);

            caretText.write(start, start + 3, '@ana');

            const caret = window.getSelection().getRangeAt(0);
            expect({ html: element.innerHTML, caret: canvas.offsetsOf(caret), caretText: caret.startContainer.textContent }).toEqual({
                html: expected,
                caret: { start: start + 4, end: start + 4 },
                caretText: '@ana',
            });
        });

        it('keeps an empty element the range never reached', () => {
            layOut('<p><a name="top"></a>Hi @an|</p>');

            caretText.write(3, 6, '@ana');

            expect(element.innerHTML).toBe('<p><a name="top"></a>Hi @ana</p>');
        });
    });

    describe('measurePosition', () => {
        it.each([
            ['left-to-right', 'ltr', 40],
            ['right-to-left', 'rtl', 52],
        ])('measures a position at the reading-start edge of the character after it in %s text', (_, direction, x) => {
            layOut(`<p dir="${direction}" style="direction: ${direction}">Hi @an|</p>`);
            vi.spyOn(Range.prototype, 'getClientRects').mockReturnValue([new DOMRect(40, 60, 12, 20)]);

            const rect = caretText.measurePosition(3);

            expect({ x: rect.x, y: rect.y, width: rect.width, height: rect.height }).toEqual({ x, y: 60, width: 0, height: 20 });
        });

        it('measures a position that starts a block in that block, in its direction', () => {
            layOut('<p>One</p><p dir="rtl" style="direction: rtl">@an|</p>');
            vi.spyOn(Range.prototype, 'getClientRects').mockImplementation(function () {
                return [this.startContainer.textContent === '@an' ? new DOMRect(40, 60, 12, 20) : new DOMRect(400, 10, 12, 20)];
            });

            const rect = caretText.measurePosition(3);

            expect({ x: rect.x, y: rect.y }).toEqual({ x: 52, y: 60 });
        });
    });
});
