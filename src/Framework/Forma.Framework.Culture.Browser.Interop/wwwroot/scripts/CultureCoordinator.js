// The document's culture coordinator, on the page state synchronizer: the pair the page accepted last with its version, every
// runtime's registration, which receives each pair accepted, and the document's language and direction, which follow the
// accepted pair.

import { PageStateSynchronizer, PageStateRegistration } from '../../state-sync/scripts/PageStateSynchronizer.js';

const root = document.documentElement;

// A year, in seconds: how long the browser keeps the cookie naming the culture route last chosen.
const routeCookieMaxAge = 31536000;

// What the coordinator read as the document loaded: the switch's policy, or why it can't start.
let initialization = null;

// The attribute naming the runtimes whose culture states have registered with the document, for a check to wait on; a reader
// never sees it.
const RegisteredAttribute = 'data-forma-culture-registered';

// The pairs the page accepts, in the order of its sequence, the marker's pair number zero until a switch, and every runtime's
// registration.
const synchronizer = new PageStateSynchronizer({
    write: writePair,
    toArguments: pair => [pair.culture, pair.uiCulture],
    markRegistered: runtimes => writeAttribute(RegisteredAttribute, runtimes),
});

// What the server last served to the document's attributes.
let servedPair = readPair();

// The switch by address waiting for its navigation's landing, and the pairs earlier switches navigated to that haven't
// landed: one of their late landings is the page's culture, never the waiting switch's.
let pendingSwitch = null;
let earlierPairs = [];

// The history entry state of an address a following document replaces to follow its application's culture, which tells
// a navigation handler that the page and the user's work stay.
export const FollowMark = 'forma-culture';

// What a following document knows of its own landings: the addresses its replacements went to that haven't landed, in
// the order it made them, the address the last traversal arrived at, and whether it has landed at all.
let replacements = [];
let traversalAddress = null;
let hasLanded = false;

// How many readdresses a following document began, so a destination its registration names late moves the page only for
// the last, and the readdresses waiting for the destination their registration names.
let readdressOrder = 0;
const readdresses = new Set();

/**
 * Settles once every readdress waiting for the destination its registration names when this is called has moved the page
 * or left it where it is.
 */
export function readdressed() {
    return Promise.allSettled([...readdresses]);
}

/** Reads the page's culture marker and the switch's policy from the document's head, once, as the document loads. */
export function initialize(head = document.head) {
    if (initialization !== null) {
        return;
    }

    const marker = readMarker(head);

    if (marker === null) {
        initialization = {
            error: new Error('The page carries no valid culture marker. A coordinated prerendered page places FormaPageHead in its head, which publishes the cultures the server rendered it in.'),
        };
        console.error(initialization.error);

        return;
    }

    initialization = { policy: readPolicy(head) };
    synchronizer.start({ ...marker, direction: servedPair.direction });

    // A traversal is told by the document's own history, since the location's change reports one as any other; a landing
    // is the traversal's only where it lands at the address the traversal arrived at, which a refused one never leaves.
    if (initialization.policy.follows) {
        addEventListener('popstate', () => traversalAddress = withoutHash(location.href));
    }
}

/**
 * Registers the culture state named `identity` with the receiver every accepted pair is delivered to, recovering its live
 * registration where it has one, and completes once the state has adopted the accepted pair, from when the document's
 * `data-forma-culture-registered` names its runtime until it is released. On a page the document's load didn't initialize
 * the coordinator on, a standalone app's, `start` starts it. Where `resolvesDestinations`, the receiver names the address
 * each switch by address navigates to.
 */
export async function register(identity, receiver, runtime = 'server', start = null, resolvesDestinations = false) {
    const { error } = getInitialization(start);

    if (error) {
        throw error;
    }

    const registration = synchronizer.register(identity, () => new CultureCoordinatorRegistration(identity, runtime));
    registration.receiver = receiver;
    registration.resolvesDestinations = resolvesDestinations;
    await synchronizer.adopt(registration);

    return registration;
}

