import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { attach as attachRichTextEditor } from '#composer/RichTextEditor.js';
import { Canvas } from '#composer/RichTextEditor/Canvas.js';
import { TextEdits } from '#browser/text/TextEdits.js';
import { TextSources } from '#browser/text/TextSources.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { fakeOwner } from '#support/owner.js';

describe('RichTextEditor', () => {
    /** @type {HTMLElement} */
    let editor;
    /** @type {ReturnType<typeof fakeOwner>} */
    let owner;

    // The editors attached in a test, whose listeners on the document stay until they are disposed after it.
    const handles = [];
    const attach = (target, options) => {
        const handle = attachRichTextEditor(target, options);
        handles.push(handle);

        return handle;
    };

    // A clipboard of the test's own on the navigator, which its prototype's gives way to again after the test.
    function stubClipboard(clipboard) {
        Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
        return clipboard;
    }

    beforeEach(() => {
        vi.useFakeTimers();
        document.body.innerHTML = '<div id="editor" contenteditable="true"><p>Hello world</p></div>';
        editor = document.querySelector('#editor');
        owner = fakeOwner();
        // The owner's sanitizer keeps the markup a paste or a drop sends it as it came.
        owner.invokeMethodAsync.mockImplementation((method, transfer) => Promise.resolve(method === 'SanitizeMarkupAsync' ? transfer.value : undefined));
    });

    afterEach(() => cleanUp(
        () => disposeEach(handles.splice(0)),
        () => delete navigator.clipboard,
        () => vi.useRealTimers(),
    ));

    /** Listens as the canvas's edits do, recording the document the canvas holds at each commit. */
    function listenToCommits() {
        const source = TextSources.of(editor);
        const commits = [];
        const controller = new AbortController();
        source.listen(() => {}, () => commits.push(source.read()), controller.signal);

        return { source, commits, controller };
    }

    it('provides its canvas as the source its edits read and write, a commit never counting where the document stayed', () => {
        attach(editor, { owner });

        const source = TextSources.of(editor);

        expect(source.read()).toBe('<p>Hello world</p>');
        expect(source.commitsUnchanged).toBe(false);
    });

    it('provides the selection in its canvas, in the offsets it reports its selection in', () => {
        attach(editor, { owner });
        const range = document.createRange();
        range.setStart(editor.querySelector('p').firstChild, 5);
        range.setEnd(editor.querySelector('p').firstChild, 11);
        window.getSelection().removeAllRanges();
        window.getSelection().addRange(range);

        expect(TextSources.of(editor).selection()).toEqual({ start: 5, end: 11 });
    });

    it('provides the selection the author last made in its canvas once the document\'s selection is elsewhere, and none before any', () => {
        document.body.insertAdjacentHTML('beforeend', '<p id="outside">Outside</p>');
        attach(editor, { owner });
        const source = TextSources.of(editor);
        const outside = document.createRange();
        outside.selectNodeContents(document.querySelector('#outside'));
        window.getSelection().removeAllRanges();
        window.getSelection().addRange(outside);
        const before = source.selection();
        const caret = document.createRange();
        caret.setStart(editor.querySelector('p').firstChild, 5);
        window.getSelection().removeAllRanges();
        window.getSelection().addRange(caret);
        editor.dispatchEvent(new Event('keyup'));
        window.getSelection().removeAllRanges();
        window.getSelection().addRange(outside);

        expect(before).toBeNull();
        expect(source.selection()).toEqual({ start: 5, end: 5 });
    });

    it('writes a document of its owner through its source', () => {
        attach(editor, { owner });

        TextSources.of(editor).write('<p>Updated</p>');

        expect(editor.innerHTML).toBe('<p>Updated</p>');
    });

    it('commits the document once typing pauses', () => {
        attach(editor, { owner, debounceDelay: 300 });
        const { commits } = listenToCommits();

        editor.innerHTML = '<p>Typing...</p>';
        editor.dispatchEvent(new Event('input', { bubbles: true }));

        expect(commits).toEqual([]);

        vi.advanceTimersByTime(300);

        expect(commits).toEqual(['<p>Typing...</p>']);
    });

    it('commits a document its pause committed before its edits listened as they start listening', () => {
        attach(editor, { owner, debounceDelay: 300 });

        editor.innerHTML = '<p>Typed early</p>';
        editor.dispatchEvent(new Event('input', { bubbles: true }));
        vi.advanceTimersByTime(300);
        const { commits } = listenToCommits();

        expect(commits).toEqual(['<p>Typed early</p>']);
    });

    it('commits the document at once as the canvas loses the focus', () => {
        attach(editor, { owner, debounceDelay: 300 });
        const { commits } = listenToCommits();

        editor.innerHTML = '<p>Immediate blur</p>';
        editor.dispatchEvent(new Event('input', { bubbles: true }));
        editor.dispatchEvent(new Event('blur', { bubbles: true }));
        vi.advanceTimersByTime(300);

        expect(commits).toEqual(['<p>Immediate blur</p>']);
    });

    it('commits the document at once as the input router commits the edit of the element holding the focus', () => {
        attach(editor, { owner, debounceDelay: 300 });
        const { commits } = listenToCommits();

        editor.innerHTML = '<p>Before a shortcut</p>';
        editor.dispatchEvent(new Event('input', { bubbles: true }));
        editor.dispatchEvent(new Event('change', { bubbles: true }));
        vi.advanceTimersByTime(300);

        expect(commits).toEqual(['<p>Before a shortcut</p>']);
    });

    it('commits the document a command leaves ahead of answering with its selection', () => {
        const handle = attach(editor, { owner });
        const { commits } = listenToCommits();
        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        const result = handle.exec('bold');

        expect(commits).toEqual(['<p><b>Hello world</b></p>']);
        expect(result).not.toHaveProperty('html');
        expect(result.selection.activeStyles).toContain('bold');
    });

    it('hears nothing of the canvas once disposed', () => {
        const handle = attach(editor, { owner });
        handle.dispose();

        expect(TextSources.of(editor).read()).toBeUndefined();
    });

    it('converts the block the caret sits in', () => {
        const handle = attach(editor, { owner });
        const text = editor.querySelector('p').firstChild;
        const range = document.createRange();
        range.setStart(text, 2);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('formatBlock', 'h1');

        expect(editor.innerHTML).toBe('<h1>Hello world</h1>');
    });

    it('keeps a selection whose boundaries are the block itself over the text it converts', () => {
        editor.innerHTML = '<p>first</p><p>second</p>';
        const handle = attach(editor, { owner });
        const second = editor.querySelectorAll('p')[1];
        const range = document.createRange();
        range.setStart(second, 0);
        range.setEnd(second, 1);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('formatBlock', 'h4');
        const restored = selection.getRangeAt(0);

        expect(editor.innerHTML).toBe('<p>first</p><h4>second</h4>');
        expect(restored.startContainer).toBe(editor.querySelector('h4'));
        expect(restored.endContainer).toBe(editor.querySelector('h4'));
        expect(restored.toString()).toBe('second');
    });

    it('converts text typed straight into the canvas, which stands in no block, as a paragraph of its own', () => {
        editor.innerHTML = 'Title';
        const handle = attach(editor, { owner });
        const text = editor.firstChild;
        const range = document.createRange();
        range.setStart(text, 5);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('formatBlock', 'h1');
        const restored = selection.getRangeAt(0);

        expect(editor.innerHTML).toBe('<h1>Title</h1>');
        expect(restored.startContainer).toBe(text);
        expect(restored.startOffset).toBe(5);
    });

    it('converts loose text a selection spans with the blocks beside it, each run of it a block of its own', () => {
        editor.innerHTML = 'one<b>two</b><p>three</p>four';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.setStart(editor, 0);
        range.setEnd(editor, editor.childNodes.length);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('formatBlock', 'h3');
        const restored = selection.getRangeAt(0);

        expect(editor.innerHTML).toBe('<h3>one<b>two</b></h3><h3>three</h3><h3>four</h3>');
        expect(restored.toString()).toBe('onetwothreefour');
    });

    it('leaves loose text the selection does not touch where it stands', () => {
        editor.innerHTML = 'before<p>inside</p>';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.setStart(editor.querySelector('p').firstChild, 2);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('formatBlock', 'h2');

        expect(editor.innerHTML).toBe('before<h2>inside</h2>');
    });

    it('converts every block a selection spans, leaving nested ones to their innermost', () => {
        editor.innerHTML = '<p>first</p><blockquote><p>second</p></blockquote><p>third</p>';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.setStart(editor.querySelector('p').firstChild, 1);
        range.setEnd(editor.querySelectorAll('p')[2].firstChild, 3);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('formatBlock', 'h2');

        expect(editor.innerHTML).toBe('<h2>first</h2><blockquote><h2>second</h2></blockquote><h2>third</h2>');
    });

    it('reveals a block by index, with the caret at its start', () => {
        editor.innerHTML = '<p>first</p><p>second</p><p>third</p>';
        const handle = attach(editor, { owner });
        const revealed = [];
        vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(function () { revealed.push(this); });

        handle.exec('revealBlock', 2);
        const caret = window.getSelection().getRangeAt(0);

        expect(revealed).toEqual([editor.querySelectorAll('p')[2]]);
        expect(caret.collapsed).toBe(true);
        expect(caret.startContainer).toBe(editor.querySelectorAll('p')[2]);
        expect(caret.startOffset).toBe(0);
    });

    it('leaves the caret alone when asked to reveal a block past the last', () => {
        editor.innerHTML = '<p>only</p>';
        const handle = attach(editor, { owner });
        vi.spyOn(Element.prototype, 'scrollIntoView').mockImplementation(() => { throw new Error('nothing to reveal'); });

        expect(() => handle.exec('revealBlock', 4)).not.toThrow();
    });

    it('aligns the block the caret sits in', () => {
        const handle = attach(editor, { owner });
        const text = editor.querySelector('p').firstChild;
        const range = document.createRange();
        range.setStart(text, 2);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('justifyCenter');

        expect(editor.querySelector('p').style.textAlign).toBe('center');
    });

    it('selects the whole canvas', () => {
        const handle = attach(editor, { owner });

        handle.exec('selectAll');

        expect(window.getSelection().toString()).toBe('Hello world');
    });

    it.each([
        ['foreColor', 'color', '#d32f2f'],
        ['hiliteColor', 'background-color', '#ffff00'],
        ['fontName', 'font-family', 'Georgia'],
    ])('writes %s as an inline style over the selection', (command, property, value) => {
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec(command, value);

        const span = editor.querySelector('span');
        expect(span).not.toBeNull();
        expect(span.style.getPropertyValue(property)).toBe(value);
        expect(span.textContent).toBe('Hello world');
    });

    it('writes the font size exactly as the caller expressed it', () => {
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('fontSize', '1.5rem');

        expect(editor.querySelector('span').style.fontSize).toBe('1.5rem');
    });

    it('unwraps the span when a font size is cleared', () => {
        editor.innerHTML = '<p><span style="font-size: 1.5rem;">Hello world</span></p>';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('fontSize', null);

        expect(editor.querySelector('span')).toBeNull();
        expect(editor.querySelector('p').innerHTML).toBe('Hello world');
    });

    it('writes semantic markup for bold rather than a styled span', () => {
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('bold');

        expect(editor.querySelector('b')).not.toBeNull();
        expect(editor.querySelector('span')).toBeNull();
    });

    it('keeps what holds no text elsewhere in the document as it formats a selection', () => {
        editor.innerHTML = '<p>Hello world</p><p><video class="forma-composer-resource" src="/media/clip.mp4" controls></video></p><ul><li></li></ul><p>After</p>';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('bold');

        expect(editor.querySelector('b').textContent).toBe('Hello world');
        expect(editor.querySelector('p > video')).not.toBeNull();
        expect(editor.querySelector('ul > li')).not.toBeNull();
    });

    it('keeps a paragraph holding a video alone as it formats a selection reaching across it', () => {
        editor.innerHTML = '<p>Hello</p><p><video class="forma-composer-resource" src="/media/clip.mp4" controls></video></p><p>After</p>';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.setStart(editor.querySelector('p').firstChild, 2);
        range.setEnd(editor.querySelectorAll('p')[2].firstChild, 3);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('bold');

        expect(editor.querySelector('p > video, p > b > video')).not.toBeNull();
    });

    it('reports colors as hex so they match the toolbar options', () => {
        editor.innerHTML = '<p><span style="color: rgb(211, 47, 47);">Hello world</span></p>';
        const handle = attach(editor, { owner });

        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('span').firstChild);
        const selected = window.getSelection();
        selected.removeAllRanges();
        selected.addRange(range);

        const { selection } = handle.exec('bold');

        expect(selection.activeStyles).toContain('text-color:#d32f2f');
    });

    it('reports link and anchor as active styles so the toolbar can offer removal', () => {
        editor.innerHTML = '<p><a href="https://example.com">Site</a><a id="stage" name="stage">Stage</a></p>';
        const handle = attach(editor, { owner });
        const [link, anchor] = editor.querySelectorAll('a');
        const selected = window.getSelection();

        const linkRange = document.createRange();
        linkRange.selectNodeContents(link);
        selected.removeAllRanges();
        selected.addRange(linkRange);

        expect(handle.exec('bold').selection.activeStyles).toContain('link');

        const anchorRange = document.createRange();
        anchorRange.selectNodeContents(anchor);
        selected.removeAllRanges();
        selected.addRange(anchorRange);

        expect(handle.exec('bold').selection.activeStyles).toContain('anchor');
    });

    it('gives lead to the paragraph loose text joins, never to the canvas', () => {
        editor.innerHTML = 'Intro';
        const handle = attach(editor, { owner });
        const range = document.createRange();
        range.setStart(editor.firstChild, 2);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('lead');

        expect(editor.innerHTML).toBe('<p class="forma-composer-lead">Intro</p>');
        expect(editor.classList.contains('forma-composer-lead')).toBe(false);
    });

    it('toggles lead paragraph class', () => {
        const handle = attach(editor, { owner });

        handle.exec('lead');
        expect(editor.querySelector('p').classList.contains('forma-composer-lead')).toBe(true);

        handle.exec('lead');
        expect(editor.querySelector('p').classList.contains('forma-composer-lead')).toBe(false);
    });

    it('sets direction on the active block', () => {
        const handle = attach(editor, { owner });

        handle.exec('dir', 'rtl');
        expect(editor.querySelector('p').getAttribute('dir')).toBe('rtl');

        handle.exec('dir', 'ltr');
        expect(editor.querySelector('p').getAttribute('dir')).toBe('ltr');

        handle.exec('dir', null);
        expect(editor.querySelector('p').hasAttribute('dir')).toBe(false);
    });

    it('sets line height on the active block', () => {
        const handle = attach(editor, { owner });

        handle.exec('lineHeight', '1.8');
        expect(editor.querySelector('p').style.lineHeight).toBe('1.8');

        handle.exec('lineHeight', null);
        expect(editor.querySelector('p').style.lineHeight).toBe('');
    });

    it('inserts a horizontal rule between the split halves of the block', () => {
        const handle = attach(editor, { owner });
        const text = editor.querySelector('p').firstChild;
        const range = document.createRange();
        range.setStart(text, 5);
        range.collapse(true);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('insertHorizontalRule');

        expect(editor.innerHTML).toBe('<p>Hello</p><hr><p> world</p>');
    });

    it('inserts link with href and target', () => {
        const handle = attach(editor, { owner });

        handle.exec('createLink', {
            href: 'https://example.com',
            name: 'Example Site',
            openInNewTab: true,
        });

        const link = editor.querySelector('a');
        expect(link).not.toBeNull();
        expect(link.getAttribute('href')).toBe('https://example.com');
        expect(link.getAttribute('target')).toBe('_blank');
        expect(link.textContent).toBe('Example Site');
    });

    it('falls back to the href when no name is supplied', () => {
        const handle = attach(editor, { owner });

        handle.exec('createLink', { href: 'https://example.com' });

        expect(editor.querySelector('a').textContent).toBe('https://example.com');
    });

    it('inserts anchor with id and name', () => {
        const handle = attach(editor, { owner });

        handle.exec('createLink', {
            isAnchor: true,
            name: 'section-1',
        });

        const anchor = editor.querySelector('a[name="section-1"]');
        expect(anchor).not.toBeNull();
        expect(anchor.getAttribute('id')).toBe('section-1');
    });

    it('wraps the selected text when anchoring rather than inserting an empty anchor', () => {
        editor.innerHTML = '<p>Stage report</p>';
        const handle = attach(editor, { owner });

        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('createLink', { isAnchor: true, name: 'stage' });

        const anchor = editor.querySelector('a[name="stage"]');
        expect(anchor).not.toBeNull();
        expect(anchor.textContent).toBe('Stage report');
    });

    it('uses the selected text as the link name when the dialog leaves it blank', () => {
        editor.innerHTML = '<p>Stage report</p>';
        const handle = attach(editor, { owner });

        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('createLink', { href: 'https://example.com' });

        expect(editor.querySelector('a').textContent).toBe('Stage report');
    });

    it('reports the saved selection text so the link dialog can prefill from it', () => {
        editor.innerHTML = '<p>Stage report</p>';
        const handle = attach(editor, { owner });

        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);
        document.dispatchEvent(new Event('selectionchange'));

        expect(handle.beginLinkDialog().value.text).toBe('Stage report');
    });

    it('anchors the text a dialog was opened against even after the caret collapses', () => {
        editor.innerHTML = '<p>Stage report</p>';
        const handle = attach(editor, { owner });

        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('p'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);
        document.dispatchEvent(new Event('selectionchange'));

        // Opening the dialog freezes the range; closing it collapses the live caret.
        handle.beginLinkDialog('a[name]');
        selection.collapseToEnd();
        document.dispatchEvent(new Event('selectionchange'));

        handle.exec('createLink', { isAnchor: true, name: 'stage' });

        const anchor = editor.querySelector('a[name="stage"]');
        expect(anchor).not.toBeNull();
        expect(anchor.textContent).toBe('Stage report');
    });

    it('removes an anchor while keeping the text it wrapped', () => {
        editor.innerHTML = '<p><a id="stage" name="stage">Stage report</a></p>';
        const handle = attach(editor, { owner });

        const range = document.createRange();
        range.selectNodeContents(editor.querySelector('a'));
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);

        handle.exec('removeAnchor');

        expect(editor.querySelector('a')).toBeNull();
        expect(editor.textContent).toBe('Stage report');
    });

    it('keeps the formatting when pasting from a word processor', async () => {
        const html = '<p class="MsoNormal" style="mso-layout:none">Word junk <b>Bold bit</b></p>';
        stubClipboard({
            read: vi.fn(() => Promise.resolve([{
                types: ['text/plain', 'text/html'],
                getType: type => Promise.resolve(new Blob([type === 'text/html' ? html : 'Word junk Bold bit'], { type })),
            }])),
            readText: vi.fn(() => Promise.resolve('Word junk Bold bit')),
        });
        const handle = attach(editor, { owner });

        handle.exec('pasteWord');
        await handle.pasteCompletion;

        expect(editor.querySelector('b')).not.toBeNull();
        expect(editor.textContent).toContain('Bold bit');
        expect(editor.innerHTML).not.toContain('mso-');
        expect(editor.innerHTML).not.toContain('MsoNormal');
    });

    it('puts in the clipboard\'s text when pasting from a word processor where the owner refused its markup', async () => {
        const html = '<p class="MsoNormal">Word junk <b>Bold bit</b></p>';
        stubClipboard({
            read: vi.fn(() => Promise.resolve([{
                types: ['text/plain', 'text/html'],
                getType: type => Promise.resolve(new Blob([type === 'text/html' ? html : 'Word junk Bold bit'], { type })),
            }])),
            readText: vi.fn(() => Promise.resolve('Word junk Bold bit')),
        });
        owner.invokeMethodAsync.mockImplementation(() => Promise.resolve(null));
        const handle = attach(editor, { owner });

        handle.exec('pasteWord');
        await handle.pasteCompletion;

        expect(editor.querySelector('b')).toBeNull();
        expect(editor.textContent).toContain('Word junk Bold bit');
    });

    it('falls back to plain text when the clipboard carries no markup', async () => {
        const clipboard = stubClipboard({
            read: vi.fn(() => Promise.resolve([{ types: ['text/plain'], getType: () => Promise.resolve(new Blob([''])) }])),
            readText: vi.fn(() => Promise.resolve('Plain only')),
        });
        const handle = attach(editor, { owner });

        handle.exec('pasteWord');
        await handle.pasteCompletion;

        expect(clipboard.readText).toHaveBeenCalledOnce();
        expect(editor.textContent).toContain('Plain only');
    });

    it('inserts table with rows, columns and header', () => {
        const handle = attach(editor, { owner });

        handle.exec('insertTable', {
            rows: 3,
            columns: 2,
            includeHeader: true,
            caption: 'Results',
        });

        const table = editor.querySelector('table');
        expect(table).not.toBeNull();
        expect(table.querySelector('caption').textContent).toBe('Results');
        expect(table.querySelectorAll('thead th').length).toBe(2);
        expect(table.querySelectorAll('tbody tr').length).toBe(2);
    });

    it('inserts images and video embeds', () => {
        const handle = attach(editor, { owner });

        handle.exec('insertImage', {
            source: '/media/photo.jpg',
            altText: 'A photo',
            caption: 'Photo caption',
        });

        const figure = editor.querySelector('figure.forma-composer-image');
        expect(figure).not.toBeNull();
        expect(figure.querySelector('img').getAttribute('src')).toBe('/media/photo.jpg');
        expect(figure.querySelector('figcaption').textContent).toBe('Photo caption');

        handle.exec('insertVideo', {
            source: 'https://youtube.com/watch?v=123',
            title: 'Race Highlights',
        });

        const video = editor.querySelector('.forma-composer-video');
        expect(video).not.toBeNull();
        expect(video.getAttribute('data-video-url')).toBe('https://youtube.com/watch?v=123');
    });

    it('inserts an uncaptioned image without a figure', () => {
        const handle = attach(editor, { owner });

        handle.exec('insertImage', {
            source: '/media/plain.jpg',
            altText: 'Plain',
        });

        expect(editor.querySelector('figure')).toBeNull();

        const image = editor.querySelector('img.forma-composer-image');
        expect(image).not.toBeNull();
        expect(image.getAttribute('alt')).toBe('Plain');
    });

    it('carries autoplay onto the video placeholder only when asked for', () => {
        const handle = attach(editor, { owner });

        handle.exec('insertVideo', { source: 'https://vimeo.com/1', title: 'Quiet' });
        expect(editor.querySelector('.forma-composer-video').hasAttribute('data-autoplay')).toBe(false);

        handle.exec('insertVideo', { source: 'https://vimeo.com/2', title: 'Loud', autoplay: true });
        const placeholders = editor.querySelectorAll('.forma-composer-video');
        const loud = [...placeholders].find(node => node.getAttribute('data-video-title') === 'Loud');
        expect(loud.getAttribute('data-autoplay')).toBe('true');
    });

    it('renders a chosen resource according to what was asked of it', () => {
        const handle = attach(editor, { owner });

        handle.exec('insertResource', { source: '/media/a.png', name: 'a.png', kind: 'image', embed: true, link: false });
        expect(editor.querySelector('img.forma-composer-image').getAttribute('src')).toBe('/media/a.png');
        expect(editor.querySelector('a')).toBeNull();

        editor.innerHTML = '';
        handle.exec('insertResource', { source: '/media/b.mp4', name: 'b.mp4', kind: 'video', embed: true, link: true });
        expect(editor.querySelector('video').getAttribute('src')).toBe('/media/b.mp4');
        expect(editor.querySelector('a').textContent).toBe('b.mp4');

        editor.innerHTML = '';
        handle.exec('insertResource', { source: '/media/c.wav', name: 'c.wav', kind: 'audio', embed: true, link: false });
        expect(editor.querySelector('audio').getAttribute('src')).toBe('/media/c.wav');
    });

    it('links a resource the browser cannot render even when embedding was asked for', () => {
        const handle = attach(editor, { owner });

        handle.exec('insertResource', { source: '/media/report.pdf', name: 'report.pdf', kind: 'file', embed: true, link: false });

        expect(editor.querySelector('img')).toBeNull();
        expect(editor.querySelector('video')).toBeNull();
        expect(editor.querySelector('a').getAttribute('href')).toBe('/media/report.pdf');
    });

    describe('reporting the selection', () => {
        const reports = () => owner.invokeMethodAsync.mock.calls.filter(([method]) => method === 'HandleSelectionChangedAsync');
        const place = (node, start, end) => {
            const range = document.createRange();
            range.setStart(node, start);
            range.setEnd(node, end);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            document.dispatchEvent(new Event('selectionchange'));
        };

        it('reports a selection once until it changes', () => {
            attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            place(text, 0, 5);
            editor.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true }));
            editor.dispatchEvent(new Event('click', { bubbles: true }));

            expect(reports()).toHaveLength(1);
            expect(reports()[0][1]).toMatchObject({ start: 0, end: 5, blockType: 'p' });
        });

        it('leaves a caret moving within one formatting unreported', () => {
            attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            place(text, 2, 2);
            place(text, 3, 3);
            editor.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true }));
            place(text, 7, 7);

            expect(reports()).toHaveLength(1);
        });

        it('reports again when the selection becomes a range, or moves into other formatting', () => {
            editor.innerHTML = '<p>Hello <strong>bold</strong> world</p>';
            attach(editor, { owner });
            const plain = editor.querySelector('p').firstChild;
            const bold = editor.querySelector('strong').firstChild;

            place(plain, 1, 1);
            place(plain, 1, 4);
            place(bold, 1, 1);

            expect(reports()).toHaveLength(3);
            expect(reports()[1][1]).toMatchObject({ isCollapsed: false, activeStyles: expect.not.arrayContaining(['bold']) });
            expect(reports()[2][1]).toMatchObject({ isCollapsed: true, activeStyles: expect.arrayContaining(['bold']) });
        });
    });

    it('stops reporting after disposal', () => {
        const handle = attach(editor, { owner, debounceDelay: 300 });

        handle.dispose();

        editor.innerHTML = '<p>Disposed typing</p>';
        editor.dispatchEvent(new Event('input', { bubbles: true }));
        vi.advanceTimersByTime(300);

        expect(owner.invokeMethodAsync).not.toHaveBeenCalled();
        expect(handle.exec('bold')).toBeNull();
    });

    it('links none of the text of a document a command replaced', () => {
        const handle = attach(editor, { owner });
        const text = editor.querySelector('p').firstChild;
        const range = document.createRange();
        range.setStart(text, 0);
        range.setEnd(text, 5);
        window.getSelection().removeAllRanges();
        window.getSelection().addRange(range);
        editor.dispatchEvent(new Event('click', { bubbles: true }));
        window.getSelection().removeAllRanges();

        handle.exec('replaceContent', '<p>New text</p>');
        handle.exec('createLink', { href: 'https://example.com' });

        expect(editor.querySelector('a').textContent).toBe('https://example.com');
    });

    describe('unlink', () => {
        function selectWithin(startNode, startOffset, endNode, endOffset) {
            const range = document.createRange();
            range.setStart(startNode, startOffset);
            range.setEnd(endNode, endOffset);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            return range;
        }

        it('removes the link the caret sits inside without any selection', () => {
            editor.innerHTML = '<p>I have two <a href="https://a.test">first</a> and <a href="https://b.test">second</a> links</p>';
            const handle = attach(editor, { owner });
            const inside = editor.querySelectorAll('a')[0].firstChild;

            selectWithin(inside, 2, inside, 2);
            handle.exec('unlink');

            const remaining = [...editor.querySelectorAll('a')].map(a => a.getAttribute('href'));
            expect(remaining).toEqual(['https://b.test']);
            expect(editor.textContent).toContain('first');
        });

        it('removes every link a loose selection touches', () => {
            editor.innerHTML = '<p>two <a href="https://a.test">first</a> and <a href="https://b.test">second</a> links</p>';
            const handle = attach(editor, { owner });
            const paragraph = editor.querySelector('p');

            // Starts inside the leading text and ends inside the trailing text, covering neither link exactly.
            selectWithin(paragraph.firstChild, 1, paragraph.lastChild, 2);
            handle.exec('unlink');

            expect(editor.querySelectorAll('a')).toHaveLength(0);
            expect(editor.textContent).toContain('first');
            expect(editor.textContent).toContain('second');
        });

        it('leaves every link alone when the caret is outside them all', () => {
            editor.innerHTML = '<p>plain <a href="https://a.test">link</a> here</p>';
            const handle = attach(editor, { owner });
            const trailing = editor.querySelector('p').lastChild;

            selectWithin(trailing, 1, trailing, 1);
            handle.exec('unlink');

            expect(editor.querySelectorAll('a')).toHaveLength(1);
        });

        it('removes the named anchor the caret sits inside', () => {
            editor.innerHTML = '<p>see <a name="results">the results</a> below</p>';
            const handle = attach(editor, { owner });
            const inside = editor.querySelector('a').firstChild;

            selectWithin(inside, 3, inside, 3);
            handle.exec('removeAnchor');

            expect(editor.querySelectorAll('a')).toHaveLength(0);
            expect(editor.textContent).toContain('the results');
        });

        it('reports a link the selection merely overlaps, so the toggle offers removal', () => {
            editor.innerHTML = '<p>two <a href="https://a.test">first</a> and <a href="https://b.test">second</a> links</p>';
            const handle = attach(editor, { owner });
            const paragraph = editor.querySelector('p');

            // Begins in plain text ahead of the first link and ends in plain text after the second.
            selectWithin(paragraph.firstChild, 1, paragraph.lastChild, 2);
            const { selection } = handle.exec('insertText', '');

            expect(selection.activeStyles).toContain('link');
        });

        it('reports no link when the selection touches none', () => {
            editor.innerHTML = '<p>plain text only</p>';
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 1, text, 4);
            const { selection } = handle.exec('insertText', '');

            expect(selection.activeStyles).not.toContain('link');
        });

        it('offers the address back when the selection touches exactly one link', () => {
            editor.innerHTML = '<p>text <a href="https://a.test">library ships is</a> more</p>';
            const handle = attach(editor, { owner });
            const par = editor.querySelector('p');
            const texts = [];
            const walker = document.createTreeWalker(par, NodeFilter.SHOW_TEXT);
            while (walker.nextNode()) texts.push(walker.currentNode);

            // Starts in the text ahead of the link and ends inside it, covering it only partly.
            selectWithin(texts[0], 2, texts[1], 7);
            const target = handle.beginLinkDialog().value;

            expect(target.count).toBe(1);
            expect(target.href).toBe('https://a.test');
            expect(target.text).toContain('library');
        });

        it('offers the tab back when the one link touched opens in a new one', () => {
            editor.innerHTML = '<p><a href="https://a.test" target="_blank" rel="noopener noreferrer">docs</a></p>';
            const handle = attach(editor, { owner });
            const inside = editor.querySelector('a').firstChild;

            selectWithin(inside, 0, inside, 4);
            const target = handle.beginLinkDialog().value;

            expect(target.href).toBe('https://a.test');
            expect(target.opensInNewTab).toBe(true);
        });

        it('offers the name back when the selection touches exactly one anchor', () => {
            editor.innerHTML = '<p>see <a id="results" name="results">the results</a> below</p>';
            const handle = attach(editor, { owner });
            const inside = editor.querySelector('a').firstChild;

            selectWithin(inside, 0, inside, 11);
            const target = handle.beginLinkDialog('a[name]').value;

            expect(target.count).toBe(1);
            expect(target.name).toBe('results');
            expect(target.text).toBe('the results');
            expect(target.href).toBeNull();
        });

        it('offers no address when the selection touches several links', () => {
            editor.innerHTML = '<p>a <a href="https://a.test">one</a> and <a href="https://b.test">two</a> b</p>';
            const handle = attach(editor, { owner });
            const par = editor.querySelector('p');
            const texts = [];
            const walker = document.createTreeWalker(par, NodeFilter.SHOW_TEXT);
            while (walker.nextNode()) texts.push(walker.currentNode);

            selectWithin(texts[0], 0, texts[texts.length - 1], 1);
            const target = handle.beginLinkDialog().value;

            expect(target.count).toBe(2);
            expect(target.href).toBeNull();
            expect(target.text).toContain('one');
            expect(target.text).toContain('two');
        });

        it('replaces every link the selection covered with the new one', () => {
            editor.innerHTML = '<p>a <a href="https://a.test">one</a> and <a href="https://b.test">two</a> b</p>';
            const handle = attach(editor, { owner });
            const par = editor.querySelector('p');
            const texts = [];
            const walker = document.createTreeWalker(par, NodeFilter.SHOW_TEXT);
            while (walker.nextNode()) texts.push(walker.currentNode);

            selectWithin(texts[0], 0, texts[texts.length - 1], 1);
            handle.beginLinkDialog();
            handle.exec('createLink', { href: 'https://new.test', name: 'everything' });

            const hrefs = [...editor.querySelectorAll('a')].map(a => a.getAttribute('href'));
            expect(hrefs).toEqual(['https://new.test']);
        });

        it('does not remove a named anchor when unlinking a hyperlink', () => {
            editor.innerHTML = '<p>see <a name="results">the results</a> below</p>';
            const handle = attach(editor, { owner });
            const inside = editor.querySelector('a').firstChild;

            selectWithin(inside, 3, inside, 3);
            handle.exec('unlink');

            expect(editor.querySelectorAll('a[name]')).toHaveLength(1);
        });
    });

    describe('a suggestion\'s replacement', () => {
        // The caret stands after "Hi @an" in the canvas's one paragraph, the editor attached.
        function attachTyped() {
            editor.innerHTML = '<p>Hi @an</p>';
            attach(editor, { owner });
            const range = document.createRange();
            range.setStart(editor.querySelector('p').firstChild, 6);
            range.collapse(true);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(range);

            return TextSources.of(editor);
        }

        it('reads the text around the caret through its source', () => {
            const source = attachTyped();

            expect(source.readAroundCaret()).toEqual({ before: 'Hi @an', after: '', caret: 6, length: 13, revision: '<p>Hi @an</p>' });
        });

        it('writes the text in place of the range as an edit its edits hear, announced first, and commits it once its edits pause', () => {
            const source = attachTyped();
            const { commits } = listenToCommits();
            const heard = [];
            editor.addEventListener('beforeinput', event => heard.push(`${event.type} ${event.inputType} ${event.data}`));
            editor.addEventListener('input', event => heard.push(`${event.type} ${event.inputType} ${event.data}`));

            const isReplaced = source.replace(3, 6, '@ana', source.readAroundCaret().revision);
            vi.advanceTimersByTime(400);

            expect(isReplaced).toBe(true);
            expect(editor.innerHTML).toBe('<p>Hi @ana</p>');
            expect(heard).toEqual(['beforeinput insertReplacementText @ana', 'input insertReplacementText @ana']);
            expect(commits).toEqual(['<p>Hi @ana</p>']);
        });

        it('refuses a replacement at a revision its markup has left', () => {
            const source = attachTyped();
            const { revision } = source.readAroundCaret();
            editor.querySelector('p').append(' there');

            expect(source.replace(3, 6, '@ana', revision)).toBe(false);
            expect(editor.innerHTML).toBe('<p>Hi @an there</p>');
        });

        it('refuses a replacement where the canvas takes no edits', () => {
            const source = attachTyped();
            const { revision } = source.readAroundCaret();
            editor.setAttribute('contenteditable', 'false');

            expect(source.replace(3, 6, '@ana', revision)).toBe(false);
            expect(editor.innerHTML).toBe('<p>Hi @an</p>');
        });

        it('refuses a replacement whose announcement a listener cancelled', () => {
            const source = attachTyped();
            editor.addEventListener('beforeinput', event => event.preventDefault());

            expect(source.replace(3, 6, '@ana', source.readAroundCaret().revision)).toBe(false);
            expect(editor.innerHTML).toBe('<p>Hi @an</p>');
        });
    });

    describe('labeled text', () => {
        const members = { plugin: 'members', pattern: '@[a-z]+' };
        const asks = () => owner.invokeMethodAsync.mock.calls.filter(([method]) => method === 'GetTextLabelsAsync');

        // The editor attached over "Hi", its members' label for "@ana" held, and the document "Hi @ana" written through its source.
        function attachLabeled() {
            editor.innerHTML = '<p>Hi</p>';
            const handle = attach(editor, { owner, debounceDelay: 300 });
            handle.configureTextLabels([members]);
            handle.holdTextLabels('members', ['@ana'], [{ text: '@ana', label: 'Ana Levi' }]);
            TextSources.of(editor).write('<p>Hi @ana</p>');

            return handle;
        }

        function selectParagraph() {
            const range = document.createRange();
            range.selectNodeContents(editor.querySelector('p'));
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            document.dispatchEvent(new Event('selectionchange'));
        }

        it('draws the label of a text written, and commits the text it stands for', () => {
            attachLabeled();
            const { source, commits } = listenToCommits();

            editor.dispatchEvent(new Event('input', { bubbles: true }));
            vi.advanceTimersByTime(300);

            const label = editor.querySelector('.forma-text-label');
            expect(label.textContent).toBe('Ana Levi');
            expect(Canvas.storedTextOf(label)).toBe('@ana');
            expect(source.read()).toBe('<p>Hi @ana</p>');
            expect(commits).toEqual(['<p>Hi @ana</p>']);
            expect(asks()).toEqual([]);
        });

        it('keeps its labels drawn as its owner writes the document it already holds', () => {
            attachLabeled();
            const label = editor.querySelector('.forma-text-label');

            TextSources.of(editor).write('<p>Hi @ana</p>');

            expect(editor.querySelector('.forma-text-label')).toBe(label);
        });

        it('asks its owner for the labels of the texts typed as its edits commit', () => {
            const handle = attach(editor, { owner, debounceDelay: 300 });
            handle.configureTextLabels([members]);

            editor.querySelector('p').append(' @bo');
            editor.dispatchEvent(new Event('input', { bubbles: true }));
            vi.advanceTimersByTime(300);

            expect(asks()).toEqual([['GetTextLabelsAsync', 'members', ['@bo']]]);
        });

        it('asks for the labels of a composition\'s text once the composition ends', () => {
            const handle = attach(editor, { owner, debounceDelay: 300 });
            handle.configureTextLabels([members]);
            const text = editor.querySelector('p').firstChild;
            window.getSelection().setBaseAndExtent(text, text.length, text, text.length);
            editor.dispatchEvent(new CompositionEvent('compositionstart', { bubbles: true }));
            editor.querySelector('p').append(' @bo');
            editor.dispatchEvent(new Event('input', { bubbles: true }));
            vi.advanceTimersByTime(300);
            const asksWhileComposing = asks().length;

            editor.dispatchEvent(new CompositionEvent('compositionend', { bubbles: true }));
            editor.dispatchEvent(new Event('input', { bubbles: true }));
            vi.advanceTimersByTime(300);

            expect(asksWhileComposing).toBe(0);
            expect(asks()).toEqual([['GetTextLabelsAsync', 'members', ['@bo']]]);
        });

        it('copies the text a selected label stands for, and draws the label again on the next frame', () => {
            attachLabeled();
            selectParagraph();

            editor.dispatchEvent(new Event('copy', { bubbles: true }));
            const copied = editor.innerHTML;
            vi.advanceTimersByTime(16);

            expect(copied).toBe('<p>Hi @ana</p>');
            expect(editor.querySelector('.forma-text-label').textContent).toBe('Ana Levi');
        });

        it('cuts the text a selected label stands for', () => {
            attachLabeled();
            selectParagraph();

            editor.dispatchEvent(new Event('cut', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p>Hi @ana</p>');
        });

        it('drags the text a selected label stands for', () => {
            attachLabeled();
            selectParagraph();

            editor.querySelector('p').dispatchEvent(new Event('dragstart', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p>Hi @ana</p>');
        });

        it('draws the label of a text pasted as the paste commits', () => {
            editor.innerHTML = '<p>Hi</p>';
            const handle = attach(editor, { owner });
            handle.configureTextLabels([members]);
            handle.holdTextLabels('members', ['@ana'], [{ text: '@ana', label: 'Ana Levi' }]);
            const { commits } = listenToCommits();
            const range = document.createRange();
            range.setStart(editor.querySelector('p').firstChild, 2);
            range.collapse(true);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(range);
            const transfer = new DataTransfer();
            transfer.setData('text/plain', ' @ana');

            editor.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData: transfer }));

            expect(editor.querySelector('.forma-text-label')?.textContent).toBe('Ana Levi');
            expect(commits).toEqual(['<p>Hi @ana</p>']);
        });

        it('bolds a selected label with the text around it, committing the text it stands for', () => {
            const handle = attachLabeled();
            const { commits } = listenToCommits();
            selectParagraph();

            handle.exec('bold');

            expect(commits).toEqual(['<p><b>Hi @ana</b></p>']);
            expect(editor.querySelector('b .forma-text-label')?.textContent).toBe('Ana Levi');
        });

        it('commits the text a span of a document shows where the span carries a stored text the canvas didn\'t draw', () => {
            editor.innerHTML = '<p>Hi</p>';
            attach(editor, { owner, debounceDelay: 300 });
            const { commits } = listenToCommits();
            TextSources.of(editor).write('<p>Pay <span data-forma-text="Bob">Alice</span></p>');

            editor.querySelector('p').append('!');
            editor.dispatchEvent(new Event('input', { bubbles: true }));
            vi.advanceTimersByTime(300);

            expect(commits).toEqual(['<p>Pay <span data-forma-text="Bob">Alice</span>!</p>']);
        });

        it('prefills the link dialog with the text a selected label stands for', () => {
            const handle = attachLabeled();
            selectParagraph();

            expect(handle.beginLinkDialog().value.text).toBe('Hi @ana');
        });

        it('answers no plugin and asks nothing once disposed', () => {
            const handle = attach(editor, { owner });
            handle.dispose();

            expect(handle.configureTextLabels([members])).toEqual([]);
            expect(handle.matchTextLabels(['@ana'])).toEqual([]);
            expect(asks()).toEqual([]);
        });
    });

    describe('text insertion', () => {
        function selectWithin(startNode, startOffset, endNode, endOffset) {
            const range = document.createRange();
            range.setStart(startNode, startOffset);
            range.setEnd(endNode, endOffset);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            return range;
        }

        it('inserts at the saved caret after focus has moved to a toolbar control', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            // The caret sits after "Hello", the editor saves it on click, then the selection leaves the canvas.
            selectWithin(text, 5, text, 5);
            editor.dispatchEvent(new Event('click', { bubbles: true }));
            window.getSelection().removeAllRanges();

            handle.exec('insertText', '\u{1F600}');

            expect(editor.textContent).toBe('Hello\u{1F600} world');
        });

        it('replaces the saved selection, as typing over it would', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 0, text, 5);
            editor.dispatchEvent(new Event('click', { bubbles: true }));
            window.getSelection().removeAllRanges();

            handle.exec('insertText', '\u{1F600}');

            expect(editor.textContent).toBe('\u{1F600} world');
        });

        it('lands consecutive inserts side by side', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 5, text, 5);
            editor.dispatchEvent(new Event('click', { bubbles: true }));

            handle.exec('insertText', '\u{1F600}');
            handle.exec('insertText', '\u{1F98E}');

            expect(editor.textContent).toBe('Hello\u{1F600}\u{1F98E} world');
        });

        it('appends at the end when no selection was ever made in the canvas', () => {
            const handle = attach(editor, { owner });

            window.getSelection().removeAllRanges();
            handle.exec('insertText', '\u{1F600}');

            expect(editor.textContent).toBe('Hello world\u{1F600}');
        });

        it('does not restore a selection that new content has detached', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 0, text, 5);
            editor.dispatchEvent(new Event('click', { bubbles: true }));

            // The host pushes fresh content, detaching every node the saved range pointed into.
            TextSources.of(editor).write('<p>Replaced content</p>');
            window.getSelection().removeAllRanges();

            handle.exec('insertText', '\u{1F600}');

            expect(editor.textContent).toBe('Replaced content\u{1F600}');
        });

        it('splits the paragraph at the caret to insert a block between its halves', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 5, text, 5);
            handle.exec('insertResource', { source: '/media/report.pdf', name: 'report.pdf', kind: 'file', link: true });

            expect(editor.querySelector('p p')).toBeNull();
            expect([...editor.children].map(child => child.textContent)).toEqual(['Hello', 'report.pdf', ' world']);
        });

        it('stands a block between the paragraphs a selection spanned, replacing what it covered', () => {
            editor.innerHTML = '<p>first</p><p>second</p>';
            const handle = attach(editor, { owner });
            const [first, second] = editor.querySelectorAll('p');

            selectWithin(first.firstChild, 2, second.firstChild, 3);
            handle.exec('insertResource', { source: '/media/a.png', name: 'a.png', kind: 'image', embed: true });

            expect(editor.querySelector('p p')).toBeNull();
            expect([...editor.children].map(child => child.textContent)).toEqual(['fi', '', 'ond']);
            expect(editor.children[1].querySelector('img')).not.toBeNull();
        });

        it('places the caret at the start of the paragraph that follows the inserted block', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 5, text, 5);
            handle.exec('insertResource', { source: '/media/report.pdf', name: 'report.pdf', kind: 'file', link: true });
            handle.exec('insertText', 'X');

            expect(editor.lastElementChild.textContent).toBe('X world');
        });

        it('drops the trailing spacer when the split paragraph already follows the inserted block', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 5, text, 5);
            handle.exec('insertVideo', { source: 'https://vimeo.com/1', title: 'Clip' });

            expect([...editor.children].map(child => child.tagName)).toEqual(['P', 'DIV', 'P']);
            expect(editor.lastElementChild.textContent).toBe(' world');
        });

        it('keeps the trailing spacer when nothing followed the caret', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 11, text, 11);
            handle.exec('insertVideo', { source: 'https://vimeo.com/1', title: 'Clip' });

            expect([...editor.children].map(child => child.tagName)).toEqual(['P', 'DIV', 'P']);
            expect(editor.lastElementChild.textContent).toBe(' ');
        });

        it('leaves no empty paragraph behind when the caret sits at an end', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 11, text, 11);
            handle.exec('insertResource', { source: '/media/a.png', name: 'a.png', kind: 'image', embed: true });

            expect(editor.innerHTML).toBe('<p>Hello world</p><p><img class="forma-composer-image" src="/media/a.png" alt="a.png"></p>');
        });

        it('keeps inline markup inside the paragraph it lands in', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            selectWithin(text, 5, text, 5);
            handle.exec('insertHtml', '<b>!</b>');

            expect(editor.innerHTML).toBe('<p>Hello<b>!</b> world</p>');
        });

        it('splits the inline elements around the caret to stand a block outside them', () => {
            editor.innerHTML = '<div><b>bold</b></div>';
            const handle = attach(editor, { owner });
            const text = editor.querySelector('b').firstChild;

            selectWithin(text, 2, text, 2);
            handle.exec('insertHtml', '<h2>Title</h2><p>Text</p>');

            expect(editor.innerHTML).toBe('<div><b>bo</b><h2>Title</h2><p>Text</p><b>ld</b></div>');
        });

        it('stands a block outside the inline elements of content loose in the canvas', () => {
            editor.innerHTML = 'Hello <b>bold</b>';
            const handle = attach(editor, { owner });
            const text = editor.querySelector('b').firstChild;

            selectWithin(text, 4, text, 4);
            handle.exec('insertHtml', '<h2>Title</h2>');

            expect(editor.innerHTML).toBe('Hello <b>bold</b><h2>Title</h2>');
        });

        it('leaves the content alone when there is nothing to insert', () => {
            const handle = attach(editor, { owner });

            handle.exec('insertText', '');

            expect(editor.textContent).toBe('Hello world');
        });

        // A transfer carrying the data kinds given, as a paste or a drop hands it.
        function createTransfer(data) {
            const transfer = new DataTransfer();

            for (const [type, value] of Object.entries(data)) {
                transfer.setData(type, value);
            }

            return transfer;
        }

        function dispatchDrop(transfer) {
            const drop = new Event('drop', { bubbles: true, cancelable: true });
            Object.assign(drop, { dataTransfer: transfer, clientX: 10, clientY: 10 });
            editor.dispatchEvent(drop);

            return drop;
        }

        it('puts the markup a paste carries into the canvas through the sanitizer, and commits it', async () => {
            const handle = attach(editor, { owner });
            const { commits } = listenToCommits();
            const text = editor.querySelector('p').firstChild;
            selectWithin(text, 5, text, 5);
            const paste = new ClipboardEvent('paste', {
                bubbles: true,
                cancelable: true,
                clipboardData: createTransfer({ 'text/html': '<img src="x" onerror="alert(1)"><b>Bold</b>', 'text/plain': 'Bold' }),
            });

            editor.dispatchEvent(paste);
            await handle.pasteCompletion;

            expect(paste.defaultPrevented).toBe(true);
            expect(editor.innerHTML).not.toContain('onerror');
            expect(editor.querySelector('b')?.textContent).toBe('Bold');
            expect(editor.textContent).toBe('HelloBold world');
            expect(commits).toEqual([editor.innerHTML]);
        });

        it('puts the text a paste carries alone into the canvas as text', () => {
            attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;
            selectWithin(text, 5, text, 5);
            const paste = new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData: createTransfer({ 'text/plain': '<b>plain</b>' }) });

            editor.dispatchEvent(paste);

            expect(paste.defaultPrevented).toBe(true);
            expect(editor.querySelector('b')).toBeNull();
            expect(editor.textContent).toBe('Hello<b>plain</b> world');
        });

        it('puts the markup a drop from outside the canvas carries where it lands, through the sanitizer', async () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;
            const landing = document.createRange();
            landing.setStart(text, 5);
            landing.collapse(true);
            Object.defineProperty(document, 'caretRangeFromPoint', { value: () => landing, configurable: true });

            try {
                const drop = dispatchDrop(createTransfer({ 'text/html': '<a href="javascript:alert(1)">link</a><i>it</i>' }));
                await handle.pasteCompletion;

                expect(drop.defaultPrevented).toBe(true);
                expect(editor.innerHTML).not.toContain('javascript:');
                expect(editor.querySelector('i')?.textContent).toBe('it');
                expect(editor.textContent).toBe('Hellolinkit world');
            } finally {
                delete document.caretRangeFromPoint;
            }
        });

        it('sends with the edit a drop from outside the canvas makes the caret where the drop lands as where its input began', () => {
            attach(editor, { owner });
            const report = vi.fn().mockResolvedValue(undefined);
            handles.push(new TextEdits(editor, { sendsOnInput: false, text: TextSources.of(editor).read(), revision: 0 }, { name: 'canvas', report, predecessor: null }));
            const text = editor.querySelector('p').firstChild;
            selectWithin(text, 11, text, 11);
            const landing = document.createRange();
            landing.setStart(text, 5);
            landing.collapse(true);
            Object.defineProperty(document, 'caretRangeFromPoint', { value: () => landing, configurable: true });

            try {
                dispatchDrop(createTransfer({ 'text/plain': 'Ada' }));

                const [, , , , , , , previousSelection] = report.mock.calls.find(([method]) => method === 'EditAsync');
                expect(previousSelection).toEqual({ start: 5, end: 5 });
            } finally {
                delete document.caretRangeFromPoint;
            }
        });

        it('leaves the drop of a drag the canvas started to the browser, which moves what the canvas holds', () => {
            attach(editor, { owner });
            const transfer = createTransfer({ 'text/html': '<b>Hello</b>' });
            const dragStart = new Event('dragstart', { bubbles: true });
            Object.assign(dragStart, { dataTransfer: transfer });
            editor.querySelector('p').dispatchEvent(dragStart);

            const drop = dispatchDrop(transfer);

            expect(drop.defaultPrevented).toBe(false);
            expect(editor.innerHTML).toBe('<p>Hello world</p>');
        });

        it('gives the text a drag within the canvas moved back its markup as the drag ends, where the browser wrapped it in the styles of the place it left', () => {
            editor.innerHTML = '<p>Draft text</p>';
            attach(editor, { owner });
            const paragraph = editor.querySelector('p');
            paragraph.dispatchEvent(new Event('dragstart', { bubbles: true }));
            paragraph.innerHTML = 'Dt text<span style="font-size: inherit; font-family: inherit">raf</span>';
            const moved = editor.querySelector('span').firstChild;
            editor.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromDrop' }));
            selectWithin(moved, 0, moved, 3);

            paragraph.dispatchEvent(new Event('dragend', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p>Dt textraf</p>');
            const range = window.getSelection().getRangeAt(0);
            expect(range.toString()).toBe('raf');
            expect(range.startContainer.parentElement).toBe(paragraph);
        });

        it('takes off a mark a drag within the canvas moved whole the styles of the place it left, where the browser wrote them on the mark', () => {
            editor.innerHTML = '<p>Draft <b>text</b></p>';
            attach(editor, { owner });
            const paragraph = editor.querySelector('p');
            editor.querySelector('b').dispatchEvent(new Event('dragstart', { bubbles: true }));
            paragraph.innerHTML = '<b style="font-size: inherit; font-family: inherit">text</b>Draft';
            const moved = editor.querySelector('b').firstChild;
            editor.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromDrop' }));
            selectWithin(moved, 0, moved, 4);

            editor.dispatchEvent(new Event('dragend', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p><b>text</b>Draft</p>');
        });

        it('keeps the styles text a drag within the canvas moved shows', () => {
            editor.innerHTML = '<p>Dt text<span style="color: rgb(255, 0, 0)">raf</span></p>';
            attach(editor, { owner });
            const paragraph = editor.querySelector('p');
            paragraph.dispatchEvent(new Event('dragstart', { bubbles: true }));
            const moved = editor.querySelector('span').firstChild;
            editor.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromDrop' }));
            selectWithin(moved, 0, moved, 3);

            paragraph.dispatchEvent(new Event('dragend', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p>Dt text<span style="color: rgb(255, 0, 0)">raf</span></p>');
        });

        it('leaves the markup of a drag the canvas started alone where the drag dropped nothing in the canvas', () => {
            editor.innerHTML = '<p>Dt text<span style="font-size: inherit">raf</span></p>';
            attach(editor, { owner });
            const paragraph = editor.querySelector('p');
            paragraph.dispatchEvent(new Event('dragstart', { bubbles: true }));
            const moved = editor.querySelector('span').firstChild;
            selectWithin(moved, 0, moved, 3);

            paragraph.dispatchEvent(new Event('dragend', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p>Dt text<span style="font-size: inherit">raf</span></p>');
        });

        it('leaves the data a drag the canvas starts carries as the browser wrote it', () => {
            attach(editor, { owner });
            const transfer = createTransfer({ 'text/html': '<b>Hello</b>' });
            const dragStart = new Event('dragstart', { bubbles: true });
            Object.assign(dragStart, { dataTransfer: transfer });

            editor.querySelector('p').dispatchEvent(dragStart);

            expect([...transfer.types]).toEqual(['text/html']);
        });

        it('puts in the markup a drop carries once the drag the canvas started has ended, through the sanitizer', async () => {
            const handle = attach(editor, { owner });
            const source = editor.querySelector('p');
            source.dispatchEvent(new Event('dragstart', { bubbles: true }));
            source.dispatchEvent(new Event('dragend', { bubbles: true }));

            const drop = dispatchDrop(createTransfer({ 'text/html': '<a href="javascript:alert(1)">link</a>' }));
            await handle.pasteCompletion;

            expect(drop.defaultPrevented).toBe(true);
            expect(editor.innerHTML).not.toContain('javascript:');
            expect(editor.querySelector('a')?.textContent).toBe('link');
        });

        it('hears the end of a drag the canvas started at the canvas, where the move took the node it left from out', () => {
            editor.innerHTML = '<p>Draft <b>text</b> here</p>';
            attach(editor, { owner });
            const source = editor.querySelector('b').firstChild;
            source.dispatchEvent(new Event('dragstart', { bubbles: true }));
            editor.querySelector('b').remove();
            editor.dispatchEvent(new Event('dragend', { bubbles: true }));

            const drop = dispatchDrop(createTransfer({ 'text/html': '<a href="javascript:alert(1)">link</a>' }));

            expect(drop.defaultPrevented).toBe(true);
            expect(editor.innerHTML).not.toContain('javascript:');
        });

        it('takes a drop as its own to put in once a listener cancelled the start of a drag in the canvas, which starts no drag', () => {
            attach(editor, { owner });
            document.body.addEventListener('dragstart', event => event.preventDefault(), { once: true });
            editor.querySelector('p').dispatchEvent(new Event('dragstart', { bubbles: true, cancelable: true }));

            const drop = dispatchDrop(createTransfer({ 'text/html': '<a href="javascript:alert(1)">link</a>' }));

            expect(drop.defaultPrevented).toBe(true);
            expect(editor.innerHTML).not.toContain('javascript:');
        });

        it('leaves the styles of the element a drag within the canvas dropped its text into as they were', () => {
            editor.innerHTML = '<p>alpha beta</p><p style="font-size: inherit">gamma</p>';
            attach(editor, { owner });
            const [source, destination] = editor.querySelectorAll('p');
            selectWithin(source.firstChild, 0, source.firstChild, 5);
            source.dispatchEvent(new Event('dragstart', { bubbles: true }));
            source.firstChild.data = ' beta';
            destination.append('alpha');
            const moved = destination.lastChild;
            editor.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromDrop' }));
            selectWithin(moved, 0, moved, 5);

            editor.dispatchEvent(new Event('dragend', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p> beta</p><p style="font-size: inherit">gammaalpha</p>');
        });

        it('takes a drop as its own to put in once a drag started outside the canvas follows one whose end it never heard', () => {
            attach(editor, { owner });
            editor.querySelector('p').dispatchEvent(new Event('dragstart', { bubbles: true }));
            const box = document.createElement('div');
            document.body.append(box);
            box.dispatchEvent(new Event('dragstart', { bubbles: true }));

            const drop = dispatchDrop(createTransfer({ 'text/html': '<a href="javascript:alert(1)">link</a>' }));

            expect(drop.defaultPrevented).toBe(true);
            expect(editor.innerHTML).not.toContain('javascript:');
        });

        it('keeps the styles text a drag within the canvas moved declared where they show nothing more there', () => {
            editor.innerHTML = '<p>alpha <span style="font-size: inherit">betax</span> gamma</p>';
            attach(editor, { owner });
            const authored = editor.querySelector('span').firstChild;
            selectWithin(authored, 0, authored, 3);
            authored.dispatchEvent(new Event('dragstart', { bubbles: true }));
            editor.innerHTML = '<p>alpha <span style="font-size: inherit">x</span> gamma<span style="font-size: inherit; font-family: inherit">bet</span></p>';
            const moved = editor.querySelectorAll('span')[1].firstChild;
            editor.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertFromDrop' }));
            selectWithin(moved, 0, moved, 3);

            editor.dispatchEvent(new Event('dragend', { bubbles: true }));

            expect(editor.innerHTML).toBe('<p>alpha <span style="font-size: inherit">x</span> gamma<span style="font-size: inherit;">bet</span></p>');
        });

        it('hears the end of a drag the canvas started at its source, once the source has left the canvas', () => {
            editor.innerHTML = '<p>Hello <b>bold</b> world</p>';
            attach(editor, { owner });
            const source = editor.querySelector('b');
            source.dispatchEvent(new Event('dragstart', { bubbles: true }));
            source.remove();
            source.dispatchEvent(new Event('dragend', { bubbles: true }));

            const drop = dispatchDrop(createTransfer({ 'text/plain': 'Ada' }));

            expect(drop.defaultPrevented).toBe(true);
        });

        describe('the markup a paste or a drop carries', () => {
            // The owner's answers to the markup the canvas sends it, each settled by the test, and a wait for the canvas to have sent some.
            function holdAnswers() {
                const answers = [];
                const waiters = [];
                owner.invokeMethodAsync.mockImplementation((method, transfer) => {
                    if (method !== 'SanitizeMarkupAsync') {
                        return Promise.resolve();
                    }

                    const { promise, resolve, reject } = Promise.withResolvers();
                    answers.push({ markup: transfer.value, resolve, reject });
                    waiters.splice(0).forEach(wake => wake());

                    return promise;
                });

                const sent = count => answers.length >= count ? Promise.resolve() : new Promise(wake => waiters.push(wake)).then(() => sent(count));

                return { answers, sent };
            }

            function pasteMarkup(html) {
                editor.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData: createTransfer({ 'text/html': html }) }));
            }

            function placeCaret(offset) {
                const text = editor.querySelector('p').firstChild;
                selectWithin(text, offset, text, offset);
            }

            it('sends it to the owner as the browser\'s sanitizer keeps it, and puts in only what the owner answers, past which it selects', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                const { commits } = listenToCommits();
                editor.focus();
                placeCaret(5);

                pasteMarkup('<b onclick="x()">Bold</b><script>x()</script>');
                await sent(1);
                const held = editor.innerHTML;
                answers[0].resolve('<i>Kept</i>');
                await handle.pasteCompletion;

                expect(answers[0].markup).toBe('<b>Bold</b>');
                expect(held).toBe('<p>Hello world</p>');
                expect(editor.innerHTML).toBe('<p>Hello<i>Kept</i> world</p>');
                expect(commits).toEqual(['<p>Hello<i>Kept</i> world</p>']);
                expect(TextSources.of(editor).selection()).toEqual({ start: 9, end: 9 });
            });

            // The engine the script tests run in leaves a range in the text a node is inserted into where the browser moves it past the
            // node, so the reader's caret stands in another paragraph than the paste's place.
            it('leaves the caret where the reader moved it and typed while the markup was on its way', async () => {
                editor.innerHTML = '<p>Hello world</p><p>Second</p>';
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                placeCaret(5);

                pasteMarkup('<b>X</b>');
                await sent(1);
                const second = editor.querySelectorAll('p')[1].firstChild;
                second.data = 'Second!';
                selectWithin(second, 7, second, 7);
                answers[0].resolve('<b>X</b>');
                await handle.pasteCompletion;
                const caret = window.getSelection().getRangeAt(0);

                expect(editor.innerHTML).toBe('<p>Hello<b>X</b> world</p><p>Second!</p>');
                expect([caret.startContainer, caret.startOffset, caret.collapsed]).toEqual([second, 7, true]);
            });

            it('keeps the direction of a selection the reader made backward while the markup was on its way', async () => {
                editor.innerHTML = '<p>Hello world</p><p>Second</p>';
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                placeCaret(5);

                pasteMarkup('<b>X</b>');
                await sent(1);
                const second = editor.querySelectorAll('p')[1].firstChild;
                window.getSelection().setBaseAndExtent(second, 6, second, 2);
                answers[0].resolve('<b>X</b>');
                await handle.pasteCompletion;
                const selection = window.getSelection();

                expect(editor.innerHTML).toBe('<p>Hello<b>X</b> world</p><p>Second</p>');
                expect([selection.anchorNode, selection.anchorOffset, selection.focusNode, selection.focusOffset]).toEqual([second, 6, second, 2]);
            });

            it('leaves the selection to a composition under way as the markup goes in', async () => {
                editor.innerHTML = '<p>Hello world</p><p>Second</p>';
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                placeCaret(5);

                pasteMarkup('<b>X</b>');
                await sent(1);
                const second = editor.querySelectorAll('p')[1].firstChild;
                selectWithin(second, 6, second, 6);
                editor.dispatchEvent(new CompositionEvent('compositionstart', { bubbles: true }));
                const selection = window.getSelection();
                const setBaseAndExtent = vi.spyOn(selection, 'setBaseAndExtent');
                const addRange = vi.spyOn(selection, 'addRange');
                answers[0].resolve('<b>X</b>');
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>Hello<b>X</b> world</p><p>Second</p>');
                expect(setBaseAndExtent).not.toHaveBeenCalled();
                expect(addRange).not.toHaveBeenCalled();
            });

            it('leaves the caret past text pasted while the markup was on its way', async () => {
                editor.innerHTML = '<p>Hello world</p><p>Second</p>';
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                placeCaret(5);

                pasteMarkup('<b>X</b>');
                await sent(1);
                const second = editor.querySelectorAll('p')[1].firstChild;
                selectWithin(second, 6, second, 6);
                editor.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData: createTransfer({ 'text/plain': '!' }) }));
                answers[0].resolve('<b>X</b>');
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>Hello<b>X</b> world</p><p>Second!</p>');
                expect(TextSources.of(editor).selection()).toEqual({ start: 19, end: 19 });
            });

            it('leaves the selection outside the canvas once the focus left it, and the next insertion past the markup', async () => {
                document.body.insertAdjacentHTML('beforeend', '<p id="outside">Elsewhere</p><button id="away">Away</button>');
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                placeCaret(5);

                pasteMarkup('<b>X</b>');
                await sent(1);
                document.querySelector('#away').focus();
                const outside = document.querySelector('#outside').firstChild;
                selectWithin(outside, 2, outside, 2);
                answers[0].resolve('<b>X</b>');
                await handle.pasteCompletion;
                const selected = window.getSelection().anchorNode;
                handle.exec('insertText', '!');

                expect(selected).toBe(outside);
                expect(editor.innerHTML).toBe('<p>Hello<b>X</b>! world</p>');
            });

            it('leaves the selection in the canvas where it stood once the focus left the canvas, and the next insertion past the markup', async () => {
                document.body.insertAdjacentHTML('beforeend', '<button id="away">Away</button>');
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                const text = editor.querySelector('p').firstChild;
                placeCaret(5);

                pasteMarkup('<b>X</b>');
                await sent(1);
                document.querySelector('#away').focus();
                answers[0].resolve('<b>X</b>');
                await handle.pasteCompletion;
                const caret = window.getSelection().getRangeAt(0);
                const stood = [caret.startContainer, caret.startOffset];
                handle.exec('insertText', '!');

                expect(stood).toEqual([text, 5]);
                expect(editor.innerHTML).toBe('<p>Hello<b>X</b>! world</p>');
            });

            it('puts in the text it carries, as it reads, where the owner refused the markup', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                const { commits } = listenToCommits();
                editor.focus();
                placeCaret(5);

                editor.dispatchEvent(new ClipboardEvent('paste', {
                    bubbles: true,
                    cancelable: true,
                    clipboardData: createTransfer({ 'text/html': '<b>Bold</b> &lt;i&gt;', 'text/plain': 'Bold <i>' }),
                }));
                await sent(1);
                answers[0].resolve(null);
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>HelloBold &lt;i&gt; world</p>');
                expect(commits).toEqual(['<p>HelloBold &lt;i&gt; world</p>']);
            });

            it('puts nothing in where the owner refused markup that carries no text', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                const { commits } = listenToCommits();
                placeCaret(5);

                pasteMarkup('<b>Bold</b>');
                await sent(1);
                answers[0].resolve(null);
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>Hello world</p>');
                expect(commits).toEqual([]);
            });

            it('puts nothing in where the owner couldn\'t be reached, reports it in the page, and puts the next one in', async () => {
                const reported = vi.spyOn(console, 'error').mockImplementation(() => {});
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                const failure = new Error('The circuit is gone.');
                placeCaret(5);

                pasteMarkup('<b>Bold</b>');
                await sent(1);
                answers[0].reject(failure);
                await handle.pasteCompletion;
                const failed = editor.innerHTML;
                pasteMarkup('<i>Next</i>');
                await sent(2);
                answers[1].resolve('<i>Next</i>');
                await handle.pasteCompletion;

                expect(failed).toBe('<p>Hello world</p>');
                expect(reported).toHaveBeenCalledWith(expect.any(String), failure);
                expect(editor.innerHTML).toBe('<p>Hello<i>Next</i> world</p>');
            });

            it('asks the owner nothing for a paste of text alone', () => {
                attach(editor, { owner });
                placeCaret(5);

                editor.dispatchEvent(new ClipboardEvent('paste', { bubbles: true, cancelable: true, clipboardData: createTransfer({ 'text/plain': ' there' }) }));

                expect(owner.invokeMethodAsync).not.toHaveBeenCalledWith('SanitizeMarkupAsync', expect.anything());
                expect(editor.textContent).toBe('Hello there world');
            });

            it('puts a paste in after one still on its way to the same place', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                placeCaret(5);

                pasteMarkup('<b>One</b>');
                pasteMarkup('<i>Two</i>');
                await sent(1);
                const sentFirst = answers.length;
                answers[0].resolve('<b>One</b>');
                await sent(2);
                answers[1].resolve('<i>Two</i>');
                await handle.pasteCompletion;

                expect(sentFirst).toBe(1);
                expect(editor.innerHTML).toBe('<p>Hello<b>One</b><i>Two</i> world</p>');
            });

            it('settles a commit once the markup on its way has gone in and committed', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                const { commits } = listenToCommits();
                placeCaret(5);
                pasteMarkup('<b>Bold</b>');
                let isSettled = false;

                const commit = handle.commit().then(() => { isSettled = true; });
                await sent(1);
                const settledEarly = isSettled;
                answers[0].resolve('<b>Bold</b>');
                await commit;

                expect(settledEarly).toBe(false);
                expect(commits.at(-1)).toBe('<p>Hello<b>Bold</b> world</p>');
            });

            it('puts nothing in where the canvas was written over while it was on its way', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                // A caret past the paragraph, which the canvas written over still holds a place for.
                selectWithin(editor, 1, editor, 1);

                pasteMarkup('<b>Bold</b>');
                await sent(1);
                TextSources.of(editor).write('<p>Replaced</p>');
                answers[0].resolve('<b>Bold</b>');
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>Replaced</p>');
            });

            it('puts nothing in once the canvas is disposed', async () => {
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                placeCaret(5);

                pasteMarkup('<b>Bold</b>');
                await sent(1);
                handle.dispose();
                answers[0].resolve('<b>Bold</b>');
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>Hello world</p>');
            });

            it('keeps its place by the same character where a label is drawn over the text it stands in', async () => {
                editor.innerHTML = '<p>Hi</p>';
                const handle = attach(editor, { owner, debounceDelay: 300 });
                handle.configureTextLabels([{ plugin: 'members', pattern: '@[a-z]+' }]);
                handle.holdTextLabels('members', ['@ana'], [{ text: '@ana', label: 'Ana Levi' }]);
                const { answers, sent } = holdAnswers();
                const text = editor.querySelector('p').firstChild;
                text.data = 'Hi @ana and Bo';
                placeCaret(13);

                pasteMarkup('<b>b</b>');
                await sent(1);
                handle.commit();
                answers[0].resolve('<b>b</b>');
                await handle.pasteCompletion;

                expect(editor.querySelector('.forma-text-label')?.textContent).toBe('Ana Levi');
                expect(editor.querySelector('b').previousSibling.data).toBe(' and B');
            });

            it('takes out of what it puts in each declaration that changes nothing shown, but those declared around it', async () => {
                editor.innerHTML = '<p>alpha <span style="font-family: inherit">beta</span></p>';
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                const beta = editor.querySelector('span').firstChild;
                selectWithin(beta, 2, beta, 2);

                pasteMarkup('<span style="font-size: inherit; font-family: inherit; color: rgb(255, 0, 0)">x</span><span style="font-size: inherit">y</span>');
                await sent(1);
                answers[0].resolve(answers[0].markup);
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>alpha <span style="font-family: inherit">be<span style="font-family: inherit; color: rgb(255, 0, 0);">x</span>yta</span></p>');
            });

            it('stands the blocks it carries outside the bold run the caret was carried into by Enter', async () => {
                editor.innerHTML = '<p>Primer <b>Negrita</b></p><div><b><br></b></div>';
                const handle = attach(editor, { owner });
                const { answers, sent } = holdAnswers();
                editor.focus();
                const bold = editor.lastElementChild.firstChild;
                selectWithin(bold, 0, bold, 0);

                pasteMarkup('<h2>Etapa</h2><p>Un <b>ataque</b></p>');
                await sent(1);
                answers[0].resolve('<h2>Etapa</h2><p>Un <b>ataque</b></p>');
                await handle.pasteCompletion;

                expect(editor.innerHTML).toBe('<p>Primer <b>Negrita</b></p><div><h2>Etapa</h2><p>Un <b>ataque</b></p></div>');
            });
        });
    });

    describe('a dialog\'s frozen selection', () => {
        /** Selects the characters between two offsets of the canvas's first paragraph, as the author does, and reports it. */
        function selectInParagraph(start, end) {
            const text = editor.querySelector('p').firstChild;
            const range = document.createRange();
            range.setStart(text, start);
            range.setEnd(text, end);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            document.dispatchEvent(new Event('selectionchange'));
        }

        // Moves the selection's range to a caret in the paragraph at the offset, as the browser moves it before it tells of the change.
        function placeCaretUntold(offset) {
            const range = window.getSelection().getRangeAt(0);
            range.setStart(editor.querySelector('p').firstChild, offset);
            range.collapse(true);
        }

        /** Moves the selection into a control of a dialog, as a body's own field takes it. */
        function selectInDialog() {
            const field = document.createElement('input');
            field.value = 'Search';
            document.body.append(field);
            field.focus();
            field.select();
            document.dispatchEvent(new Event('selectionchange'));
        }

        it('answers where the frozen selection stands, counted in the canvas\'s text', () => {
            editor.innerHTML = '<p>Hello <b>bold</b> world</p>';
            const handle = attach(editor, { owner });
            const text = editor.querySelector('b').firstChild;
            const range = document.createRange();
            range.setStart(text, 1);
            range.setEnd(text, 3);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(range);
            document.dispatchEvent(new Event('selectionchange'));

            expect(handle.freezeSelection()).toEqual({ start: 7, end: 9 });
        });

        it('answers null where the canvas holds no selection to freeze', () => {
            const handle = attach(editor, { owner });

            expect(handle.freezeSelection()).toBeNull();
        });

        it('writes a dialog\'s text as text over the selection frozen as it opened, whatever the dialog\'s controls select', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(6, 11);
            handle.freezeSelection();
            selectInDialog();

            const result = handle.writeText('<b>there</b>');

            expect(editor.innerHTML).toBe('<p>Hello &lt;b&gt;there&lt;/b&gt;</p>');
            expect(result.selection).toMatchObject({ start: 18, end: 18, isCollapsed: true });
        });

        it('writes nothing, and answers null, once the canvas was rewritten after the selection froze', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(6, 11);
            handle.freezeSelection();

            TextSources.of(editor).write('<p>Replaced</p>');
            const result = handle.writeText('there');

            expect(result).toBeNull();
            expect(editor.innerHTML).toBe('<p>Replaced</p>');
        });

        it('writes nothing once the text the frozen selection covered is taken out of the canvas', () => {
            editor.innerHTML = '<p>Hello world</p><p>Second</p>';
            const handle = attach(editor, { owner });
            selectInParagraph(6, 11);
            handle.freezeSelection();

            editor.querySelector('p').remove();
            const result = handle.writeText('there');

            expect(result).toBeNull();
            expect(editor.innerHTML).toBe('<p>Second</p>');
        });

        it('writes nothing for an empty text', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(6, 11);
            handle.freezeSelection();

            expect(handle.writeText('')).toBeNull();
            expect(editor.innerHTML).toBe('<p>Hello world</p>');
        });

        it('lets the next edit land on the author\'s selection again once the frozen one is released', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(0, 5);
            handle.freezeSelection();
            handle.releaseSelection();
            selectInParagraph(6, 11);

            handle.writeText('there');

            expect(editor.textContent).toBe('Hello there');
        });

        it('puts the selection between two offsets of the canvas\'s text, where the next edit lands', () => {
            editor.innerHTML = '<p>Hello <b>bold</b> world</p>';
            const handle = attach(editor, { owner });

            handle.select(7, 9);
            window.getSelection().removeAllRanges();
            handle.writeText('X');

            expect(editor.innerHTML).toBe('<p>Hello <b>bXd</b> world</p>');
        });

        it('puts the caret at the end of the text for offsets past it', () => {
            const handle = attach(editor, { owner });

            handle.select(40, 40);
            handle.writeText('!');

            expect(editor.textContent).toBe('Hello world!');
        });

        it('gives the canvas the focus with the selection between two offsets, where the author\'s next keystroke lands', () => {
            editor.innerHTML = '<p>Hello <b>bold</b> world</p>';
            const handle = attach(editor, { owner });
            const toolbarButton = document.createElement('button');
            document.body.append(toolbarButton);
            toolbarButton.focus();

            handle.select(7, 9);

            const range = window.getSelection().getRangeAt(0);
            expect(document.activeElement).toBe(editor);
            expect([range.startContainer.textContent, range.startOffset, range.endContainer.textContent, range.endOffset]).toEqual(['bold', 1, 'bold', 3]);
        });

        it('gives the canvas the focus with the caret a dialog\'s insertion left, once the dialog\'s controls held it', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(5, 5);
            handle.freezeSelection();
            selectInDialog();
            handle.writeText(', there');
            selectInDialog();

            handle.focus();
            const range = window.getSelection().getRangeAt(0);
            const textBefore = document.createRange();
            textBefore.selectNodeContents(editor);
            textBefore.setEnd(range.startContainer, range.startOffset);

            expect(document.activeElement).toBe(editor);
            expect([range.collapsed, textBefore.toString()]).toEqual([true, 'Hello, there']);
        });

        it('puts the caret a dialog\'s insertion left back as the canvas takes the focus a closing dialog hands it', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(5, 5);
            handle.freezeSelection();
            selectInDialog();
            handle.writeText(', there');
            selectInDialog();
            // WebKit moves the document's selection into the field that takes the focus, out of the canvas.
            const dialogText = document.createElement('p');
            dialogText.textContent = 'Words';
            document.body.append(dialogText);
            const outside = document.createRange();
            outside.setStart(dialogText.firstChild, 2);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(outside);

            editor.focus();
            const range = window.getSelection().getRangeAt(0);
            const textBefore = document.createRange();
            textBefore.selectNodeContents(editor);
            textBefore.setEnd(range.startContainer, range.startOffset);

            expect([editor.contains(range.startContainer), range.collapsed, textBefore.toString()]).toEqual([true, true, 'Hello, there']);
        });

        it('puts the selection a dialog froze back as the canvas takes the focus the dialog\'s cancel hands back, still frozen for the next edit', () => {
            const handle = attach(editor, { owner });
            selectInParagraph(5, 5);
            handle.freezeSelection();
            selectInDialog();
            // WebKit moves the document's selection into the field that takes the focus, out of the canvas.
            const dialogText = document.createElement('p');
            dialogText.textContent = 'Words';
            document.body.append(dialogText);
            const outside = document.createRange();
            outside.setStart(dialogText.firstChild, 2);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(outside);

            editor.focus();
            const range = window.getSelection().getRangeAt(0);
            const textBefore = document.createRange();
            textBefore.selectNodeContents(editor);
            textBefore.setEnd(range.startContainer, range.startOffset);
            const placed = [editor.contains(range.startContainer), range.collapsed, textBefore.toString()];
            handle.writeText(',');

            expect({ placed, text: editor.textContent }).toEqual({ placed: [true, true, 'Hello'], text: 'Hello, world' });
        });

        it('puts the selection the next edit lands on back as the canvas takes the focus with the caret the browser put at its start', () => {
            attach(editor, { owner });
            selectInParagraph(5, 5);
            selectInDialog();
            // Chromium on Tab or a script's focus, and Firefox on every way in, put the caret at the canvas's start before the focus.
            placeCaretUntold(0);

            editor.focus();
            const range = window.getSelection().getRangeAt(0);

            expect([range.startContainer.textContent, range.startOffset, range.collapsed]).toEqual(['Hello world', 5, true]);
        });

        it('keeps the selection a press placed in the canvas as the canvas takes the focus', () => {
            attach(editor, { owner });
            selectInParagraph(2, 2);
            selectInDialog();
            editor.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
            editor.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));
            // A press moves the caret the canvas remembers before the browser tells of the change.
            window.getSelection().getRangeAt(0).setStart(editor.querySelector('p').firstChild, 8);

            editor.focus();
            const range = window.getSelection().getRangeAt(0);

            expect([range.startContainer.textContent, range.startOffset]).toEqual(['Hello world', 8]);
        });

        it('keeps the caret the author moved as the editor gives the focus to a canvas that already holds it', () => {
            const handle = attach(editor, { owner });
            editor.focus();
            selectInParagraph(5, 5);
            // An arrow key moves the caret before the browser tells of the change.
            placeCaretUntold(8);

            handle.focus();
            const range = window.getSelection().getRangeAt(0);

            expect([range.startContainer.textContent, range.startOffset]).toEqual(['Hello world', 8]);
        });

        it('puts the selection between two offsets on a canvas that already holds the focus', () => {
            const handle = attach(editor, { owner });
            editor.focus();
            selectInParagraph(2, 2);

            handle.select(6, 9);
            const range = window.getSelection().getRangeAt(0);

            expect([range.startOffset, range.endOffset, range.toString()]).toEqual([6, 9, 'wor']);
        });

        it('keeps the caret an edit left as the canvas takes the focus again before the browser tells of the change', () => {
            attach(editor, { owner });
            selectInParagraph(5, 5);
            placeCaretUntold(8);
            editor.dispatchEvent(new Event('input', { bubbles: true }));
            // The focus goes elsewhere and the selection with it, before the browser tells of the edit's caret.
            const elsewhere = document.createElement('p');
            elsewhere.textContent = 'Words';
            document.body.append(elsewhere);
            const outside = document.createRange();
            outside.setStart(elsewhere.firstChild, 2);
            window.getSelection().removeAllRanges();
            window.getSelection().addRange(outside);

            editor.focus();
            const range = window.getSelection().getRangeAt(0);

            expect([range.startContainer.textContent, range.startOffset]).toEqual(['Hello world', 8]);
        });

        it('puts the selection the next edit lands on back as the canvas takes the focus after a press that was never let go', () => {
            attach(editor, { owner });
            editor.focus();
            selectInParagraph(5, 5);
            // A context menu, or a drag the browser takes, keeps the press from ever being let go.
            editor.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
            editor.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }));
            vi.advanceTimersByTime(0);
            selectInDialog();
            placeCaretUntold(0);

            editor.focus();
            const range = window.getSelection().getRangeAt(0);

            expect([range.startContainer.textContent, range.startOffset]).toEqual(['Hello world', 5]);
        });
    });

    describe('inline formatting engine', () => {
        function select(startNode, startOffset, endNode, endOffset) {
            const range = document.createRange();
            range.setStart(startNode, startOffset);
            range.setEnd(endNode, endOffset);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            return range;
        }

        it('marks only the covered part of a word', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            select(text, 0, text, 5);
            handle.exec('bold');

            expect(editor.querySelector('p').innerHTML).toBe('<b>Hello</b> world');
        });

        it('removes the mark again when toggled over the same selection', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            select(text, 0, text, 5);
            handle.exec('bold');
            handle.exec('bold');

            expect(editor.querySelector('b')).toBeNull();
            expect(editor.textContent).toBe('Hello world');
        });

        it('unmarks just the selected middle of a marked run', () => {
            editor.innerHTML = '<p><b>Hello world</b></p>';
            const handle = attach(editor, { owner });
            const text = editor.querySelector('b').firstChild;

            select(text, 2, text, 8);
            handle.exec('bold');

            const html = editor.querySelector('p').innerHTML;
            expect(html).toBe('<b>He</b>llo wo<b>rld</b>');
        });

        it('extends a mark over a selection that is only partly marked', () => {
            editor.innerHTML = '<p><b>Hello</b> world</p>';
            const handle = attach(editor, { owner });
            const bold = editor.querySelector('b').firstChild;
            const tail = editor.querySelector('p').lastChild;

            select(bold, 0, tail, 6);
            handle.exec('bold');

            expect(editor.querySelectorAll('b')).toHaveLength(1);
            expect(editor.querySelector('b').textContent).toBe('Hello world');
        });

        it('marks each paragraph of a cross-block selection without wrapping the blocks', () => {
            editor.innerHTML = '<p>first</p><p>second</p>';
            const handle = attach(editor, { owner });
            const [one, two] = editor.querySelectorAll('p');

            select(one.firstChild, 0, two.firstChild, 6);
            handle.exec('italic');

            expect(editor.innerHTML).toBe('<p><i>first</i></p><p><i>second</i></p>');
        });

        it('arms a mark at the caret so the next typed text carries it', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            select(text, 5, text, 5);
            handle.exec('bold');

            const armed = editor.querySelector('b');
            expect(armed).not.toBeNull();
            expect(window.getSelection().anchorNode.parentElement).toBe(armed);
        });

        it('keeps armed markers out of the document its edits read', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            select(text, 5, text, 5);
            handle.exec('bold');

            expect(TextSources.of(editor).read()).toBe('<p>Hello world</p>');
        });

        it('keeps an armed mark inside another out of the document its edits read', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            select(text, 5, text, 5);
            handle.exec('bold');
            handle.exec('italic');

            expect(editor.querySelector('b i, i b')).not.toBeNull();
            expect(TextSources.of(editor).read()).toBe('<p>Hello world</p>');
        });

        it('reads a zero-width space and an empty element of the document\'s own as they stand', () => {
            const html = '<p>\u0e01\u200b\u0e02<span class="mark"></span><b></b></p>';
            editor.innerHTML = html;
            attach(editor, { owner });

            expect(TextSources.of(editor).read()).toBe(html);
        });

        it('dissolves an armed mark nothing was typed into when focus leaves', () => {
            const handle = attach(editor, { owner });
            const text = editor.querySelector('p').firstChild;

            select(text, 5, text, 5);
            handle.exec('bold');
            editor.dispatchEvent(new Event('blur', { bubbles: true }));

            expect(editor.querySelector('b')).toBeNull();
        });

        // Typing into an armed mark leaves its marker before what was typed, until the focus leaves.
        function typeIntoArmedMark(handle, typed) {
            const text = editor.querySelector('p').firstChild;
            select(text, 5, text, 5);
            handle.exec('bold');
            const carrier = editor.querySelector('b').firstChild;
            carrier.appendData(typed);
            select(carrier, carrier.length, carrier, carrier.length);

            return carrier;
        }

        it('provides the selection after text typed into an armed mark in the offsets of the document its edits read', () => {
            const handle = attach(editor, { owner });
            typeIntoArmedMark(handle, 'X');

            expect(TextSources.of(editor).read()).toBe('<p>Hello<b>X</b> world</p>');
            expect(TextSources.of(editor).selection()).toEqual({ start: 6, end: 6 });
        });

        it('puts the selection between two offsets of the document its edits read while an armed mark holds its marker', () => {
            const handle = attach(editor, { owner });
            typeIntoArmedMark(handle, 'X');

            handle.select(6, 6);
            handle.writeText('Y');

            expect(editor.textContent.replaceAll('\uFEFF', '')).toBe('HelloXY world');
        });

        it('puts a selection it provided back in the document its edits read', () => {
            const handle = attach(editor, { owner });
            typeIntoArmedMark(handle, 'X');
            const source = TextSources.of(editor);
            const { start, end } = source.selection();

            const committedDocument = source.read();
            source.write('<p></p>');
            source.write(committedDocument);
            handle.select(start, end);
            handle.writeText('Y');

            expect(editor.innerHTML).toBe('<p>Hello<b>XY</b> world</p>');
        });

        it('strips marks and styles together, leaving links standing', () => {
            editor.innerHTML = '<p><b>bold</b> <span style="color: red;">red</span> <a href="https://a.test">link</a></p>';
            const handle = attach(editor, { owner });
            const paragraph = editor.querySelector('p');

            select(paragraph.firstChild ?? paragraph, 0, paragraph.lastChild, paragraph.lastChild.childNodes.length);
            const range = document.createRange();
            range.selectNodeContents(paragraph);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            handle.exec('removeFormat');

            expect(editor.querySelector('b')).toBeNull();
            expect(editor.querySelector('span')).toBeNull();
            expect(editor.querySelector('a')).not.toBeNull();
            expect(editor.textContent).toBe('bold red link');
        });
    });

    describe('list engine', () => {
        function selectContents(node) {
            const range = document.createRange();
            range.selectNodeContents(node);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
        }

        it('turns adjacent paragraphs into one list', () => {
            editor.innerHTML = '<p>one</p><p>two</p>';
            const handle = attach(editor, { owner });

            selectContents(editor);
            handle.exec('insertUnorderedList');

            expect(editor.innerHTML).toBe('<ul><li>one</li><li>two</li></ul>');
        });

        it('dissolves a list back into paragraphs when toggled again', () => {
            editor.innerHTML = '<ul><li>one</li><li>two</li></ul>';
            const handle = attach(editor, { owner });

            selectContents(editor);
            handle.exec('insertUnorderedList');

            expect(editor.innerHTML).toBe('<p>one</p><p>two</p>');
        });

        it('re-types a whole list into the other kind', () => {
            editor.innerHTML = '<ul><li>one</li><li>two</li></ul>';
            const handle = attach(editor, { owner });

            selectContents(editor);
            handle.exec('insertOrderedList');

            expect(editor.innerHTML).toBe('<ol><li>one</li><li>two</li></ol>');
        });

        it('keeps a list nested in a dissolved item\'s list inside it', () => {
            editor.innerHTML = '<ul><li>one<ul><li>two<ul><li>three</li></ul></li></ul></li></ul>';
            const handle = attach(editor, { owner });

            selectContents(editor.querySelector('li').firstChild);
            handle.exec('insertUnorderedList');

            expect(editor.innerHTML).toBe('<p>one</p><ul><li>two<ul><li>three</li></ul></li></ul>');
        });

        it('nests an item under its predecessor on indent', () => {
            editor.innerHTML = '<ul><li>one</li><li>two</li></ul>';
            const handle = attach(editor, { owner });
            const second = editor.querySelectorAll('li')[1];

            selectContents(second.firstChild);
            handle.exec('indent');

            expect(editor.innerHTML).toBe('<ul><li>one<ul><li>two</li></ul></li></ul>');
        });

        it('lifts a nested item back out on outdent', () => {
            editor.innerHTML = '<ul><li>one<ul><li>two</li></ul></li></ul>';
            const handle = attach(editor, { owner });
            const nested = editor.querySelector('ul ul li');

            selectContents(nested.firstChild);
            handle.exec('outdent');

            expect(editor.innerHTML).toBe('<ul><li>one</li><li>two</li></ul>');
        });

        it('indents a paragraph by a reading-direction-aware margin', () => {
            const handle = attach(editor, { owner });
            const paragraph = editor.querySelector('p');

            selectContents(paragraph.firstChild);
            handle.exec('indent');
            expect(paragraph.style.marginInlineStart).toBe('40px');

            handle.exec('outdent');
            expect(paragraph.style.marginInlineStart).toBe('');
        });
    });

    describe('reopening what a dialog built', () => {
        function doubleClick(node) {
            node.dispatchEvent(new MouseEvent('dblclick', { bubbles: true, cancelable: true }));
        }

        it('reports an image with what it already holds', () => {
            editor.innerHTML = '<figure class="forma-composer-image"><img src="/cat.png" alt="A cat" /><figcaption>Tiddles</figcaption></figure>';
            attach(editor, { owner });

            doubleClick(editor.querySelector('img'));

            expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleImageActivatedAsync', { value: {
                source: '/cat.png',
                altText: 'A cat',
                caption: 'Tiddles',
            } });
        });

        it('reports a video with what it already holds', () => {
            editor.innerHTML = '<div class="forma-composer-video" data-video-url="https://example.com/v" data-video-title="Clip" data-autoplay="true"><p>Clip</p></div>';
            attach(editor, { owner });

            doubleClick(editor.querySelector('.forma-composer-video p'));

            expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleVideoActivatedAsync', { value: {
                source: 'https://example.com/v',
                title: 'Clip',
                autoplay: true,
            } });
        });

        it('reports an embed with what it already holds', () => {
            editor.innerHTML = '<div class="forma-composer-embed" data-embed-type="form" data-embed-id="42" data-settings="wide">[Embed: form]</div>';
            attach(editor, { owner });

            doubleClick(editor.querySelector('.forma-composer-embed'));

            expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleEmbedActivatedAsync', { value: {
                embedType: 'form',
                identifier: '42',
                settings: 'wide',
            } });
        });

        it('reports a link so its own dialog reopens on it', () => {
            editor.innerHTML = '<p>Read <a href="https://example.com">the notice</a> first.</p>';
            attach(editor, { owner });

            doubleClick(editor.querySelector('a[href]'));

            expect(owner.invokeMethodAsync).toHaveBeenCalledWith('HandleLinkActivatedAsync', false);
        });

        it('replaces the element rather than adding a second, even after a dialog took the caret', () => {
            editor.innerHTML = '<p>before</p><figure class="forma-composer-image"><img src="/cat.png" alt="A cat" /></figure>';
            const handle = attach(editor, { owner });

            doubleClick(editor.querySelector('img'));

            // The collapsed caret a closing dialog hands the canvas, elsewhere in it.
            const elsewhere = document.createRange();
            elsewhere.selectNodeContents(editor.querySelector('p').firstChild);
            elsewhere.collapse(true);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(elsewhere);

            handle.exec('insertHtml', '<figure class="forma-composer-image"><img src="/dog.png" alt="A dog" /></figure>');

            expect(editor.querySelectorAll('img')).toHaveLength(1);
            expect(editor.querySelector('img').getAttribute('src')).toBe('/dog.png');
        });

        it('says nothing about plain text, which no dialog built', () => {
            attach(editor, { owner });

            doubleClick(editor.querySelector('p'));

            expect(owner.invokeMethodAsync).not.toHaveBeenCalledWith('HandleImageActivatedAsync', expect.anything());
        });
    });

});
