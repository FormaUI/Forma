import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { TextSources } from '#browser/text/TextSources.js';
import { cleanUp } from '#support/cleanup.js';
import { sizeScroller } from '#support/platform.js';

/** @type {HTMLTextAreaElement} */
let field;

function holding(value, caret = value.length, end = caret) {
    field.value = value;
    field.setSelectionRange(caret, end);

    return TextSources.of(field);
}

beforeEach(() => {
    document.body.innerHTML = '<textarea id="field"></textarea>';
    field = document.querySelector('#field');
});

afterEach(() => cleanUp(() => vi.restoreAllMocks()));

describe('TextSources', () => {
    describe('a field\'s own source', () => {
        describe('readAroundCaret', () => {
            it('reads the text before the caret, the character after it, the caret, the length and the text as its revision', () => {
                expect(holding('Hi @an, then', 6).readAroundCaret()).toEqual({
                    before: 'Hi @an', after: ',', caret: 6, length: 12, revision: 'Hi @an, then',
                });
            });

            it('reads nothing after a caret at the text\'s end', () => {
                expect(holding('Hi @an').readAroundCaret().after).toBe('');
            });

            it('keeps a character after the caret past the Basic Multilingual Plane whole', () => {
                const grinning = String.fromCodePoint(0x1F600);

                expect(holding(`Hi @an${grinning}`, 6).readAroundCaret().after).toBe(grinning);
            });

            it('reads nothing around a selection that isn\'t collapsed', () => {
                expect(holding('Hi @an', 3, 6).readAroundCaret()).toBeNull();
            });
        });

        describe('replace', () => {
            it('puts the text in place of the range, the caret after it, as an input announced first', () => {
                const source = holding('Hi @an, then', 6);
                const setRangeText = vi.spyOn(field, 'setRangeText');
                const heard = [];
                field.addEventListener('beforeinput', event => heard.push(`${event.type} ${event.inputType} ${event.data} ${event.cancelable}`));
                field.addEventListener('input', event => heard.push(`${event.type} ${event.inputType} ${event.data}`));

                expect(source.replace(3, 6, '@ana', 'Hi @an, then')).toBe(true);
                expect(field.value).toBe('Hi @ana, then');
                expect(setRangeText).toHaveBeenCalledWith('@ana', 3, 6, 'end');
                expect(heard).toEqual(['beforeinput insertReplacementText @ana true', 'input insertReplacementText @ana']);
            });

            it('refuses a text that no longer stands at the revision given', () => {
                const source = holding('Hi @an');

                expect(source.replace(3, 6, '@ana', 'Yo @an')).toBe(false);
                expect(field.value).toBe('Hi @an');
            });

            it('refuses where the field is read-only or disabled', () => {
                const source = holding('Hi @an');
                field.readOnly = true;

                expect(source.replace(3, 6, '@ana', 'Hi @an')).toBe(false);

                field.readOnly = false;
                field.disabled = true;

                expect(source.replace(3, 6, '@ana', 'Hi @an')).toBe(false);
                expect(field.value).toBe('Hi @an');
            });

            it('refuses a text that lengthens the field past its maximum length', () => {
                const source = holding('Hi @an');
                field.maxLength = 6;

                expect(source.replace(3, 6, '@ana', 'Hi @an')).toBe(false);
                expect(field.value).toBe('Hi @an');
            });

            it('takes a text that shortens a field already past its maximum length', () => {
                const source = holding('Hi @anabel');
                field.maxLength = 6;

                expect(source.replace(3, 10, '@ana', 'Hi @anabel')).toBe(true);
                expect(field.value).toBe('Hi @ana');
            });

            it('counts the maximum length in UTF-16 code units', () => {
                const tag = String.fromCodePoint(0x1F3F7);
                const source = holding('Hi @an');
                field.maxLength = 7;

                expect(source.replace(3, 6, `${tag}ana`, 'Hi @an')).toBe(false);
            });

            it('refuses a replacement a listener cancels as it is announced, writing nothing', () => {
                const source = holding('Hi @an');
                const input = vi.fn();
                field.addEventListener('beforeinput', event => event.preventDefault());
                field.addEventListener('input', input);

                expect(source.replace(3, 6, '@ana', 'Hi @an')).toBe(false);
                expect(field.value).toBe('Hi @an');
                expect(input).not.toHaveBeenCalled();
            });
        });

        describe('measurePosition', () => {
            it('measures the position through the field\'s mirror', () => {
                const source = holding('Hi @an');
                field.getBoundingClientRect = () => new DOMRect(0, 0, 300, 80);
                sizeScroller(field, { clientWidth: 300, clientHeight: 80 });
                vi.spyOn(Element.prototype, 'getClientRects').mockReturnValue([new DOMRect(40, 10, 12, 24)]);

                const rect = source.measurePosition(3);

                expect({ x: rect.x, y: rect.y, width: rect.width }).toEqual({ x: 40, y: 10, width: 0 });
            });
        });
    });
});
