/**
 * TextLabels — the canvas's labeled text: each stretch of its text a plugin's pattern matches, drawn as the label the plugin gives it,
 * while the canvas counts, commits, copies and moves the text it stands for.
 */

import { Canvas } from './Canvas.js';

export class TextLabels {
    /** The class a label is drawn with. */
    static ClassName = 'forma-text-label';

    /** The markup of an element, each labeled text in it written as the text it stands for. */
    static markupOf(element) {
        if (!element.querySelector(Canvas.TextLabelSelector)) {
            return element.innerHTML;
        }

        const copy = element.cloneNode(true);

        for (const label of copy.querySelectorAll(Canvas.TextLabelSelector)) {
            label.replaceWith(Canvas.storedTextOf(label));
        }

        return copy.innerHTML;
    }

    #canvas;
    #memory;
    #ask;

    /** Each plugin whose labels the canvas draws, in registration order: its pattern, the labels it gave and the texts it is asked for. */
    #plugins = [];

    /** The elements an edit touched since the canvas last matched, each with the elements under it that are matched with it. */
    #touched = new Map();

    /** What taking each answer a plugin gave leads to, by the promise its ask returned. */
    #answersTaken = new WeakMap();

    #observer = new MutationObserver(records => this.#collect(records));
    #controller = new AbortController();
    #isDisposed = false;

    /** Whether a composition is under way in the canvas, whose block no label is drawn in until it ends. */
    #isComposing = false;

    /** Whether the text standing loose in the canvas, outside its blocks, is left as it stands, as where a renderer owns it. */
    #leavesLooseText;

