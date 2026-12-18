/**
 * Asset — scripts, modules, stylesheets and sprites loaded once per document
 */

const SpriteTimeout = 15_000;
const SpriteHostId = 'forma-sprite-definitions';
const SvgNamespace = 'http://www.w3.org/2000/svg';

const loads = new Map();
const sheets = new Map();

// The host the symbols are adopted into, and the symbol ids it holds; a host swept away with the body starts them afresh.
let spriteHost = null;
let adoptedSymbolIds = new Set();

function getOrStart(map, key, start) {
    const existingLoad = map.get(key);

    if (existingLoad) {
        return existingLoad;
    }

    const pendingLoad = start().catch(error => {
        map.delete(key);
        throw error;
    });

    map.set(key, pendingLoad);

    return pendingLoad;
}

async function attempt(start) {
    try {
        await start();
        return true;
    } catch {
        return false;
    }
}

function loadElement(tag, url, configure) {
    return new Promise((resolve, reject) => {
        const element = document.createElement(tag);

        configure(element);

        element.addEventListener('load', resolve, { once: true });
        element.addEventListener('error', () => {
            element.remove();
            reject(new Error(url));
        }, { once: true });

        document.head.appendChild(element);
    });
}

function loadOnce(kind, url, start) {
    return attempt(() => getOrStart(loads, `${kind}:${url}`, start));
}

/**
 * Loads the module at `url` once, reporting whether it loaded.
 * @param {string} url
 * @param {(address: string) => Promise<unknown>} [importer] What loads the module from its address: the platform's dynamic
 *   import, unless a caller gives its own.
 */
export function loadModule(url, importer = address => import(address)) {
    // A dynamic import resolves a relative address against this script's own, so it's read against the page's base first,
    // as a script element's and a stylesheet link's are.
    const address = new URL(url, document.baseURI).href;

    return loadOnce('module', address, () => importer(address));
}

export function loadScript(url) {
    return loadOnce('script', url, () => loadElement('script', url, script => {
        script.src = url;
        script.async = true;
    }));
}

export function loadStyle(url) {
    return loadOnce('style', url, () => loadElement('link', url, link => {
        link.rel = 'stylesheet';
        link.href = url;
    }));
}

// The host is held by reference, since sanitized content in the page may carry its id.
function getSpriteHost() {
    if (spriteHost?.isConnected) {
        return spriteHost;
    }

    const host = spriteHost = document.createElementNS(SvgNamespace, 'svg');
    host.id = SpriteHostId;
    host.setAttribute('aria-hidden', 'true');
    host.setAttribute('focusable', 'false');
    host.style.cssText = 'position:absolute;inline-size:0;block-size:0;overflow:hidden';

    document.body.appendChild(host);
    adoptedSymbolIds = new Set();

    return host;
}

function fetchSheet(url, timeoutMs) {
    return getOrStart(sheets, url, async () => {
        const markup = await fetchText(url, timeoutMs);
        const parsedDocument = new DOMParser().parseFromString(markup, 'image/svg+xml');

        if (parsedDocument.querySelector('parsererror')) {
            throw new Error(`Could not parse SVG sprite: ${url}`);
        }

        return [...parsedDocument.querySelectorAll('symbol')];
    });
}

// The sprite's markup, the request abandoned once the timeout passes and its timer cleared as soon as the markup arrives.
async function fetchText(url, timeoutMs) {
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(new DOMException(`Loading the SVG sprite ${url} timed out.`, 'TimeoutError')), timeoutMs);

    try {
        const response = await fetch(url, { signal: controller.signal });

        if (!response.ok) {
            throw new Error(`Could not load SVG sprite: ${url}`);
        }

        return await response.text();
    } finally {
        clearTimeout(timeout);
    }
}

/**
 * Adopts a sprite's symbols into the current document.
 *
 * The sheet is fetched and parsed once; its symbols are adopted into whichever sprite host
 * the document holds now.
 */
export function loadSprite(url, timeoutMs = SpriteTimeout) {
    return attempt(async () => {
        const symbols = await fetchSheet(url, timeoutMs);
        const host = getSpriteHost();

        for (const symbol of symbols) {
            if (!adoptedSymbolIds.has(symbol.id)) {
                host.appendChild(document.importNode(symbol, true));
                adoptedSymbolIds.add(symbol.id);
            }
        }
    });
}
