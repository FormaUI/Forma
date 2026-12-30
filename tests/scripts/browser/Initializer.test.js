import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import { uninstall as uninstallReconnectNotice } from '#browser/components/ReconnectNotice.js';
import { uninstall as uninstallShareMenus } from '#browser/components/ShareMenu.js';
import { uninstall as uninstallSteppers } from '#browser/components/Stepper.js';
import { uninstall as uninstallTooltips } from '#browser/components/Tooltip.js';
import { UnheardChanges } from '#browser/text/UnheardChanges.js';
import { cleanUp } from '#support/cleanup.js';
import { stubResizeObserver } from '#support/platform.js';

const root = document.documentElement;

// Settles once the document's root carries the mark of the scripts installed, as the initializer writes it.
function whenInstalled() {
    return new Promise(resolve => {
        const observer = new MutationObserver(() => {
            if (root.hasAttribute('data-forma-installed')) {
                observer.disconnect();
                resolve();
            }
        });
        observer.observe(root, { attributes: true, attributeFilter: ['data-forma-installed'] });

        if (root.hasAttribute('data-forma-installed')) {
            observer.disconnect();
            resolve();
        }
    });
}

async function loadInitializer() {
    return await import('../../../src/Framework/Forma.Framework.Browser.Interop/wwwroot/formaui-net.Framework.Browser.Interop.lib.module.js');
}

describe('The browser initializer', () => {
    /** @type {ReturnType<typeof stubResizeObserver>} */
    let resizes;

    beforeEach(() => {
        resizes = stubResizeObserver();
    });

    afterEach(() => cleanUp(
        () => uninstallReconnectNotice(),
        () => uninstallShareMenus(),
        () => uninstallSteppers(),
        () => uninstallTooltips(),
        () => UnheardChanges.uninstall(),
        () => document.body.replaceChildren(),
        () => root.removeAttribute('data-forma-installed'),
        () => resizes.restore(),
    ));

    it('marks the document once the scripts a statically rendered page runs are installed', async () => {
        // Arrange
        const initializer = await loadInitializer();
        await initializer.beforeWebStart();
        const isMarkedBefore = root.hasAttribute('data-forma-installed');

        // Act
        initializer.afterWebStarted(new EventTarget());
        await whenInstalled();

        // Assert
        expect(isMarkedBefore).toBe(false);
        expect(root.hasAttribute('data-forma-installed')).toBe(true);
    });

    it('marks the document again once an enhanced update patched the mark away', async () => {
        // Arrange
        const initializer = await loadInitializer();
        const blazor = new EventTarget();
        await initializer.beforeWebStart();
        initializer.afterWebStarted(blazor);
        await whenInstalled();

        // Act — the response patches the root, which carries none of what the initializer wrote
        root.removeAttribute('data-forma-installed');
        blazor.dispatchEvent(new Event('enhancedload'));

        // Assert
        expect(root.hasAttribute('data-forma-installed')).toBe(true);
    });

    it('hands a reconnect notice the states Blazor dispatches once started', async () => {
        // Arrange
        const initializer = await loadInitializer();
        document.body.innerHTML = '<dialog id="components-reconnect-modal" class="forma-reconnect-notice"></dialog>';
        const notice = document.querySelector('#components-reconnect-modal');
        await initializer.beforeWebStart();
        initializer.afterWebStarted(new EventTarget());

        // Act
        notice.dispatchEvent(new CustomEvent('components-reconnect-state-changed', { detail: { state: 'show' } }));

        // Assert
        expect(notice.open).toBe(true);
    });

    it('marks a web view\'s document once the tooltip\'s script is installed', async () => {
        // Arrange
        const initializer = await loadInitializer();
        await initializer.beforeStart();

        // Act
        initializer.afterStarted();
        await whenInstalled();

        // Assert
        expect(root.hasAttribute('data-forma-installed')).toBe(true);
    });

    it.each(['beforeWebStart', 'beforeStart'])('hears a field\'s change from Blazor\'s start, before its edits listen, in %s', async start => {
        // Arrange
        const initializer = await loadInitializer();
        document.body.innerHTML = '<input id="field">';
        const field = document.querySelector('#field');

        // Act — Blazor starts, and the reader presses Enter in the field
        await initializer[start]();
        field.dispatchEvent(new Event('change', { bubbles: true }));

        // Assert
        expect(UnheardChanges.take(field)).toBe(true);
    });
});
