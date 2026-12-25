/**
 * The visual viewport, which the headless DOM lacks: the window's whole layout viewport at no offset, as a desktop
 * browser's is, for every test that stubs none of its own.
 */

class VisualViewport extends EventTarget {
    get offsetLeft() {
        return 0;
    }

    get offsetTop() {
        return 0;
    }

    get width() {
        return innerWidth;
    }

    get height() {
        return innerHeight;
    }
}

globalThis.visualViewport ??= new VisualViewport();