/** Releases the registrations of the circuit the client closed, leaving the document on the accepted pair. */
export function releaseCircuit() {
    synchronizer.releaseRuntime('server');
}

/** Follows the document's enhanced page updates: each navigation holds the document until it lands, its landing is accepted from its response's marker, and the accepted pair is set again after each update. */
export function track(blazor) {
    // A landing is read from its response's marker; a navigation that ends without landing leaves the accepted pair, and
    // leaves a switch waiting on it canceled.
    synchronizer.track(blazor, {
        land: () => {
            servedPair = readPair();
            land(readMarker(document.head));
        },
        end: cancelPendingSwitch,
    });
}

// A culture state's registration with the coordinator.
class CultureCoordinatorRegistration extends PageStateRegistration {
    #lastFollow = 0;
    resolvesDestinations = false;

    constructor(identity, runtime) {
        super(synchronizer, identity, runtime);
    }

    /**
     * Requests a switch to `culture` and `uiCulture`, written `direction`, completing with `accepted` once the switch was
     * accepted and this registration's state applied it, or with `canceled` where its navigation didn't land. Under the
     * address policy a pair no route carries is refused before anything changes. A request this registration made before
     * one already received, by its place `order` among them, is obsolete: it completes with `canceled`, changing nothing.
     */
    request(culture, uiCulture, direction, order) {
        if (!this.takeRequest(order)) {
            return Promise.resolve('canceled');
        }

        const policy = getInitialization().policy;
        const route = policy?.kind === 'address' ? findRouteByPair(policy, culture, uiCulture) : null;

        if (policy?.kind === 'address' && route === null) {
            return Promise.reject(new Error(`No configured culture route represents the culture ${culture} with the UI culture ${uiCulture}, so the switch can't be made by address.`));
        }

        const pendingWork = synchronizer.enqueue(async () => {
            if (!this.isLive) {
                throw new Error('The culture state requesting the switch is no longer registered with the page.');
            }

            if (route !== null) {
                const destination = this.resolvesDestinations
                    ? await this.resolveDestination(policy, route, location.href)
                    : buildDestination(policy, route, location.href);

                return { landing: navigate(policy, route, this, destination) };
            }

            persist(culture, uiCulture);
            await this.deliver(synchronizer.accept({ culture, uiCulture, direction }, [this]));

            return { landing: Promise.resolve('accepted') };
        });

        // A switch by address settles once its navigation is under way, so a newer one supersedes it rather than waiting for
        // its landing.
        return pendingWork.then(({ landing }) => landing);
    }

    /**
     * Accepts the interactive landing a culture route page reports at the route `token` names, or at a plain address where
     * it is null, completing once this registration's state applied the page's pair. A report this registration made
     * before one already received is obsolete and accepts nothing; interactive routing without culture routes records
     * nothing.
     */
    async reportLanding(token, order) {
        if (!this.takeLanding(order)) {
            return;
        }

        const policy = getInitialization().policy;
        const route = policy?.kind === 'address' ? findRouteByToken(policy, token) : null;

        if (route === null) {
            return;
        }

        if (policy.follows) {
            await this.#landFollowing(policy, toPair(route));

            return;
        }

        // No request carries an interactive landing to the server, so the browser names the route last chosen; a web view's
        // document has no server to name it to.
        if (!policy.isWebView) {
            writeRouteCookie(policy, route.token);
        }

        await acceptLanding(toPair(route), this);
    }

