/**
 * CaretGeometry — where a position in a text field's text is drawn
 *
 * A field draws its text out of the page's reach, so a position in it is measured in a mirror: an element as wide as the
 * field's padding box, holding the field's text in the field's own type and wrapping, with the character at the position
 * in an element of its own, whose first box, against the mirror's, is where the field draws that character.
 */

/** The computed properties that lay a field's text out, which its mirror takes from it. */
const TextProperties = [
    'direction', 'writingMode', 'unicodeBidi',
    'fontFamily', 'fontSize', 'fontSizeAdjust', 'fontStretch', 'fontStyle', 'fontVariant', 'fontWeight', 'fontKerning',
    'fontFeatureSettings', 'fontVariationSettings', 'fontOpticalSizing', 'fontSynthesis', 'lineHeight',
    'letterSpacing', 'wordSpacing', 'textTransform', 'textIndent', 'textAlign', 'textRendering', 'tabSize',
    'whiteSpace', 'whiteSpaceCollapse', 'textWrapMode', 'overflowWrap', 'wordBreak', 'lineBreak', 'hyphens',
    'paddingTop', 'paddingRight', 'paddingBottom', 'paddingLeft',
];

/** What a position at the text's end is measured by, a character that takes no width. */
const ZeroWidthSpace = '\u200B';

export class CaretGeometry {
    #field;

    /** @param {HTMLInputElement | HTMLTextAreaElement} field */
    constructor(field) {
        this.#field = field;
    }

    /**
     * The rectangle of the position at `offset` in the field's text, in the viewport's coordinates: as wide as nothing, at the
     * reading-start edge of the character after it, on that character's line, and as tall as that line's text. A position the
     * field has scrolled out of its view is measured at the nearest edge of the part of the field its text shows in.
     * @param {number} offset The position, in the UTF-16 code units of the field's value.
     * @returns {DOMRect}
     */
    measure(offset) {
        const field = this.#field;
        const style = getComputedStyle(field);
        const bounds = field.getBoundingClientRect();
        const isRightToLeft = style.direction === 'rtl';
        const paddingInline = parseFloat(style.paddingLeft) + parseFloat(style.paddingRight);
        const paddingBlock = parseFloat(style.paddingTop) + parseFloat(style.paddingBottom);

        // The mirror stands over the field's padding box, a scroll bar left out, so its text wraps at the width the field's does.
        const mirror = field.ownerDocument.createElement('div');

        for (const property of TextProperties) {
            mirror.style[property] = style[property];
        }

        Object.assign(mirror.style, {
            position: 'fixed',
            left: `${bounds.left + field.clientLeft}px`,
            top: `${bounds.top + field.clientTop}px`,
            boxSizing: 'content-box',
            width: `${Math.max(0, field.clientWidth - paddingInline)}px`,
            border: '0',
            margin: '0',
            overflow: 'hidden',
            visibility: 'hidden',
            pointerEvents: 'none',
        });

        // A single-line field never wraps, and draws its line in the middle of its content box.
        const line = field.ownerDocument.createElement('div');

        if (field instanceof HTMLInputElement) {
            Object.assign(mirror.style, { display: 'flex', alignItems: 'center', height: `${Math.max(0, field.clientHeight - paddingBlock)}px` });
            Object.assign(line.style, { whiteSpace: 'pre', flex: 'none', minWidth: '100%' });
        }

        // The text after the character stays in the mirror, so a word the character starts breaks onto the line the field breaks
        // it onto, and the character's direction resolves over the whole of the field's text.
        const value = field.value;
        const next = value.codePointAt(offset);
        const characterText = next === undefined ? '' : String.fromCodePoint(next);
        const character = field.ownerDocument.createElement('span');
        character.textContent = characterText || ZeroWidthSpace;
        line.append(value.slice(0, offset), character, value.slice(offset + characterText.length));
        mirror.append(line);
        (field.ownerDocument.body ?? field.ownerDocument.documentElement).append(mirror);

        try {
            // The character is measured against the mirror, so a transformed ancestor that moves the mirror moves its character with it.
            const frame = mirror.getBoundingClientRect();
            const box = character.getClientRects()[0] ?? character.getBoundingClientRect();
            const viewLeft = bounds.left + field.clientLeft;
            const viewTop = bounds.top + field.clientTop;
            const edge = (isRightToLeft ? box.right : box.left) - frame.left;
            const x = clamp(viewLeft + edge - field.scrollLeft, viewLeft, viewLeft + field.clientWidth);
            const top = clamp(viewTop + box.top - frame.top - field.scrollTop, viewTop, viewTop + field.clientHeight);
            const bottom = clamp(viewTop + box.bottom - frame.top - field.scrollTop, viewTop, viewTop + field.clientHeight);

            return new DOMRect(x, top, 0, bottom - top);
        } finally {
            mirror.remove();
        }
    }
}

function clamp(value, least, most) {
    return Math.min(Math.max(value, least), most);
}
