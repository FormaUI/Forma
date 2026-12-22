import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import { disposeEach } from '#support/cleanup.js';
import { TopLayer } from '#browser/presentation/TopLayer.js';

// A manual popover whose showings are recorded, in the order the top layer asked for them.
function createPopover() {
    const popover = document.createElement('div');
    popover.setAttribute('popover', 'manual');
    popover.calls = [];
    let isOpen = false;
    popover.showPopover = () => {
        popover.calls.push('show');
        isOpen = true;
    };
    popover.hidePopover = () => {
        popover.calls.push('hide');
        isOpen = false;
    };
    const matches = popover.matches.bind(popover);
    popover.matches = selector => selector === ':popover-open' ? isOpen : matches(selector);
    document.body.append(popover);

    return popover;
}

describe('TopLayer', () => {
    let popover;

    // The top layers attached in a test, whose listeners stay until they are released after it.
    const topLayers = [];
    const attach = predecessor => {
        const topLayer = new TopLayer(popover, {}, { predecessor });
        topLayers.push(topLayer);

        return topLayer;
    };

    beforeEach(() => {
        popover = createPopover();
    });

    afterEach(() => disposeEach(topLayers.splice(0)));

    it('shows the element as it attaches', () => {
        attach(null);

        expect(popover.calls).toEqual(['show']);
    });

    it('shows an element already shown again, so it stands above everything shown since', () => {
        const first = attach(null);

        attach(first);

        expect(popover.calls).toEqual(['show', 'hide', 'show']);
    });

    it('hides the element as it is released', () => {
        const topLayer = attach(null);

        topLayer.dispose();

        expect(popover.calls).toEqual(['show', 'hide']);
        expect(popover.matches(':popover-open')).toBe(false);
    });

    it('leaves the element shown as an interaction it handed over to is released', () => {
        const first = attach(null);
        attach(first);

        first.dispose();

        expect(popover.matches(':popover-open')).toBe(true);
    });

    it('shows an element pressed inside again once the press ends, so the press keeps its pointer capture', () => {
        const first = attach(null);
        popover.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));

        attach(first);
        const callsWhilePressed = [...popover.calls];
        globalThis.dispatchEvent(new PointerEvent('pointerup'));

        expect(callsWhilePressed).toEqual(['show']);
        expect(popover.calls).toEqual(['show', 'hide', 'show']);
    });

    it('shows an element pressed inside again as the browser window loses the focus', () => {
        const first = attach(null);
        popover.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));

        attach(first);
        globalThis.dispatchEvent(new Event('blur'));

        expect(popover.calls).toEqual(['show', 'hide', 'show']);
    });
});