    // A following document's landing, which leaves its history entry unmarked: one its own replacement made requests
    // nothing; a traversal and its first landing take the application's culture, replacing their address where it is
    // another culture's; a navigation the page made to another culture's address is accepted, and its delivery requests
    // the switch from the application's coordinator. A landing at one replacement's address passes over every replacement
    // made before it, and a landing elsewhere over them all, since a later navigation supersedes them.
    async #landFollowing(policy, pair) {
        const replacementIndex = replacements.findIndex(destination => isSameAddress(destination, location.href));
        const isAdopting = (traversalAddress !== null && isSameAddress(traversalAddress, location.href)) || !hasLanded;
        replacements = replacementIndex >= 0 ? replacements.slice(replacementIndex + 1) : [];
        traversalAddress = null;
        hasLanded = true;
        unmarkHistoryEntry();

        if (replacementIndex >= 0 || isSamePair(synchronizer.accepted, pair)) {
            return;
        }

        if (isAdopting) {
            readdress(policy, synchronizer.accepted, this);

            return;
        }

        await acceptLanding(pair, this);
    }

    /**
     * Follows the pair `culture` and `uiCulture`, written `direction`, the application's coordinator accepted, on a page
     * whose document follows an application's coordinator: the document takes its language and direction, and under the
     * address policy the page's address moves into the pair's route. A follow this registration made before one already
     * received, by its place `order` among them, is obsolete and takes nothing.
     */
    follow(culture, uiCulture, direction, order) {
        if (order <= this.#lastFollow) {
            return;
        }

        this.#lastFollow = order;
        const policy = getInitialization().policy;
        const pair = { culture, uiCulture, direction };

        if (!isSamePair(synchronizer.accepted, pair)) {
            synchronizer.accept(pair, [this]);
        }

        if (policy?.kind === 'address') {
            readdress(policy, pair, this);
        }
    }

    /**
     * The address the page at `href` leads to in `route`, as this registration's receiver names it, or the page's own
     * address in the route where it names none or can't be reached.
     */
    async resolveDestination(policy, route, href) {
        const relativeAddress = getRelativeAddress(policy, href);

        if (relativeAddress !== null) {
            try {
                const resolved = await this.receiver.invokeMethodAsync('ResolveDestinationAsync', relativeAddress, route.token);

                if (typeof resolved === 'string') {
                    return `${new URL(href).origin}${policy.root}${resolved.replace(/^\/+/, '')}`;
                }
            } catch {
                // A receiver gone with its circuit leaves the page's own address, as a page without destinations takes.
            }
        }

        return buildDestination(policy, route, href);
    }
}

function getInitialization(start = null) {
    if (initialization === null) {
        if (start === null || document.head.querySelector('meta[name="forma-culture"]') !== null) {
            initialize();
        } else {
            startPage(start);
        }
    }

    return initialization;
}

// A page no server published a marker in publishes the marker and policy its runtime supplies, as a server publishes them,
// and takes the marker's pair; its coordinator then starts from them as any page's does. A web view's page carries culture
// addresses as a server's does, since its application gives each culture its base.
function startPage(start, head = document.head) {
    if (start.policy.content === 'address' && !('data-web-view' in start.policy)) {
        initialization = {
            error: new Error('A page without a server has no base for each culture its addresses carry, so a standalone app switches its culture state alone or through a cookie rather than through culture addresses.'),
        };
        console.error(initialization.error);

        return;
    }

    head.append(createMeta('forma-culture', start.marker), createMeta('forma-culture-policy', start.policy));
    writePair({ uiCulture: start.marker['data-ui-culture'] ?? null, direction: start.direction });
    servedPair = readPair();
    initialize(head);
}

function createMeta(name, attributes) {
    const meta = document.createElement('meta');
    meta.name = name;

    for (const [attribute, value] of Object.entries(attributes)) {
        meta.setAttribute(attribute, value);
    }

    return meta;
}

// A server-rendered landing takes its pair from its own response's marker; a response without a valid marker leaves the
// accepted pair.
function land(marker) {
    if (marker !== null && synchronizer.accepted !== null) {
        acceptLanding({ ...marker, direction: servedPair.direction }).then(() => {}, () => {});
    } else {
        cancelPendingSwitch();
    }
}

