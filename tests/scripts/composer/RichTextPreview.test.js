import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import { attach as attachRichTextPreview } from '#composer/RichTextPreview.js';
import { Canvas } from '#composer/RichTextEditor/Canvas.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { fakeOwner } from '#support/owner.js';
import { stubAnimationFrames } from '#support/platform.js';

describe('RichTextPreview', () => {
    /** @type {HTMLElement} */
    let page;
    /** @type {ReturnType<typeof fakeOwner>} */
    let owner;
    /** The animation frames the test flushes by hand. */
    let frames;

    const handles = [];
    const attach = (target, options) => {
        const handle = attachRichTextPreview(target, options);
        handles.push(handle);

        return handle;
    };

    const members = { plugin: 'members', pattern: '@[a-z]+' };
    const asks = () => owner.invokeMethodAsync.mock.calls.filter(([method]) => method === 'GetTextLabelsAsync');

    beforeEach(() => {
        document.body.innerHTML = '<article id="page">@loose <p>Hi @ana</p></article>';
        page = document.querySelector('#page');
        owner = fakeOwner();
        frames = stubAnimationFrames();
    });

    afterEach(() => cleanUp(() => disposeEach(handles.splice(0)), () => frames.restore()));

    it('asks its owner for the labels of the texts in the elements it holds, leaving the text its renderer holds loose', () => {
        const handle = attach(page, { owner });

        handle.configureTextLabels([members]);

        expect(asks()).toEqual([['GetTextLabelsAsync', 'members', ['@ana']]]);
    });

    it('asks for the labels of the text standing loose in the element its document stands in', () => {
        page.innerHTML = '<div class="forma-composer-preview-content">Hi @ana <p>and @bo</p></div>';

        attach(page, { owner }).configureTextLabels([members]);

        expect(asks()).toEqual([['GetTextLabelsAsync', 'members', ['@ana', '@bo']]]);
    });

    it.each(['copy', 'dragstart'])('shows the text a selected label stands for as a %s carries it', type => {
        page.innerHTML = `<div class="forma-composer-preview-content"><p>Hi <span class="forma-text-label" contenteditable="false" ${Canvas.TextLabelAttribute}="@ana">Ana Levi</span></p></div>`;
        attach(page, { owner });
        const range = document.createRange();
        range.selectNodeContents(page.querySelector('p'));
        window.getSelection().removeAllRanges();
        window.getSelection().addRange(range);

        page.querySelector('p').dispatchEvent(new Event(type, { bubbles: true }));

        expect(page.querySelector('p').innerHTML).toBe('Hi @ana');
    });

    it('answers the plugins whose pattern won\'t compile', () => {
        const handle = attach(page, { owner });

        expect(handle.configureTextLabels([members, { plugin: 'broken', pattern: '(' }])).toEqual(['broken']);
    });

    it('matches the document again as it renders one', () => {
        const handle = attach(page, { owner });
        handle.configureTextLabels([members]);
        owner.invokeMethodAsync.mockClear();
        page.querySelector('p').textContent = 'Hi @bo';

        handle.matchTextLabels();

        expect(asks()).toEqual([['GetTextLabelsAsync', 'members', ['@bo']]]);
    });

    it('answers no plugin and asks nothing once disposed', () => {
        const handle = attach(page, { owner });
        handle.dispose();

        expect(handle.configureTextLabels([members])).toEqual([]);
        handle.matchTextLabels();
        handle.refreshTextLabels('members');

        expect(asks()).toEqual([]);
    });
});
