import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import { disposeEach } from '#support/cleanup.js';
import { stubPopover } from '#support/platform.js';
import { TopLayer } from '#browser/presentation/TopLayer.js';

describe('TopLayer', () => {
    let popover;

    // The top layers attached in a test, whose listeners stay until they are released after it.
    const topLayers = [];
    const attach = (predecessor, element = popover) => {
        const topLayer = new TopLayer(element, {}, { predecessor });
        topLayers.push(topLayer);

        return topLayer;
    };

    // A later generation of the registration, which releases its predecessor as replaced before it is made, as the engine does.
    const replace = (predecessor, element = popover) => {
        predecessor.dispose(true);

        return attach(predecessor, element);
    };

    beforeEach(() => {
        popover = stubPopover();
    });

    afterEach(() => disposeEach(topLayers.splice(0)));

    it('shows the element as it attaches', () => {
        attach(null);

        expect(popover.calls).toEqual(['show']);
    });

    it('shows an element already shown again, so it stands above everything shown since', () => {
        const first = attach(null);

        replace(first);

        expect(popover.calls).toEqual(['show', 'hide', 'show']);
    });

    it('hides the element as it is released', () => {
        const topLayer = attach(null);

        topLayer.dispose();

        expect(popover.calls).toEqual(['show', 'hide']);
        expect(popover.matches(':popover-open')).toBe(false);
    });

    it('leaves the element shown as it is released for an interaction replacing it', () => {
        const topLayer = attach(null);

        topLayer.dispose(true);

        expect(popover.calls).toEqual(['show']);
        expect(popover.matches(':popover-open')).toBe(true);
    });

    it('hides the element of an interaction it replaces on another element', () => {
        const first = attach(null);
        const other = stubPopover();

        replace(first, other);

        expect(popover.matches(':popover-open')).toBe(false);
        expect(other.matches(':popover-open')).toBe(true);
    });

    it('shows an element pressed inside again once the press ends, so the press keeps its pointer capture', () => {
        const first = attach(null);
        popover.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));

        replace(first);
        const callsWhilePressed = [...popover.calls];
        globalThis.dispatchEvent(new PointerEvent('pointerup'));

        expect(callsWhilePressed).toEqual(['show']);
        expect(popover.calls).toEqual(['show', 'hide', 'show']);
    });

    it('hands over no press from an interaction released for good, which no longer hears the press end', () => {
        const released = attach(null);
        popover.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
        released.dispose();
        const next = attach(released);

        replace(next);

        expect(popover.calls).toEqual(['show', 'hide', 'show', 'hide', 'show']);
    });

    it('shows an element pressed inside again as the browser window loses the focus', () => {
        const first = attach(null);
        popover.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));

        replace(first);
        globalThis.dispatchEvent(new Event('blur'));

        expect(popover.calls).toEqual(['show', 'hide', 'show']);
    });
});