// A landing is accepted as the next switch, without waiting for any registration, unless it is the accepted pair
// already. The registration that reported it, and the requester of a switch waiting on it, await their own delivery; a
// switch waiting on a landing at another pair was replaced by it, and is canceled, unless an earlier switch navigated
// there, whose late landing leaves the waiting switch waiting.
async function acceptLanding(pair, reporter = null) {
    const earlierIndex = earlierPairs.findIndex(earlier => isSamePair(pair, earlier));

    if (earlierIndex >= 0) {
        earlierPairs.splice(earlierIndex, 1);
    }

    const isEarlier = earlierIndex >= 0 && pendingSwitch !== null && !isSamePair(pair, pendingSwitch.route);
    const waitingSwitch = isEarlier ? null : takePendingSwitch();

    // A navigation the waiting switch made lands after every earlier one, so none of theirs can land after it.
    if (waitingSwitch !== null && isSamePair(pair, waitingSwitch.route)) {
        earlierPairs = [];
    }

    const awaitedRegistrations = [reporter, waitingSwitch?.requester].filter(registration => registration != null);
    const isNew = pair.culture !== synchronizer.accepted.culture || pair.uiCulture !== synchronizer.accepted.uiCulture;
    const currentPair = isNew ? synchronizer.accept(pair, awaitedRegistrations) : synchronizer.accepted;
    const deliveries = isNew ? new Map([...new Set(awaitedRegistrations)].map(registration => [registration, registration.deliver(currentPair)])) : new Map();

    if (waitingSwitch !== null) {
        if (isSamePair(pair, waitingSwitch.route)) {
            deliveries.get(waitingSwitch.requester)?.then(() => waitingSwitch.resolve('accepted'), waitingSwitch.reject) ?? waitingSwitch.resolve('accepted');
        } else {
            waitingSwitch.resolve('canceled');
        }
    }

    if (reporter !== null) {
        await deliveries.get(reporter);
    }
}

// A switch by address navigates to `destination`, the page the current one leads to in its route: a full load leaves the
// document, and an in-place navigation completes once its landing is accepted, or as timed out where none arrives within
// the policy's timeout, as one a navigation handler refused doesn't; a newer switch supersedes it, which completes it as
// canceled.
function navigate(policy, route, requester, destination) {
    if (isSamePair(synchronizer.accepted, route) && isSameAddress(destination, location.href)) {
        return Promise.resolve('accepted');
    }

    if (!policy.switchesInPlace) {
        location.assign(destination);

        return new Promise(() => {});
    }

    return new Promise((resolve, reject) => {
        const superseded = takePendingSwitch();

        if (superseded !== null) {
            earlierPairs.push(superseded.route);
            superseded.resolve('canceled');
        }

        const attempt = { route, requester, resolve, reject, timeout: 0 };
        attempt.timeout = setTimeout(() => timeOut(attempt), policy.switchTimeout);
        pendingSwitch = attempt;
        (synchronizer.blazor ?? window.Blazor).navigateTo(destination);
    });
}

// A switch whose navigation didn't land in time completes as timed out; its landing, should it arrive, is still the page's.
function timeOut(attempt) {
    if (pendingSwitch !== attempt) {
        return;
    }

    takePendingSwitch();
    earlierPairs.push(attempt.route);
    attempt.resolve('timed-out');
}

// The switch waiting for its landing, no longer waiting.
function takePendingSwitch() {
    const waitingSwitch = pendingSwitch;
    pendingSwitch = null;

    if (waitingSwitch !== null) {
        clearTimeout(waitingSwitch.timeout);
    }

    return waitingSwitch;
}

