import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { install, uninstall, findTooltip } from '#browser/components/Tooltip.js';
import { configure, describe as describeScope } from '#input/InputRouter.js';
import { cleanUp } from '#support/cleanup.js';
import { pointerEvent, recordMutationObservers, stubAnimationFrames, stubResizeObserver } from '#support/platform.js';

describe('Tooltip', () => {
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;
    /** @type {ReturnType<typeof stubAnimationFrames>} */
    let frames;
    /** @type {ReturnType<typeof recordMutationObservers>} */
    let mutations;
    /** @type {HTMLElement} */
    let control;
    /** @type {HTMLElement} */
    let tooltip;

    // The popover the headless DOM lacks, its open state kept on the element as the browser keeps it.
    const stubPopover = element => {
        let isOpen = false;
        const matches = element.matches.bind(element);
        element.showPopover = vi.fn(() => { isOpen = true; });
        element.hidePopover = vi.fn(() => { isOpen = false; });
        element.matches = selector => selector === ':popover-open' ? isOpen : matches(selector);

        return () => isOpen;
    };

    let isShown;

    const point = (type, target, { pointerType = 'mouse', relatedTarget = null } = {}) =>
        target.dispatchEvent(Object.assign(pointerEvent(type, { pointerType }), { relatedTarget }));

    beforeEach(() => {
        vi.useFakeTimers();
        resizes = stubResizeObserver();
        frames = stubAnimationFrames();
        mutations = recordMutationObservers();
        document.body.innerHTML = `
            <button id="save" aria-describedby="hint save-tip">Save</button>
            <p id="hint">Saves the draft.</p>
            <span id="save-tip" class="forma-tooltip" role="tooltip" popover="manual">Saved drafts are kept for a month</span>
            <button id="elsewhere">Elsewhere</button>`;
        control = document.querySelector('#save');
        tooltip = document.querySelector('#save-tip');
        isShown = stubPopover(tooltip);
        install();
    });

    afterEach(() => cleanUp(
        () => uninstall(),
        () => configure({ bindings: {} }),
        () => resizes.restore(),
        () => frames.restore(),
        () => mutations.restore(),
        () => vi.useRealTimers(),
    ));

    it('finds the tooltip a control names among its descriptions', () => {
        const found = findTooltip(control);

        expect(found?.control).toBe(control);
        expect(found?.tooltip).toBe(tooltip);
    });

    it('finds no tooltip for a control describing itself by other text alone', () => {
        control.setAttribute('aria-describedby', 'hint');

        expect(findTooltip(control)).toBeNull();
    });

    it('shows the tooltip once a pointer has rested on its control', () => {
        point('pointerover', control);

        vi.advanceTimersByTime(499);
        expect(isShown()).toBe(false);
        vi.advanceTimersByTime(1);

        expect(isShown()).toBe(true);
    });

    it('keeps the tooltip while the pointer moves from the control onto it', () => {
        point('pointerover', control);
        vi.advanceTimersByTime(500);

        point('pointerout', control, { relatedTarget: tooltip });

        expect(isShown()).toBe(true);
    });

    it('hides the tooltip once the pointer leaves a control a press left focused', () => {
        const matches = control.matches.bind(control);
        control.matches = selector => selector !== ':focus-visible' && matches(selector);
        control.focus();
        point('pointerover', control);
        vi.advanceTimersByTime(500);

        point('pointerout', control, { relatedTarget: document.querySelector('#elsewhere') });

        expect(isShown()).toBe(false);
    });

    it('keeps the tooltip the keyboard\'s focus shows as the pointer leaves the control', () => {
        control.focus();
        point('pointerover', control);

        point('pointerout', control, { relatedTarget: document.querySelector('#elsewhere') });

        expect(isShown()).toBe(true);
    });

    it('hides the tooltip once the pointer leaves the control and the tooltip', () => {
        point('pointerover', control);
        vi.advanceTimersByTime(500);

        point('pointerout', control, { relatedTarget: document.querySelector('#elsewhere') });

        expect(isShown()).toBe(false);
    });

    it('shows nothing for a pointer that leaves before the delay passes', () => {
        point('pointerover', control);
        point('pointerout', control, { relatedTarget: document.querySelector('#elsewhere') });

        vi.advanceTimersByTime(500);

        expect(isShown()).toBe(false);
    });

    it('shows nothing once a render takes the tooltip away during the delay', () => {
        point('pointerover', control);

        tooltip.remove();
        mutations.flush();
        vi.advanceTimersByTime(500);

        expect(tooltip.showPopover).not.toHaveBeenCalled();
    });

    it('shows the tooltip at once on a tap on its control', () => {
        point('pointerdown', control, { pointerType: 'touch' });

        expect(isShown()).toBe(true);
    });

    it('hides the tooltip on Escape', () => {
        point('pointerdown', control, { pointerType: 'touch' });

        document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));

        expect(isShown()).toBe(false);
    });

    it('hides the tooltip on a tap elsewhere', () => {
        point('pointerdown', control, { pointerType: 'touch' });

        point('pointerdown', document.querySelector('#elsewhere'), { pointerType: 'touch' });

        expect(isShown()).toBe(false);
    });

    it('hides the tooltip once a render takes its control away', () => {
        point('pointerdown', control, { pointerType: 'touch' });

        control.remove();
        mutations.flush();

        expect(tooltip.hidePopover).toHaveBeenCalled();
    });

    // A click on the target, answering whether its default was prevented; from the keyboard where it follows no press.
    const clickOn = (target, { detail = 1 } = {}) => {
        const click = new MouseEvent('click', { bubbles: true, cancelable: true, detail });
        target.dispatchEvent(click);
        return click.defaultPrevented;
    };

    // The keys a range takes while it holds the focus, each answering whether its default was prevented.
    const pressOnRange = (range, name) => {
        const event = new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true });
        range.dispatchEvent(event);
        return event.defaultPrevented;
    };

    const addRange = () => {
        document.body.insertAdjacentHTML('beforeend', '<input id="volume" type="range" aria-disabled="true" aria-describedby="save-tip" />');
        return document.querySelector('#volume');
    };

    it('keeps a press on a control disabled with its reason from acting, from the pointer and from the keyboard', () => {
        control.setAttribute('aria-disabled', 'true');

        point('pointerover', control);
        const isPressRefused = clickOn(control);
        point('pointerover', document.querySelector('#elsewhere'));
        control.focus();
        const isKeyRefused = clickOn(control, { detail: 0 });

        expect([isPressRefused, isKeyRefused]).toEqual([true, true]);
    });

    it('keeps a press on the label of a box disabled with its reason from checking it', () => {
        document.body.insertAdjacentHTML('beforeend', '<label id="agree-label" for="agree">Agree</label><input id="agree" type="checkbox" aria-disabled="true" aria-describedby="save-tip" />');

        point('pointerover', document.querySelector('#agree-label'));

        expect(clickOn(document.querySelector('#agree'))).toBe(true);
    });

    it('leaves a press on an enabled control to act', () => {
        point('pointerover', control);

        expect(clickOn(control)).toBe(false);
    });

    it('routes the presses on a control disabled with its reason on the control, so a host can give them back', () => {
        control.setAttribute('aria-disabled', 'true');
        point('pointerover', control);
        const routed = describeScope(control)?.routes.map(route => route.action);

        configure({ bindings: { 'tooltip.refuse-activation': null } });

        expect(routed).toEqual(['tooltip.keep-value', 'tooltip.refuse-activation']);
        expect(clickOn(control)).toBe(false);
    });

    it('lets go of a control once the pointer moves on, but not while a press it began there lasts', () => {
        point('pointerover', control);
        point('pointerdown', control);
        point('pointerover', document.querySelector('#elsewhere'));
        const isHeldWhilePressed = describeScope(control) !== null;

        point('pointerup', document.querySelector('#elsewhere'));
        point('pointerover', document.querySelector('#elsewhere'));

        expect(isHeldWhilePressed).toBe(true);
        expect(describeScope(control)).toBeNull();
    });

    it('keeps the keys and a press from moving a range disabled with its reason, Tab still moving on', () => {
        const range = addRange();
        const press = pointerEvent('pointerdown');

        point('pointerover', range);
        range.dispatchEvent(press);
        range.focus();

        expect(['ArrowRight', 'End', 'Tab'].map(name => pressOnRange(range, name))).toEqual([true, true, false]);
        expect(press.defaultPrevented).toBe(true);
    });

    it('routes the keys and the press on a range disabled with its reason, so a host can give them back, and lets them go with the focus', () => {
        const range = addRange();
        range.focus();
        point('pointerover', range);

        configure({ bindings: { 'tooltip.keep-value': null } });
        const press = pointerEvent('pointerdown');
        range.dispatchEvent(press);
        const isKeyTaken = pressOnRange(range, 'ArrowRight');
        point('pointerup', range);
        point('pointerover', document.querySelector('#elsewhere'));
        document.querySelector('#elsewhere').focus();

        expect([press.defaultPrevented, isKeyTaken]).toEqual([false, false]);
        expect(describeScope(range)).toBeNull();
    });

    it('leaves the keys to a range whose reason is gone while it holds the focus', () => {
        const range = addRange();
        range.focus();

        range.removeAttribute('aria-disabled');

        expect(pressOnRange(range, 'ArrowRight')).toBe(false);
    });

    it('places the tooltip above its control', () => {
        control.getBoundingClientRect = () => ({ top: 300, bottom: 330, left: 100, right: 180, width: 80, height: 30 });
        Object.defineProperty(tooltip, 'offsetWidth', { value: 120, configurable: true });
        Object.defineProperty(tooltip, 'offsetHeight', { value: 24, configurable: true });
        vi.stubGlobal('innerWidth', 1024);
        vi.stubGlobal('innerHeight', 768);

        point('pointerdown', control, { pointerType: 'touch' });
        frames.flush();

        expect(tooltip.style.top).toBe('272px');
        expect(tooltip.style.left).toBe('80px');
    });

    it('shows the tooltip of a control the keyboard reached before the script arrived', () => {
        uninstall();
        control.focus();

        install();

        expect(control.matches(':focus-visible')).toBe(true);
        expect(isShown()).toBe(true);
    });

    it('shows the tooltip of a control the pointer rests on as the script arrives, once the delay passes', () => {
        uninstall();
        const matches = control.matches.bind(control);
        control.matches = selector => selector === ':hover' || matches(selector);

        install();

        vi.advanceTimersByTime(499);
        expect(isShown()).toBe(false);
        vi.advanceTimersByTime(1);
        expect(isShown()).toBe(true);
    });

    it('shows nothing once uninstalled, hiding the tooltip it showed', () => {
        point('pointerdown', control, { pointerType: 'touch' });

        uninstall();
        point('pointerover', control);
        vi.advanceTimersByTime(500);

        expect(isShown()).toBe(false);
    });
});
