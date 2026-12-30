import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach as attachAnchoredPopover } from '#browser/behaviors/AnchoredPopover.js';
import { FocusHeirs } from '#browser/focus/FocusHeirs.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { stubAnimationFrames, stubMutationObserver, stubResizeObserver } from '#support/platform.js';

// The popovers attached in a test, whose listeners on the window stay until they are disposed after it.
const handles = [];
const attach = (target, options) => {
    const handle = attachAnchoredPopover(target, options);
    handles.push(handle);

    return handle;
};

describe('AnchoredPopover', () => {
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;
    /** @type {ReturnType<typeof stubMutationObserver>} */
    let mutations;
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;
    /** @type {HTMLElement} */
    let anchor;
    /** @type {HTMLElement} */
    let popover;

    function setAnchorRect(rect) {
        anchor.getBoundingClientRect = () => rect;
    }

    function setPopupHeight(height) {
        Object.defineProperty(popover, 'offsetHeight', { value: height, configurable: true });
    }

    beforeEach(() => {
        resizes = stubResizeObserver();
        mutations = stubMutationObserver();
        frames = stubAnimationFrames();
        document.body.innerHTML = '<button id="anchor">Open</button><div id="popover"></div>';
        anchor = document.querySelector('#anchor');
        popover = document.querySelector('#popover');

        setAnchorRect({ top: 100, bottom: 130, left: 50, right: 90, width: 40, height: 30 });
        Object.defineProperty(popover, 'offsetWidth', { value: 200, configurable: true });
        setPopupHeight(150);

        vi.stubGlobal('innerWidth', 1024);
        vi.stubGlobal('innerHeight', 768);
        Object.defineProperty(document.documentElement, 'clientWidth', { value: 1024, configurable: true });
        popover.showPopover = vi.fn();
        popover.matches = () => false;
    });

    // The heirs a test registers, disposed after it.
    const registrations = [];

    afterEach(() => cleanUp(
        () => disposeEach(handles.splice(0)),
        () => disposeEach(registrations.splice(0)),
        () => resizes.restore(),
        () => mutations.restore(),
        () => frames.restore(),
        () => { delete document.documentElement.clientWidth; },
    ));

    describe('landing the focus as it opens', () => {
        const fill = () => {
            popover.innerHTML = `
                <input id="search" />
                <button role="menuitem" id="first">First</button>
                <button role="menuitem" id="off" disabled>Off</button>
                <button role="menuitem" id="last">Last</button>`;
        };

        it('focuses the first or the last of the controls it names as it shows, in the same task', () => {
            fill();
            const handle = attach(popover, { anchor, focusSelector: '[role="menuitem"]:not(:disabled)' });

            handle.open(anchor, 'first');
            const first = document.activeElement?.id;
            handle.close();
            handle.open(anchor, 'last');

            expect(first).toBe('first');
            expect(document.activeElement?.id).toBe('last');
        });

        it('reads no control past the first or the last it focuses, however many it holds', () => {
            popover.innerHTML = Array.from({ length: 50 }, (_, index) => `<button role="menuitem" id="item-${index}">Item ${index}</button>`).join('');
            const checked = [];

            for (const item of popover.querySelectorAll('[role="menuitem"]')) {
                item.checkVisibility = () => {
                    checked.push(item.id);

                    return true;
                };
            }

            const handle = attach(popover, { anchor, focusSelector: '[role="menuitem"]' });

            handle.open(anchor, 'first');
            const checkedForFirst = checked.splice(0);
            handle.close();
            handle.open(anchor, 'last');

            expect(checkedForFirst).toEqual(['item-0']);
            expect(checked).toEqual(['item-49']);
            expect(document.activeElement?.id).toBe('item-49');
        });

        it('focuses the first focusable control where it names none, and leaves the focus where it stands where no end is asked', () => {
            fill();
            anchor.focus();
            const handle = attach(popover, { anchor });

            handle.open(anchor);
            const unmoved = document.activeElement?.id;
            handle.close();
            handle.open(anchor, 'first');

            expect(unmoved).toBe('anchor');
            expect(document.activeElement?.id).toBe('search');
        });
    });

    describe('opening as it attaches', () => {
        it('shows the popover, lands the focus where the opening names and holds its trigger, in the attach', () => {
            popover.innerHTML = '<button id="first">First</button><button id="last">Last</button>';
            const handle = attach(popover, { anchor, opening: { trigger: anchor, focus: 'last' } });
            const focused = document.activeElement?.id;

            handle.close(true);

            expect(popover.showPopover).toHaveBeenCalledOnce();
            expect(focused).toBe('last');
            expect(document.activeElement?.id).toBe('anchor');
        });

        it('stays closed where no opening is given', () => {
            attach(popover, { anchor });

            expect(popover.showPopover).not.toHaveBeenCalled();
        });

        it('throws an opening that fails, ending hidden with nothing it observed or listened to', () => {
            const failure = new Error('The anchor could not be measured.');
            anchor.getBoundingClientRect = () => {
                throw failure;
            };
            let isShown = false;
            popover.showPopover = vi.fn(() => { isShown = true; });
            popover.hidePopover = vi.fn(() => { isShown = false; });
            popover.matches = selector => (selector === ':popover-open' ? isShown : Element.prototype.matches.call(popover, selector));
            const listened = vi.spyOn(globalThis, 'addEventListener');
            let signals;

            try {
                expect(() => attachAnchoredPopover(popover, { anchor, opening: { trigger: anchor } })).toThrow(failure);
            } finally {
                signals = listened.mock.calls.map(([, , options]) => options?.signal);
                listened.mockRestore();
            }

            expect(popover.showPopover).toHaveBeenCalledOnce();
            expect(isShown).toBe(false);
            expect(signals).not.toHaveLength(0);
            expect(signals.every(signal => signal?.aborted)).toBe(true);
            expect(resizes.latest().isConnected).toBe(false);
        });
    });

    it('places the popover below the anchor when it fits', () => {
        const handle = attach(popover, { anchor });

        handle.open();

        expect(popover.style.left).toBe('50px');
        expect(popover.style.top).toBe('134px');
    });

    it('places the popover above the anchor where asked and it fits', () => {
        setAnchorRect({ top: 400, bottom: 430, left: 50, right: 90, width: 40, height: 30 });
        const handle = attach(popover, { anchor, side: 'above' });

        handle.open();

        expect(popover.style.top).toBe('246px');
    });

    it('places a popover asked above below the anchor where there is no room above', () => {
        const handle = attach(popover, { anchor, side: 'above' });

        handle.open();

        expect(popover.style.top).toBe('134px');
    });

    it('centers the popover on the anchor where asked', () => {
        setAnchorRect({ top: 400, bottom: 430, left: 300, right: 340, width: 40, height: 30 });
        const handle = attach(popover, { anchor, align: 'center' });

        handle.open();

        expect(popover.style.left).toBe('220px');
    });

    it('publishes the anchor\'s inline size on the popover, again as the anchor widens', () => {
        const handle = attach(popover, { anchor });
        handle.open();
        const opened = popover.style.getPropertyValue('--forma-popover-anchor-inline-size');
        setAnchorRect({ top: 100, bottom: 130, left: 50, right: 370.4, width: 320.4, height: 30 });

        resizes.latest().deliver([{ target: popover }]);
        frames.flush();

        expect(opened).toBe('40px');
        expect(popover.style.getPropertyValue('--forma-popover-anchor-inline-size')).toBe('320px');
    });

    it('flips above the anchor when there is no room below', () => {
        setAnchorRect({ top: 700, bottom: 730, left: 50, right: 90, width: 40, height: 30 });
        const handle = attach(popover, { anchor });

        handle.open();

        expect(popover.style.top).toBe('546px');
    });

    it('mirrors the inline start for a right-to-left anchor', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 360, right: 400, width: 40, height: 30 });
        anchor.style.direction = 'rtl';
        const handle = attach(popover, { anchor, align: 'start' });

        handle.open();

        // The anchor's right edge minus the popover's width.
        expect(popover.style.left).toBe('200px');
    });

    // By default the popover extends toward the wider side of the viewport, whichever way the text runs.
    it('extends leftward from an anchor in the right half by default', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 900, right: 940, width: 40, height: 30 });
        const handle = attach(popover, { anchor });

        handle.open();

        expect(popover.style.left).toBe('740px');
    });

    it('extends rightward from a right-to-left anchor in the left half by default', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 360, right: 400, width: 40, height: 30 });
        anchor.style.direction = 'rtl';
        const handle = attach(popover, { anchor });

        handle.open();

        expect(popover.style.left).toBe('360px');
    });

    it('extends toward the reading start from an anchor at dead center', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 492, right: 532, width: 40, height: 30 });
        const leftToRight = attach(popover, { anchor });
        leftToRight.open();
        const leftToRightPosition = popover.style.left;
        leftToRight.close();

        anchor.style.direction = 'rtl';
        const rightToLeft = attach(popover, { anchor });
        rightToLeft.open();

        expect(leftToRightPosition).toBe('332px');
        expect(popover.style.left).toBe('492px');
    });

    it('lines the popover up with the anchor end edge when aligned to the end', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 360, right: 400, width: 40, height: 30 });
        const handle = attach(popover, { anchor, align: 'end' });

        handle.open();

        expect(popover.style.left).toBe('200px');
    });

    it('mirrors the end alignment for a right-to-left anchor', () => {
        anchor.style.direction = 'rtl';
        const handle = attach(popover, { anchor, align: 'end' });

        handle.open();

        // The reading-end edge is the anchor's left edge, so the popover starts there.
        expect(popover.style.left).toBe('50px');
    });

    it('clamps the inline start so the popover never opens off-screen', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 5, right: 45, width: 40, height: 30 });
        anchor.style.direction = 'rtl';
        const handle = attach(popover, { anchor, align: 'start' });

        handle.open();

        // The mirrored position, right minus width, is negative, so the gap floors it.
        expect(popover.style.left).toBe('4px');
    });

    it('recalculates position when the popover itself changes size after opening', () => {
        setAnchorRect({ top: 700, bottom: 730, left: 50, right: 90, width: 40, height: 30 });
        setPopupHeight(30);
        const handle = attach(popover, { anchor });
        handle.open();
        expect(popover.style.top).toBe('734px');

        setPopupHeight(200);
        resizes.latest().deliver([{ target: popover }]);
        frames.flush();

        expect(popover.style.top).toBe('496px');
    });

    describe('a rectangle anchor', () => {
        // A position in a field's text, as wide as nothing, in a field laid out in the context's direction.
        const caretAt = left => new DOMRect(left, 100, 0, 30);

        it('hangs from the rectangle as each placement measures it', () => {
            const measure = vi.fn(() => caretAt(360));
            const handle = attach(popover, { anchor: { measure, context: anchor }, align: 'start' });

            handle.open();

            expect(measure).toHaveBeenCalledTimes(1);
            expect(popover.style.left).toBe('360px');
            expect(popover.style.top).toBe('134px');
            expect(popover.style.getPropertyValue('--forma-popover-anchor-inline-size')).toBe('0px');
        });

        it('reads the direction of the element giving its context', () => {
            anchor.style.direction = 'rtl';
            const handle = attach(popover, { anchor: { measure: () => caretAt(360), context: anchor }, align: 'start' });

            handle.open();

            // The rectangle's right edge minus the popover's width.
            expect(popover.style.left).toBe('160px');
        });

        it('places the popover again on request, as the rectangle moves with nothing scrolled or resized', () => {
            let left = 360;
            const handle = attach(popover, { anchor: { measure: () => caretAt(left), context: anchor }, align: 'start' });
            handle.open();
            left = 420;
            handle.place();

            expect(popover.hasAttribute('data-forma-placed')).toBe(false);

            frames.flush();

            expect(popover.style.left).toBe('420px');
        });

        it('places nothing on request while closed', () => {
            const measure = vi.fn(() => caretAt(360));
            const handle = attach(popover, { anchor: { measure, context: anchor } });
            handle.open();
            handle.close();
            handle.place();

            expect(frames.pending).toBe(0);
            expect(measure).toHaveBeenCalledTimes(1);
        });
    });

    describe('marking where it stands', () => {
        const isPlaced = () => popover.hasAttribute('data-forma-placed');

        it('marks the popover placed once a placement has measured the size it was first laid out at', () => {
            const handle = attach(popover, { anchor });

            handle.open();
            const isPlacedAsShown = isPlaced();
            resizes.latest().deliver([{ target: popover }]);
            const isPlacedWhileWaiting = isPlaced();
            frames.flush();

            expect(isPlacedAsShown).toBe(false);
            expect(isPlacedWhileWaiting).toBe(false);
            expect(isPlaced()).toBe(true);
        });

        it('takes the mark away while it waits to be placed again, and gives it back once it is', () => {
            const handle = attach(popover, { anchor });
            handle.open();
            resizes.latest().deliver([{ target: popover }]);
            frames.flush();

            dispatchEvent(new Event('scroll'));
            const isPlacedWhileWaiting = isPlaced();
            frames.flush();

            expect(isPlacedWhileWaiting).toBe(false);
            expect(isPlaced()).toBe(true);
        });

        it('keeps the mark away from a placement measuring a size it wasn\'t laid out at, until it is laid out and placed at one', () => {
            const handle = attach(popover, { anchor });
            handle.open();
            resizes.latest().deliver([{ target: popover }]);

            setPopupHeight(200);
            frames.flush();
            const isPlacedAtAnotherSize = isPlaced();
            resizes.latest().deliver([{ target: popover }]);
            frames.flush();

            expect(isPlacedAtAnotherSize).toBe(false);
            expect(isPlaced()).toBe(true);
        });

        it('takes the mark away as it closes', () => {
            const handle = attach(popover, { anchor });
            handle.open();
            resizes.latest().deliver([{ target: popover }]);
            frames.flush();

            handle.close();

            expect(isPlaced()).toBe(false);
        });
    });

    it('stops observing once closed', () => {
        const handle = attach(popover, { anchor });
        handle.open();
        const observer = resizes.latest();

        handle.close();

        expect(observer.isConnected).toBe(false);
    });

    it('hides the popover once closed, so an element that stays in the document disappears', () => {
        popover.hidePopover = vi.fn();
        const handle = attach(popover, { anchor });
        handle.open();
        popover.matches = selector => selector === ':popover-open';

        handle.close();

        expect(popover.hidePopover).toHaveBeenCalledOnce();
    });

    it('does not hide a popover that is not showing', () => {
        popover.hidePopover = vi.fn();
        const handle = attach(popover, { anchor });

        handle.close();

        expect(popover.hidePopover).not.toHaveBeenCalled();
    });

    it('returns focus to the trigger on a close that asks for it while focus is inside', () => {
        popover.innerHTML = '<button id="inside">Inside</button>';
        const handle = attach(popover, { anchor });
        handle.open(anchor);
        popover.querySelector('#inside').focus();

        handle.close(true);

        expect(document.activeElement).toBe(anchor);
    });

    it('returns focus to the trigger on a close that asks for it while focus has fallen to the page', () => {
        popover.innerHTML = '<button id="inside">Inside</button>';
        const handle = attach(popover, { anchor });
        handle.open(anchor);
        popover.querySelector('#inside').focus();
        popover.querySelector('#inside').blur();

        handle.close(true);

        expect(document.activeElement).toBe(anchor);
    });

    it('hands the focus to the heir the surface that took the trigger away names on a close that asks for it', () => {
        document.body.insertAdjacentHTML('beforeend', '<button id="next">Next</button>');
        popover.innerHTML = '<button id="inside">Inside</button>';
        const handle = attach(popover, { anchor });
        handle.open(anchor);
        popover.querySelector('#inside').focus();
        registrations.push(FocusHeirs.register(element => {
            if (element !== anchor) {
                return false;
            }

            document.querySelector('#next').focus();
            return true;
        }));
        anchor.remove();

        handle.close(true);

        expect(document.activeElement.id).toBe('next');
    });

    it('leaves focus alone on a close that asks for it while focus is elsewhere', () => {
        document.body.insertAdjacentHTML('beforeend', '<button id="elsewhere">Elsewhere</button>');
        const handle = attach(popover, { anchor });
        handle.open(anchor);
        document.querySelector('#elsewhere').focus();

        handle.close(true);

        expect(document.activeElement.id).toBe('elsewhere');
    });

    it('leaves focus alone on a close that does not ask for it', () => {
        popover.innerHTML = '<button id="inside">Inside</button>';
        const handle = attach(popover, { anchor });
        handle.open(anchor);
        popover.querySelector('#inside').focus();

        handle.close();

        expect(document.activeElement.id).toBe('inside');
    });

    it('places the popover again when the direction changes while it is open, with nothing resized or scrolled', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 600, right: 640, width: 40, height: 30 });
        const handle = attach(popover, { anchor, align: 'start' });
        handle.open();
        expect(popover.style.left).toBe('600px');

        anchor.style.direction = 'rtl';
        mutations.latest().deliver([{ type: 'attributes', attributeName: 'dir', target: document.documentElement }]);
        frames.flush();

        expect(popover.style.left).toBe('440px');
    });

    it('reads the direction of the anchor itself over that of the document', () => {
        setAnchorRect({ top: 100, bottom: 130, left: 600, right: 640, width: 40, height: 30 });
        document.documentElement.style.direction = 'rtl';
        anchor.style.direction = 'ltr';

        try {
            attach(popover, { anchor, align: 'start' }).open();

            expect(popover.style.left).toBe('600px');
        } finally {
            document.documentElement.style.direction = '';
        }
    });

    it('watches every dir attribute while open, and stops once closed', () => {
        const handle = attach(popover, { anchor });
        handle.open();
        const observer = mutations.latest();
        expect(observer.targets).toEqual([document.documentElement]);

        handle.close();

        expect(observer.targets).toEqual([]);
        expect(observer.isConnected).toBe(false);
    });

    describe('measuring the part of the page the reader sees', () => {
        // The visual viewport a pinch zoom or a phone's keyboard leaves, standing for the window's own.
        function stubVisualViewport({ offsetLeft = 0, offsetTop = 0, width = 1024, height = 768 }) {
            const viewport = Object.assign(new EventTarget(), { offsetLeft, offsetTop, width, height });
            vi.stubGlobal('visualViewport', viewport);

            return viewport;
        }

        const room = () => popover.style.getPropertyValue('--forma-popover-available-block-size');

        // Content that caps its height at the room a placement publishes, as the library's lists do, at the height given where it has
        // the room.
        function setCappedPopupHeight(height) {
            Object.defineProperty(popover, 'offsetHeight', {
                get: () => (room() === '' ? height : Math.min(height, Number.parseFloat(room()))),
                configurable: true,
            });
        }

        it('publishes the room on the side it takes, clear of the anchor and the visible edge', () => {
            const handle = attach(popover, { anchor });

            handle.open();

            expect(popover.style.top).toBe('134px');
            expect(room()).toBe('630px');
        });

        it('flips above the anchor where a phone\'s keyboard leaves too little room below', () => {
            stubVisualViewport({ height: 400 });
            setAnchorRect({ top: 300, bottom: 330, left: 50, right: 90, width: 40, height: 30 });
            const handle = attach(popover, { anchor });

            handle.open();

            expect(popover.style.top).toBe('146px');
            expect(room()).toBe('292px');
        });

        it('measures the room from the visual viewport\'s offsets, taking the side with more where it fits on neither', () => {
            stubVisualViewport({ offsetLeft: 0, offsetTop: 200, width: 1024, height: 300 });
            setAnchorRect({ top: 330, bottom: 360, left: 50, right: 90, width: 40, height: 30 });
            const handle = attach(popover, { anchor });

            handle.open();

            expect(popover.style.top).toBe('364px');
            expect(room()).toBe('132px');
        });

        it('stands above the anchor at the height its content caps itself at, in the placement that publishes the room', () => {
            setCappedPopupHeight(300);
            stubVisualViewport({ height: 400 });
            setAnchorRect({ top: 220, bottom: 250, left: 50, right: 90, width: 40, height: 30 });
            const handle = attach(popover, { anchor });

            handle.open();

            // Above has 212 pixels of room and below 142, so the popover takes the room above, its top the visible edge's gap.
            expect(popover.style.top).toBe('4px');
            expect(room()).toBe('212px');
        });

        it('keeps the side asked for where content that doesn\'t cap itself fits on neither', () => {
            setPopupHeight(300);
            stubVisualViewport({ height: 400 });
            setAnchorRect({ top: 220, bottom: 250, left: 50, right: 90, width: 40, height: 30 });
            const handle = attach(popover, { anchor });

            handle.open();

            expect(popover.style.top).toBe('254px');
            expect(room()).toBe('142px');
        });

        it('chooses its side by its content\'s own height as it opens again, whatever room it was capped at before', () => {
            setCappedPopupHeight(250);
            const viewport = stubVisualViewport({ height: 400 });
            setAnchorRect({ top: 100, bottom: 162, left: 50, right: 90, width: 40, height: 62 });
            const handle = attach(popover, { anchor });
            handle.open();
            const cappedRoom = room();
            handle.close();

            viewport.height = 800;
            setAnchorRect({ top: 500, bottom: 562, left: 50, right: 90, width: 40, height: 62 });
            handle.open();

            // Capped at 230 pixels below as it first opened, the content takes its whole height above, where it now fits.
            expect(cappedRoom).toBe('230px');
            expect(popover.style.top).toBe('246px');
            expect(room()).toBe('492px');
        });

        it('moves to the side its content fits whole on as its anchor moves while it is open', () => {
            setCappedPopupHeight(250);
            const viewport = stubVisualViewport({ height: 400 });
            setAnchorRect({ top: 100, bottom: 162, left: 50, right: 90, width: 40, height: 62 });
            const handle = attach(popover, { anchor });
            handle.open();

            viewport.height = 800;
            setAnchorRect({ top: 500, bottom: 562, left: 50, right: 90, width: 40, height: 62 });
            viewport.dispatchEvent(new Event('resize'));
            frames.flush();

            expect(popover.style.top).toBe('246px');
            expect(room()).toBe('492px');
        });

        describe('laying its content out again with no room published', () => {
            // A layout with no room published lays capped content out at its whole height, which costs a layout of all of it, and in
            // WebKit and Firefox pulls a scrolled list back to the top of the shorter range it then has.
            let uncappedReads;

            beforeEach(() => {
                uncappedReads = 0;
                Object.defineProperty(popover, 'offsetHeight', {
                    get: () => {
                        uncappedReads += room() === '' ? 1 : 0;

                        return room() === '' ? 250 : Math.min(250, Number.parseFloat(room()));
                    },
                    configurable: true,
                });
                popover.innerHTML = '<div id="rows"></div>';
                stubVisualViewport({ height: 400 });
                setAnchorRect({ top: 100, bottom: 162, left: 50, right: 90, width: 40, height: 62 });
            });

            // Opens the popover, capped at the 230 pixels below its anchor, and counts the reads of its height from then on.
            function open() {
                attach(popover, { anchor }).open();
                uncappedReads = 0;
            }

            // Scrolls the element given before its scroll event comes, and places the popover again as the window resizes.
            function scrollAndPlaceAgain(scrolled) {
                Object.defineProperty(scrolled, 'scrollTop', { value: 80, configurable: true });
                dispatchEvent(new Event('resize'));
                frames.flush();
            }

            it('leaves its content capped once something in it stands scrolled, so nothing in it scrolls back', () => {
                open();

                scrollAndPlaceAgain(popover.querySelector('#rows'));

                expect(uncappedReads).toBe(0);
                expect(popover.style.top).toBe('166px');
                expect(room()).toBe('230px');
            });

            it('reads what an open shadow root in its content holds', () => {
                popover.innerHTML = '<div id="host"></div>';
                const shadow = popover.querySelector('#host').attachShadow({ mode: 'open' });
                shadow.innerHTML = '<div id="rows"></div>';
                open();

                scrollAndPlaceAgain(shadow.querySelector('#rows'));

                expect(uncappedReads).toBe(0);
            });

            it('does so only once its content can have changed, never as the page scrolls', () => {
                open();
                const content = mutations.instances.find(observer => observer.targets.includes(popover));

                dispatchEvent(new Event('scroll'));
                frames.flush();
                content.deliver([{ type: 'attributes', attributeName: 'style', target: popover }]);
                frames.flush();
                const readsAsPlaced = uncappedReads;
                content.deliver([{ type: 'childList', target: popover.querySelector('#rows') }]);
                frames.flush();

                expect(readsAsPlaced).toBe(0);
                expect(uncappedReads).toBe(1);
            });

            it('takes a resize to the size its placement measured for no change of its content', () => {
                let width = 200;
                Object.defineProperty(popover, 'offsetWidth', { get: () => width, configurable: true });
                open();

                resizes.latest().deliver([{ target: popover }]);
                frames.flush();
                const readsAtPlacedSize = uncappedReads;
                width = 240;
                resizes.latest().deliver([{ target: popover }]);
                frames.flush();

                expect(readsAtPlacedSize).toBe(0);
                expect(uncappedReads).toBe(1);
            });

            it('does so as a font finishes loading', () => {
                const fonts = new EventTarget();
                Object.defineProperty(document, 'fonts', { value: fonts, configurable: true });

                try {
                    open();

                    fonts.dispatchEvent(new Event('loadingdone'));
                    frames.flush();

                    expect(uncappedReads).toBe(1);
                } finally {
                    delete document.fonts;
                }
            });
        });

        it('takes the side its content fits whole on as the content grows past its room while nothing in it is scrolled', () => {
            let contentHeight = 120;
            Object.defineProperty(popover, 'offsetHeight', {
                get: () => (room() === '' ? contentHeight : Math.min(contentHeight, Number.parseFloat(room()))),
                configurable: true,
            });
            stubVisualViewport({ height: 600 });
            setAnchorRect({ top: 408, bottom: 450, left: 50, right: 90, width: 40, height: 42 });
            const handle = attach(popover, { anchor });
            handle.open();
            const topAsOpened = popover.style.top;

            contentHeight = 242;
            resizes.latest().deliver([{ target: popover }]);
            frames.flush();

            // Opened below with 142 pixels of room, the content grows past them and takes its whole height in the 400 above.
            expect(topAsOpened).toBe('454px');
            expect(popover.style.top).toBe('162px');
            expect(room()).toBe('400px');
        });

        it('keeps a popover wider than the visual viewport in its place in the window as the reader pans', () => {
            const viewport = stubVisualViewport({ offsetLeft: 500, offsetTop: 0, width: 150, height: 768 });
            setAnchorRect({ top: 100, bottom: 130, left: 520, right: 560, width: 40, height: 30 });
            const handle = attach(popover, { anchor, align: 'start' });
            handle.open();
            const leftBeforePan = popover.style.left;

            viewport.offsetLeft = 600;
            viewport.dispatchEvent(new Event('scroll'));
            frames.flush();

            expect(leftBeforePan).toBe('520px');
            expect(popover.style.left).toBe('520px');
        });

        it('keeps a popover wider than the visual viewport against its anchor\'s reading start in right-to-left text as the reader pans', () => {
            const viewport = stubVisualViewport({ offsetLeft: 500, offsetTop: 0, width: 150, height: 768 });
            setAnchorRect({ top: 100, bottom: 130, left: 520, right: 560, width: 40, height: 30 });
            anchor.style.direction = 'rtl';
            const handle = attach(popover, { anchor, align: 'start' });
            handle.open();
            const leftBeforePan = popover.style.left;

            viewport.offsetLeft = 600;
            viewport.dispatchEvent(new Event('scroll'));
            frames.flush();

            expect(leftBeforePan).toBe('360px');
            expect(popover.style.left).toBe('360px');
        });

        it('keeps the inline start inside the visual viewport a pinch zoom panned', () => {
            stubVisualViewport({ offsetLeft: 500, offsetTop: 0, width: 400, height: 768 });
            setAnchorRect({ top: 100, bottom: 130, left: 450, right: 490, width: 40, height: 30 });
            const handle = attach(popover, { anchor, align: 'start' });

            handle.open();

            expect(popover.style.left).toBe('504px');
        });

        it('extends toward the wider side of the visual viewport by default', () => {
            stubVisualViewport({ width: 400 });
            setAnchorRect({ top: 100, bottom: 130, left: 300, right: 340, width: 40, height: 30 });
            const handle = attach(popover, { anchor });

            handle.open();

            // The anchor stands in the visual viewport's right half, though in the window's left.
            expect(popover.style.left).toBe('140px');
        });

        it('places the popover again as the visual viewport resizes or scrolls, with the window unchanged', () => {
            const viewport = stubVisualViewport({});
            setAnchorRect({ top: 300, bottom: 330, left: 50, right: 90, width: 40, height: 30 });
            const handle = attach(popover, { anchor });
            handle.open();

            viewport.height = 400;
            viewport.dispatchEvent(new Event('resize'));
            frames.flush();
            const topAfterResize = popover.style.top;
            viewport.offsetTop = 200;
            viewport.dispatchEvent(new Event('scroll'));
            frames.flush();

            expect(topAfterResize).toBe('146px');
            // Panned down by 200, the visible area holds 262 pixels of room below the anchor and 92 above it.
            expect(popover.style.top).toBe('334px');
        });

        it('stops listening to the visual viewport once closed', () => {
            const viewport = stubVisualViewport({});
            const handle = attach(popover, { anchor });
            handle.open();

            handle.close();
            viewport.dispatchEvent(new Event('resize'));

            expect(frames.pending).toBe(0);
        });
    });

    it('repositions when the browser window scrolls or resizes', () => {
        const handle = attach(popover, { anchor });
        handle.open();

        setAnchorRect({ top: 700, bottom: 730, left: 50, right: 90, width: 40, height: 30 });
        dispatchEvent(new Event('scroll'));
        frames.flush();

        expect(popover.style.top).toBe('546px');
    });
});