// A following document moves its page to the one it leads to in the route carrying `pair`, its query and fragment kept, in
// place of the current history entry and under the mark a navigation handler reads. A destination `registration` names
// arrives later, and moves the page only where no later readdress began and the page is where it was.
function readdress(policy, pair, registration) {
    const route = findRouteByPair(policy, pair.culture, pair.uiCulture);

    if (route === null) {
        return;
    }

    if (!registration.resolvesDestinations) {
        replaceAddress(buildDestination(policy, route, location.href));

        return;
    }

    const order = ++readdressOrder;
    const href = location.href;

    const readdress = registration.resolveDestination(policy, route, href).then(destination => {
        if (order === readdressOrder && isSameAddress(withoutHash(href), location.href)) {
            replaceAddress(destination);
        }
    });

    readdresses.add(readdress);
    readdress.finally(() => readdresses.delete(readdress));
}

function replaceAddress(destination) {
    if (isSameAddress(destination, location.href)) {
        return;
    }

    replacements.push(destination);
    (synchronizer.blazor ?? window.Blazor).navigateTo(`${destination}${location.hash}`, { replaceHistoryEntry: true, historyEntryState: FollowMark });
}

// The entry a replacement landed at keeps its page, so a traversal back to it is an ordinary one, which a navigation
// handler may hold for the user's work; Blazor's own index on the entry stays.
function unmarkHistoryEntry() {
    if (history.state?.userState === FollowMark) {
        history.replaceState({ ...history.state, userState: null }, '');
    }
}

function withoutHash(href) {
    const address = new URL(href);
    address.hash = '';

    return address.href;
}

function cancelPendingSwitch() {
    takePendingSwitch()?.resolve('canceled');
}

// Under the cookie policy, the cookie is written in request localization's serialization and read back before the
// switch is accepted, so it names the last pair accepted.
function persist(culture, uiCulture) {
    const policy = initialization.policy;

    if (policy.kind !== 'cookie') {
        return;
    }

    const value = `c=${culture}|uic=${uiCulture}`;
    document.cookie = serializeCookie(policy, value);

    if (readCookie(policy.name) !== value) {
        throw new Error(`The culture cookie ${policy.name} couldn't be read back, so the switch wasn't accepted.`);
    }
}

function serializeCookie(policy, value) {
    const attributes = [`${encodeURIComponent(policy.name)}=${encodeURIComponent(value)}`, `path=${policy.path}`];

    if (policy.domain !== null) {
        attributes.push(`domain=${policy.domain}`);
    }

    if (policy.maxAge !== null) {
        attributes.push(`max-age=${policy.maxAge}`);
    }

    attributes.push(`samesite=${policy.sameSite}`);

    if (policy.isSecure) {
        attributes.push('secure');
    }

    return attributes.join('; ');
}

// The cookie the server reads for a request whose address names no culture, its name carrying the application's path
// base already escaped.
function writeRouteCookie(policy, token) {
    const attributes = [`${policy.cookieName}=${encodeURIComponent(token)}`, `path=${policy.cookiePath}`, `max-age=${routeCookieMaxAge}`, 'samesite=lax'];

    if (location.protocol === 'https:') {
        attributes.push('secure');
    }

    document.cookie = attributes.join('; ');
}

function readCookie(name) {
    const prefix = `${encodeURIComponent(name)}=`;
    const entry = document.cookie.split('; ').find(cookie => cookie.startsWith(prefix));

    return entry === undefined ? null : decodeURIComponent(entry.slice(prefix.length));
}

// The address `href` holds relative to the application's root, its query kept and its fragment dropped, or null outside it.
function getRelativeAddress(policy, href) {
    const url = new URL(href);
    const rootPath = policy.root.toLowerCase();
    const path = url.pathname.toLowerCase();

    if (path.startsWith(rootPath)) {
        return `${url.pathname.slice(rootPath.length)}${url.search}`;
    }

    return path === rootPath.slice(0, -1) ? url.search : null;
}