    /**
     * @param {Canvas} canvas
     * @param {import('./SelectionMemory.js').SelectionMemory} memory
     * @param {(plugin: string, texts: string[]) => Promise<Array<{ text: string, label: string }>>} ask Asks a plugin for its labels.
     * @param {{ leavesLooseText?: boolean }} options
     */
    constructor(canvas, memory, ask, { leavesLooseText = false } = {}) {
        this.#canvas = canvas;
        this.#memory = memory;
        this.#ask = ask;
        this.#leavesLooseText = leavesLooseText;

        // An input method composes into a text node of its own, which drawing a label in its block would take from it.
        const { signal } = this.#controller;
        canvas.element.addEventListener('compositionstart', () => { this.#isComposing = true; }, { signal });
        canvas.element.addEventListener('compositionend', () => {
            this.#isComposing = false;
            this.matchTouched();
        }, { signal });
    }

    /** Whether a composition is under way in the canvas. */
    get isComposing() {
        return this.#isComposing;
    }

    /**
     * Takes the plugins whose labels the canvas draws, in registration order, each with the pattern its text matches, draws every
     * label the canvas holds by them, and answers the plugins whose pattern won't compile; a plugin keeping its pattern keeps its labels.
     * @param {Array<{ plugin: string, pattern: string }>} plugins
     * @returns {string[]}
     */
    configure(plugins) {
        const failedPlugins = [];
        const configuredPlugins = [];

        for (const { plugin, pattern } of plugins) {
            const kept = this.#plugins.find(configured => configured.id === plugin && configured.pattern === pattern);

            if (kept) {
                configuredPlugins.push(kept);
                continue;
            }

            const expression = TextLabels.#compile(pattern);

            if (expression) {
                configuredPlugins.push({ id: plugin, pattern, expression, labels: new Map(), asked: new Map(), waiting: new Map(), refreshes: 0 });
            } else {
                failedPlugins.push(plugin);
            }
        }

        this.#plugins = configuredPlugins;

        if (configuredPlugins.length > 0) {
            this.#observer.observe(this.#canvas.element, { childList: true, characterData: true, subtree: true });
        } else {
            this.#observer.disconnect();
        }

        this.matchAll();

        return failedPlugins;
    }

    /** Matches every block the canvas holds, as it loads a document. */
    matchAll() {
        this.#observer.takeRecords();
        this.#touched.clear();
        this.#match([[this.#canvas.element, TextLabels.#Everything]]);
    }

    /** Matches the blocks an edit touched since the canvas last matched. */
    matchTouched() {
        this.#collect(this.#observer.takeRecords());
        const touched = [...this.#touched];
        this.#touched.clear();
        this.#match(touched);
    }

    /**
     * Answers, for each plugin, the stretches of the texts its pattern matches whose labels the canvas doesn't hold, so they can be
     * asked for before the texts are written.
     * @param {string[]} texts
     * @returns {Array<{ plugin: string, texts: string[] }>}
     */
    matchTexts(texts) {
        const unheld = new Map();

        for (const text of texts) {
            for (const match of this.#matchesIn(text)) {
                if (!match.plugin.labels.has(match.text)) {
                    unheld.set(match.plugin, (unheld.get(match.plugin) ?? new Set()).add(match.text));
                }
            }
        }

        return [...unheld].map(([plugin, matched]) => ({ plugin: plugin.id, texts: [...matched] }));
    }

    /**
     * Holds the labels a plugin gave for texts asked for before they were written, a text it gave none for shown as the text itself.
     * @param {string} plugin
     * @param {string[]} texts
     * @param {Array<{ text: string, label: string }>} labels
     */
    hold(plugin, texts, labels) {
        const configured = this.#plugins.find(candidate => candidate.id === plugin);

        if (configured) {
            this.#take(configured, texts, labels);
            this.#drawWaiting(configured, texts);
        }
    }

    /**
     * Asks a plugin again for every text it matched, as its labels changed, and draws the labels it answers, an answer to an earlier
     * refresh left unused; the document's text, its history and the selection stay as they are.
     * @param {string} plugin
     */
    refresh(plugin) {
        const configured = this.#plugins.find(candidate => candidate.id === plugin);

        if (!configured) {
            return;
        }

        const matched = new Set();

        for (const run of this.#runsIn(this.#canvas.element, TextLabels.#Everything)) {
            for (const match of this.#matchesIn(TextLabels.#textOf(run))) {
                if (match.plugin === configured) {
                    matched.add(match.text);
                }
            }
        }

        // A label held for a text the canvas no longer shows is asked for again should the text return.
        for (const text of configured.labels.keys()) {
            if (!matched.has(text)) {
                configured.labels.delete(text);
            }
        }

        // The refresh's answer draws every label the canvas holds, so no text waits on an answer it leaves unused.
        configured.refreshes++;
        configured.waiting.clear();

        if (matched.size > 0) {
            this.#askFor(configured, [...matched], () => this.matchAll());
        }
    }

    /**
     * Settles once the canvas has taken what `answer`, the promise an ask returned, settled with, and drawn what it leads to.
     * @param {Promise<unknown>} answer
     */
    answerTaken(answer) {
        return this.#answersTaken.get(answer);
    }

    /**
     * Shows each labeled text the selection covers as the text it stands for, so a copy, a cut or a drag carries that text, and draws
     * its labels again before the page paints, once the browser has read what it carries.
     */
    revealSelected() {
        const range = this.#canvas.currentRange();

        if (!range || range.collapsed || !this.#canvas.contains(range.commonAncestorContainer)) {
            return;
        }

        const labels = [...this.#canvas.element.querySelectorAll(Canvas.TextLabelSelector)].filter(label => range.intersectsNode(label));

        if (labels.length === 0) {
            return;
        }

        this.#memory.replaceRuns(labels.map(label => ({ run: [label], nodes: [document.createTextNode(Canvas.storedTextOf(label))] })));

        requestAnimationFrame(() => {
            if (!this.#isDisposed) {
                this.matchTouched();
            }
        });
    }

    /** Moves an end of the selection that falls inside a labeled text out of it, so the labeled text is taken whole or not at all. */
    keepSelectionWhole() {
        const selection = window.getSelection();
        const range = this.#canvas.currentRange();

        if (!range || !this.#canvas.contains(range.commonAncestorContainer)) {
            return;
        }

        const startLabel = this.#labelHolding(range.startContainer);
        const endLabel = this.#labelHolding(range.endContainer);

        if (!startLabel && !endLabel) {
            return;
        }

        const wholeRange = range.cloneRange();

        if (range.collapsed) {
            wholeRange.setStartAfter(startLabel);
            wholeRange.collapse(true);
        } else {
            if (startLabel) {
                wholeRange.setStartBefore(startLabel);
            }

            if (endLabel) {
                wholeRange.setEndAfter(endLabel);
            }
        }

        // A selection made backward, its focus at its start, keeps its focus there.
        const isBackward = !range.collapsed && selection.focusNode === range.startContainer && selection.focusOffset === range.startOffset;
        const ends = [[wholeRange.startContainer, wholeRange.startOffset], [wholeRange.endContainer, wholeRange.endOffset]];
        const [anchor, focus] = isBackward ? ends.reverse() : ends;
        selection.setBaseAndExtent(...anchor, ...focus);
    }

    dispose() {
        this.#isDisposed = true;
        this.#observer.disconnect();
        this.#controller.abort();
    }

    /** The elements under a matched element that are matched with it: every one, or every one but a block of its own. */
    static #Everything = () => true;
    static #InlineOnly = element => !element.matches(Canvas.BlockLikeSelector);
    static #Nothing = () => false;

    // The pattern built with the flags g and u, or null where it won't compile.
    static #compile(pattern) {
        try {
            return new RegExp(pattern, 'gu');
        } catch {
            return null;
        }
    }

    // Each element a record touched: the block holding its target, without the blocks within it, and an element it added, whole.
    #collect(records) {
        for (const record of records) {
            this.#touch(this.#blockOf(record.target), TextLabels.#InlineOnly);

            for (const node of record.addedNodes) {
                if (node.nodeType === Node.ELEMENT_NODE) {
                    this.#touch(node, TextLabels.#Everything);
                }
            }
        }
    }

    #touch(element, descends) {
        if (this.#touched.get(element) !== TextLabels.#Everything) {
            this.#touched.set(element, descends);
        }
    }

    #blockOf(node) {
        const block = Canvas.elementOf(node)?.closest(Canvas.BlockLikeSelector);

        return block && this.#canvas.contains(block) ? block : this.#canvas.element;
    }

