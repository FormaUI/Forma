import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { SubmissionHold } from '#browser/text/SubmissionHold.js';
import { TextEdits } from '#browser/text/TextEdits.js';
import { cleanUp, disposeEach } from '#support/cleanup.js';

describe('SubmissionHold', () => {
    /** @type {HTMLFormElement} */
    let form;
    /** @type {Array<{ dispose(): void }>} */
    let handles;
    /** @type {Array<SubmitEvent>} */
    let submissions;

    const listener = event => {
        event.preventDefault();
        submissions.push(event);
    };

    beforeEach(() => {
        document.body.innerHTML = `
            <form id="form"><textarea id="field"></textarea><button id="save" type="submit">Save</button></form>
            <form id="other"><textarea id="elsewhere"></textarea><button type="submit">Send</button></form>`;
        form = document.querySelector('#form');
        handles = [];
        submissions = [];
        document.addEventListener('submit', listener);
    });

    afterEach(() => cleanUp(
        () => document.removeEventListener('submit', listener),
        () => disposeEach(handles),
    ));

    // A field's edits with one on its way until the returned function delivers it.
    const delivering = element => {
        let deliver;
        const edits = { element, isDelivering: true, deliveryCompletion: new Promise(resolve => { deliver = resolve; }) };
        handles.push(SubmissionHold.track(edits));

        return () => {
            edits.isDelivering = false;
            deliver();
        };
    };

    it('holds a submission while an edit of a field in the form is on its way, and makes it again by the same submitter once it arrives', async () => {
        const deliver = delivering(document.querySelector('#field'));

        form.requestSubmit(document.querySelector('#save'));
        const heldBack = submissions.length;
        deliver();
        await SubmissionHold.holdCompletion;

        expect(heldBack).toBe(0);
        expect(submissions).toHaveLength(1);
        expect(submissions[0].submitter).toBe(document.querySelector('#save'));
    });

    it('lets a submission through when no edit is on its way', () => {
        handles.push(SubmissionHold.track({ element: document.querySelector('#field'), isDelivering: false, deliveryCompletion: Promise.resolve() }));

        form.requestSubmit();

        expect(submissions).toHaveLength(1);
    });

    it('lets a form through whose fields have nothing on its way, though another form’s do', () => {
        delivering(document.querySelector('#elsewhere'));

        form.requestSubmit();

        expect(submissions).toHaveLength(1);
    });

    it('holds nothing once the edits are no longer tracked', () => {
        delivering(document.querySelector('#field'));
        disposeEach(handles.splice(0));

        form.requestSubmit();

        expect(submissions).toHaveLength(1);
    });

    it('holds the submission of a field whose edit the owner has yet to take', async () => {
        let take;
        const field = document.querySelector('#field');
        const report = vi.fn(() => new Promise(resolve => { take = resolve; }));
        const edits = new TextEdits(field, { sendsOnInput: true, text: '', revision: 0 }, { name: 'owner o, registration 1.1', report, predecessor: null });
        handles.push(edits);
        field.value = 'Ada';
        field.dispatchEvent(new Event('input', { bubbles: true }));

        form.requestSubmit();
        const heldBack = submissions.length;
        take();
        await SubmissionHold.holdCompletion;

        expect(heldBack).toBe(0);
        expect(submissions).toHaveLength(1);
    });

    // A field's edits, the owner taking each send only once the returned function is called.
    const editsTakenLater = field => {
        const takes = [];
        const report = vi.fn(() => new Promise(resolve => takes.push(resolve)));
        const edits = new TextEdits(field, { sendsOnInput: true, text: '', revision: 0 }, { name: 'owner o, registration 1.1', report, predecessor: null });
        handles.push(edits);

        return { edits, takeAll: () => takes.splice(0).forEach(take => take()) };
    };

    const type = (field, text) => {
        field.value = text;
        field.dispatchEvent(new Event('input', { bubbles: true }));
    };

    it('ends a held submission where the reader edits a field of the form while it waits', async () => {
        const field = document.querySelector('#field');
        const { edits, takeAll } = editsTakenLater(field);
        type(field, 'Ada');

        form.requestSubmit();
        type(field, 'Ada!');
        takeAll();
        await SubmissionHold.holdCompletion;
        takeAll();
        await edits.deliveryCompletion;

        expect(submissions).toHaveLength(0);
    });

    it('makes a held submission again where the owner writes a text of its own into a field meanwhile', async () => {
        const field = document.querySelector('#field');
        const { edits, takeAll } = editsTakenLater(field);
        type(field, 'ada');

        form.requestSubmit();
        edits.write('Ada');
        takeAll();
        await SubmissionHold.holdCompletion;

        expect(submissions).toHaveLength(1);
    });
});