/**
 * The address `href` carries in `route`'s culture, as the server builds it: the address relative to the application's
 * root, its culture segment replaced by the route's token, or left without one for the default route where the default
 * carries none, a declared page's path in the route's culture, its query kept and its fragment dropped, or the page's
 * fallback, query and all, where the culture lacks it. An address outside the root is the root's.
 */
export function buildDestination(policy, route, href) {
    const url = new URL(href);
    const rootPath = policy.root;
    const rootAddress = rootPath.slice(0, -1);
    let relativePath = '';

    if (url.pathname.toLowerCase().startsWith(rootPath.toLowerCase())) {
        relativePath = url.pathname.slice(rootPath.length);
    } else if (url.pathname.toLowerCase() !== rootAddress.toLowerCase()) {
        url.search = '';
    }

    // The culture segment the path opens with is replaced; a path without one is kept as written.
    let path = `/${relativePath}`;
    const segments = path.split('/').filter(segment => segment !== '');

    if (segments.length > 0 && findRouteByToken(policy, decodeSegment(segments[0]), false) !== null) {
        path = segments.length === 1 ? '/' : `/${segments.slice(1).join('/')}`;
    }

    const localized = localizePath(policy, route, path);
    path = localized.path;

    if (localized.isFallback) {
        url.search = '';
    }

    const token = escapeData(route.token);
    const isUnprefixed = route.token === policy.defaultToken && !policy.prefixesDefault;
    const prefixedPath = isUnprefixed ? path : path === '/' ? `/${token}` : `/${token}${path}`;

    return `${url.origin}${rootPath}${prefixedPath.replace(/^\/+/, '')}${url.search}`;
}

// The path, escaped and without its culture segment, in `route`'s culture: the path of the declared page it opens with
// there, the rest of the path kept, or the page's fallback where the culture lacks it; the path itself where no page holds
// it. A page's path is compared segment by segment, unescaped and in any case, the longest where two match.
function localizePath(policy, route, path) {
    const segments = path.split('/').filter(segment => segment !== '');
    const found = findPage(policy, segments.map(decodeSegment));

    if (found === null) {
        return { path, isFallback: false };
    }

    const target = found.page.paths[route.token];

    if (target === undefined) {
        return { path: `/${toSegments(found.page.fallback ?? '').map(escapeData).join('/')}`, isFallback: true };
    }

    return { path: `/${[...toSegments(target).map(escapeData), ...segments.slice(found.length)].join('/')}`, isFallback: false };
}

// The declared page whose path the unescaped `segments` open with, the longest, and how many segments that path takes.
function findPage(policy, segments) {
    let found = null;

    for (const page of policy.pages ?? []) {
        for (const path of Object.values(page.paths)) {
            const pathSegments = toSegments(path);

            if (pathSegments.length <= segments.length && (found === null || pathSegments.length > found.length)
                && pathSegments.every((segment, index) => segment.toUpperCase() === segments[index].toUpperCase())) {
                found = { page, length: pathSegments.length };
            }
        }
    }

    return found;
}

function toSegments(path) {
    return path.split('/').filter(segment => segment !== '');
}

