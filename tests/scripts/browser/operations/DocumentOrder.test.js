import { describe, it, expect, beforeEach } from 'vitest';
import { read } from '#browser/operations/DocumentOrder.js';

describe('DocumentOrder', () => {
    beforeEach(() => {
        document.body.innerHTML = `
            <div id="menu">
                <div role="group"><button role="menuitem" data-key="b"></button><button role="menuitem" data-key="c"></button></div>
                <button role="menuitem" data-key="a"></button>
                <button role="menuitem"></button>
                <span data-key="other"></span>
            </div>`;
    });

    const byId = id => document.getElementById(id);

    it('gives the keys of the elements the selector matches in the order the document holds them', () => {
        expect(read(byId('menu'), '[role=menuitem]', 'data-key')).toEqual({ value: ['b', 'c', 'a'] });
    });

    it('leaves out an element carrying no key', () => {
        expect(read(byId('menu'), '[role=menuitem], span', 'data-key')).toEqual({ value: ['b', 'c', 'a', 'other'] });
    });

    it('gives no keys for a container no longer in the document', () => {
        const menu = byId('menu');
        menu.remove();

        expect(read(menu, '[role=menuitem]', 'data-key')).toEqual({ value: [] });
        expect(read(null, '[role=menuitem]', 'data-key')).toEqual({ value: [] });
    });
});
