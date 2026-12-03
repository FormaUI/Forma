import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach } from '#browser/components/Virtualize.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { fakeOwner } from '#support/owner.js';
import { sizeScroller, stubAnimationFrames, stubMutationObserver, stubResizeObserver } from '#support/platform.js';

describe('Virtualize', () => {
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;
    /** @type {ReturnType<typeof stubMutationObserver>} */
    let drawings;
    /** @type {ReturnType<typeof fakeOwner>} */
    let owner;
    /** @type {HTMLElement} */
    let scroller;
    /** @type {HTMLElement} */
    let start;

    const handles = [];
    const attachList = (overrides = {}) => {
        const handle = attach(start, { owner, spacerAttribute: 'data-virtualize-spacer', ...overrides });
        handles.push(handle);

        return handle;
    };

    // The scroller stands 100px down the page with a 300px viewport onto 2,000px of list, scrolled 400px into it, past its start.
    const place = (element, top, height) => {
        element.getBoundingClientRect = () => ({ top, bottom: top + height, height, left: 0, right: 200, width: 200, x: 0, y: top });
    };

    beforeEach(() => {
        frames = stubAnimationFrames();
        resizes = stubResizeObserver();
        drawings = stubMutationObserver();
        owner = fakeOwner();
        document.body.innerHTML = `
            <div id="scroller" style="overflow-y: auto">
                <div id="list">
                    <div id="start" data-virtualize-spacer="start"></div>
                    <div class="item" id="first">First</div>
                    <div class="item" id="second">Second</div>
                    <div data-virtualize-spacer="gap"></div>
                    <div class="item" id="third">Third</div>
                    <div data-virtualize-spacer="end"></div>
                </div>
            </div>`;
        scroller = document.querySelector('#scroller');
        start = document.querySelector('#start');
        sizeScroller(scroller, { clientHeight: 300, scrollHeight: 2000, clientTop: 0, scrollTop: 400 });
        place(scroller, 100, 300);
        place(start, -300, 0);
        place(document.querySelector('#first'), -300, 20);
        place(document.querySelector('#second'), -280, 20);
        place(document.querySelector('#third'), 460, 40);
    });

    afterEach(() => cleanUp(
        () => disposeEach(handles.splice(0)),
        () => frames.restore(),
        () => resizes.restore(),
        () => drawings.restore(),
    ));

    it('reports how far the viewport has scrolled into the list, its height and the room an item drawn takes', () => {
        attachList();

        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleViewportAsync', 400, 300, 20);
    });

    it('counts the space between two items as part of the room an item takes', () => {
        place(document.querySelector('#second'), -268, 20);

        attachList();
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleViewportAsync', 400, 300, 32);
    });

    it('measures the items by their own heights where no two drawn items stand together', () => {
        document.querySelector('#second').remove();

        attachList();
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleViewportAsync', 400, 300, 30);
    });

    // The list drawn again with other items, a hundred pixels apart, where it stood with items twenty apart.
    const drawOtherItems = () => {
        const list = document.querySelector('#list');
        list.querySelectorAll('.item').forEach(item => item.remove());
        const end = list.querySelector('[data-virtualize-spacer=end]');

        [-300, -200, -100].forEach(top => {
            const item = document.createElement('div');
            item.className = 'item';
            list.insertBefore(item, end);
            place(item, top, 100);
        });
    };

    const sizeList = width => {
        document.querySelector('#list').getBoundingClientRect = () => ({ top: -300, bottom: 0, height: 300, left: 0, right: width, width, x: 0, y: -300 });
    };

    it('keeps the size it measured through a render that only changes which items are drawn', () => {
        attachList();
        frames.flush();

        drawOtherItems();
        drawings.latest().deliver([]);
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledTimes(1);
    });

    it('measures again once the list is scrolled', () => {
        attachList();
        frames.flush();
        drawOtherItems();

        place(start, -350, 0);
        scroller.dispatchEvent(new Event('scroll'));
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenLastCalledWith('HandleViewportAsync', 450, 300, 100);
    });

    it('measures again once the list changes its width', () => {
        sizeList(200);
        attachList();
        frames.flush();
        drawOtherItems();

        sizeList(320);
        resizes.latest().deliver([]);
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenLastCalledWith('HandleViewportAsync', 400, 300, 100);
    });

    it('measures again once an item that stays drawn changes its height', () => {
        attachList();
        frames.flush();

        place(document.querySelector('#first'), -300, 32);
        place(document.querySelector('#second'), -268, 20);
        resizes.latest().deliver([]);
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenLastCalledWith('HandleViewportAsync', 400, 300, 32);
    });

    it('reports once a frame however many changes arrive in it', () => {
        attachList();
        frames.flush();

        place(start, -350, 0);
        scroller.dispatchEvent(new Event('scroll'));
        scroller.dispatchEvent(new Event('scroll'));
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledTimes(2);
        expect(owner.invokeMethodAsync).toHaveBeenLastCalledWith('HandleViewportAsync', 450, 300, 20);
    });

    it('stays quiet through a change that moves nothing it reports', () => {
        attachList();
        frames.flush();

        resizes.latest().deliver([]);
        drawings.latest().deliver([]);
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledTimes(1);
    });

    it('scrolls at once so the point asked for stands at the top of the viewport', () => {
        const handle = attachList();
        scroller.scrollTo = vi.fn();

        handle.scrollTo(1000);

        expect(scroller.scrollTo).toHaveBeenCalledWith({ top: 1000, behavior: 'instant' });
    });

    it('brings a drawn item into view by the least scroll, and says whether it is in view', () => {
        const handle = attachList();
        const third = document.querySelector('#third');
        third.scrollIntoView = vi.fn(() => place(third, 360, 40));

        const inView = handle.reveal(2, 'nearest');

        expect(third.scrollIntoView).toHaveBeenCalledWith({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
        expect(inView).toBe(true);
    });

    it('aligns a drawn item to the top when asked', () => {
        const handle = attachList();
        const second = document.querySelector('#second');
        second.scrollIntoView = vi.fn();

        handle.reveal(1, 'start');

        expect(second.scrollIntoView).toHaveBeenCalledWith({ block: 'start', inline: 'nearest', behavior: 'instant' });
    });

    it('answers false for an item it does not draw', () => {
        const handle = attachList();

        expect(handle.reveal(3, 'nearest')).toBe(false);
    });

    it('stands in the page where nothing around the list scrolls', () => {
        scroller.style.overflowY = 'visible';
        place(start, -120, 0);

        attachList();
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleViewportAsync', 120, window.innerHeight, 20);
    });

    it('stands in the page where the container around the list grows with it, as one a narrow page lets grow does', () => {
        sizeScroller(scroller, { clientHeight: 2000, scrollHeight: 2000 });
        place(start, -120, 0);

        attachList();
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleViewportAsync', 120, window.innerHeight, 20);
    });

    it('follows the list to the page once its container stops bounding it, and back once it bounds it again', () => {
        attachList();
        frames.flush();

        sizeScroller(scroller, { clientHeight: 2000, scrollHeight: 2000 });
        place(start, -150, 0);
        document.dispatchEvent(new Event('scroll'));
        frames.flush();
        const inPage = owner.invokeMethodAsync.mock.lastCall;

        sizeScroller(scroller, { clientHeight: 300, scrollHeight: 2000 });
        resizes.latest().deliver([]);
        frames.flush();

        expect(inPage).toEqual(['HandleViewportAsync', 150, window.innerHeight, 20]);
        expect(owner.invokeMethodAsync).toHaveBeenLastCalledWith('HandleViewportAsync', 250, 300, 20);
    });

    it("answers a scroll of the page and of what holds the list, and leaves another element's to it", () => {
        const other = document.createElement('div');
        document.body.append(other);
        attachList();
        frames.flush();

        place(start, -350, 0);
        other.dispatchEvent(new Event('scroll'));
        frames.flush();
        const callsAfterOther = owner.invokeMethodAsync.mock.calls.length;
        scroller.dispatchEvent(new Event('scroll'));
        frames.flush();

        expect(callsAfterOther).toBe(1);
        expect(owner.invokeMethodAsync).toHaveBeenCalledTimes(2);
    });

    it('stops reporting once disposed', () => {
        const handle = attachList();
        frames.flush();

        handle.dispose();
        place(start, -500, 0);
        scroller.dispatchEvent(new Event('scroll'));
        frames.flush();

        expect(owner.invokeMethodAsync).toHaveBeenCalledTimes(1);
        expect(resizes.latest().isConnected).toBe(false);
        expect(drawings.latest().isConnected).toBe(false);
    });
});