// Escapes as .NET's Uri.EscapeDataString does, every character but the unreserved ones.
function escapeData(value) {
    return encodeURIComponent(value).replace(/[!'()*]/g, character => `%${character.charCodeAt(0).toString(16).toUpperCase()}`);
}

/** The route a token or alias names, in any case, or the default route for a plain address, where `token` is null. */
export function findRouteByToken(policy, token, defaultsToPlain = true) {
    if (token === null || token === undefined) {
        return defaultsToPlain ? policy.routes.find(route => route.token === policy.defaultToken) ?? null : null;
    }

    const name = token.toLowerCase();

    return policy.routes.find(route => route.token.toLowerCase() === name || route.aliases.some(alias => alias.toLowerCase() === name)) ?? null;
}

// A segment whose escapes don't decode is compared as written, which names no token.
function decodeSegment(segment) {
    try {
        return decodeURIComponent(segment);
    } catch {
        return segment;
    }
}

function findRouteByPair(policy, culture, uiCulture) {
    return policy.routes.find(route => isSamePair({ culture, uiCulture }, route)) ?? null;
}

function toPair(route) {
    return { culture: route.culture, uiCulture: route.uiCulture, direction: route.direction };
}

function isSamePair(pair, other) {
    return pair.culture.toLowerCase() === other.culture.toLowerCase() && pair.uiCulture.toLowerCase() === other.uiCulture.toLowerCase();
}

function isSameAddress(destination, href) {
    return destination === withoutHash(href);
}

function readMarker(head) {
    const marker = head?.querySelector('meta[name="forma-culture"]') ?? null;

    if (marker === null) {
        return null;
    }

    // Each name is read on its own, and a missing attribute reads as null, which names no culture.
    const culture = marker.getAttribute('data-culture');
    const uiCulture = marker.getAttribute('data-ui-culture');

    return isCultureName(culture) && isCultureName(uiCulture) ? { culture, uiCulture } : null;
}

// The milliseconds a switch in place waits for its landing, 30 seconds where the page published none a timer can hold.
function readSwitchTimeout(published) {
    const timeout = Number(published);

    return published !== null && Number.isInteger(timeout) && timeout > 0 && timeout <= 2147483647 ? timeout : 30000;
}

/** The switch's policy the page published in `head`, the state alone where it published none. */
export function readPolicy(head) {
    const policy = head?.querySelector('meta[name="forma-culture-policy"]');
    const kind = policy?.getAttribute('content') ?? 'state';
    const follows = policy?.hasAttribute('data-follows') ?? false;
    const isWebView = policy?.hasAttribute('data-web-view') ?? false;

    if (kind === 'address') {
        return {
            kind,
            follows,
            isWebView,
            routes: JSON.parse(policy.getAttribute('data-routes') ?? '[]'),
            defaultToken: policy.getAttribute('data-default'),
            prefixesDefault: policy.getAttribute('data-prefix') === 'always',
            switchesInPlace: policy.getAttribute('data-switch') === 'in-place',
            switchTimeout: readSwitchTimeout(policy.getAttribute('data-switch-timeout')),
            root: policy.getAttribute('data-root') ?? '/',
            cookieName: policy.getAttribute('data-cookie-name'),
            cookiePath: policy.getAttribute('data-cookie-path') ?? '/',
            pages: JSON.parse(policy.getAttribute('data-pages') ?? '[]'),
        };
    }

    if (kind !== 'cookie') {
        return { kind, follows, isWebView };
    }

    const maxAge = policy.getAttribute('data-max-age');

    return {
        kind,
        follows,
        isWebView,
        name: policy.getAttribute('data-name'),
        path: policy.getAttribute('data-path') ?? '/',
        domain: policy.getAttribute('data-domain'),
        maxAge: maxAge === null ? null : Number(maxAge),
        isSecure: policy.hasAttribute('data-secure'),
        sameSite: policy.getAttribute('data-same-site') ?? 'lax',
    };
}

// The marker names the invariant culture by the empty name; any other name has to read as a language tag, a check of its
// syntax alone, never of whether the browser supports the culture.
function isCultureName(name) {
    if (name === null) {
        return false;
    }

    if (name === '') {
        return true;
    }

    try {
        return Intl.getCanonicalLocales(name).length === 1;
    } catch {
        return false;
    }
}

function readPair() {
    return { uiCulture: root.getAttribute('lang'), direction: root.getAttribute('dir') };
}

function writePair(pair) {
    writeAttribute('lang', pair.uiCulture);
    writeAttribute('dir', pair.direction);
}

function writeAttribute(name, value) {
    if (value === null) {
        root.removeAttribute(name);
    } else if (root.getAttribute(name) !== value) {
        root.setAttribute(name, value);
    }
}
