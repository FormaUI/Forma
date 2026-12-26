/**
 * RichTextEditor — the visual contenteditable component: lifecycle, events, and command dispatch
 * over the editing modules under RichTextEditor/.
 */

import { sanitize } from '../../forma/core/scripts/Sanitizer.js';
import { Transfer } from '../../forma/core/scripts/Transfer.js';
import { TextSources } from '../../forma/browser/scripts/text/TextSources.js';
import { Canvas } from './RichTextEditor/Canvas.js';
import { SelectionMemory } from './RichTextEditor/SelectionMemory.js';
import { InlineFormatter } from './RichTextEditor/InlineFormatter.js';
import { BlockFormatter } from './RichTextEditor/BlockFormatter.js';
import { ListFormatter } from './RichTextEditor/ListFormatter.js';
import { Links } from './RichTextEditor/Links.js';
import { TableEditor } from './RichTextEditor/TableEditor.js';
import { MediaMarkup } from './RichTextEditor/MediaMarkup.js';
import { ContentWriter } from './RichTextEditor/ContentWriter.js';
import { SelectionInspector } from './RichTextEditor/SelectionInspector.js';
import { CaretText } from './RichTextEditor/CaretText.js';
import { TextLabels } from './RichTextEditor/TextLabels.js';

export function attach(target, options = {}) {
    return new RichTextEditor(target, options);
}