describe('AnchoredPopover keeping focus', () => {
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;
    /** @type {ReturnType<typeof stubMutationObserver>} */
    let mutations;
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;

    beforeEach(() => {
        resizes = stubResizeObserver();
        mutations = stubMutationObserver();
        frames = stubAnimationFrames();
        document.body.innerHTML = '<button id="anchor">Open</button><div id="popover"><button id="one">One</button><button id="two">Two</button><button id="three">Three</button></div><button id="after">After</button>';
    });

    function tab(shiftKey = false) {
        const event = new KeyboardEvent('keydown', { key: 'Tab', shiftKey, bubbles: true, cancelable: true });
        document.activeElement.dispatchEvent(event);

        return event;
    }

    afterEach(() => cleanUp(
        () => disposeEach(handles.splice(0)),
        () => resizes.restore(),
        () => mutations.restore(),
        () => frames.restore(),
    ));

    it('moves Tab between the popover controls and wraps at the end', () => {
        const handle = attach(document.querySelector('#popover'), { anchor: document.querySelector('#anchor'), keepsFocus: true });
        handle.open();
        document.querySelector('#three').focus();

        const event = tab();

        expect(document.activeElement.id).toBe('one');
        expect(event.defaultPrevented).toBe(true);
    });

    it('moves Shift+Tab back and wraps at the start', () => {
        const handle = attach(document.querySelector('#popover'), { anchor: document.querySelector('#anchor'), keepsFocus: true });
        handle.open();
        document.querySelector('#one').focus();

        tab(true);

        expect(document.activeElement.id).toBe('three');
    });

    it('leaves Tab to the page when the popover does not keep focus', () => {
        const handle = attach(document.querySelector('#popover'), { anchor: document.querySelector('#anchor') });
        handle.open();
        document.querySelector('#three').focus();

        const event = tab();

        expect(event.defaultPrevented).toBe(false);
    });
});
