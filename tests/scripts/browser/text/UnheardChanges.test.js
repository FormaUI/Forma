import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import { UnheardChanges } from '#browser/text/UnheardChanges.js';
import { cleanUp } from '#support/cleanup.js';

// A field's change, as an Enter or the reader leaving it raises it.
function change(field) {
    field.dispatchEvent(new Event('change', { bubbles: true }));
}

describe('UnheardChanges', () => {
    /** @type {HTMLInputElement} */
    let field;

    beforeEach(() => {
        document.body.innerHTML = '<input id="field"><input id="other">';
        field = document.querySelector('#field');
    });

    afterEach(() => cleanUp(() => UnheardChanges.uninstall()));

    it('takes the change a field made before edits listened to it', () => {
        // Arrange
        UnheardChanges.install();
        change(field);

        // Act
        const hasChanged = UnheardChanges.take(field);

        // Assert
        expect(hasChanged).toBe(true);
        expect(UnheardChanges.take(document.querySelector('#other'))).toBe(false);
    });

    it('leaves a field\'s later changes to the edits listening to it once taken', () => {
        // Arrange
        UnheardChanges.install();
        change(field);
        UnheardChanges.take(field);

        // Act
        change(field);

        // Assert
        expect(UnheardChanges.take(field)).toBe(false);
    });

    it('hears nothing before it is installed or once uninstalled', () => {
        // Arrange
        change(field);
        UnheardChanges.install();
        UnheardChanges.uninstall();
        change(document.querySelector('#other'));

        // Act
        const hasFieldChanged = UnheardChanges.take(field);
        const hasOtherChanged = UnheardChanges.take(document.querySelector('#other'));

        // Assert
        expect(hasFieldChanged).toBe(false);
        expect(hasOtherChanged).toBe(false);
    });
});
