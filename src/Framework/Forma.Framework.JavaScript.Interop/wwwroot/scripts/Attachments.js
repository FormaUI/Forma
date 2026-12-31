/**
 * Attachments — the instances modules attach in the page, each held under its owner's key
 */

/** @typedef {{ dispose: () => void }} Instance */

/** @type {Map<string, { generation: number, instance: Instance }>} */
const attachments = new Map();

/** @type {Map<string, Promise<Record<string, (...args: unknown[]) => Instance | null>>>} */
const modules = new Map();

/**
 * Attaches through an export of the module at a path under the owner's key, releasing first what an earlier attach under the key made.
 * @param {string} key The owner's key.
 * @param {number} generation The attach's generation, which a release names.
 * @param {string} path The module's path, relative to the document's base.
 * @param {string} identifier The module's export making the instance.
 * @param {...unknown} args What the export takes.
 * @returns {Promise<Instance | null>} The instance, or null where the export made none.
 */
export async function attach(key, generation, path, identifier, ...args) {
    const module = await loadModule(path);
    release(key, generation);

    return hold(key, generation, module[identifier](...args));
}

/**
 * Holds under the owner's key an instance made by a script of the owner's own, releasing first what an earlier attach under the key made.
 * @param {string} key The owner's key.
 * @param {number} generation The attach's generation, which a release names.
 * @param {Instance | null | undefined} instance The instance.
 * @returns {Instance | null} The instance.
 */
export function hold(key, generation, instance) {
    release(key, generation);

    if (instance === null || instance === undefined) {
        return null;
    }

    attachments.set(key, { generation, instance });

    return instance;
}

/**
 * Releases the instance held under the owner's key where an attach of the generation, or an earlier one, made it.
 * @param {string} key The owner's key.
 * @param {number} generation The latest generation released.
 */
export function release(key, generation) {
    const attachment = attachments.get(key);

    if (attachment !== undefined && attachment.generation <= generation) {
        attachments.delete(key);
        attachment.instance.dispose();
    }
}

/**
 * Loads the module at a path ahead of its first attach.
 * @param {string} path The module's path, relative to the document's base.
 */
export async function load(path) {
    await loadModule(path);
}

// A load is shared while under way and once made, so attaches to one module resume in the order they came; one that failed is
// dropped, so the next attach loads the module again.
function loadModule(path) {
    let module = modules.get(path);

    if (module === undefined) {
        module = import(new URL(path, document.baseURI).href);
        modules.set(path, module);
        module.catch(() => modules.delete(path));
    }

    return module;
}
