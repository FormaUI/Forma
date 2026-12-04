import { describe, it, expect, beforeEach } from 'vitest';
import { read } from '#browser/operations/ElementLabels.js';

describe('ElementLabels', () => {
    beforeEach(() => {
        document.body.innerHTML = `
            <div id="menu">
                <button id="text" data-key="rename"><svg aria-hidden="true"></svg> Rename
                    <span>  this   file </span></button>
                <button id="labeled" data-key="close" aria-label="Close"><span>×</span></button>
                <button id="marked" data-key="pin">Pin<span aria-hidden="true">✓</span></button>
                <button id="unkeyed">Archive</button>
            </div>`;
    });

    const byId = id => document.getElementById(id);

    it('reads each element by its text, white space collapsed and what assistive technology skips left out, beside its key', () => {
        expect(read(byId('menu'), '#text, #marked', 'data-key')).toEqual({ value: [{ key: 'rename', label: 'Rename this file' }, { key: 'pin', label: 'Pin' }] });
    });

    it('reads an element by its own label where it carries one', () => {
        expect(read(byId('menu'), '#labeled', 'data-key')).toEqual({ value: [{ key: 'close', label: 'Close' }] });
    });

    it('reads the elements in the order the document holds them and leaves out an element carrying no key', () => {
        expect(read(byId('menu'), 'button', 'data-key').value.map(label => label.key)).toEqual(['rename', 'close', 'pin']);
    });

    it('reads no labels for a container no longer in the document', () => {
        const menu = byId('menu');
        menu.remove();

        expect(read(menu, 'button', 'data-key')).toEqual({ value: [] });
        expect(read(null, 'button', 'data-key')).toEqual({ value: [] });
    });
});
