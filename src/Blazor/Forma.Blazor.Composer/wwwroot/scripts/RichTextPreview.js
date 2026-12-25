/**
 * RichTextPreview — the rich text document laid out as a reader sees it, its labeled text drawn as the canvas draws it.
 */

import { Canvas } from './RichTextEditor/Canvas.js';
import { SelectionMemory } from './RichTextEditor/SelectionMemory.js';
import { TextLabels } from './RichTextEditor/TextLabels.js';

export function attach(target, options = {}) {
    return new RichTextPreview(target, options);
}

class RichTextPreview {
    #textLabels;
    #controller = new AbortController();
    #isDisposed = false;

    constructor(target, { owner }) {
        const canvas = new Canvas(target);

        // The page's renderer owns the nodes standing loose in it, so labels are drawn in the elements it renders alone.
        this.#textLabels = new TextLabels(
            canvas,
            new SelectionMemory(canvas),
            (plugin, texts) => owner.invokeMethodAsync('GetTextLabelsAsync', plugin, texts),
            { leavesLooseText: true });

        // A copy and a drag carry the text a labeled text stands for.
        const { signal } = this.#controller;
        target.addEventListener('copy', () => this.#textLabels.revealSelected(), { signal });
        target.addEventListener('dragstart', () => this.#textLabels.revealSelected(), { signal });
    }

    /**
     * Takes the plugins whose labels the page shows text by, in registration order, each with the pattern its text matches, and
     * answers the plugins whose pattern won't compile.
     */
    configureTextLabels(plugins) {
        return this.#isDisposed ? [] : this.#textLabels.configure(plugins ?? []);
    }

    /** Asks a plugin again for the labels of every text it matched, as its labels changed. */
    refreshTextLabels(plugin) {
        if (!this.#isDisposed) {
            this.#textLabels.refresh(plugin);
        }
    }

    /** Draws the labels of the document the page shows, as it renders one. */
    matchTextLabels() {
        if (!this.#isDisposed) {
            this.#textLabels.matchAll();
        }
    }

    dispose() {
        this.#isDisposed = true;
        this.#controller.abort();
        this.#textLabels.dispose();
    }
}