    #labelHolding(node) {
        const label = Canvas.elementOf(node)?.closest(Canvas.TextLabelSelector);

        return label && this.#canvas.contains(label) ? label : null;
    }

    /**
     * Draws the labels the runs of the elements hold, rebuilding only a run whose labels differ from what it shows, with the selection
     * kept over the same text, and asks each plugin for the texts it matched whose labels the canvas doesn't hold.
     */
    #match(elements) {
        if (this.#plugins.length === 0 || this.#isDisposed) {
            return;
        }

        // The edits made since the canvas last heard of them are matched next, apart from the drawing made here.
        this.#collect(this.#observer.takeRecords());

        const replacements = [];
        const unheld = new Map();
        const composingBlock = this.#composingBlock();

        for (const [element, descends] of elements) {
            if (!element.isConnected || !this.#canvas.contains(element)) {
                continue;
            }

            for (const run of this.#runsIn(element, descends)) {
                // The block a composition is under way in is matched once it ends.
                if (composingBlock && this.#blockOf(run[0]) === composingBlock) {
                    this.#touch(composingBlock, TextLabels.#InlineOnly);
                    continue;
                }

                const segments = this.#segmentsOf(run, unheld);

                if (segments && !TextLabels.#shows(run, segments)) {
                    replacements.push({ run, nodes: segments.map(segment => (segment.plugin === undefined ? document.createTextNode(segment.text) : TextLabels.#draw(segment))) });
                }
            }
        }

        if (replacements.length > 0) {
            this.#memory.replaceRuns(replacements);
        }

        // What drawing changed is no edit.
        this.#observer.takeRecords();

        for (const [plugin, waiting] of unheld) {
            const texts = [...waiting.keys()].filter(text => !plugin.asked.has(text));

            for (const [text, parents] of waiting) {
                plugin.waiting.set(text, new Set([...(plugin.waiting.get(text) ?? []), ...parents]));
            }

            if (texts.length > 0) {
                this.#askFor(plugin, texts, () => this.#drawWaiting(plugin, texts));
            }
        }
    }

    // The block holding the caret of a composition under way in the canvas.
    #composingBlock() {
        const focusNode = window.getSelection()?.focusNode;

        return this.#isComposing && focusNode && this.#canvas.contains(focusNode) ? this.#blockOf(focusNode) : null;
    }

    // Asks a plugin for the labels of texts, each text asked for by this ask until another asks for it, and takes its answer once it comes.
    #askFor(plugin, texts, draw) {
        const answer = this.#ask(plugin.id, texts);

        for (const text of texts) {
            plugin.asked.set(text, answer);
        }

        this.#answersTaken.set(answer, this.#takeAnswer(plugin, texts, plugin.refreshes, answer, draw));
    }

    // Holds the labels an answer gives unless a refresh came since it was asked for, and draws them.
    async #takeAnswer(plugin, texts, refreshes, answer, draw) {
        let labels;

        try {
            labels = await answer;
        } catch (error) {
            // A disposed owner answers with a rejection.
            if (!this.#isDisposed) {
                throw error;
            }

            return;
        } finally {
            for (const text of texts) {
                if (plugin.asked.get(text) === answer) {
                    plugin.asked.delete(text);
                }
            }
        }

        if (this.#isDisposed || !this.#plugins.includes(plugin) || plugin.refreshes !== refreshes) {
            return;
        }

        this.#take(plugin, texts, labels);
        draw();
    }

    #take(plugin, texts, labels) {
        const given = new Map((Array.isArray(labels) ? labels : [])
            .filter(answer => typeof answer?.text === 'string' && typeof answer.label === 'string' && answer.label !== '')
            .map(answer => [answer.text, answer.label]));

        for (const text of texts) {
            plugin.labels.set(text, given.get(text) ?? null);
        }
    }

    #drawWaiting(plugin, texts) {
        const parents = new Set();

        for (const text of texts) {
            for (const parent of plugin.waiting.get(text) ?? []) {
                parents.add(parent);
            }

            plugin.waiting.delete(text);
        }

        this.#match([...parents].map(parent => [parent, TextLabels.#Nothing]));
    }

    /**
     * The runs under an element: each sequence of adjacent text and labeled text one element holds, which is one text of the stored
     * document, in the elements the matched element descends into, never in a labeled text or content that can't be edited.
     */
    #runsIn(root, descends) {
        const runs = [];

        const visit = element => {
            const keepsRuns = !(this.#leavesLooseText && element === this.#canvas.element);
            let run = [];

            const close = () => {
                if (run.length > 0 && keepsRuns) {
                    runs.push(run);
                }

                run = [];
            };

            for (const child of element.childNodes) {
                if (child.nodeType === Node.TEXT_NODE || TextLabels.#isLabel(child)) {
                    run.push(child);
                    continue;
                }

                close();

                if (child.nodeType === Node.ELEMENT_NODE && child.getAttribute('contenteditable') !== 'false' && descends(child)) {
                    visit(child);
                }
            }

            close();
        };

        visit(root);

        return runs;
    }

    /**
     * What a run shows: its text, each stretch a plugin matched and holds a label for drawn by it, or null for a run holding a
     * pending-format marker, which is left as it stands. A matched text with no label held is shown as text and added to those unheld.
     */
    #segmentsOf(run, unheld) {
        const text = TextLabels.#textOf(run);

        if (text.includes(Canvas.PendingMarker)) {
            return null;
        }

        const segments = [];
        let index = 0;

        for (const match of this.#matchesIn(text)) {
            const label = match.plugin.labels.get(match.text);

            if (label === undefined) {
                const waiting = unheld.get(match.plugin) ?? new Map();
                waiting.set(match.text, (waiting.get(match.text) ?? new Set()).add(run[0].parentNode));
                unheld.set(match.plugin, waiting);
            }

            if (typeof label !== 'string') {
                continue;
            }

            if (match.start > index) {
                segments.push({ text: text.slice(index, match.start) });
            }

            segments.push({ text: match.text, plugin: match.plugin.id, label });
            index = match.end;
        }

        if (index < text.length) {
            segments.push({ text: text.slice(index) });
        }

        return segments;
    }

    /** Each stretch of a text a plugin's pattern matches, in order: the plugins in registration order, an overlap left to the earlier. */
    #matchesIn(text) {
        const matches = [];

        for (const plugin of this.#plugins) {
            for (const found of text.matchAll(plugin.expression)) {
                const start = found.index;
                const end = start + found[0].length;

                if (end > start && !matches.some(claimed => claimed.start < end && start < claimed.end)) {
                    matches.push({ start, end, text: found[0], plugin });
                }
            }
        }

        return matches.sort((first, second) => first.start - second.start);
    }

    static #isLabel(node) {
        return node.nodeType === Node.ELEMENT_NODE && node.matches(Canvas.TextLabelSelector);
    }

    static #textOf(run) {
        return run.map(node => (node.nodeType === Node.TEXT_NODE ? node.data : Canvas.storedTextOf(node))).join('');
    }

    // Whether a run already shows the segments: the same texts, each labeled text by the same plugin and label.
    static #shows(run, segments) {
        const shown = [];

        for (const node of run) {
            if (node.nodeType === Node.TEXT_NODE) {
                if (shown.length > 0 && shown.at(-1).plugin === undefined) {
                    shown.at(-1).text += node.data;
                } else if (node.data !== '') {
                    shown.push({ text: node.data });
                }
            } else {
                shown.push({ text: Canvas.storedTextOf(node), plugin: node.dataset.formaTextPlugin, label: node.textContent });
            }
        }

        return shown.length === segments.length
            && shown.every((segment, index) => segment.text === segments[index].text
                && segment.plugin === segments[index].plugin
                && segment.label === segments[index].label);
    }

    // A label is the inline's text, never markup, and its stored text an attribute a screen reader doesn't read.
    static #draw({ text, plugin, label }) {
        const element = document.createElement('span');
        element.className = TextLabels.ClassName;
        element.contentEditable = 'false';
        element.setAttribute(Canvas.TextLabelAttribute, text);
        element.dataset.formaTextPlugin = plugin;
        element.textContent = label;

        return element;
    }
}
