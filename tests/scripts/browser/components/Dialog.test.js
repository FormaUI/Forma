import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach } from '#browser/components/Dialog.js';
import { FocusHeirs } from '#browser/focus/FocusHeirs.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { stubAnimationFrames } from '#support/platform.js';

describe('Dialog', () => {
    /** @type {HTMLDialogElement} */
    let dialog;
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;

    // The heirs a test registers, disposed after it.
    const registrations = [];

    beforeEach(() => {
        frames = stubAnimationFrames();
        document.body.innerHTML = '<dialog><p>Body</p></dialog>';
        dialog = document.querySelector('dialog');
    });

    // A frame the dialog asked for and the test didn't run is dropped with the stub.
    afterEach(() => cleanUp(
        () => disposeEach(registrations.splice(0)),
        () => frames.restore(),
    ));

    const pressOn = target => target.dispatchEvent(new Event('pointerdown', { bubbles: true }));

    const clickScrim = () => {
        pressOn(dialog);
        dialog.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    };

    it('opens the dialog as a modal', () => {
        const handle = attach(dialog);

        handle.open();

        expect(dialog.open).toBe(true);
    });

    it('closes the dialog', () => {
        const handle = attach(dialog);
        handle.open();

        handle.close();

        expect(dialog.open).toBe(false);
    });

    it('focuses the first control inside the part asked for', () => {
        document.body.innerHTML = '<dialog><header><button id="close">Close</button></header><div class="body"><input id="url"><input id="text"></div></dialog>';
        dialog = document.querySelector('dialog');
        const handle = attach(dialog);

        handle.open({ focusWithin: '.body' });

        expect(document.activeElement.id).toBe('url');
    });

    it('leaves focus where the browser put it when the part has no control', () => {
        document.body.innerHTML = '<dialog><header><button id="close">Close</button></header><div class="body"><p>Body</p></div></dialog>';
        dialog = document.querySelector('dialog');
        const handle = attach(dialog);
        dialog.querySelector('#close').focus();

        handle.open({ focusWithin: '.body' });

        expect(document.activeElement.id).toBe('close');
    });

    it('closes on a scrim click when asked', () => {
        const handle = attach(dialog);
        handle.open({ closeOnScrimClick: true });

        clickScrim();

        expect(dialog.open).toBe(false);
    });

    it('leaves a click that began as a press on the content and ended beside it alone', () => {
        const handle = attach(dialog);
        handle.open({ closeOnScrimClick: true });

        pressOn(dialog.querySelector('p'));
        dialog.dispatchEvent(new MouseEvent('click', { bubbles: true }));

        expect(dialog.open).toBe(true);
    });

    it('leaves a click on the content alone', () => {
        const handle = attach(dialog);
        handle.open({ closeOnScrimClick: true });

        dialog.querySelector('p').dispatchEvent(new MouseEvent('click', { bubbles: true }));

        expect(dialog.open).toBe(true);
    });

    it('leaves a scrim click alone while the dialog is busy, and closes on one once it is no longer', () => {
        const handle = attach(dialog);
        handle.open({ closeOnScrimClick: true });
        dialog.setAttribute('aria-busy', 'true');

        clickScrim();
        const isOpenWhileBusy = dialog.open;
        dialog.removeAttribute('aria-busy');
        clickScrim();

        expect([isOpenWhileBusy, dialog.open]).toEqual([true, false]);
    });

    it('closes on a scrim click when asked, however often it was opened since', () => {
        const handle = attach(dialog);
        handle.open({ closeOnScrimClick: true });
        handle.open({ closeOnScrimClick: true });

        clickScrim();

        expect(dialog.open).toBe(false);
    });

    it('ignores a scrim click when not asked', () => {
        const handle = attach(dialog);
        handle.open();

        clickScrim();

        expect(dialog.open).toBe(true);
    });

    // The dialog closing itself, as Escape or a method="dialog" form does, bypasses the handle's close().
    it('closes once on a scrim click after the dialog closed itself and reopened', () => {
        const handle = attach(dialog);
        const close = vi.spyOn(dialog, 'close');

        handle.open({ closeOnScrimClick: true });
        dialog.close();
        handle.open({ closeOnScrimClick: true });
        close.mockClear();
        clickScrim();

        expect(close).toHaveBeenCalledTimes(1);
    });

    it('stops closing on a scrim click once disposed', () => {
        const handle = attach(dialog);
        handle.open({ closeOnScrimClick: true });

        handle.dispose();
        clickScrim();

        expect(dialog.open).toBe(true);
    });

    describe('handing the focus back', () => {
        // The dialog closing, its close event delivered, the focus left on nothing, as the browser leaves it where it can't hand it
        // back, and the frame after.
        const closeOnto = (handle, focus = () => document.body.focus()) => {
            handle.close();
            dialog.dispatchEvent(new Event('close'));
            focus();
            frames.flush();
        };

        it('hands the focus back to the element that held it as the dialog opened', () => {
            document.body.insertAdjacentHTML('afterbegin', '<button id="opener">Rename</button>');
            const opener = document.querySelector('#opener');
            opener.focus();
            const handle = attach(dialog);
            handle.open();

            closeOnto(handle);

            expect(document.activeElement).toBe(opener);
        });

        it('hands the focus to the nearest ancestor that can take it once a menu holding the opener has gone', () => {
            document.body.insertAdjacentHTML('afterbegin', '<div id="item" tabindex="-1"><div popover><button id="rename">Rename</button></div></div>');
            document.querySelector('#rename').focus();
            const handle = attach(dialog);
            handle.open();
            document.querySelector('[popover]').remove();

            closeOnto(handle);

            expect(document.activeElement).toBe(document.querySelector('#item'));
        });

        it('hands the focus back from a control of the closed dialog still holding it, as WebKit leaves it', () => {
            dialog.innerHTML = '<input id="name" />';
            document.body.insertAdjacentHTML('afterbegin', '<div id="item" tabindex="-1"><div popover><button id="rename">Rename</button></div></div>');
            document.querySelector('#rename').focus();
            const handle = attach(dialog);
            handle.open();
            document.querySelector('[popover]').remove();

            closeOnto(handle, () => document.querySelector('#name').focus());

            expect(document.activeElement).toBe(document.querySelector('#item'));
        });

        it('leaves the focus in the dialog once it opens again', () => {
            dialog.innerHTML = '<input id="name" />';
            document.body.insertAdjacentHTML('afterbegin', '<button id="opener">Rename</button>');
            document.querySelector('#opener').focus();
            const handle = attach(dialog);
            handle.open();

            closeOnto(handle, () => {
                handle.open();
                document.querySelector('#name').focus();
            });

            expect(document.activeElement).toBe(document.querySelector('#name'));
        });

        it('hands the focus back once disposed after its owner took it away while open', () => {
            document.body.insertAdjacentHTML('afterbegin', '<div id="item" tabindex="-1"><div popover><button id="rename">Rename</button></div></div>');
            document.querySelector('#rename').focus();
            const handle = attach(dialog);
            handle.open();
            document.querySelector('[popover]').remove();
            dialog.remove();

            handle.dispose();
            document.body.focus();
            frames.flush();

            expect(document.activeElement).toBe(document.querySelector('#item'));
        });

        it('hands the focus to the heir the surface that took the opener away names', () => {
            document.body.insertAdjacentHTML('afterbegin', '<div id="list"><div id="item" tabindex="-1"><button id="delete">Delete</button></div><button id="next">Next</button></div>');
            const item = document.querySelector('#item');
            registrations.push(FocusHeirs.register(element => {
                if (item.isConnected || !item.contains(element)) {
                    return false;
                }

                document.querySelector('#next').focus();
                return true;
            }));
            document.querySelector('#delete').focus();
            const handle = attach(dialog);
            handle.open();
            item.remove();

            closeOnto(handle);

            expect(document.activeElement).toBe(document.querySelector('#next'));
        });

        it('leaves a focus that has gone somewhere where it went', () => {
            document.body.insertAdjacentHTML('afterbegin', '<button id="opener">Rename</button><input id="elsewhere" />');
            document.querySelector('#opener').focus();
            const handle = attach(dialog);
            handle.open();

            closeOnto(handle, () => document.querySelector('#elsewhere').focus());

            expect(document.activeElement).toBe(document.querySelector('#elsewhere'));
        });
    });

    describe('handing the focus to the element its owner names', () => {
        // The opener focused and the dialog open over it, with a control of its own holding the focus.
        const openOverOpener = () => {
            document.body.insertAdjacentHTML('afterbegin', '<button id="opener">Insert</button><div id="editor" tabindex="0"></div>');
            document.querySelector('#opener').focus();
            dialog.insertAdjacentHTML('beforeend', '<input id="field" />');
            const handle = attach(dialog);
            handle.open();
            dialog.querySelector('#field').focus();

            return handle;
        };

        it('closes the dialog with the focus on the element named, none other outside the dialog taking it first', () => {
            const handle = openOverOpener();
            const editor = document.querySelector('#editor');
            const focused = [];
            const record = event => focused.push(event.target.id);
            document.addEventListener('focusin', record, true);
            registrations.push({ dispose: () => document.removeEventListener('focusin', record, true) });

            handle.close(editor);
            dialog.dispatchEvent(new Event('close'));
            frames.flush();

            expect({ isOpen: dialog.open, active: document.activeElement, focused }).toEqual({ isOpen: false, active: editor, focused: ['editor'] });
        });

        it('keeps the dialog where it stood in the document', () => {
            const handle = openOverOpener();
            const next = document.createElement('p');
            dialog.after(next);

            handle.close(document.querySelector('#editor'));

            expect({ isConnected: dialog.isConnected, nextSibling: dialog.nextElementSibling }).toEqual({ isConnected: true, nextSibling: next });
        });

        it('hands the focus to the element named once its owner took the dialog away', () => {
            const handle = openOverOpener();
            const editor = document.querySelector('#editor');
            dialog.remove();

            handle.close(editor);
            handle.dispose();
            frames.flush();

            expect(document.activeElement).toBe(editor);
        });

        it.each([
            ['isn\'t in the document, so it can\'t take the focus', () => document.createElement('button')],
            ['is disabled', () => {
                document.body.insertAdjacentHTML('beforeend', '<button id="target" disabled>Go</button>');
                return document.querySelector('#target');
            }],
        ])('closes the dialog and hands the focus back to what opened it where the element named %s', (_, createTarget) => {
            const handle = openOverOpener();

            handle.close(createTarget());
            dialog.dispatchEvent(new Event('close'));
            frames.flush();

            expect({ isOpen: dialog.open, active: document.activeElement?.id }).toEqual({ isOpen: false, active: 'opener' });
        });

        it('closes the dialog, hands the focus back to what opened it and throws where what is named isn\'t an element', () => {
            const handle = openOverOpener();

            expect(() => handle.close(document.createTextNode('editor'))).toThrow(TypeError);
            dialog.dispatchEvent(new Event('close'));
            frames.flush();

            expect({ isOpen: dialog.open, active: document.activeElement?.id }).toEqual({ isOpen: false, active: 'opener' });
        });
    });
});