class RichTextEditor {
    /** Which callback each reopened kind reports to. */
    static #Activations = {
        image: 'HandleImageActivatedAsync',
        video: 'HandleVideoActivatedAsync',
        embed: 'HandleEmbedActivatedAsync',
    };

    #canvas;
    #memory;
    #inline;
    #blocks;
    #lists;
    #links;
    #tables;
    #writer;
    #inspector;
    #caretText;
    #textLabels;

    #owner;
    #debounceDelay;
    #debounceTimer = null;
    #controller = new AbortController();
    #isDisposed = false;

    /** Whether the task at hand is a press on the canvas, so the focus it gives the canvas keeps the caret where it was pressed. */
    #isPressed = false;

    /** The canvas as the source its edits read and write, the commit they take from it, and whether one went unheard. */
    #textSource;
    #commit = null;
    #isCommitUnheard = false;

    /** What the owner was last told of the selection: the block, the styles and whether it is a caret. */
    #lastSelectionKey = null;

    /** The transfers on their way into the canvas, each going in after the one before it, which a commit waits for. */
    #paste = Promise.resolve();

    /**
     * The drag the canvas started, until it ends: the event that started it, the style properties what it drags declares, the
     * style each styled element of the canvas held as it started, and whether the browser put what it carries into the canvas.
     * Its drop, which moves what the canvas holds already, is left to the browser.
     */
    #drag = null;

    constructor(target, { owner, debounceDelay = 400 }) {
        this.#canvas = new Canvas(target);
        this.#memory = new SelectionMemory(this.#canvas);
        this.#inline = new InlineFormatter(this.#canvas);
        this.#blocks = new BlockFormatter(this.#canvas);
        this.#lists = new ListFormatter(this.#canvas);
        this.#links = new Links(this.#canvas);
        this.#tables = new TableEditor(this.#canvas);
        this.#writer = new ContentWriter(this.#canvas, this.#memory);
        this.#inspector = new SelectionInspector(this.#canvas, this.#links);
        this.#caretText = new CaretText(this.#canvas, () => this.#markup());
        this.#textLabels = new TextLabels(this.#canvas, this.#memory, (plugin, texts) => this.#owner.invokeMethodAsync('GetTextLabelsAsync', plugin, texts));

        this.#owner = owner;
        this.#debounceDelay = debounceDelay;

        // The document's edits read the canvas through its markup, which the canvas commits at its own pace, and its suggestions read and
        // write its text around the caret.
        this.#textSource = TextSources.provide(target, {
            commitsUnchanged: false,
            read: () => this.#markup(),
            write: html => this.#write(html),
            selection: () => this.#selectionOffsets(),
            holdsFocus: () => target.contains(target.ownerDocument.activeElement),
            listen: (onInput, onCommit, signal) => {
                this.#commit = onCommit;
                signal.addEventListener('abort', () => { this.#commit = null; });

                // A pause that ended before the edits listened committed to nothing, so its commit is made as they start.
                if (this.#isCommitUnheard) {
                    this.#isCommitUnheard = false;
                    onCommit();
                }
            },
            readAroundCaret: () => this.#caretText.readAroundCaret(),
            measurePosition: offset => this.#caretText.measurePosition(offset),
            replace: (start, end, text, revision) => this.#replace(start, end, text, revision),
        });

        const { signal } = this.#controller;

        target.addEventListener('input', event => this.#handleInput(event), { signal });
        target.addEventListener('focus', () => this.#handleFocus(), { signal });
        target.addEventListener('blur', () => this.#handleBlur(), { signal });

        // A press gives the canvas the focus in the task that presses it, and a touch's compatibility press after its pointer is
        // up, so either marks the press for its own task alone, whether or not it is ever let go, as a context menu takes it.
        target.addEventListener('pointerdown', () => this.#markPress(), { signal });
        target.addEventListener('mousedown', () => this.#markPress(), { signal });

        // The input router commits the edit of the element holding the focus before it routes an action from it.
        target.addEventListener('change', () => this.#commitNow(), { signal });
        target.addEventListener('click', () => this.#reportSelection(), { signal });
        target.addEventListener('keyup', () => this.#reportSelection(), { signal });
        target.addEventListener('dblclick', event => this.#handleDoubleClick(event), { signal });
        target.addEventListener('paste', event => this.#handlePaste(event), { signal });

        // A copy and a cut carry the text a labeled text stands for.
        target.addEventListener('copy', () => this.#textLabels.revealSelected(), { signal });
        target.addEventListener('cut', () => this.#textLabels.revealSelected(), { signal });
        target.addEventListener('drop', event => this.#handleDrop(event), { signal });

        // Every drag the document starts or ends passes the document, the canvas's own among them, so no drag outlives its end there.
        document.addEventListener('dragstart', event => this.#startDrag(event), { capture: true, signal });
        document.addEventListener('dragend', () => this.#endDrag(), { capture: true, signal });

        // A drop's caret goes where it lands as the drop passes the document on its way to the canvas, ahead of any listener on the canvas,
        // so the canvas's edits read the start of the input it makes there.
        document.addEventListener('drop', event => this.#placeDropCaret(event), { capture: true, signal });

        document.addEventListener('selectionchange', () => this.#handleSelectionChange(), { signal });
    }

    /**
     * Opens whatever the author double-clicked in the dialog that built it, selecting the element
     * whole first so that confirming the dialog replaces it.
     */
    #handleDoubleClick(event) {
        const from = Canvas.elementOf(event.target);

        if (!from || !this.#canvas.contains(from)) {
            return;
        }

        const foundMedia = MediaMarkup.Kinds
            .map(({ kind, selector }) => ({ kind, element: from.closest(selector) }))
            .find(({ element }) => element && this.#canvas.contains(element));

        if (!foundMedia) {
            return;
        }

        // Replaces the word a double-click selects with the whole element.
        event.preventDefault();
        this.#canvas.selectNode(foundMedia.element);
        this.#memory.save();

        // A closing dialog returns a collapsed caret to the canvas; freezing keeps the element-wide
        // selection the replacement reads.
        this.#memory.freeze();

        if (foundMedia.kind === 'link' || foundMedia.kind === 'anchor') {
            this.#tell('HandleLinkActivatedAsync', foundMedia.kind === 'anchor');

            return;
        }

        // What the element holds can be large, an image carried as a data address among it.
        this.#tell(RichTextEditor.#Activations[foundMedia.kind], Transfer.of(MediaMarkup.read(foundMedia.kind, foundMedia.element)));
    }

    /**
     * The key distinguishing one selection snapshot from the last: its block, its styles and whether it is a caret.
     * Offsets stay out of the key, so a caret moving within one formatting reports nothing; a report carries the
     * offsets of the change that raised it.
     */
    static #keyOf(snapshot) {
        return snapshot ? JSON.stringify([snapshot.blockType, snapshot.activeStyles, snapshot.isCollapsed]) : null;
    }

    /** Reports to the owner, letting go of the rejection a disposed owner answers with. */
    #tell(method, ...args) {
        this.#owner?.invokeMethodAsync(method, ...args).catch(() => {});
    }

    dispose() {
        this.#isDisposed = true;

        if (this.#debounceTimer !== null) {
            clearTimeout(this.#debounceTimer);
            this.#debounceTimer = null;
        }

        this.#controller.abort();
        this.#textSource.dispose();
        this.#textLabels.dispose();
    }

    /** The markup the canvas commits: each labeled text as the text it stands for, and no pending-format marker. */
    #markup() {
        return InlineFormatter.stripMarkers(TextLabels.markupOf(this.#canvas.element));
    }

    /**
     * Takes the plugins whose labels the canvas draws, in registration order, each with the pattern its text matches, and answers the
     * plugins whose pattern won't compile.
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

    /** Answers, for each plugin, the stretches of the texts its pattern matches whose labels the canvas doesn't hold. */
    matchTextLabels(texts) {
        return this.#isDisposed ? [] : this.#textLabels.matchTexts(texts ?? []);
    }

    /** Holds the labels a plugin gave for texts asked for before they're written. */
    holdTextLabels(plugin, texts, labels) {
        if (!this.#isDisposed) {
            this.#textLabels.hold(plugin, texts ?? [], labels ?? []);
        }
    }

    /**
     * Writes the text in place of the range between the offsets, the caret after it, as an edit the canvas's edits hear as they hear
     * typing, announced first so they take where it began; where the canvas's markup stands at the revision and the canvas takes edits.
     */
    #replace(start, end, text, revision) {
        const element = this.#canvas.element;

        // The composer's maximum length holds in .NET, which refuses an edit past it whether typed or written here.
        if (this.#isDisposed || !element.isContentEditable || this.#caretText.revision !== revision) {
            return false;
        }

        const init = { bubbles: true, composed: true, inputType: 'insertReplacementText', data: text };

        if (!element.dispatchEvent(new InputEvent('beforeinput', { ...init, cancelable: true }))) {
            return false;
        }

        this.#caretText.write(start, end, text);
        element.dispatchEvent(new InputEvent('input', init));

        return true;
    }

    /**
     * Commits what the canvas holds through its edits at once, cutting its pause short, and settles once every transfer on its way
     * has gone in, each committing as it does.
     */
    commit() {
        this.#commitNow();

        return this.#paste;
    }

    /**
     * Settles once every transfer on its way, the last paste command's among them, has put what it carries into the canvas, or
     * found nothing it could put there; a paste command itself answers as the paste starts, since reading the clipboard may wait
     * for the reader's permission.
     */
    get pasteCompletion() {
        return this.#paste;
    }

    // A document of the owner's own, written through the canvas's edits.
    #write(html) {
        // The comparison ignores pending-format markers and labels, so a round trip leaves a pending mark armed and a label drawn.
        if (this.#markup() !== html) {
            this.#canvas.html = html;
            this.#lastSelectionKey = null;
            // The rewrite detached every node the remembered selection pointed into.
            this.#memory.forget();
            this.#textLabels.matchAll();
        }
    }

    /**
     * What the link dialog is about to act on: the text the selection covers, the address of the single
     * link it touches, and how many links it touches, through the transfer, since the selection can
     * cover the whole document.
     */
    beginLinkDialog(selector = 'a[href]') {
        const frozenRange = this.#memory.freeze();

        if (!frozenRange) {
            return Transfer.of({ text: '', href: null, name: null, opensInNewTab: false, count: 0 });
        }

        const selectedText = frozenRange.collapsed ? '' : Canvas.textOf(frozenRange);
        const touchedLinks = this.#links.getTouchingLinks(frozenRange, selector);
        const singleLink = touchedLinks.length === 1 ? touchedLinks[0] : null;
        const linkRange = document.createRange();

        if (singleLink) {
            linkRange.selectNodeContents(singleLink);
        }

        return Transfer.of({
            text: selectedText || (singleLink ? Canvas.textOf(linkRange) : ''),
            href: singleLink?.getAttribute('href') ?? null,
            name: singleLink?.getAttribute('name') ?? null,
            opensInNewTab: singleLink?.getAttribute('target') === '_blank',
            count: touchedLinks.length,
        });
    }

    /**
     * Freezes the selection the author last made for a plugin's dialog about to open, so the selection the dialog's own
     * controls take doesn't move where its insertion goes, and answers where it stands, or null where the canvas holds none.
     */
    freezeSelection() {
        const frozenRange = this.#memory.freeze();

        return frozenRange ? this.#canvas.offsetsOf(frozenRange) : null;
    }

    /** Releases the selection a plugin's dialog froze, so the canvas's edits land on the author's selection again. */
    releaseSelection() {
        this.#memory.release();
    }

    /**
     * Gives the canvas the focus with the selection over the text between two offsets, as the canvas counts its text, so
     * the author's next keystroke and the next edit land there, as a command gives it the focus.
     */
    select(start, end) {
        if (this.#isDisposed) {
            return;
        }

        this.#memory.remember(this.#canvas.rangeAt(start, end));
        this.#focusRemembered();
    }

    /**
     * Gives the canvas the focus with the selection the author last made in it, or the last edit left, where the next keystroke
     * lands. A canvas that already holds the focus keeps its selection as it stands, so a caret the author moved since stays.
     */
    focus() {
        if (this.#isDisposed || document.activeElement === this.#canvas.element) {
            return;
        }

        this.#focusRemembered();
    }

    #focusRemembered() {
        this.#canvas.focus();
        this.#memory.restore();
    }

    #markPress() {
        this.#isPressed = true;
        setTimeout(() => { this.#isPressed = false; }, 0);
    }

    /**
     * Writes text, as text, at the selection a plugin's dialog froze, or at the author's where none was frozen, answering
     * as exec does, and null where the frozen selection has gone, as the canvas being rewritten takes it.
     */
    writeText(text) {
        if (this.#isDisposed || !text || this.#memory.isFrozenLost) {
            return null;
        }

        return this.exec('insertText', text);
    }

    exec(command, value = null) {
        if (this.#isDisposed) {
            return null;
        }

        this.#canvas.focus();

        switch (command) {
            case 'bold':
            case 'italic':
            case 'underline':
            case 'subscript':
            case 'superscript':
            case 'code':
                this.#withSelection(() => this.#inline.toggle(command));
                break;

            case 'strikeThrough':
                this.#withSelection(() => this.#inline.toggle('strike'));
                break;

            case 'removeFormat':
                this.#withSelection(() => this.#inline.clearFormatting());
                break;

            case 'fontName':
                this.#withSelection(() => this.#inline.applyStyle('font-family', value));
                break;

            case 'fontSize':
                this.#withSelection(() => this.#inline.applyStyle('font-size', value));
                break;

            case 'foreColor':
                this.#withSelection(() => this.#inline.applyStyle('color', value));
                break;

            case 'hiliteColor':
                this.#withSelection(() => this.#inline.applyStyle('background-color', value));
                break;

            case 'insertUnorderedList':
                this.#withSelection(() => this.#lists.toggle(false));
                break;

            case 'insertOrderedList':
                this.#withSelection(() => this.#lists.toggle(true));
                break;

            case 'indent':
                this.#withSelection(() => this.#lists.indent());
                break;

            case 'outdent':
                this.#withSelection(() => this.#lists.outdent());
                break;

            case 'justifyLeft':
                this.#withSelection(() => this.#blocks.align('left'));
                break;

            case 'justifyCenter':
                this.#withSelection(() => this.#blocks.align('center'));
                break;

            case 'justifyRight':
                this.#withSelection(() => this.#blocks.align('right'));
                break;

            case 'justifyFull':
                this.#withSelection(() => this.#blocks.align('justify'));
                break;

            case 'formatBlock':
                this.#withSelection(() => this.#blocks.convert(value));
                break;

            case 'lead':
                this.#withSelection(() => this.#blocks.toggleLead());
                break;

            case 'lineHeight':
                this.#withSelection(() => this.#blocks.setLineHeight(value));
                break;

            case 'dir':
                this.#withSelection(() => this.#blocks.setDirection(value));
                break;

            case 'revealBlock':
                this.#blocks.reveal(value);
                break;

            case 'insertHorizontalRule':
                this.#withSelection(() => this.#blocks.insertRule());
                break;

            case 'createLink':
                this.#createLink(value);
                break;

            case 'unlink':
                this.#unwrapAnchors('a[href]');
                break;

            case 'removeAnchor':
                this.#unwrapAnchors('a[name]');
                break;

            case 'selectAll':
                this.#canvas.selectAll();
                this.#memory.save();
                break;

            case 'insertText':
                this.#writer.insertText(value);
                break;

            case 'insertHtml':
                this.#writer.insertHtml(value);
                break;

            case 'insertTable':
                this.#writer.insertHtml(TableEditor.markup(value));
                break;

            case 'tableAddRowBefore':
                this.#withSelection(() => this.#tables.addRow(true));
                break;

            case 'tableAddRowAfter':
                this.#withSelection(() => this.#tables.addRow(false));
                break;

            case 'tableDeleteRow':
                this.#withSelection(() => this.#tables.deleteRow());
                break;

            case 'tableAddColBefore':
                this.#withSelection(() => this.#tables.addColumn(true));
                break;

            case 'tableAddColAfter':
                this.#withSelection(() => this.#tables.addColumn(false));
                break;

            case 'tableDeleteCol':
                this.#withSelection(() => this.#tables.deleteColumn());
                break;

            case 'tableToggleHeader':
                this.#withSelection(() => this.#tables.toggleHeader());
                break;

            case 'tableDelete':
                this.#withSelection(() => this.#tables.deleteTable());
                break;

            case 'insertImage':
                this.#writer.insertHtml(MediaMarkup.image(value));
                break;

            case 'insertResource':
                this.#writer.insertHtml(MediaMarkup.resource(value));
                break;

            case 'insertVideo':
                this.#writer.insertHtml(MediaMarkup.video(value));
                break;

            case 'insertEmbed':
                this.#writer.insertHtml(MediaMarkup.embed(value));
                break;

            case 'replaceContent':
                this.#canvas.html = value ?? '';
                // The rewrite detached every node the remembered selection pointed into.
                this.#memory.forget();
                this.#textLabels.matchAll();
                break;

            case 'pasteText':
                this.#pasteText();
                break;

            case 'pasteWord':
                this.#pasteWord();
                break;
        }

        // The document the command leaves reaches the owner as an edit, ahead of this answer.
        this.#commitNow();
        const selection = this.#inspector.snapshot();
        this.#lastSelectionKey = RichTextEditor.#keyOf(selection);

        return { selection };
    }

    /** Runs an operation over the selection the author last made in the canvas, and keeps its outcome. */
    #withSelection(operation) {
        this.#memory.restore();
        operation();
        this.#memory.save();
    }

    // An edit remembers the caret it left at once, ahead of the selection change the browser tells of later, so a focus or a restore
    // that comes between puts back where the author is typing.
    #handleInput(event) {
        this.#memory.save();

        const drag = this.#ownDrag();
        if (event.inputType === 'insertFromDrop' && drag) {
            drag.isDroppedHere = true;
        }

        this.#scheduleCommit();
    }

    // Commits what the canvas holds once its edits pause.
    #scheduleCommit() {
        if (this.#debounceTimer !== null) {
            clearTimeout(this.#debounceTimer);
        }

        this.#debounceTimer = setTimeout(() => {
            this.#debounceTimer = null;
            this.#flushContent();
        }, this.#debounceDelay);
    }

    /**
     * Gives the text a drag within the canvas moved back the markup it had, where the browser wrapped it in the styles of the
     * place it left, keeping the style properties the dragged text declared, the styles the move left as they were, and the
     * text selected as the move left it.
     */
    #keepMovedMarkup(drag) {
        const range = this.#canvas.currentRange();
        if (!range || !this.#canvas.contains(range.startContainer)) {
            return;
        }

        const { start, end } = this.#canvas.offsetsOf(range);
        this.#inline.dropRedundantStyles(range, drag.declaredProperties, drag.stylesAtStart);
        this.#canvas.normalize();

        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(this.#canvas.rangeAt(start, end));
        this.#scheduleCommit();
    }

    // A focus that comes any way but a press on the canvas, a closing dialog handing it back, Tab or a script's focus, puts back
    // the selection the next edit lands on, the one a dialog froze among them, which stays frozen for the edit, since the browser
    // may already have put the caret at the canvas's start. A press keeps the caret where it was pressed.
    #handleFocus() {
        if (this.#isPressed) {
            return;
        }

        this.#memory.show();
    }

    #handleBlur() {
        // A format armed at the caret but never typed into is dropped as focus leaves.
        this.#inline.clearPendingMarkers();

        this.#commitNow();
        this.#reportSelection();
    }

    // Commits what the canvas holds at once, cutting its pause short.
    #commitNow() {
        if (this.#debounceTimer !== null) {
            clearTimeout(this.#debounceTimer);
            this.#debounceTimer = null;
        }

        this.#flushContent();
    }

    #flushContent() {
        if (this.#isDisposed) {
            return;
        }

        // The labels the edits call for are drawn as they commit.
        this.#textLabels.matchTouched();

        if (this.#commit) {
            this.#commit();
        } else {
            this.#isCommitUnheard = true;
        }
    }

    /**
     * Where the canvas's selection stands, in the offsets it reports its selection in: the document's where it lies in the canvas, as
     * typing leaves it, or the one the author last made, which a commit as the focus leaves still holds, and null where it holds none.
     */
    #selectionOffsets() {
        const currentRange = this.#canvas.currentRange();
        const range = currentRange && this.#canvas.contains(currentRange.startContainer) ? currentRange : this.#memory.peek();

        return range ? this.#canvas.offsetsOf(range) : null;
    }

    #handleSelectionChange() {
        const selection = window.getSelection();
        if (!selection || selection.rangeCount === 0) {
            return;
        }

        const element = Canvas.elementOf(selection.anchorNode);

        if (element && this.#canvas.contains(element)) {
            this.#textLabels.keepSelectionWhole();
            this.#reportSelection();
        }
    }

    /** Remembers the selection and tells the owner of it, once per distinct block, styles and caret-or-range. */
    #reportSelection() {
        if (this.#isDisposed) {
            return;
        }

        this.#memory.save();
        const snapshot = this.#inspector.snapshot();
        if (!snapshot) {
            return;
        }

        const key = RichTextEditor.#keyOf(snapshot);
        if (key === this.#lastSelectionKey) {
            return;
        }

        this.#lastSelectionKey = key;
        this.#tell('HandleSelectionChangedAsync', snapshot);
    }

    /**
     * Unwraps every matching anchor the selection touches, keeping whatever text each held.
     * A caret inside one is enough, and a selection overlapping several unwraps all of them.
     */
    #unwrapAnchors(selector) {
        this.#memory.restore();

        const range = this.#canvas.currentRange();
        if (!range) {
            return;
        }

        if (this.#links.unwrapTouching(range, selector) === 0) {
            return;
        }

        // Unwrapping leaves the text split where the anchor used to start and end.
        this.#canvas.normalize();
        this.#memory.save();
    }

    #createLink(data) {
        const range = this.#memory.peek();
        const selectedText = range && !range.collapsed ? Canvas.textOf(range) : '';
        const html = Links.markup(data, selectedText);

        if (!html) {
            return;
        }

        // Whatever the selection already covered becomes one link, so the links it replaces go first.
        // Their text nodes survive the unwrapping, which leaves the range covering the same words.
        if (!data.isAnchor && range && !range.collapsed) {
            this.#links.unwrapTouching(range, 'a[href]');
        }

        this.#writer.insertHtml(html);
    }

    /**
     * Puts what a paste the browser makes carries into the canvas as the paste commands do, its markup through the
     * sanitizer, where the browser would write it as it came until the canvas commits.
     */
    #handlePaste(event) {
        if (!RichTextEditor.#carriesContent(event.clipboardData)) {
            return;
        }

        event.preventDefault();
        this.#memory.forget();
        this.#memory.save();
        this.#insertTransfer(event.clipboardData);
    }

    /**
     * Puts what a drop from outside the canvas carries where it lands, as a paste does; a drop of a drag the canvas
     * started moves what the canvas holds already, which the browser does.
     */
    #handleDrop(event) {
        if (!this.#takesDrop(event)) {
            return;
        }

        event.preventDefault();
        this.#insertTransfer(event.dataTransfer);
    }

    /** Puts the caret where a drop the canvas takes lands, before the drop reaches the canvas. */
    #placeDropCaret(event) {
        if (this.#isDisposed || !(event.target instanceof Node) || !this.#canvas.contains(event.target) || !this.#takesDrop(event)) {
            return;
        }

        this.#memory.forget();

        const range = RichTextEditor.#caretRangeAt(event.clientX, event.clientY);
        const selection = window.getSelection();

        if (range && selection && this.#canvas.contains(range.startContainer)) {
            selection.removeAllRanges();
            selection.addRange(range);
            this.#memory.save();
        }
    }

    // A drop from outside the canvas carrying content is the canvas's to put in; one of a drag the canvas started is the browser's.
    #takesDrop(event) {
        return this.#ownDrag() === null && RichTextEditor.#carriesContent(event.dataTransfer);
    }

    // The drag the canvas started, while the event that started it stands: a start a listener cancelled starts no drag, which never ends.
    #ownDrag() {
        return this.#drag?.start.defaultPrevented === false ? this.#drag : null;
    }

    /**
     * Takes a drag the canvas starts as its own, with the style properties what it drags declares and the style each styled
     * element of the canvas holds, and ends any drag started before it. The browser tells the drag's end at the canvas where
     * its move took the node the drag left from out of the canvas, and at that node alone where the node left the document,
     * so its end is heard at both.
     */
    #startDrag(event) {
        if (!this.#canvas.contains(event.target)) {
            this.#drag = null;
            return;
        }

        // A drag moves the text a labeled text stands for.
        this.#textLabels.revealSelected();

        const range = this.#canvas.currentRange();
        const drag = {
            start: event,
            declaredProperties: range && this.#canvas.contains(range.startContainer) ? this.#inline.declaredPropertiesOf(range) : new Set(),
            stylesAtStart: new Map(Array.from(this.#canvas.element.querySelectorAll('[style]'), element => [element, element.getAttribute('style')])),
            isDroppedHere: false,
        };

        this.#drag = drag;
        event.target.addEventListener('dragend', () => {
            if (this.#drag === drag) {
                this.#endDrag();
            }
        }, { once: true, signal: this.#controller.signal });
    }

    // WebKit selects the text a drag moved only as the drag ends, so its markup is put right then.
    #endDrag() {
        const drag = this.#drag;
        this.#drag = null;

        if (drag?.isDroppedHere) {
            this.#keepMovedMarkup(drag);
        }
    }

    /**
     * Puts what a paste or a drop carries into the canvas: its text at once, and its markup, as the browser's sanitizer keeps it, once
     * the owner's sanitizer has passed it, at the place it was meant for, or its text there where the owner answered no markup.
     */
    #insertTransfer(transfer) {
        const html = transfer.getData('text/html');

        if (html) {
            const content = { markup: sanitize(html), text: transfer.getData('text/plain') };
            this.#queueTransfer(Promise.resolve(content), this.#writer.restoreRange());
            return;
        }

        this.#writer.insertText(transfer.getData('text/plain'));
        this.#flushContent();
    }

    /**
     * Puts in what a transfer reads once every transfer before it has gone in: its text over the remembered selection, and its markup
     * over the range it was meant for once the owner's sanitizer has passed it, where null means the canvas's end, or there the text it
     * carries beside the markup where the owner answered none. A range the canvas was written over meanwhile takes nothing. A transfer
     * that fails puts nothing in, and the page's console reports it, since the connection that failed can't carry its own failure.
     */
    #queueTransfer(reading, range) {
        const rewriteCount = this.#canvas.rewriteCount;
        const outcome = reading.then(content => ({ content }), error => ({ error }));

        if (range) {
            this.#memory.hold(range);
        }

        this.#paste = this.#paste
            .then(() => outcome)
            .then(async ({ content, error }) => {
                if (error) {
                    throw error;
                }

                if (this.#isDisposed) {
                    return;
                }

                if (content?.markup) {
                    const sanitized = await this.#owner.invokeMethodAsync('SanitizeMarkupAsync', Transfer.of(content.markup));

                    if (this.#isDisposed || this.#canvas.rewriteCount !== rewriteCount) {
                        return;
                    }

                    const markup = sanitized || RichTextEditor.#markupOfText(content.text);

                    if (markup) {
                        this.#putMarkup(markup, range);
                    }
                } else if (content?.text) {
                    this.#writer.insertText(content.text);
                    this.#flushContent();
                }
            })
            .catch(error => console.error('The rich text canvas couldn\'t put in what a paste or a drop carried.', error))
            .finally(() => {
                if (range) {
                    this.#memory.letGo(range);
                }
            });
    }

    /**
     * Puts sanitized markup in over a range, takes out of what it put in each declaration that changes nothing the canvas shows, other
     * than those of the properties declared around it, as a drag's move does, and commits. The selection goes past it where the canvas
     * holds the focus and the reader's selection still stands where the transfer was to go, and the remembered selection does where it
     * stands there; either left elsewhere stays where the reader put it. A transfer still on its way to where this one goes, or into
     * what it replaces, goes in past it, as it would at the caret this one leaves.
     */
    #putMarkup(markup, range) {
        const around = range?.cloneRange();
        around?.collapse(true);
        const declaredProperties = around ? this.#inline.declaredPropertiesOf(around) : new Set();
        const stylesBefore = new Map(Array.from(this.#canvas.element.querySelectorAll('[style]'), element => [element, element.getAttribute('style')]));
        const followingRanges = range ? this.#memory.heldWithin(range) : [];
        const selected = this.#canvas.currentRange();
        const remembered = this.#memory.peek();
        const isSelectionFollowing = range !== null && this.#holdsFocus() && selected !== null && RichTextEditor.#standsAt(selected, range);
        const isMemoryFollowing = range !== null && !isSelectionFollowing && remembered !== null && RichTextEditor.#standsAt(remembered, range);
        // A range moves as the insertion splits and joins the texts it stands in, where WebKit's caret keeps its offset in the text it
        // stood in though the range its selection reports moves, so the reader's selection is kept as a range of its own and put back.
        const readerRange = !isSelectionFollowing && selected !== null && this.#canvas.contains(selected.startContainer) ? selected.cloneRange() : null;
        const isReaderBackward = readerRange !== null && RichTextEditor.#isBackward(window.getSelection(), selected);
        const { insertedNodes, caret } = this.#writer.insertHtmlAt(markup, range);

        if (insertedNodes.length > 0) {
            const inserted = document.createRange();
            inserted.setStartBefore(insertedNodes[0]);
            inserted.setEndAfter(insertedNodes.at(-1));

            // The caret is a live range, which moves as the styles dropped and the texts joined move what it stands by.
            this.#inline.dropRedundantStyles(inserted, declaredProperties, stylesBefore);
            this.#canvas.normalize();
        }

        if (caret) {
            if (isSelectionFollowing) {
                const selection = window.getSelection();
                selection.removeAllRanges();
                selection.addRange(caret.cloneRange());
                this.#memory.save();
            } else if (isMemoryFollowing) {
                this.#memory.remember(caret);
            }

            for (const following of followingRanges) {
                following.setStart(caret.endContainer, caret.endOffset);
                following.collapse(true);
            }
        }

        const current = readerRange ? this.#canvas.currentRange() : null;

        // A canvas holding the focus takes the reader's selection back whatever its selection reports, since WebKit's caret can stand
        // elsewhere, in the direction the reader made it; a composition under way keeps the selection its input method holds.
        if (readerRange && !this.#textLabels.isComposing && (this.#holdsFocus() || current === null || !RichTextEditor.#standsAt(current, readerRange))) {
            RichTextEditor.#select(readerRange, isReaderBackward);
        }

        this.#flushContent();
    }

    // The markup that holds a text as it reads, which is none where the text is none or empty.
    static #markupOfText(text) {
        if (!text) {
            return null;
        }

        const holder = document.createElement('div');
        holder.textContent = text;

        return holder.innerHTML;
    }

    /** Whether the canvas holds the focus. */
    #holdsFocus() {
        return this.#canvas.contains(this.#canvas.element.ownerDocument.activeElement);
    }

    // Whether a selection runs from the end of its range back to its start.
    static #isBackward(selection, range) {
        return !range.collapsed && selection.anchorNode === range.endContainer && selection.anchorOffset === range.endOffset;
    }

    // Selects a range, from its end back to its start where it's backward.
    static #select(range, isBackward) {
        const selection = window.getSelection();

        if (isBackward) {
            selection.setBaseAndExtent(range.endContainer, range.endOffset, range.startContainer, range.startOffset);
        } else {
            selection.setBaseAndExtent(range.startContainer, range.startOffset, range.endContainer, range.endOffset);
        }
    }

    // Whether a range stands where another does, at both of its ends.
    static #standsAt(range, place) {
        return range.startContainer.getRootNode() === place.startContainer.getRootNode()
            && range.compareBoundaryPoints(Range.START_TO_START, place) === 0
            && range.compareBoundaryPoints(Range.END_TO_END, place) === 0;
    }

    static #carriesContent(transfer) {
        return Boolean(transfer?.getData('text/html') || transfer?.getData('text/plain'));
    }

    /** The caret at a point of the page, where the browser can say. */
    static #caretRangeAt(x, y) {
        if (document.caretPositionFromPoint) {
            const position = document.caretPositionFromPoint(x, y);

            if (!position) {
                return null;
            }

            const range = document.createRange();
            range.setStart(position.offsetNode, position.offset);
            range.collapse(true);

            return range;
        }

        return document.caretRangeFromPoint?.(x, y) ?? null;
    }

    // Reads the clipboard's text for a paste command, which goes in after every transfer before it.
    #pasteText() {
        this.#queueTransfer(RichTextEditor.#readClipboardText().then(text => ({ text })), null);
    }

    // Reads the clipboard's markup for a paste command, which goes in over the selection the command was given, or its text where it
    // carries none.
    #pasteWord() {
        if (!navigator.clipboard?.read) {
            this.#pasteText();
            return;
        }

        const reading = navigator.clipboard.read().then(async items => {
            for (const item of items) {
                if (item.types.includes('text/html')) {
                    const text = item.types.includes('text/plain') ? await (await item.getType('text/plain')).text() : null;

                    return { markup: sanitize(await (await item.getType('text/html')).text()), text };
                }
            }

            return { text: await RichTextEditor.#readClipboardText() };
        }, RichTextEditor.#keepClipboardRefusal);

        this.#queueTransfer(reading, this.#writer.restoreRange());
    }

    // The clipboard's text, where the browser reads it, and none where the reader didn't let it be read.
    static #readClipboardText() {
        return navigator.clipboard?.readText
            ? navigator.clipboard.readText().catch(RichTextEditor.#keepClipboardRefusal)
            : Promise.resolve(null);
    }

    // A reader who doesn't let the clipboard be read pastes nothing, and every other failure stays one.
    static #keepClipboardRefusal(error) {
        if (error?.name === 'NotAllowedError') {
            return null;
        }

        throw error;
    }
}
