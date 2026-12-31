import { URL as FileURL } from 'node:url';
import { describe, it, expect, beforeEach } from 'vitest';
import { attach, hold, release, load } from '#core/Attachments.js';

// The modules an attach names are read against the page's address, which each test points at its support folder and
// the setup file puts back; the test page's own URL reads a file address against its own.
const page = new FileURL('../support/page.html', import.meta.url).href;

let keys = 0;

// Each test holds its instances under keys of its own, since the registry is the page's.
const nextKey = () => `owner-${++keys}`;

const instance = () => {
    const made = { disposals: 0, dispose: () => made.disposals++ };

    return made;
};

beforeEach(() => window.happyDOM.setURL(page));

describe('Attachments', () => {
    describe('attach', () => {
        it('makes the instance through the export it names, of what the export takes', async () => {
            const made = await attach(nextKey(), 1, 'attachable.js', 'attach', 'target', { step: 2 });

            expect(made.args).toEqual(['target', { step: 2 }]);
            expect(made.disposals).toBe(0);
        });

        it('releases what an earlier attach under the key made, the same generation included, before it makes the next', async () => {
            const key = nextKey();
            const first = await attach(key, 1, 'attachable.js', 'attach');

            const again = await attach(key, 1, 'attachable.js', 'attach');
            const later = await attach(key, 2, 'attachable.js', 'attach');

            expect(first.disposals).toBe(1);
            expect(again.disposals).toBe(1);
            expect(later.disposals).toBe(0);
        });

        it('leaves what another key holds', async () => {
            const held = await attach(nextKey(), 1, 'attachable.js', 'attach');

            await attach(nextKey(), 1, 'attachable.js', 'attach');

            expect(held.disposals).toBe(0);
        });

        it('holds nothing where the export makes nothing', async () => {
            const key = nextKey();

            await expect(attach(key, 1, 'attachable.js', 'attachNothing')).resolves.toBeNull();
            expect(() => release(key, 1)).not.toThrow();
        });

        it('rejects with what kept the module from loading', async () => {
            await expect(attach(nextKey(), 1, 'absent.js', 'attach')).rejects.toThrow();
        });
    });

    describe('hold', () => {
        it('holds an instance a script of the owner\'s made until a release names its generation', () => {
            const key = nextKey();
            const made = instance();

            expect(hold(key, 2, made)).toBe(made);
            release(key, 1);
            const disposalsAfterEarlierRelease = made.disposals;
            release(key, 2);

            expect(disposalsAfterEarlierRelease).toBe(0);
            expect(made.disposals).toBe(1);
        });

        it('releases what the key held where the script made nothing', () => {
            const key = nextKey();
            const made = instance();
            hold(key, 1, made);

            expect(hold(key, 2, null)).toBeNull();
            expect(made.disposals).toBe(1);
        });
    });

    describe('release', () => {
        it('releases an instance once', () => {
            const key = nextKey();
            const made = instance();
            hold(key, 1, made);

            release(key, 1);
            release(key, 1);

            expect(made.disposals).toBe(1);
        });
    });

    describe('load', () => {
        it('loads the module an attach names ahead of it', async () => {
            await expect(load('attachable.js')).resolves.toBeUndefined();
        });

        it('rejects with what kept the module from loading', async () => {
            await expect(load('absent.js')).rejects.toThrow();
        });
    });
});
