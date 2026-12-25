import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { CaretGeometry } from '#browser/text/CaretGeometry.js';
import { cleanUp } from '#support/cleanup.js';
import { sizeScroller } from '#support/platform.js';

/** What the mirror held as the character at the position was measured, the box the test DOM drew that character in, and the mirror's. */
let measured;
let characterBox;
let mirrorFrame;

// A field laid out at a place of its own: its border box, the padding box inside its one-pixel border, and its scroll.
function layOut(field, { scrollLeft = 0, scrollTop = 0 } = {}) {
    field.getBoundingClientRect = () => new DOMRect(100, 50, 302, 82);
    sizeScroller(field, { clientLeft: 1, clientTop: 1, clientWidth: 300, clientHeight: 80, scrollLeft, scrollTop });
}

beforeEach(() => {
    document.body.innerHTML = '<textarea id="field" style="font-family: Georgia; font-size: 20px; line-height: 24px; letter-spacing: 1px; padding: 4px 6px; white-space: pre-wrap"></textarea>'
        + '<input id="line" style="font-size: 16px; border: 1px solid; padding: 2px 8px">';
    characterBox = { left: 140, right: 152, top: 60, bottom: 84 };
    mirrorFrame = { left: 101, top: 51 };
    measured = null;

    // The test DOM lays nothing out, so the character's box is the one the test gives, taken with what its mirror held.
    vi.spyOn(Element.prototype, 'getClientRects').mockImplementation(function () {
        const line = this.parentElement;
        measured = { character: this.textContent, line, mirror: line.parentElement, before: line.firstChild.textContent, after: this.nextSibling?.textContent ?? '' };
        const { left, right, top, bottom } = characterBox;

        return [new DOMRect(left, top, right - left, bottom - top)];
    });

    // The mirror stands where the page lays it, over the field's padding box unless a test moves it.
    vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(() => new DOMRect(mirrorFrame.left, mirrorFrame.top, 300, 80));
});

afterEach(() => cleanUp(() => vi.restoreAllMocks()));

describe('CaretGeometry', () => {
    describe('measure', () => {
        it('holds the field\'s text up to the position in its mirror, with the character at the position in an element of its own', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field);

            new CaretGeometry(field).measure(3);

            expect(measured.before).toBe('Hi ');
            expect(measured.character).toBe('@');
        });

        it('holds the text after the character too, so the character\'s word breaks and its direction resolves as the field\'s do', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @anabel';
            layOut(field);

            new CaretGeometry(field).measure(3);

            expect(measured.after).toBe('anabel');
        });

        it('lays its mirror over the field\'s content box, in the field\'s own type and wrapping', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field);

            new CaretGeometry(field).measure(3);
            const { style } = measured.mirror;

            expect({ left: style.left, top: style.top, width: style.width, boxSizing: style.boxSizing, position: style.position }).toEqual({
                left: '101px', top: '51px', width: '288px', boxSizing: 'content-box', position: 'fixed',
            });
            expect({ fontFamily: style.fontFamily, fontSize: style.fontSize, lineHeight: style.lineHeight, letterSpacing: style.letterSpacing }).toEqual({
                fontFamily: 'Georgia', fontSize: '20px', lineHeight: '24px', letterSpacing: '1px',
            });
            expect({ paddingLeft: style.paddingLeft, paddingTop: style.paddingTop, whiteSpace: style.whiteSpace, visibility: style.visibility }).toEqual({
                paddingLeft: '6px', paddingTop: '4px', whiteSpace: 'pre-wrap', visibility: 'hidden',
            });
        });

        it('lays a single-line field\'s text on one line in the middle of its content box', () => {
            const field = document.querySelector('#line');
            field.value = 'Hi @ana';
            layOut(field);

            new CaretGeometry(field).measure(3);

            expect(measured.line.style.whiteSpace).toBe('pre');
            expect({ display: measured.mirror.style.display, alignItems: measured.mirror.style.alignItems, height: measured.mirror.style.height })
                .toEqual({ display: 'flex', alignItems: 'center', height: '76px' });
        });

        it('lays a single-line field\'s mirror over its padding box, whatever client box its engine reports', () => {
            const field = document.querySelector('#line');
            field.value = 'Hi @ana';
            layOut(field);
            // Chromium reports a text box's client box without its padding.
            sizeScroller(field, { clientLeft: 9, clientWidth: 284 });

            const rect = new CaretGeometry(field).measure(3);

            expect({ left: measured.mirror.style.left, width: measured.mirror.style.width }).toEqual({ left: '101px', width: '284px' });
            expect(rect.x).toBe(140);
        });

        it('measures the position at the reading-start edge of the character after it, as wide as nothing and as tall as its text', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field);

            const rect = new CaretGeometry(field).measure(3);

            expect({ x: rect.x, y: rect.y, width: rect.width, height: rect.height }).toEqual({ x: 140, y: 60, width: 0, height: 24 });
        });

        it('takes a right-to-left field\'s reading-start edge, the character\'s right', () => {
            const field = document.querySelector('#field');
            field.style.direction = 'rtl';
            field.value = 'שלום @אנ';
            layOut(field);

            expect(new CaretGeometry(field).measure(5).x).toBe(152);
        });

        it('measures the character against its mirror, wherever the page moves the mirror', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field);
            mirrorFrame = { left: 11, top: 21 };
            characterBox = { left: 50, right: 62, top: 30, bottom: 54 };

            const rect = new CaretGeometry(field).measure(3);

            expect({ x: rect.x, y: rect.y, height: rect.height }).toEqual({ x: 140, y: 60, height: 24 });
        });

        it('moves the position by the field\'s scroll', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field, { scrollLeft: 20, scrollTop: 5 });

            const rect = new CaretGeometry(field).measure(3);

            expect({ x: rect.x, y: rect.y, height: rect.height }).toEqual({ x: 120, y: 55, height: 24 });
        });

        it('measures a position the field has scrolled out of its view at the nearest edge of the part its text shows in', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field, { scrollLeft: 80 });

            expect(new CaretGeometry(field).measure(3).x).toBe(101);
        });

        it('measures a position at the text\'s end by a character that takes no width', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field);

            new CaretGeometry(field).measure(7);

            expect(measured.before).toBe('Hi @ana');
            expect(measured.character).toBe('\u200B');
            expect(measured.after).toBe('');
        });

        it('keeps a character past the Basic Multilingual Plane whole', () => {
            const field = document.querySelector('#field');
            const tag = String.fromCodePoint(0x1F3F7);
            field.value = `Hi ${tag}ana`;
            layOut(field);

            new CaretGeometry(field).measure(3);

            expect(measured.character).toBe(tag);
        });

        it('leaves no mirror in the page', () => {
            const field = document.querySelector('#field');
            field.value = 'Hi @ana';
            layOut(field);
            const childCount = document.body.childElementCount;

            new CaretGeometry(field).measure(3);

            expect(document.body.childElementCount).toBe(childCount);
            expect(measured.mirror.isConnected).toBe(false);
        });
    });
});
