import { describe, it, expect, beforeEach, afterEach } from 'vitest';
import { attach as attachRichTextPreview } from '#composer/RichTextPreview.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';
import { fakeOwner } from '#support/owner.js';

describe('RichTextPreview', () => {
    /** @type {HTMLElement} */
    let page;
    /** @type {ReturnType<typeof fakeOwner>} */
    let owner;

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
    });

    afterEach(() => cleanUp(() => disposeEach(handles.splice(0))));

    it('asks its owner for the labels of the texts in its blocks, leaving the text its renderer holds loose', () => {
        const handle = attach(page, { owner });

        handle.configureTextLabels([members]);

        expect(asks()).toEqual([['GetTextLabelsAsync', 'members', ['@ana']]]);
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
