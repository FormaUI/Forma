import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach } from '#dataview/SelectionInteraction.js';
import { FocusHeirs } from '#browser/focus/FocusHeirs.js';
import { Transfer } from '#core/Transfer.js';
import { configure, register, resolve } from '#input/InputRouter.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { fakeOwner } from '#support/owner.js';
import { recordMutationObservers, stubAnimationFrames } from '#support/platform.js';

describe('SelectionInteraction', () => {
    /** @type {HTMLTableElement} */
    let grid;
    /** @type {ReturnType<typeof fakeOwner>} */
    let owner;
    /** @type {ReturnType<typeof recordMutationObservers>} */
    let mutations;
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;

    // What a render leaves for the list to do: it sees the render's changes once the render has finished, and takes a focus
    // that fell to nothing back on the frame after.
    const finishRender = () => {
        mutations.flush();
        frames.flush();
    };

    const row = (key, trailing) =>
        `<tr><td><span data-row-key="${key}" tabindex="-1">Row</span></td><td>${trailing}</td></tr>`;

    // The handles attached in a test, whose registrations the router holds until they are disposed after it.
    const handles = [];
    const attachSelection = (target, options) => {
        const handle = attach(target, options);
        handles.push(handle);

        return handle;
    };

    beforeEach(() => {
        mutations = recordMutationObservers();
        frames = stubAnimationFrames();
        document.body.innerHTML = `
            <table id="grid"><tbody>
                ${row(1, '<input type="checkbox" />')}
                ${row(2, '<a href="#go">Go</a>')}
                ${row(3, '<button>Edit</button>')}
                ${row(4, '<input type="text" />')}
            </tbody></table>`;
        grid = document.querySelector('#grid');
        owner = fakeOwner();
    });

    afterEach(() => cleanUp(
        () => disposeEach(handles.splice(0)),
        () => configure({ bindings: {} }),
        () => mutations.restore(),
        () => frames.restore(),
    ));

    const cellOf = key => document.querySelector(`[data-row-key="${key}"]`);
    const selected = () => expect(owner.invokeMethodAsync);

    // A pointer press followed by the click it produces.
    const click = (element, modifiers = {}) => {
        element.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0, pointerId: 1, ...modifiers }));
        element.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1, ...modifiers }));
    };

    const doubleClick = element => {
        click(element);
        click(element);
        element.dispatchEvent(new MouseEvent('dblclick', { bubbles: true, cancelable: true, detail: 2 }));
    };

    const press = (element, key, modifiers = {}) => {
        const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers });
        element.dispatchEvent(event);

        return event;
    };

    describe('with the pointer', () => {
        it('selects the clicked item', () => {
            attachSelection(grid, { owner });

            click(cellOf(2));

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, false);
        });

        it('lands focus on the clicked item, so the keys carry on from it', () => {
            attachSelection(grid, { owner });

            click(cellOf(2));
            press(cellOf(2), 'ArrowDown');

            expect(document.activeElement).toBe(cellOf(3));
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 3, false);
        });

        it('toggles rather than replaces when control is held', () => {
            attachSelection(grid, { owner });

            click(cellOf(2), { ctrlKey: true });

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, true);
        });

        it('extends from the last plain click to the shift-clicked item', () => {
            attachSelection(grid, { owner });

            click(cellOf(2));
            click(cellOf(4), { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleRangeSelectAsync', { value: [2, 3, 4] }, false);
        });

        it('carries a range past the budget of the transfer as a stream of its tokens', () => {
            // A budget thirty rows cross, where the transfer's own takes thousands.
            vi.spyOn(Transfer, 'budget', 'get').mockReturnValue(64);
            globalThis.DotNet = { createJSStreamReference: bytes => ({ bytes }) };

            try {
                const tokens = Array.from({ length: 30 }, (_, index) => index + 1);
                grid.querySelector('tbody').innerHTML = tokens.map(token => row(token, '')).join('');
                attachSelection(grid, { owner });

                click(cellOf(1));
                click(cellOf(tokens.length), { shiftKey: true });

                const [method, transfer, additive] = owner.invokeMethodAsync.mock.lastCall;
                expect(JSON.stringify(tokens).length).toBeGreaterThan(Transfer.budget);
                expect(method).toBe('HandleRangeSelectAsync');
                expect(additive).toBe(false);
                expect(JSON.parse(new TextDecoder().decode(transfer.stream.bytes))).toEqual(tokens);
            } finally {
                delete globalThis.DotNet;
            }
        });

        it('extends backwards from the anchor to the item reached', () => {
            attachSelection(grid, { owner });

            click(cellOf(3));
            click(cellOf(1), { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleRangeSelectAsync', { value: [3, 2, 1] }, false);
        });

        it('selects rather than extends when nothing anchored the range', () => {
            attachSelection(grid, { owner });

            click(cellOf(3), { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 3, false);
        });

        it('stops a shift-click selecting the text it crosses', () => {
            attachSelection(grid, { owner });
            click(cellOf(1));

            const event = new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0, pointerId: 1, shiftKey: true });
            cellOf(3).dispatchEvent(event);

            expect(event.defaultPrevented).toBe(true);
        });

        it.each`
            element         | selector
            ${'a checkbox'} | ${'input[type="checkbox"]'}
            ${'a link'}     | ${'a[href]'}
            ${'a button'}   | ${'button'}
        `('leaves a click on $element to that element', ({ selector }) => {
            attachSelection(grid, { owner });

            click(grid.querySelector(selector));

            selected().not.toHaveBeenCalled();
        });

        it('leaves the default of the click that selects alone', () => {
            attachSelection(grid, { owner });

            cellOf(2).dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0, pointerId: 1 }));
            const event = new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 });
            cellOf(2).dispatchEvent(event);

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, false);
            expect(event.defaultPrevented).toBe(false);
        });

        it('ignores a click outside any item', () => {
            attachSelection(grid, { owner });

            click(grid);

            selected().not.toHaveBeenCalled();
        });
    });

    describe('with the keyboard', () => {
        it('moves to the next item on ArrowDown', () => {
            attachSelection(grid, { owner });
            cellOf(1).focus();

            press(cellOf(1), 'ArrowDown');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, false);
        });

        it('moves to the previous item on ArrowUp', () => {
            attachSelection(grid, { owner });
            cellOf(3).focus();

            press(cellOf(3), 'ArrowUp');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, false);
        });

        it('jumps to the first item on Home', () => {
            attachSelection(grid, { owner });
            cellOf(3).focus();

            press(cellOf(3), 'Home');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 1, false);
        });

        it('jumps to the last item on End', () => {
            attachSelection(grid, { owner });
            cellOf(1).focus();

            press(cellOf(1), 'End');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 4, false);
        });

        it('starts from the first item when nothing is focused', () => {
            attachSelection(grid, { owner });

            press(grid, 'ArrowDown');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 1, false);
        });

        it('stays put at the end of the list', () => {
            attachSelection(grid, { owner });
            cellOf(4).focus();

            const event = press(cellOf(4), 'ArrowDown');

            selected().not.toHaveBeenCalled();
            expect(event.defaultPrevented).toBe(false);
        });

        it('moves focus to the item it selected', () => {
            attachSelection(grid, { owner });
            cellOf(1).focus();

            press(cellOf(1), 'ArrowDown');

            expect(document.activeElement).toBe(cellOf(2));
        });

        it('leaves the tab stop on the focused item alone', () => {
            attachSelection(grid, { owner });
            cellOf(1).focus();

            press(cellOf(1), 'ArrowDown');

            expect([...grid.querySelectorAll('[data-row-key]')].map(cell => cell.tabIndex)).toEqual([-1, 0, -1, -1]);
        });

        it('moves without selecting when control is held', () => {
            attachSelection(grid, { owner });
            cellOf(1).focus();

            press(cellOf(1), 'ArrowDown');
            owner.invokeMethodAsync.mockClear();
            press(cellOf(2), 'ArrowDown', { ctrlKey: true });

            expect(document.activeElement).toBe(cellOf(3));
            selected().not.toHaveBeenCalled();
        });

        it('extends the range when shift is held', () => {
            attachSelection(grid, { owner });
            click(cellOf(1));
            cellOf(1).focus();

            press(cellOf(1), 'ArrowDown', { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleRangeSelectAsync', { value: [1, 2] }, false);
        });

        // The router's native table gives the caret keys to the field and a vertical arrow to the list.
        it('leaves the caret keys to a text field inside an item', () => {
            attachSelection(grid, { owner });
            const field = grid.querySelector('input[type="text"]');

            const home = press(field, 'Home');
            const left = press(field, 'ArrowLeft');

            selected().not.toHaveBeenCalled();
            expect(home.defaultPrevented).toBe(false);
            expect(left.defaultPrevented).toBe(false);
        });

        it('moves between items on a vertical arrow pressed in a text field inside an item', () => {
            attachSelection(grid, { owner });
            cellOf(4).focus();
            const field = grid.querySelector('input[type="text"]');

            press(field, 'ArrowUp');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 3, false);
        });

        it('declares the keys as routes on the list', () => {
            attachSelection(grid, { owner });
            cellOf(1).focus();

            const event = press(cellOf(1), 'ArrowDown');

            expect(resolve(event)).toMatchObject({ owner: grid, action: 'selection.next', precedence: 'structural' });
        });

        it('leaves a key pressed in a control of the list outside its items alone', () => {
            attachSelection(grid, { owner });
            grid.insertAdjacentHTML('afterbegin', '<thead><tr><th><button id="sort">Name</button></th></tr></thead>');
            document.querySelector('#sort').focus();

            const event = press(document.querySelector('#sort'), 'ArrowDown');

            selected().not.toHaveBeenCalled();
            expect(event.defaultPrevented).toBe(false);
        });

        it('leaves a key inside a nested scope that is open to that scope', () => {
            attachSelection(grid, { owner });
            cellOf(2).insertAdjacentHTML('afterend', '<div id="popup" popover="manual"><button id="option">Option</button></div>');
            const popup = register(document.querySelector('#popup'), {});
            handles.push(popup);
            popup.activate();
            document.querySelector('#option').focus();

            const event = press(document.querySelector('#option'), 'ArrowDown');

            selected().not.toHaveBeenCalled();
            expect(event.defaultPrevented).toBe(false);
        });

        it('takes the host\'s remap of a move', () => {
            configure({ bindings: { 'selection.next': [{ type: 'keydown', key: 'j' }] } });
            attachSelection(grid, { owner });
            cellOf(1).focus();

            press(cellOf(1), 'j');
            const unbound = press(cellOf(2), 'ArrowDown');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, false);
            expect(unbound.defaultPrevented).toBe(false);
        });

        it('moves nothing from a remapped key at the end of the list', () => {
            configure({ bindings: { 'selection.next': [{ type: 'keydown', key: 'j' }] } });
            attachSelection(grid, { owner });
            cellOf(4).focus();

            expect(() => press(cellOf(4), 'j')).not.toThrow();

            selected().not.toHaveBeenCalled();
        });
    });

    describe('among boxes the reader checks', () => {
        const options = () => ({ owner, selects: false, moves: true });

        it.each`
            key            | from | to
            ${'ArrowDown'} | ${1} | ${2}
            ${'ArrowUp'}   | ${3} | ${2}
            ${'Home'}      | ${3} | ${1}
            ${'End'}       | ${1} | ${4}
        `('moves the focus alone on $key', ({ key, from, to }) => {
            attachSelection(grid, options());
            cellOf(from).focus();

            const event = press(cellOf(from), key);

            expect(document.activeElement).toBe(cellOf(to));
            expect(event.defaultPrevented).toBe(true);
            selected().not.toHaveBeenCalled();
        });

        it('moves the focus alone whatever modifier is held', () => {
            attachSelection(grid, options());
            cellOf(1).focus();

            press(cellOf(1), 'ArrowDown', { shiftKey: true });
            press(cellOf(2), 'ArrowDown', { ctrlKey: true });

            expect(document.activeElement).toBe(cellOf(3));
            selected().not.toHaveBeenCalled();
        });

        it('leaves Space to the box', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            const event = press(cellOf(2), ' ');

            expect(event.defaultPrevented).toBe(false);
            selected().not.toHaveBeenCalled();
        });

        it('asks an owner that seeks for the last item, to move the focus alone', () => {
            document.body.innerHTML = `<div id="list">${[[1, 10], [2, 11]].map(([key, position]) => `<div class="item" data-item-position="${position}"><span data-row-key="${key}" tabindex="-1">Item</span></div>`).join('')}</div>`;
            grid = document.querySelector('#list');
            attachSelection(grid, { ...options(), itemSelector: '.item', positionAttribute: 'data-item-position', seeks: true });
            cellOf(1).focus();

            press(cellOf(1), 'End', { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleSeekAsync', 1, true, 'focus', null);
        });
    });

    describe('as one tab stop', () => {
        const tabIndexes = () => [...grid.querySelectorAll('[data-row-key]')].map(marker => marker.tabIndex);

        it('makes the first marker the tab stop once attached', () => {
            attachSelection(grid, { owner, selects: false, moves: true });

            expect(tabIndexes()).toEqual([0, -1, -1, -1]);
        });

        it('makes a marker taking the focus the tab stop', () => {
            attachSelection(grid, { owner });

            cellOf(3).focus();

            expect(tabIndexes()).toEqual([-1, -1, 0, -1]);
        });

        it('draws a marker a render adds out of the tab order', () => {
            attachSelection(grid, { owner });
            cellOf(2).focus();

            grid.querySelector('tbody').insertAdjacentHTML('beforeend', '<tr><td><span data-row-key="5">Row</span></td></tr>');
            mutations.flush();

            expect(tabIndexes()).toEqual([-1, 0, -1, -1, -1]);
        });

        it('hands the focus and the tab stop to the marker after the focused one once it is gone', () => {
            attachSelection(grid, { owner });
            cellOf(3).focus();

            cellOf(3).closest('tr').remove();
            finishRender();

            expect(tabIndexes()).toEqual([-1, -1, 0]);
            expect(document.activeElement).toBe(cellOf(4));
        });

        it('leaves the tab order alone where the keys move nothing', () => {
            attachSelection(grid, { owner, selects: false });

            cellOf(3).focus();

            expect(tabIndexes()).toEqual([-1, -1, -1, -1]);
        });
    });

    describe('over items that are their own markers', () => {
        /** @type {HTMLElement} */
        let list;
        const itemOf = key => document.querySelector(`[data-item="${key}"]`);
        const options = extra => ({ owner, itemSelector: '[data-item]', itemKeyAttribute: 'data-item', selects: false, moves: true, ...extra });

        beforeEach(() => {
            document.body.insertAdjacentHTML('beforeend', `
                <div id="list">
                    <div data-item="1" data-row-key="1"><span class="name">One</span></div>
                    <div data-item="2" data-row-key="2"><span class="name">Two</span></div>
                    <div data-item="3" data-row-key="3"><span class="name">Three</span></div>
                </div>`);
            list = document.querySelector('#list');
        });

        it('stands as one tab stop on the first item, the arrows moving the focus alone', () => {
            attachSelection(list, options());
            itemOf(1).focus();

            const event = press(itemOf(1), 'ArrowDown');

            expect([1, 2, 3].map(key => itemOf(key).tabIndex)).toEqual([-1, 0, -1]);
            expect(document.activeElement).toBe(itemOf(2));
            expect(event.defaultPrevented).toBe(true);
            selected().not.toHaveBeenCalled();
        });

        it('writes a tab index on every item, so a press can land the focus on any of them', () => {
            attachSelection(list, options());

            expect([1, 2, 3].map(key => itemOf(key).getAttribute('tabindex'))).toEqual(['0', '-1', '-1']);
        });

        it('activates the item pressed and the item Enter is pressed on', () => {
            attachSelection(list, options());

            click(itemOf(2).querySelector('.name'));
            press(itemOf(3), 'Enter');

            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2], ['HandleActivateAsync', 3]]);
        });

        it('hands the focus to the box its item draws once the item stops being its own marker', () => {
            attachSelection(list, options());
            itemOf(2).focus();

            itemOf(2).removeAttribute('data-row-key');
            itemOf(2).insertAdjacentHTML('afterbegin', '<input type="checkbox" data-row-key="2" />');
            mutations.flush();

            const box = itemOf(2).querySelector('input');
            expect(document.activeElement).toBe(box);
            expect(box.tabIndex).toBe(0);
        });

        it('takes every item out of the Tab sequence once the items draw boxes in their place, the tab stop on the box of its item', () => {
            attachSelection(list, options());
            itemOf(1).focus();
            press(itemOf(1), 'ArrowDown');
            document.body.focus();

            [1, 2, 3].forEach(key => {
                itemOf(key).removeAttribute('data-row-key');
                itemOf(key).insertAdjacentHTML('afterbegin', `<input type="checkbox" data-row-key="${key}" />`);
            });
            mutations.flush();

            expect([1, 2, 3].map(key => itemOf(key).hasAttribute('tabindex'))).toEqual([false, false, false]);
            expect([1, 2, 3].map(key => itemOf(key).querySelector('input').tabIndex)).toEqual([-1, 0, -1]);
        });

        it('gives the items back the tab index they had once it lets them go', () => {
            itemOf(3).setAttribute('tabindex', '-1');
            const handle = attachSelection(list, options());
            itemOf(1).focus();
            press(itemOf(1), 'ArrowDown');

            handle.dispose();

            expect([1, 2, 3].map(key => itemOf(key).getAttribute('tabindex'))).toEqual([null, null, '-1']);
        });

        it('takes the focus back onto the item once the box holding it goes and the item is its own marker again', () => {
            [1, 2, 3].forEach(key => {
                itemOf(key).removeAttribute('data-row-key');
                itemOf(key).insertAdjacentHTML('afterbegin', `<input type="checkbox" data-row-key="${key}" />`);
            });
            attachSelection(list, options());
            itemOf(2).querySelector('input').focus();

            // The box holding the focus leaves, and the focus falls to nothing, as the browser drops it from an element removed.
            itemOf(2).querySelector('input').dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
            [1, 2, 3].forEach(key => {
                itemOf(key).querySelector('input').remove();
                itemOf(key).setAttribute('data-row-key', `${key}`);
            });
            document.body.focus();
            finishRender();

            expect(document.activeElement).toBe(itemOf(2));
        });

        it('takes the focus back onto the item once the box holding it goes with no focusout, as WebKit drops it', () => {
            [1, 2, 3].forEach(key => {
                itemOf(key).removeAttribute('data-row-key');
                itemOf(key).insertAdjacentHTML('afterbegin', `<input type="checkbox" data-row-key="${key}" />`);
            });
            attachSelection(list, options());
            itemOf(2).querySelector('input').focus();

            [1, 2, 3].forEach(key => {
                itemOf(key).querySelector('input').remove();
                itemOf(key).setAttribute('data-row-key', `${key}`);
            });
            document.body.focus();
            finishRender();

            expect(document.activeElement).toBe(itemOf(2));
        });

        it('asks the owner to check the item a press lands on where a press checks, its box taking the focus, Enter still activating it', () => {
            [1, 2, 3].forEach(key => {
                itemOf(key).removeAttribute('data-row-key');
                itemOf(key).insertAdjacentHTML('afterbegin', `<input type="checkbox" data-row-key="${key}" />`);
            });
            const clicked = [];
            list.querySelectorAll('input').forEach(box => box.addEventListener('click', () => clicked.push(Number(box.dataset.rowKey))));
            attachSelection(list, options({ checksOnPress: true }));

            click(itemOf(2).querySelector('.name'));
            const focused = document.activeElement;
            press(itemOf(3).querySelector('input'), 'Enter');

            expect(clicked).toEqual([]);
            expect(focused).toBe(itemOf(2).querySelector('input'));
            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleCheckAsync', 2], ['HandleActivateAsync', 3]]);
        });

        it('activates the item a press lands on where a press checks but the item draws no box', () => {
            attachSelection(list, options({ checksOnPress: true }));

            click(itemOf(2).querySelector('.name'));

            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
        });

        it('turns a press from activating to checking and back without attaching again', () => {
            [1, 2, 3].forEach(key => {
                itemOf(key).removeAttribute('data-row-key');
                itemOf(key).insertAdjacentHTML('afterbegin', `<input type="checkbox" data-row-key="${key}" />`);
            });
            const handle = attachSelection(list, options());

            click(itemOf(1).querySelector('.name'));
            handle.setChecksOnPress(true);
            click(itemOf(2).querySelector('.name'));
            handle.setChecksOnPress(false);
            click(itemOf(3).querySelector('.name'));

            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 1], ['HandleCheckAsync', 2], ['HandleActivateAsync', 3]]);
        });
    });

    describe('revealing an item the owner names', () => {
        /** @type {HTMLElement} */
        let list;
        const itemOf = key => document.querySelector(`[data-item="${key}"]`);
        const options = extra => ({ owner, itemSelector: '[data-item]', itemKeyAttribute: 'data-item', selects: false, moves: true, ...extra });

        beforeEach(() => {
            document.body.insertAdjacentHTML('beforeend', `
                <div id="list">
                    <div data-item="1" data-row-key="1">One</div>
                    <div data-item="2" data-row-key="2">Two</div>
                    <div data-item="3" data-row-key="3">Three</div>
                </div>`);
            list = document.querySelector('#list');
        });

        afterEach(() => {
            vi.useRealTimers();
        });

        it('lands the focus on a drawn item and makes it the tab stop', async () => {
            const handle = attachSelection(list, options());

            const isFocused = await handle.revealItem(3);

            expect(isFocused).toBe(true);
            expect(document.activeElement).toBe(itemOf(3));
            expect([1, 2, 3].map(key => itemOf(key).tabIndex)).toEqual([-1, -1, 0]);
        });

        it('lands the focus on an item once it is drawn', async () => {
            const handle = attachSelection(list, options());

            const revealed = handle.revealItem(9);
            list.insertAdjacentHTML('beforeend', '<div data-item="9" data-row-key="9">Nine</div>');

            expect(await revealed).toBe(true);
            expect(document.activeElement).toBe(itemOf(9));
        });

        it('scrolls to an item drawn with no marker, answering that it took no focus', async () => {
            list.insertAdjacentHTML('beforeend', '<div data-item="5">Five</div>');
            const handle = attachSelection(list, options());
            itemOf(5).scrollIntoView = vi.fn();

            const isFocused = await handle.revealItem(5);

            expect(isFocused).toBe(false);
            expect(itemOf(5).scrollIntoView).toHaveBeenCalledOnce();
            expect(document.activeElement).not.toBe(itemOf(5));
        });

        it('answers that an item never drawn took no focus once it stops waiting', async () => {
            vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
            const handle = attachSelection(list, options());

            const revealed = handle.revealItem(42);
            vi.advanceTimersByTime(3000);

            expect(await revealed).toBe(false);
        });

        it('answers that a reveal a newer one replaced took no focus', async () => {
            const handle = attachSelection(list, options());

            const replaced = handle.revealItem(42);
            const isFocused = await handle.revealItem(2);

            expect(await replaced).toBe(false);
            expect(isFocused).toBe(true);
            expect(document.activeElement).toBe(itemOf(2));
        });

        describe('handing the focus on from an origin', () => {
            const origin = () => document.querySelector('[data-origin] button');

            beforeEach(() => {
                list.insertAdjacentHTML('beforeend', '<div data-item="5">Five</div><div data-origin><button>Load More</button></div>');
                itemOf(5).scrollIntoView = vi.fn();
            });

            it('lands the focus on an item drawn with no marker, out of the Tab sequence, while the origin holds it', async () => {
                const handle = attachSelection(list, options());
                origin().focus();

                const isFocused = await handle.revealItem(5, '[data-origin]');

                expect(isFocused).toBe(true);
                expect(document.activeElement).toBe(itemOf(5));
                expect(itemOf(5).getAttribute('tabindex')).toBe('-1');
            });

            it('hands on a focus that fell from the origin to the page\'s body', async () => {
                const handle = attachSelection(list, options());
                origin().focus();
                origin().blur();

                expect(await handle.revealItem(5, '[data-origin]')).toBe(true);
                expect(document.activeElement).toBe(itemOf(5));
            });

            it('leaves a focus the reader took elsewhere where it is', async () => {
                const handle = attachSelection(list, options());
                const elsewhere = document.createElement('input');
                document.body.append(elsewhere);
                elsewhere.focus();

                expect(await handle.revealItem(5, '[data-origin]')).toBe(false);
                expect(document.activeElement).toBe(elsewhere);
                expect(itemOf(5).hasAttribute('tabindex')).toBe(false);
            });

            it('gives the item back its place out of the focus order once the focus leaves it', async () => {
                const handle = attachSelection(list, options());
                origin().focus();
                await handle.revealItem(5, '[data-origin]');

                origin().focus();

                expect(itemOf(5).hasAttribute('tabindex')).toBe(false);
            });

            it('lands the focus on a marked item\'s marker, as a reveal does', async () => {
                const handle = attachSelection(list, options());
                origin().focus();

                expect(await handle.revealItem(3, '[data-origin]')).toBe(true);
                expect(document.activeElement).toBe(itemOf(3));
                expect(itemOf(3).tabIndex).toBe(0);
            });
        });
    });

    describe('holding an item', () => {
        /** @type {HTMLElement} */
        let list;
        const itemOf = key => document.querySelector(`[data-item="${key}"]`);
        const options = extra => ({ owner, itemSelector: '[data-item]', itemKeyAttribute: 'data-item', selects: false, moves: true, checksOnHold: true, ...extra });
        const pointer = (element, type, init = {}) => element.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, button: 0, pointerId: 1, isPrimary: true, clientX: 10, clientY: 10, ...init }));

        beforeEach(() => {
            vi.useFakeTimers();
            document.body.insertAdjacentHTML('beforeend', `
                <div id="list">
                    <div data-item="1"><input type="checkbox" data-row-key="1" /><span class="name">One</span></div>
                    <div data-item="2"><input type="checkbox" data-row-key="2" /><span class="name">Two</span></div>
                </div>`);
            list = document.querySelector('#list');
        });

        afterEach(() => vi.useRealTimers());

        it('asks the owner to check the item a finger rests on for the hold, the click its release raises activating nothing', () => {
            attachSelection(list, options());
            const name = itemOf(2).querySelector('.name');

            pointer(name, 'pointerdown', { pointerType: 'touch' });
            vi.advanceTimersByTime(500);
            pointer(name, 'pointerup', { pointerType: 'touch' });
            const click = new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 });
            name.dispatchEvent(click);

            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleHoldAsync', 2]]);
            expect(click.defaultPrevented).toBe(true);
        });

        it('takes a finger travelling farther than a tap may for a scroll, and one lifted before the hold for a press', () => {
            attachSelection(list, options());
            const first = itemOf(1).querySelector('.name');
            const second = itemOf(2).querySelector('.name');

            pointer(first, 'pointerdown', { pointerType: 'touch' });
            pointer(first, 'pointermove', { pointerType: 'touch', clientY: 30 });
            vi.advanceTimersByTime(600);
            pointer(second, 'pointerdown', { pointerType: 'touch' });
            vi.advanceTimersByTime(200);
            pointer(second, 'pointerup', { pointerType: 'touch' });
            second.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));
            vi.advanceTimersByTime(600);

            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
        });

        it('takes a mouse resting on an item for no hold', () => {
            attachSelection(list, options());

            pointer(itemOf(2).querySelector('.name'), 'pointerdown', { pointerType: 'mouse' });
            vi.advanceTimersByTime(600);

            expect(owner.invokeMethodAsync).not.toHaveBeenCalled();
        });

        it('turns a hold from checking nothing to checking without attaching again', () => {
            const handle = attachSelection(list, options({ checksOnHold: false }));
            const name = itemOf(2).querySelector('.name');
            const hold = () => {
                pointer(name, 'pointerdown', { pointerType: 'touch' });
                vi.advanceTimersByTime(500);
                pointer(name, 'pointerup', { pointerType: 'touch' });
            };

            hold();
            handle.setChecksOnHold(true);
            hold();

            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleHoldAsync', 2]]);
        });

        describe('swiping to its actions', () => {
            const swipe = (element, across, along = 0, pointerType = 'touch') => {
                pointer(element, 'pointerdown', { pointerType });
                pointer(element, 'pointermove', { pointerType, clientX: 10 + across, clientY: 10 + along });
                pointer(element, 'pointerup', { pointerType, clientX: 10 + across, clientY: 10 + along });
            };

            it('marks the item a finger swipes toward its inline start, and takes the mark away as it swipes back', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                const name = itemOf(2).querySelector('.name');

                swipe(name, -40);
                const marked = itemOf(2).hasAttribute('data-swiped');
                swipe(name, 40);

                expect(marked).toBe(true);
                expect(itemOf(2).hasAttribute('data-swiped')).toBe(false);
                expect(owner.invokeMethodAsync).not.toHaveBeenCalled();
            });

            it('takes the mark away on a press elsewhere and on Escape, one item showing its actions at a time', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));

                swipe(itemOf(1).querySelector('.name'), -40);
                swipe(itemOf(2).querySelector('.name'), -40);
                const marks = [1, 2].map(key => itemOf(key).hasAttribute('data-swiped'));
                pointer(document.body, 'pointerdown', { pointerType: 'touch' });
                const afterPress = itemOf(2).hasAttribute('data-swiped');
                swipe(itemOf(2).querySelector('.name'), -40);
                press(itemOf(2).querySelector('.name'), 'Escape');

                expect(marks).toEqual([false, true]);
                expect(afterPress).toBe(false);
                expect(itemOf(2).hasAttribute('data-swiped')).toBe(false);
            });

            it('takes the mark away as Escape closes a menu the item\'s actions opened, so the next press opens the item', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                itemOf(2).insertAdjacentHTML('beforeend', '<button aria-expanded="false">Actions</button><div class="menu"></div>');
                const name = itemOf(2).querySelector('.name');
                const opener = itemOf(2).querySelector('button');

                swipe(name, -40);
                // The menu stands foremost while open, taking Escape for itself, as a drop-down menu does.
                const menu = register(itemOf(2).querySelector('.menu'), {
                    routes: [],
                    escape: 'dismiss',
                    onDismiss: () => {
                        opener.setAttribute('aria-expanded', 'false');
                        menu.dispose();
                    },
                });
                handles.push(menu);
                opener.setAttribute('aria-expanded', 'true');
                menu.activate();
                finishRender();
                const markedWhileOpen = itemOf(2).hasAttribute('data-swiped');
                press(opener, 'Escape');
                finishRender();
                const markedOnceClosed = itemOf(2).hasAttribute('data-swiped');
                pointer(name, 'pointerdown', { pointerType: 'touch' });
                pointer(name, 'pointerup', { pointerType: 'touch' });
                name.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));

                expect(markedWhileOpen).toBe(true);
                expect(markedOnceClosed).toBe(false);
                expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
            });

            // A finger's tap on the item's name, and the click its release raises.
            const tap = element => {
                pointer(element, 'pointerdown', { pointerType: 'touch' });
                pointer(element, 'pointerup', { pointerType: 'touch' });
                element.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));
            };

            it('takes the mark away on a tap on the item, opening it on the next tap', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                const name = itemOf(2).querySelector('.name');

                swipe(name, -40);
                tap(name);
                const markedAfterTap = itemOf(2).hasAttribute('data-swiped');
                const callsAfterTap = [...owner.invokeMethodAsync.mock.calls];
                tap(name);

                expect(markedAfterTap).toBe(false);
                expect(callsAfterTap).toEqual([]);
                expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
            });

            it.each([
                ['before the finger lifts', true],
                ['after the tap\'s click', false],
            ])('takes the mark away on a tap on the item while its menu is open, the menu\'s closing drawn %s, opening it on the next tap', (_, isDrawnFirst) => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                itemOf(2).insertAdjacentHTML('beforeend', '<button aria-expanded="false">Actions</button><div class="menu" popover="manual"></div>');
                const name = itemOf(2).querySelector('.name');
                const opener = itemOf(2).querySelector('button');
                const drawClosing = () => {
                    opener.setAttribute('aria-expanded', 'false');
                    finishRender();
                };

                swipe(name, -40);
                // The menu stands foremost while open, a press away passing through to what was pressed, as a drop-down menu's does;
                // the owner draws it closed once the press has reached it.
                const menu = register(itemOf(2).querySelector('.menu'), { routes: [], pressAway: 'pass-through', onDismiss: () => menu.dispose() });
                handles.push(menu);
                opener.setAttribute('aria-expanded', 'true');
                menu.activate();
                finishRender();
                pointer(name, 'pointerdown', { pointerType: 'touch' });

                if (isDrawnFirst) {
                    drawClosing();
                }

                pointer(name, 'pointerup', { pointerType: 'touch' });
                name.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));

                if (!isDrawnFirst) {
                    drawClosing();
                }

                const markedAfterTap = itemOf(2).hasAttribute('data-swiped');
                const callsAfterTap = [...owner.invokeMethodAsync.mock.calls];
                tap(name);

                expect(markedAfterTap).toBe(false);
                expect(callsAfterTap).toEqual([]);
                expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
            });

            it('leaves the mark on a press inside a surface its actions opened', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                itemOf(2).insertAdjacentHTML('beforeend', '<div class="menu" popover="manual"><span class="header">Actions</span></div>');
                const name = itemOf(2).querySelector('.name');

                swipe(name, -40);
                tap(itemOf(2).querySelector('.header'));

                expect(itemOf(2).hasAttribute('data-swiped')).toBe(true);
            });

            it.each([
                ['a swipe', { swipedAttribute: 'data-swiped' }],
                ['a swipe where a hold checks', { swipedAttribute: 'data-swiped', checksOnHold: true }],
            ])('keeps the click a finger\'s tap on a control its actions hold raises, %s before it raising none', (_, swiping) => {
                attachSelection(list, options(swiping));
                itemOf(2).insertAdjacentHTML('beforeend', '<button aria-expanded="false"><svg><path d="M0 0h1"></path></svg></button>');
                const icon = itemOf(2).querySelector('path');
                const clicks = [];
                itemOf(2).querySelector('button').addEventListener('click', event => clicks.push(event.defaultPrevented));

                swipe(itemOf(2).querySelector('.name'), -40);
                pointer(icon, 'pointerdown', { pointerType: 'touch', pointerId: 2 });
                vi.advanceTimersByTime(1000);
                pointer(icon, 'pointerup', { pointerType: 'touch', pointerId: 2 });
                icon.dispatchEvent(new PointerEvent('click', { bubbles: true, cancelable: true, detail: 1, pointerId: 2, pointerType: 'touch' }));

                expect(itemOf(2).hasAttribute('data-swiped')).toBe(true);
                expect(clicks).toEqual([false]);
                expect(owner.invokeMethodAsync).not.toHaveBeenCalled();
            });

            it('leaves a click from the keyboard to what it activates once a swipe\'s release raised none', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                document.body.insertAdjacentHTML('beforeend', '<button id="elsewhere">Save</button>');
                const button = document.querySelector('#elsewhere');
                const clicks = [];
                button.addEventListener('click', event => clicks.push(event.defaultPrevented));

                swipe(itemOf(2).querySelector('.name'), -40);
                button.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 0 }));
                button.remove();

                expect(clicks).toEqual([false]);
            });

            it('takes the mark away on a tap on the item of a list a surface holds, opening it on the next tap', () => {
                const surface = document.createElement('div');
                surface.setAttribute('popover', 'manual');
                document.body.append(surface);
                surface.append(list);
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                const name = itemOf(2).querySelector('.name');

                swipe(name, -40);
                tap(name);
                const markedAfterTap = itemOf(2).hasAttribute('data-swiped');
                tap(name);

                expect(markedAfterTap).toBe(false);
                expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
            });

            it('takes the mark away on a mouse\'s click on the item, opening it on the next click', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                const name = itemOf(2).querySelector('.name');
                const mouseClick = () => {
                    pointer(name, 'pointerdown', { pointerType: 'mouse' });
                    pointer(name, 'pointerup', { pointerType: 'mouse' });
                    name.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));
                };

                swipe(name, -40);
                mouseClick();
                const markedAfterClick = itemOf(2).hasAttribute('data-swiped');
                mouseClick();

                expect(markedAfterClick).toBe(false);
                expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2]]);
            });

            it('takes a press travelling up or down first for the page\'s scroll, and one in a right-to-left list toward its start the other way', () => {
                attachSelection(list, options({ swipedAttribute: 'data-swiped' }));
                const name = itemOf(2).querySelector('.name');

                pointer(name, 'pointerdown', { pointerType: 'touch' });
                pointer(name, 'pointermove', { pointerType: 'touch', clientX: 10, clientY: 30 });
                pointer(name, 'pointermove', { pointerType: 'touch', clientX: -30, clientY: 40 });
                pointer(name, 'pointerup', { pointerType: 'touch', clientX: -30, clientY: 40 });
                const scrolled = itemOf(2).hasAttribute('data-swiped');
                list.setAttribute('dir', 'rtl');
                list.style.direction = 'rtl';
                swipe(name, -40);
                const leftward = itemOf(2).hasAttribute('data-swiped');
                swipe(name, 40);

                expect(scrolled).toBe(false);
                expect(leftward).toBe(false);
                expect(itemOf(2).hasAttribute('data-swiped')).toBe(true);
            });
        });

        it('keeps the platform\'s own menu from a finger resting on an item', () => {
            attachSelection(list, options());
            const name = itemOf(2).querySelector('.name');

            pointer(name, 'pointerdown', { pointerType: 'touch' });
            const menu = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
            name.dispatchEvent(menu);

            expect(menu.defaultPrevented).toBe(true);
        });
    });

    describe('gathering its items\' controls', () => {
        const item = key => `<tr data-item-root><td><span data-row-key="${key}" tabindex="-1">Row</span></td><td><button class="open">Open</button><button class="more" data-item-actions>More</button><input type="text" class="field" /></td></tr>`;
        const controlsOf = key => [...cellOf(key).closest('tr').querySelectorAll('.open, .more, .field')];
        const reachable = key => controlsOf(key).map(control => control.tabIndex >= 0);
        const gather = (options = {}) => attachSelection(grid, { owner, itemRootSelector: '[data-item-root]', actionsSelector: '[data-item-actions]', gathersControls: true, ...options });

        beforeEach(() => {
            grid.querySelector('tbody').innerHTML = [1, 2, 3, 4].map(item).join('');
        });

        it('takes every item\'s controls but the tab stop\'s out of the Tab sequence', () => {
            gather();

            expect([1, 2, 3, 4].map(key => reachable(key).every(Boolean))).toEqual([true, false, false, false]);
            expect(cellOf(2).tabIndex).toBe(-1);
        });

        it('hands the controls to the item the focus moves to', () => {
            gather();

            cellOf(3).focus();

            expect([1, 2, 3, 4].map(key => reachable(key).every(Boolean))).toEqual([false, false, true, false]);
        });

        // A command run from a control inside an item takes the item away, its focus falling to nothing.
        const takeAway = key => {
            cellOf(key).closest('tr').remove();
            document.body.focus();
        };

        it('hands the focus of a control inside an item taken away to the item after it', () => {
            gather();
            controlsOf(2)[1].focus();

            takeAway(2);
            finishRender();

            expect(document.activeElement).toBe(cellOf(3));
        });

        it('hands the focus of a control inside the last item taken away to the item before it', () => {
            gather();
            controlsOf(4)[1].focus();

            takeAway(4);
            finishRender();

            expect(document.activeElement).toBe(cellOf(3));
        });

        it('hands the focus of a control inside the only item taken away to the first control of the empty state', () => {
            grid.querySelector('tbody').innerHTML = item(1);
            gather({ emptyStateSelector: '[data-empty-state]' });
            controlsOf(1)[1].focus();

            const tbody = grid.querySelector('tbody');
            takeAway(1);
            tbody.innerHTML = '<tr><td data-empty-state><p>No files</p><button class="add">Add Files</button></td></tr>';
            finishRender();

            expect(document.activeElement).toBe(grid.querySelector('.add'));
        });

        it('leaves a focus the reader moved elsewhere where it went', () => {
            const outside = document.createElement('button');
            document.body.append(outside);
            gather();
            controlsOf(2)[1].focus();

            outside.focus();
            takeAway(2);
            outside.focus();
            finishRender();

            expect(document.activeElement).toBe(outside);
        });

        // A dialog a control inside an item opened holds the focus while a command takes the item away, then closes and hands the
        // focus back to that control, which has gone.
        const confirmTakingAway = (key, control) => {
            const dialogControl = document.createElement('button');
            document.body.append(dialogControl);
            control.focus();
            dialogControl.focus();

            cellOf(key).closest('tr').remove();
            finishRender();
            dialogControl.remove();
            document.body.focus();

            return FocusHeirs.handOn(control);
        };

        it('hands the focus a dialog hands back to a control of an item taken away to the item after it', () => {
            gather();

            const isHandedOn = confirmTakingAway(2, controlsOf(2)[1]);

            expect(isHandedOn).toBe(true);
            expect(document.activeElement).toBe(cellOf(3));
            expect(cellOf(3).tabIndex).toBe(0);
        });

        it('hands the focus a dialog hands back to a control of the last item taken away to the item before it', () => {
            gather();

            const isHandedOn = confirmTakingAway(4, controlsOf(4)[1]);

            expect(isHandedOn).toBe(true);
            expect(document.activeElement).toBe(cellOf(3));
        });

        it('hands the focus a dialog hands back to a control of the only item taken away to the first control of the empty state', () => {
            grid.querySelector('tbody').innerHTML = item(1);
            gather({ emptyStateSelector: '[data-empty-state]' });
            const control = controlsOf(1)[1];
            const dialogControl = document.createElement('button');
            document.body.append(dialogControl);
            control.focus();
            dialogControl.focus();

            grid.querySelector('tbody').innerHTML = '<tr><td data-empty-state><p>No files</p><button class="add">Add Files</button></td></tr>';
            finishRender();
            dialogControl.remove();
            document.body.focus();
            const isHandedOn = FocusHeirs.handOn(control);

            expect(isHandedOn).toBe(true);
            expect(document.activeElement).toBe(grid.querySelector('.add'));
        });

        it('hands on nothing for a control of an item still drawn', () => {
            gather();
            const control = controlsOf(2)[1];
            control.focus();
            control.remove();

            const isHandedOn = FocusHeirs.handOn(control);

            expect(isHandedOn).toBe(false);
        });

        it('hands on nothing once disposed', () => {
            const selection = gather();
            const control = controlsOf(2)[1];
            control.focus();
            cellOf(2).closest('tr').remove();
            handles.splice(handles.indexOf(selection), 1);
            selection.dispose();

            const isHandedOn = FocusHeirs.handOn(control);

            expect(isHandedOn).toBe(false);
        });

        it('takes back nothing once disposed, letting go of the frame it would have taken the focus back in', () => {
            const selection = gather();
            controlsOf(2)[1].focus();
            takeAway(2);
            mutations.flush();
            const isTakingBack = frames.pending === 1;

            handles.splice(handles.indexOf(selection), 1);
            selection.dispose();
            frames.flush();

            expect(isTakingBack).toBe(true);
            expect(document.activeElement).toBe(document.body);
        });

        it('makes the item whose control takes the focus the one, its marker the tab stop', () => {
            gather();

            controlsOf(2)[0].focus();

            expect([1, 2, 3, 4].map(key => reachable(key).every(Boolean))).toEqual([false, true, false, false]);
            expect(cellOf(2).tabIndex).toBe(0);
        });

        it('takes the controls of an item a render adds out of the Tab sequence', () => {
            gather();

            const drawn = document.createElement('template');
            drawn.innerHTML = `<table><tbody>${item(5)}</tbody></table>`;
            grid.querySelector('tbody').append(drawn.content.querySelector('tr'));
            mutations.flush();

            expect(reachable(5)).toEqual([false, false, false]);
        });

        it('takes a control another item enables out of the Tab sequence', () => {
            controlsOf(3)[0].disabled = true;
            gather();

            controlsOf(3)[0].disabled = false;
            mutations.flush();

            expect(controlsOf(3)[0].tabIndex).toBe(-1);
        });

        it('gives each control back the tab index it had once let go', () => {
            controlsOf(2)[0].setAttribute('tabindex', '2');
            const handle = gather();

            handle.dispose();

            expect(controlsOf(2)[0].getAttribute('tabindex')).toBe('2');
            expect(controlsOf(3)[0].hasAttribute('tabindex')).toBe(false);
        });

        it('keeps the controls of the item each collection\'s tab stop holds in the Tab sequence, a tree\'s row beside a list\'s marker', () => {
            const container = document.createElement('div');
            const tree = document.createElement('div');
            tree.innerHTML = '<div data-item-root tabindex="-1"><button class="node-more">More</button></div><div data-item-root tabindex="0"><button class="node-more">More</button></div>';
            grid.before(container);
            container.append(tree, grid);
            attachSelection(container, { owner, itemRootSelector: '[data-item-root]', gathersControls: true });

            expect([...tree.querySelectorAll('.node-more')].map(control => control.tabIndex)).toEqual([-1, 0]);
            expect([1, 2, 3, 4].map(key => reachable(key).every(Boolean))).toEqual([true, false, false, false]);
        });

        it('leaves every item\'s controls in the Tab sequence while no item holds the tab stop', () => {
            gather({ selects: false });

            expect([1, 2, 3, 4].map(key => reachable(key).every(Boolean))).toEqual([true, true, true, true]);
        });

        it('presses the opener of an item\'s actions on Shift+F10 and the Menu key on its marker', () => {
            gather();
            const opener = controlsOf(1)[1];
            let presses = 0;
            opener.addEventListener('click', () => presses++);
            cellOf(1).focus();

            const shifted = press(cellOf(1), 'F10', { shiftKey: true });
            press(cellOf(1), 'ContextMenu');

            expect(presses).toBe(2);
            expect(shifted.defaultPrevented).toBe(true);
        });

        it('leaves the menu keys to a control inside the item', () => {
            gather();
            const opener = controlsOf(1)[1];
            let presses = 0;
            opener.addEventListener('click', () => presses++);
            const field = controlsOf(1)[2];
            field.focus();

            const event = press(field, 'F10', { shiftKey: true });

            expect(presses).toBe(0);
            expect(event.defaultPrevented).toBe(false);
        });

        it('takes the browser\'s own menu the key raises, and leaves the next to it', () => {
            gather();
            cellOf(1).focus();
            press(cellOf(1), 'F10', { shiftKey: true });

            const raised = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
            document.body.dispatchEvent(raised);
            const next = new MouseEvent('contextmenu', { bubbles: true, cancelable: true });
            document.body.dispatchEvent(next);

            expect(raised.defaultPrevented).toBe(true);
            expect(next.defaultPrevented).toBe(false);
        });

        it('brings the focus back to the marker once the actions hand it back to their opener', () => {
            gather();
            const opener = controlsOf(1)[1];
            const menu = document.createElement('button');
            document.body.append(menu);
            opener.addEventListener('click', () => menu.focus());
            cellOf(1).focus();

            press(cellOf(1), 'ContextMenu');
            opener.focus();

            expect(document.activeElement).toBe(cellOf(1));
        });

        it('leaves the focus on the opener once the reader has gone to another item', () => {
            gather();
            const opener = controlsOf(1)[1];
            cellOf(1).focus();

            press(cellOf(1), 'ContextMenu');
            cellOf(2).focus();
            controlsOf(1)[1].focus();

            expect(document.activeElement).toBe(opener);
        });
    });

    describe('across a packed layout', () => {
        const card = key => `<div class="card"><span data-row-key="${key}" tabindex="-1">Card</span></div>`;
        const pack = (columns, { width = 100, height = 100 } = {}) => {
            [...document.querySelectorAll('.card')].forEach((element, index) => {
                const left = (index % columns) * width;
                const top = Math.floor(index / columns) * height;
                element.getBoundingClientRect = () => ({ top, bottom: top + height, left, right: left + width, width, height, x: left, y: top });
            });
        };

        beforeEach(() => {
            document.body.innerHTML = `<div id="cards">${[1, 2, 3, 4, 5, 6].map(card).join('')}</div>`;
            grid = document.querySelector('#cards');
            pack(3);
        });

        it('moves to the card below on ArrowDown', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(2).focus();

            press(cellOf(2), 'ArrowDown');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 5, false);
        });

        it('moves to the card above on ArrowUp', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(6).focus();

            press(cellOf(6), 'ArrowUp');

            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 3, false);
        });

        it('moves along the row on ArrowRight and ArrowLeft', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(1).focus();

            press(cellOf(1), 'ArrowRight');
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 2, false);

            press(cellOf(2), 'ArrowLeft');
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 1, false);
        });

        it('stays put at the end of a row rather than wrapping', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(3).focus();

            const event = press(cellOf(3), 'ArrowRight');

            selected().not.toHaveBeenCalled();
            expect(event.defaultPrevented).toBe(false);
        });

        it('reaches the ends of the row on Home and End', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(5).focus();

            press(cellOf(5), 'Home');
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 4, false);

            press(cellOf(4), 'End');
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 6, false);
        });

        it("reads the ends of a row by the list's own direction", () => {
            grid.style.direction = 'rtl';
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(5).focus();

            press(cellOf(5), 'Home');
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 6, false);

            press(cellOf(6), 'End');
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 4, false);
        });

        it('leaves a sideways arrow alone in a single column', () => {
            pack(1);
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(2).focus();

            const event = press(cellOf(2), 'ArrowRight');

            selected().not.toHaveBeenCalled();
            expect(event.defaultPrevented).toBe(false);
        });

        it('reaches the ends of the whole list on Ctrl+Home and Ctrl+End, moving the focus alone', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            cellOf(5).focus();

            press(cellOf(5), 'Home', { ctrlKey: true });
            expect(document.activeElement).toBe(cellOf(1));

            press(cellOf(1), 'End', { ctrlKey: true });
            expect(document.activeElement).toBe(cellOf(6));
            selected().not.toHaveBeenCalled();
        });

        it('extends the range to the end of the whole list on Ctrl+Shift+End', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            click(cellOf(2));

            press(cellOf(2), 'End', { ctrlKey: true, shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleRangeSelectAsync', { value: [2, 3, 4, 5, 6] }, false);
        });

        it('moves the focus alone with Ctrl and Shift on an arrow, which reaches no end', () => {
            attachSelection(grid, { owner, itemSelector: '.card' });
            click(cellOf(1));

            press(cellOf(1), 'ArrowRight', { ctrlKey: true, shiftKey: true });

            expect(document.activeElement).toBe(cellOf(2));
            selected().toHaveBeenLastCalledWith('HandleSelectAsync', 1, false);
        });
    });

    describe('over an owner that seeks', () => {
        // Four items drawn out of a longer order, each carrying its position in it.
        const item = (key, position) => `<div class="item" data-item-position="${position}"><span data-row-key="${key}" tabindex="-1">Item</span></div>`;
        const options = () => ({ owner, itemSelector: '.item', positionAttribute: 'data-item-position', seeks: true });

        beforeEach(() => {
            document.body.innerHTML = `<div id="list">${[[1, 10], [2, 11], [3, 12], [4, 13]].map(([key, position]) => item(key, position)).join('')}</div>`;
            grid = document.querySelector('#list');
        });

        it('asks the owner for the last item on End, to select it', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            press(cellOf(2), 'End');

            selected().toHaveBeenLastCalledWith('HandleSeekAsync', 1, true, 'select', null);
        });

        it('asks for the first item on Ctrl+Home, to move the focus alone', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            press(cellOf(2), 'Home', { ctrlKey: true });

            selected().toHaveBeenLastCalledWith('HandleSeekAsync', 1, false, 'focus', null);
        });

        it('asks for the last item on Shift+End, to extend from the anchor by its position', () => {
            attachSelection(grid, options());
            click(cellOf(2));

            press(cellOf(2), 'End', { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleSeekAsync', 1, true, 'extend', 11);
        });

        it('joins a second End pressed while the first is still asked for', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            press(cellOf(2), 'End');
            press(cellOf(2), 'End');

            expect(owner.invokeMethodAsync.mock.calls.filter(([method]) => method === 'HandleSeekAsync')).toHaveLength(1);
        });

        it('asks again when the same end is pressed to select otherwise', () => {
            attachSelection(grid, options());
            click(cellOf(2));

            press(cellOf(2), 'End');
            press(cellOf(2), 'End', { shiftKey: true });

            expect(owner.invokeMethodAsync.mock.calls.filter(([method]) => method === 'HandleSeekAsync')).toEqual([
                ['HandleSeekAsync', 1, true, 'select', null],
                ['HandleSeekAsync', 2, true, 'extend', 11],
            ]);
        });

        it('asks again once the owner let a request go', () => {
            const handle = attachSelection(grid, options());
            cellOf(2).focus();

            press(cellOf(2), 'End');
            handle.cancelSeek();
            press(cellOf(2), 'End');

            expect(owner.invokeMethodAsync.mock.calls.filter(([method]) => method === 'HandleSeekAsync')).toHaveLength(2);
        });

        it('lands the focus on the item once the owner names it and it is drawn', () => {
            const handle = attachSelection(grid, options());
            cellOf(2).focus();
            press(cellOf(2), 'End');

            handle.focusItem(1, 99);
            grid.insertAdjacentHTML('beforeend', item(9, 99));
            mutations.flush();

            expect(document.activeElement).toBe(cellOf(9));
        });

        it('extends from the item it landed on, which a plain End anchors', () => {
            const handle = attachSelection(grid, options());
            cellOf(2).focus();
            press(cellOf(2), 'End');
            grid.insertAdjacentHTML('beforeend', item(9, 99));
            handle.focusItem(1, 99);

            press(cellOf(9), 'ArrowUp', { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleRangeSelectByPositionAsync', 99, 13, false);
        });

        it('lets go of an item asked for once the reader moves on', () => {
            const handle = attachSelection(grid, options());
            cellOf(2).focus();
            press(cellOf(2), 'End');

            press(cellOf(2), 'ArrowDown');
            handle.focusItem(1, 99);
            grid.insertAdjacentHTML('beforeend', item(9, 99));
            mutations.flush();

            expect(document.activeElement).toBe(cellOf(3));
        });

        it('lets go of an item still waiting to be drawn when the owner cancels it', () => {
            const handle = attachSelection(grid, options());
            cellOf(2).focus();
            press(cellOf(2), 'End');
            handle.focusItem(1, 99);

            handle.cancelSeek();
            grid.insertAdjacentHTML('beforeend', item(9, 99));
            mutations.flush();

            expect(document.activeElement).toBe(cellOf(2));
        });

        // A render drawing the focused item afresh: its element leaves, a new one takes its place, and the focus falls to nothing.
        const redraw = key => {
            const old = cellOf(key).closest('.item');
            const position = old.getAttribute('data-item-position');
            old.insertAdjacentHTML('afterend', item(key, position));
            old.querySelector('[data-row-key]').dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
            old.remove();
            document.body.focus();
        };

        it('takes the focus back onto an item a render drew afresh', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            redraw(2);
            finishRender();

            expect(document.activeElement).toBe(cellOf(2));
        });

        // A render taking the focused item's marker away, as one that can no longer take the focus draws none, leaving the item drawn.
        const unmark = key => {
            const marker = cellOf(key);
            marker.dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
            marker.remove();
            document.body.focus();
        };

        it('hands the focus to the next item that carries a marker when the focused one loses its own', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            unmark(2);
            finishRender();

            expect(document.activeElement).toBe(cellOf(3));
        });

        it('hands the focus to the previous item that carries a marker when the last one loses its own', () => {
            attachSelection(grid, options());
            cellOf(4).focus();

            unmark(4);
            finishRender();

            expect(document.activeElement).toBe(cellOf(3));
        });

        it('leaves the focus where a press sent it', () => {
            attachSelection(grid, options());
            cellOf(2).focus();

            document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }));
            redraw(2);
            finishRender();

            expect(document.activeElement).not.toBe(cellOf(2));
        });

        it.each([
            ['Tab', {}],
            ['Shift+Tab', { shiftKey: true }],
        ])('leaves the focus where %s sent it, out of the page', (_, modifiers) => {
            attachSelection(grid, options());
            cellOf(2).focus();

            // Past the page's last stop the focus goes to the browser, leaving the marker drawn and the page holding nothing.
            const tab = press(cellOf(2), 'Tab', modifiers);
            cellOf(2).blur();
            finishRender();

            expect(tab.defaultPrevented).toBe(false);
            expect(document.activeElement).toBe(document.body);
        });

        it('leaves Tab to a surface around the list that routes it', () => {
            const surface = document.createElement('div');
            grid.replaceWith(surface);
            surface.append(grid);
            let routed = false;
            handles.push(register(surface, { routes: [{ action: 'focus.next', bindings: [{ type: 'keydown', key: 'Tab' }], handle: () => { routed = true; } }] }));
            attachSelection(grid, options());
            cellOf(2).focus();

            press(cellOf(2), 'Tab');

            expect(routed).toBe(true);
        });

        // A non-focusable part of the page outside the list, where a press moves nothing the list owns.
        const elsewhere = () => {
            const paragraph = document.createElement('p');
            document.body.append(paragraph);

            return paragraph;
        };
        const pointer = (element, type, init) => element.dispatchEvent(new PointerEvent(type, { bubbles: true, cancelable: true, pointerId: 1, ...init }));

        it.each([
            ['a Tab', () => {
                press(cellOf(2), 'Tab');
                cellOf(2).dispatchEvent(new KeyboardEvent('keyup', { key: 'Tab', bubbles: true }));
            }],
            ['a press', () => click(elsewhere())],
            ['a secondary press', () => {
                const target = elsewhere();
                pointer(target, 'pointerdown', { button: 2 });
                pointer(target, 'pointerup', { button: 2 });
            }],
            ['a canceled press', () => {
                const target = elsewhere();
                pointer(target, 'pointerdown', { button: 0, pointerType: 'touch' });
                pointer(target, 'pointercancel', { button: 0, pointerType: 'touch' });
            }],
        ])('takes the focus back after %s that a host handled while keeping the focus where it was', (_, input) => {
            attachSelection(grid, options());
            cellOf(2).focus();

            input();
            redraw(2);
            finishRender();

            expect(document.activeElement).toBe(cellOf(2));
        });

        it('leaves the focus where a tap sent it, the tap moving it only after its release', () => {
            attachSelection(grid, options());
            cellOf(2).focus();
            const target = elsewhere();

            // The browser raises a tap's compatibility press, which moves the focus, between the release and the click.
            pointer(target, 'pointerdown', { button: 0, pointerType: 'touch' });
            pointer(target, 'pointerup', { button: 0, pointerType: 'touch' });
            cellOf(2).blur();
            target.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, detail: 1 }));
            finishRender();

            expect(document.activeElement).toBe(document.body);
        });

        it('extends a shift-click by position, so an anchor scrolled out of the page still counts', () => {
            attachSelection(grid, options());
            click(cellOf(1));
            cellOf(1).closest('.item').remove();

            click(cellOf(4), { shiftKey: true });

            selected().toHaveBeenLastCalledWith('HandleRangeSelectByPositionAsync', 10, 13, false);
        });
    });

    describe('activating', () => {
        it('activates a pressed item where the list does not select', () => {
            attachSelection(grid, { owner, selects: false });

            click(cellOf(2));

            selected().toHaveBeenLastCalledWith('HandleActivateAsync', 2);
        });

        it('activates on a double press where the list selects, the presses before it selecting', () => {
            attachSelection(grid, { owner });

            doubleClick(cellOf(3));

            selected().toHaveBeenNthCalledWith(1, 'HandleSelectAsync', 3, false);
            selected().toHaveBeenLastCalledWith('HandleActivateAsync', 3);
        });

        it('reads the token an item carries itself, for an item with no marker', () => {
            document.body.innerHTML = '<ul id="items"><li data-item="7"><span id="seven">Seven</span></li></ul>';
            attachSelection(document.querySelector('#items'), { owner, itemSelector: '[data-item]', itemKeyAttribute: 'data-item', selects: false });

            click(document.querySelector('#seven'));

            selected().toHaveBeenLastCalledWith('HandleActivateAsync', 7);
        });

        it('leaves a press on the item\'s own controls, and on a native control inside it, activating nothing', () => {
            document.body.innerHTML = '<ul id="items"><li data-item="7"><span data-item-control><span id="gutter">Box</span></span><button id="action">Act</button><span id="name">Seven</span></li></ul>';
            attachSelection(document.querySelector('#items'), { owner, itemSelector: '[data-item]', itemKeyAttribute: 'data-item', controlSelector: '[data-item-control]', selects: false });

            click(document.querySelector('#gutter'));
            click(document.querySelector('#action'));

            selected().not.toHaveBeenCalled();
        });

        it('activates the item whose marker holds the focus on Enter', () => {
            attachSelection(grid, { owner });
            cellOf(2).focus();

            const event = press(cellOf(2), 'Enter');

            selected().toHaveBeenLastCalledWith('HandleActivateAsync', 2);
            expect(event.defaultPrevented).toBe(true);
        });

        it('leaves Enter in a control inside an item to the control', () => {
            attachSelection(grid, { owner });
            const field = grid.querySelector('input[type="text"]');
            field.focus();

            const event = press(field, 'Enter');

            selected().not.toHaveBeenCalled();
            expect(event.defaultPrevented).toBe(false);
        });

        it('activates rather than selects where the list does not select, leaving the arrows alone', () => {
            attachSelection(grid, { owner, selects: false });
            cellOf(1).focus();

            click(cellOf(2));
            const moved = press(cellOf(1), 'ArrowDown');
            press(cellOf(1), 'Enter');

            expect(moved.defaultPrevented).toBe(false);
            expect(owner.invokeMethodAsync.mock.calls).toEqual([['HandleActivateAsync', 2], ['HandleActivateAsync', 1]]);
        });
    });

    it('stops responding once disposed', () => {
        const handle = attachSelection(grid, { owner });

        handle.dispose();
        click(cellOf(2));
        press(grid, 'ArrowDown');

        selected().not.toHaveBeenCalled();
    });
});
