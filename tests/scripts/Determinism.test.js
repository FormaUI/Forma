import { describe, it, expect } from 'vitest';
import { readdirSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { parseAst } from 'vitest/node';

// The project's folder, whose scripts the check reads.
const projectPath = import.meta.dirname;

// What a call schedules on the event loop's own time, by the function's name.
const scheduledWaits = new Map([
    ['setTimeout', 'a real timer'],
    ['setInterval', 'a real timer'],
    ['setImmediate', 'a real turn'],
    ['queueMicrotask', 'a microtask'],
    ['nextTick', 'a microtask'],
    ['requestAnimationFrame', 'a real frame'],
]);

// The objects a timer is reached through, besides its bare name.
const globalObjects = new Set(['window', 'globalThis', 'self', 'process']);

// What polls on a real interval until it holds.
const polls = new Set(['vi.waitFor', 'vi.waitUntil', 'expect.poll']);

// The comment a wait on time names itself by, with the reason it has to, on its line or the line before it.
const exceptionPattern = /\/\/\s*Waits on time:\s*\S/;

// What every wait on time spells, so a source spelling none of it is left unparsed.
const waitSpellings = /\b(?:setTimeout|setInterval|setImmediate|queueMicrotask|nextTick|requestAnimationFrame|waitFor|waitUntil|poll)\b|\bawait\b[\s(]*(?:Promise\b|null\b|undefined\b|void\b|[\d'"`-])/;

/**
 * The waits on time in a test's source, each as its line and what it waits on: a call scheduling on the event loop's own
 * time, a promise settled by one, a poll of `vi.waitFor`, `vi.waitUntil` or `expect.poll`, and an await of nothing,
 * which counts a microtask. A wait whose line, or the line before it, carries the exception comment and a reason is left
 * out.
 * @param {string} source
 * @returns {Array<{ line: number, wait: string }>}
 */
function findWaitsOnTime(source) {
    if (!waitSpellings.test(source)) {
        return [];
    }

    const lines = source.split('\n');
    const lineStarts = [0];

    for (let index = source.indexOf('\n'); index >= 0; index = source.indexOf('\n', index + 1)) {
        lineStarts.push(index + 1);
    }

    const lineOf = offset => lineStarts.findLastIndex(start => start <= offset) + 1;
    const waits = [];
    const report = (node, wait) => {
        const line = lineOf(node.start);

        if (!exceptionPattern.test(lines[line - 1]) && !exceptionPattern.test(lines[line - 2] ?? '')) {
            waits.push({ line, wait });
        }
    };

    visit(parseAst(source), node => {
        if (node.type === 'CallExpression' && scheduledWaits.has(getGlobalName(node.callee))) {
            const name = getGlobalName(node.callee);
            report(node, `calls ${name}, ${scheduledWaits.get(name)}`);
        } else if (node.type === 'NewExpression' && node.callee.type === 'Identifier' && node.callee.name === 'Promise'
            && scheduledWaits.has(getGlobalName(node.arguments[0]))) {
            const name = getGlobalName(node.arguments[0]);
            report(node, `settles a promise by ${name}, ${scheduledWaits.get(name)}`);
        } else if (node.type === 'MemberExpression' && node.object.type === 'Identifier'
            && polls.has(`${node.object.name}.${getPropertyName(node)}`)) {
            report(node, `polls through ${node.object.name}.${getPropertyName(node)}, on a real interval`);
        } else if (node.type === 'AwaitExpression' && isNothing(node.argument)) {
            report(node, 'awaits nothing, counting a microtask');
        }
    });

    return waits;
}

// Calls `act` with every node under `node`, depth first.
function visit(node, act) {
    if (Array.isArray(node)) {
        node.forEach(child => visit(child, act));
    } else if (node !== null && typeof node === 'object') {
        if (typeof node.type === 'string') {
            act(node);
        }

        for (const [key, child] of Object.entries(node)) {
            if (key !== 'type' && child !== null && typeof child === 'object') {
                visit(child, act);
            }
        }
    }
}

function isNamed(node, name) {
    return node?.type === 'Identifier' && node.name === name;
}

function getPropertyName(node) {
    return node.computed ? node.property.value : node.property.name;
}

// The name a global function is reached by, bare or through a global object, or null for anything else.
function getGlobalName(node) {
    if (node?.type === 'Identifier') {
        return node.name;
    }

    if (node?.type === 'MemberExpression' && node.object.type === 'Identifier' && globalObjects.has(node.object.name)) {
        return getPropertyName(node);
    }

    return null;
}

// Whether an awaited expression settles with nothing to wait for: `Promise.resolve()` and its `then`s, a literal,
// `undefined` or a `void`.
function isNothing(node) {
    if (node.type === 'CallExpression' && node.callee.type === 'MemberExpression' && getPropertyName(node.callee) === 'then') {
        return isNothing(node.callee.object);
    }

    if (node.type === 'CallExpression' && node.arguments.length === 0 && node.callee.type === 'MemberExpression'
        && isNamed(node.callee.object, 'Promise') && getPropertyName(node.callee) === 'resolve') {
        return true;
    }

    return node.type === 'Literal' || isNamed(node, 'undefined') || (node.type === 'UnaryExpression' && node.operator === 'void');
}

// The project's scripts, its tests and what supports them, relative to its folder, in forward slashes; the packages it
// installs are left unread.
function findScripts(folder = '') {
    return readdirSync(join(projectPath, folder), { withFileTypes: true })
        .filter(entry => entry.name !== 'node_modules')
        .flatMap(entry => {
            const path = folder === '' ? entry.name : `${folder}/${entry.name}`;

            return entry.isDirectory() ? findScripts(path) : entry.name.endsWith('.js') ? [path] : [];
        })
        .sort();
}

describe('The script tests', () => {
    it('wait for what they assert about, never on time', async () => {
        // Read side by side, since a file's opening waits on the disk more than its reading on the processor.
        const scripts = findScripts();
        const sources = await Promise.all(scripts.map(file => readFile(join(projectPath, file), 'utf8')));
        const waits = scripts.flatMap((file, index) => findWaitsOnTime(sources[index])
            .map(({ line, wait }) => `${file}:${line} ${wait}`));

        expect(scripts).toEqual(expect.arrayContaining(['Determinism.test.js', 'support/platform.js']));
        expect(waits).toEqual([]);
    });

    describe('finding a wait on time', () => {
        it.each([
            ['a promise a real timer settles', 'await new Promise(resolve => setTimeout(resolve, 10));', 'calls setTimeout, a real timer'],
            ['a timer through the window', 'window.setTimeout(done, 0);', 'calls setTimeout, a real timer'],
            ['a real turn', 'await new Promise(resolve => setImmediate(resolve));', 'calls setImmediate, a real turn'],
            ['a promise settled by a microtask', 'await new Promise(queueMicrotask);', 'settles a promise by queueMicrotask, a microtask'],
            ['a tick', 'process.nextTick(done);', 'calls nextTick, a microtask'],
            ['a real frame', 'await new Promise(resolve => requestAnimationFrame(resolve));', 'calls requestAnimationFrame, a real frame'],
            ['a frame through the global object', 'globalThis.requestAnimationFrame(() => {});', 'calls requestAnimationFrame, a real frame'],
            ['a poll', 'await vi.waitFor(() => expect(x).toBe(1));', 'polls through vi.waitFor, on a real interval'],
            ['a poll until a condition', 'await vi.waitUntil(() => isReady);', 'polls through vi.waitUntil, on a real interval'],
            ['a polled expectation', 'await expect.poll(() => count).toBe(2);', 'polls through expect.poll, on a real interval'],
            ['a counted microtask', 'await Promise.resolve();', 'awaits nothing, counting a microtask'],
            ['microtasks counted in a chain', 'await Promise.resolve().then().then();', 'awaits nothing, counting a microtask'],
            ['an await of nothing', 'await null;', 'awaits nothing, counting a microtask'],
            ['an await of undefined', 'await undefined;', 'awaits nothing, counting a microtask'],
        ])('refuses %s', (_, source, wait) => {
            expect(findWaitsOnTime(source)).toEqual([{ line: 1, wait }]);
        });

        it.each([
            ['the promise a module returns', 'await handle.revealItem(3);'],
            ['a hook a module exposes', 'await coordinator.readdressed();'],
            ['the call a spy is about to take', 'const sent = whenCalled(owner.invokeMethodAsync);\nawait sent;'],
            ['a value a test settles itself', 'await Promise.resolve(answer);'],
            ['fake timers advanced past the module\'s own', 'vi.useFakeTimers({ toFake: [\'setTimeout\'] });\nvi.advanceTimersByTime(3000);'],
            ['stubbed frames run by hand', 'frames.flush();\nexpect(window.requestAnimationFrame).not.toHaveBeenCalled();'],
            ['a spy on a timer', 'vi.spyOn(window, \'requestAnimationFrame\');'],
        ])('leaves %s', (_, source) => {
            expect(findWaitsOnTime(source)).toEqual([]);
        });

        it('leaves a wait that names itself with its reason, on its line or the line before it', () => {
            const source = [
                '// Waits on time: the browser\'s own timer is what the test checks.',
                'await new Promise(resolve => setTimeout(resolve, 0));',
                'await Promise.resolve(); // Waits on time: the microtask is the subject.',
                '// Waits on time:',
                'await Promise.resolve();',
            ].join('\n');

            expect(findWaitsOnTime(source)).toEqual([{ line: 5, wait: 'awaits nothing, counting a microtask' }]);
        });
    });
});
