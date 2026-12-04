import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { install, prepare, uninstall } from '#browser/components/ShareMenu.js';
import { cleanUp } from '#support/cleanup.js';

describe('ShareMenu', () => {
    // A static share sheet: the device's share hidden, Copy Link and Print disabled, as the menu draws them.
    function drawSheet() {
        document.body.innerHTML = `
            <div id="sheet" popover>
                <ul>
                    <li hidden><button type="button" id="share" data-forma-share-command="share" data-forma-share-title="Stage 12" data-forma-share-url="https://example.com/stage-12" disabled>Share</button></li>
                    <li><button type="button" id="copy" data-forma-share-command="copy" data-forma-share-url="https://example.com/stage-12" disabled>Copy Link</button></li>
                    <li><button type="button" id="print" data-forma-share-command="print" disabled>Print</button></li>
                </ul>
            </div>`;
    }

    beforeEach(() => {
        drawSheet();
        vi.stubGlobal('isSecureContext', true);
        vi.stubGlobal('print', vi.fn());
        Object.defineProperty(navigator, 'clipboard', { value: { writeText: vi.fn(() => Promise.resolve()) }, configurable: true });
        Object.defineProperty(navigator, 'share', { value: undefined, configurable: true });
    });

    // The navigator's own clipboard and share are the ones its prototype gives, once the test's are gone.
    afterEach(() => cleanUp(
        () => uninstall(),
        () => delete navigator.clipboard,
        () => delete navigator.share,
    ));

    it('enables the commands the browser runs and keeps the device\'s share hidden where it offers none', () => {
        prepare(document);

        expect(document.querySelector('#copy').disabled).toBe(false);
        expect(document.querySelector('#print').disabled).toBe(false);
        expect(document.querySelector('#share').closest('li').hidden).toBe(true);
    });

    it('shows the device\'s share where the browser offers one, and hides Copy Link outside a secure context', () => {
        Object.defineProperty(navigator, 'share', { value: vi.fn(() => Promise.resolve()), configurable: true });
        vi.stubGlobal('isSecureContext', false);

        prepare(document);

        expect(document.querySelector('#share').disabled).toBe(false);
        expect(document.querySelector('#share').closest('li').hidden).toBe(false);
        expect(document.querySelector('#copy').closest('li').hidden).toBe(true);
    });

    it('runs the command pressed, closing its sheet first, and answers a sheet an enhanced update replaced', () => {
        const listeners = {};
        install({ addEventListener: (name, listener) => { listeners[name] = listener; } });
        const sheet = document.querySelector('#sheet');
        sheet.matches = selector => selector === ':popover-open';
        sheet.hidePopover = vi.fn();
        document.querySelector('#copy').click();
        drawSheet();
        listeners.enhancedload();

        document.querySelector('#print').click();

        expect(navigator.clipboard.writeText).toHaveBeenCalledWith('https://example.com/stage-12');
        expect(sheet.hidePopover).toHaveBeenCalled();
        expect(window.print).toHaveBeenCalledOnce();
    });

    it('runs nothing once uninstalled, an enhanced update preparing nothing either', () => {
        const blazor = new EventTarget();
        install(blazor);
        prepare(document);

        uninstall();
        document.querySelector('#copy').disabled = true;
        blazor.dispatchEvent(new Event('enhancedload'));
        document.querySelector('#print').click();

        expect(document.querySelector('#copy').disabled).toBe(true);
        expect(window.print).not.toHaveBeenCalled();
    });
});
