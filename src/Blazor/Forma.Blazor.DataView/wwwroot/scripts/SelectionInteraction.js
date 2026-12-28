/**
 * SelectionInteraction — click and keyboard selection across a list of keyed items
 *
 * The modifier keys are read from the DOM event: Ctrl or Meta toggles, Shift extends a range.
 * Each item is identified by the key attribute the component renders on its marker. The keys
 * are routes on the input router, declared on the list, so a key inside a nested scope, a
 * select open in a cell, is that scope's, and a key in a field inside an item is the field's.
 *
 * The arrows move by where the items stand: down and up to the item below or above in the same
 * column, right and left to the neighbor in the same row, so one behavior serves rows down a
 * table, names flowing on into further columns, and cards packed across the width. Items laid
 * out nowhere yet, or all in one place, stand in one column in their document order.
 *
 * Home and End reach a row's ends where the item has neighbors across, and the list's ends where it
 * stands alone or the primary modifier is held. Where the owner holds more items than the page draws,
 * a move to the list's ends is asked of the owner, which scrolls the item into range and names its
 * position once it is drawn; the focus lands on it then, unless the reader moved on meanwhile. Each
 * move keeps its rules on the way: plain selects the item reached, the primary modifier moves the
 * focus alone, and Shift extends the range from the anchor, by position where the owner seeks, so an
 * anchor scrolled out of the page still counts. Where the list moves without selecting, its markers
 * being boxes the reader checks with Space, every move takes the focus alone.
 *
 * Wherever the keys move, the markers stand as one tab stop: the marker last focused, or the first
 * drawn until one is, so Tab enters the list once and leaves it at once. A render that draws the
 * focused item's element afresh drops the focus to nothing; with neither a press nor Tab to explain it, the focus goes back to the item's
 * marker, so Tab still leaves the list, and the page, from its last item. A press or a Tab that a host
 * handles while keeping the focus where it was explains nothing once it has ended.
 *
 * Where the list gathers its items' controls, Tab reaches the controls of the active items alone: the
 * item holding a collection's tab stop, one per collection the list holds, a tree beside a grid, and
 * the item holding the focus, every other item's controls standing out of the Tab sequence until it is
 * active, so Tab enters a collection once and leaves it after one item's controls. A press on another
 * item's control makes that item active. Shift+F10 and the Menu key on an item, its marker or itself,
 * press the control the item names as the opener of its actions, and the focus comes back to where the
 * key was pressed once the actions hand it back to their opener.
 *
 * Enter on an item's marker activates the item, a route like the moves, so the form a host wraps
 * the list in never takes it as a submission. The presses are routes too: where the list selects,
 * a press selects, a shift-press stops the browser extending its own text selection across the
 * items, and a double press activates; where it does not, a press activates, or checks the item's
 * box where the list checks on a press, as a selection mode does, the owner activating instead an
 * item that cannot be selected, so a reader can still open it. A press on a native control
 * inside an item is the control's, as is one on a part of the item a caller names as its own
 * controls, a box's cell or a card's actions.
 *
 * Where the list checks on a hold, a finger or a pen resting on an item for the platform's hold, without travelling
 * farther than a tap may, checks the item, which starts a selection on a phone; the press it rests in still scrolls,
 * and the click its release raises is the hold's, never an activation. Where the list swipes to its items' actions, a
 * finger or a pen travelling across an item toward its inline start marks the item as showing its actions, and one
 * travelling back, a tap on it, a press elsewhere, Escape or a menu its actions opened closing takes the mark away; a press that
 * travels up or down first is the page's scroll.
 *
 * An item that draws no marker of its own can be its own marker, so a list with no selection still
 * stands as one tab stop the keys move through. Where the marker holding the focus stops being one
 * while its item stays, as an item does when the box drawn inside it takes over, the focus moves to
 * the marker the item draws now.
 */

import { FocusHeirs } from '../../forma/browser/scripts/focus/FocusHeirs.js';
import { Controls } from '../../forma/core/scripts/Controls.js';
import { tell } from '../../forma/core/scripts/Owner.js';
import { Transfer } from '../../forma/core/scripts/Transfer.js';
import { register } from '../../forma/input/scripts/InputRouter.js';

/** Where each key sends the focused item: a step in a direction, or to either end of its row or the list. */
const Moves = [
    { action: 'selection.next', key: 'ArrowDown', target: (layout, index) => layout.below(index) },
    { action: 'selection.previous', key: 'ArrowUp', target: (layout, index) => layout.above(index) },
    { action: 'selection.right', key: 'ArrowRight', target: (layout, index) => layout.beside(index, 1) },
    { action: 'selection.left', key: 'ArrowLeft', target: (layout, index) => layout.beside(index, -1) },
    { action: 'selection.first', key: 'Home', edge: -1, target: (layout, index, whole) => layout.end(index, -1, whole) },
    { action: 'selection.last', key: 'End', edge: 1, target: (layout, index, whole) => layout.end(index, 1, whole) },
];

/** How long a move asked of the owner waits for its item to be drawn before it gives up the focus it would have taken. */
const SeekPatience = 3000;

/** How long, in milliseconds, a finger rests on an item before it checks the item: the platforms' long press. */
const HoldDelay = 500;

/** How far, in pixels, a resting finger may travel before its press is a scroll rather than a hold. */
const HoldTravel = 10;

/** How far, in pixels, a finger travels across an item before its press is a swipe. */
const SwipeTravel = 24;

/**
 * @param {HTMLElement} target
 * @param {{
 *   owner: import('../../forma/core/scripts/Owner.js').Owner,
 *   keyAttribute?: string,
 *   itemSelector?: string,
 *   itemKeyAttribute?: string | null,
 *   controlSelector?: string | null,
 *   selects?: boolean,
 *   moves?: boolean,
 *   checksOnPress?: boolean,
 *   positionAttribute?: string | null,
 *   seeks?: boolean,
 *   itemRootSelector?: string | null,
 *   actionsSelector?: string | null,
 *   gathersControls?: boolean
 * }} options
 */
export function attach(target, options) {
    return new SelectionInteraction(target, options);
}

/** Where the items stand, read once per key press: each item's box, and the neighbors each direction reaches. */
class Layout {
    #boxes;
    #isStacked;
    #rightToLeft;

    constructor(items, rightToLeft) {
        this.#boxes = items.map(item => item.getBoundingClientRect());
        this.#rightToLeft = rightToLeft;

        // Boxes that are all one box carry no layout, so the items stand in one column in their order.
        const firstBox = this.#boxes[0];
        this.#isStacked = this.#boxes.every(box => box.top === firstBox.top && box.left === firstBox.left);
    }

    get count() {
        return this.#boxes.length;
    }

    below(index) {
        return index < 0 ? 0 : this.#isStacked ? Math.min(this.count - 1, index + 1) : this.#findNearest(index, box => this.#sameColumn(index, box) && box.top > this.#boxes[index].top, box => box.top);
    }

    above(index) {
        return index < 0 ? this.count - 1 : this.#isStacked ? Math.max(0, index - 1) : this.#findNearest(index, box => this.#sameColumn(index, box) && box.top < this.#boxes[index].top, box => -box.top);
    }

    beside(index, direction) {
        if (index < 0 || this.#isStacked) {
            return index < 0 ? 0 : index;
        }

        const left = this.#boxes[index].left;

        return this.#findNearest(index, box => this.#sameRow(index, box) && Math.sign(box.left - left) === direction, box => direction * box.left);
    }

    /** Whether the item has no neighbors across, so its row's ends are the list's. */
    standsAlone(index) {
        return this.#rowmates(index).length === 0;
    }

    // A row's own end where the item has neighbors in its row, else the list's; the list's whenever the whole list is asked for.
    end(index, direction, isWholeList = false) {
        const rowmates = isWholeList ? [] : this.#rowmates(index);

        if (rowmates.length === 0) {
            return direction < 0 ? 0 : this.count - 1;
        }

        const row = [index, ...rowmates];
        const toStart = direction < 0 ? !this.#rightToLeft : this.#rightToLeft;

        return row.reduce((best, candidate) => (toStart ? this.#boxes[candidate].left < this.#boxes[best].left : this.#boxes[candidate].left > this.#boxes[best].left) ? candidate : best, index);
    }

    #rowmates(index) {
        return index < 0 || this.#isStacked ? [] : this.#boxes.map((_, candidate) => candidate).filter(candidate => candidate !== index && this.#sameRow(index, this.#boxes[candidate]));
    }

    #sameColumn(index, box) {
        return Math.abs(box.left - this.#boxes[index].left) < Math.max(1, this.#boxes[index].width / 2);
    }

    #sameRow(index, box) {
        return Math.abs(box.top - this.#boxes[index].top) < Math.max(1, this.#boxes[index].height / 2);
    }

    // The item nearest along the measure among those the direction admits, or the item itself where none does.
    #findNearest(index, admits, measure) {
        let bestIndex = index;
        let bestMeasure = Infinity;

        this.#boxes.forEach((box, candidate) => {
            if (candidate === index || !admits(box)) {
                return;
            }

            const value = measure(box);

            if (value < bestMeasure) {
                bestMeasure = value;
                bestIndex = candidate;
            }
        });

        return bestIndex;
    }
}

class SelectionInteraction {
    #target;
    #owner;
    #keyAttribute;
    #markerSelector;
    #itemSelector;
    #itemKeyAttribute;
    #controlSelector;
    #positionAttribute;
    #selects;
    #checksOnPress;
    #seeks;
    #registration;
    #tabStop = null;
    #anchor = null;
    #anchorPosition = null;
    #activeSeek = null;
    #lastRequest = 0;
    #stopWaiting = null;
    #listenerAbort = new AbortController();
    #heldMarker = null;
    /** The frame a focus that fell to nothing is taken back in, until it runs. */
    #restoreFrame = null;
    /** The element inside the list holding the focus, while the list holds it. */
    #focusedElement = null;
    #readerMoved = false;
    #moveStart = null;
    #itemRootSelector;
    #actionsSelector;
    #gathersControls;
    #gathered = new Map();
    #indexed = new Map();
    #actionsReturn = null;
    #suppressesContextMenu = false;
    #emptyStateSelector;
    #heirRegistration;
    #checksOnHold;
    /** The press resting on an item until it is a hold: its pointer, where it began, the item and the timer. */
    #pendingHold = null;
    #suppressesGestureClick = false;
    #swipedAttribute;
    /** The press travelling across an item until it is a swipe: its pointer, where it began, the item and whether the item showed its actions. */
    #pendingSwipe = null;
    #swipedItem = null;
    /** The registration an item showing its actions holds on the input router, which takes Escape and a press away for it. */
    #swipedRegistration = null;
    /** What sees a menu the item's actions opened close, which takes the mark away with it. */
    #swipedClosing = null;

    constructor(target, { owner, keyAttribute = 'data-row-key', itemSelector = 'tr', itemKeyAttribute = null, controlSelector = null, selects = true, moves = selects, checksOnPress = false, positionAttribute = null, seeks = false, itemRootSelector = null, actionsSelector = null, gathersControls = false, emptyStateSelector = null, checksOnHold = false, swipedAttribute = null }) {
        this.#target = target;
        this.#owner = owner;
        this.#keyAttribute = keyAttribute;
        this.#markerSelector = `[${keyAttribute}]`;
        this.#itemSelector = itemSelector;
        this.#itemKeyAttribute = itemKeyAttribute;
        this.#controlSelector = controlSelector;
        this.#positionAttribute = positionAttribute;
        this.#selects = selects;
        this.#checksOnPress = checksOnPress && !selects;
        this.#seeks = seeks && positionAttribute !== null;
        this.#itemRootSelector = itemRootSelector;
        this.#actionsSelector = itemRootSelector === null ? null : actionsSelector;
        this.#gathersControls = gathersControls && itemRootSelector !== null;
        this.#emptyStateSelector = emptyStateSelector;
        this.#checksOnHold = checksOnHold;
        this.#swipedAttribute = swipedAttribute;

        // Each key moves plain, with Shift extending the range, or with the primary modifier moving alone; one that
        // would move nothing matches nothing, so a press at the end of the list keeps its default.
        const routes = moves
            ? Moves.map(move => ({
                action: move.action,
                bindings: [
                    { type: 'keydown', key: move.key, when: event => this.#planMove(event, move) !== null },
                    { type: 'keydown', key: move.key, modifiers: { primary: true }, when: event => this.#planMove(event, move) !== null },
                ],
                handle: event => this.#move(event, move),
            }))
            : [];

        // The shift-press is taken at press time and loses its default there, before the browser extends its own text
        // selection across the items; the click that selects keeps its default.
        const selection = selects
            ? [{
                action: 'selection.select',
                bindings: [
                    { type: 'click', button: 0, when: event => this.#pressedMarker(event) !== null },
                    { type: 'pointerdown', button: 0, modifiers: { shift: true }, when: event => this.#pressedMarker(event) !== null },
                ],
                handle: event => {
                    if (event.type === 'click') {
                        this.#select(event);
                    } else {
                        event.preventDefault();
                    }
                },
            }]
            : [];

        const activation = {
            action: 'selection.activate',
            bindings: [
                { type: 'keydown', key: 'Enter', when: event => this.#focusedMarker(event) !== null },
                { type: selects ? 'dblclick' : 'click', button: 0, when: event => this.#pressedItem(event) !== null },
            ],
            handle: event => event.type === 'click' && this.#checksOnPress ? this.#check(event) : this.#activate(event),
        };

        // The menu keys on an item press the opener of its actions; a key pressed in a control inside the item is the control's own.
        const actions = this.#actionsSelector
            ? [{
                action: 'selection.actions',
                bindings: [
                    { type: 'keydown', key: 'F10', modifiers: { shift: true }, when: event => this.#actionsOpener(event) !== null },
                    { type: 'keydown', key: 'ContextMenu', when: event => this.#actionsOpener(event) !== null },
                ],
                handle: event => this.#openActions(event),
            }]
            : [];

        // A finger or a pen pressing an item starts its hold where the list checks on one, and its swipe where the list swipes to
        // its items' actions, the press keeping its default, so it still scrolls the page.
        const holding = [{
            action: 'selection.touch',
            bindings: [{ type: 'pointerdown', button: 0, when: event => (this.#checksOnHold || this.#swipedAttribute !== null) && (event.pointerType === 'touch' || event.pointerType === 'pen') && this.#pressedItem(event) !== null }],
            handle: event => {
                if (this.#checksOnHold) {
                    this.#beginHold(event);
                }

                if (this.#swipedAttribute !== null) {
                    this.#beginSwipe(event);
                }
            },
        }];


        this.#registration = register(target, { routes: [...routes, ...selection, activation, ...actions, ...holding] });

        // A render may draw the focused item's element afresh, which drops the focus to nothing; with neither a press nor Tab to
        // explain the loss, the focus goes back to the item's marker once the render has drawn it again. Both are observed rather
        // than routed, so whichever scope owns them still does, a surface keeping Tab inside itself above all. Each ends where
        // its focus has finished moving: a Tab at its release, a press at its click, where a touch tap's late compatibility press
        // has moved the focus, or at its release where it raises no click, and a press also at its cancellation.
        const signal = this.#listenerAbort.signal;
        const ownerDocument = target.ownerDocument;
        // A control inside an item holds its item too, so a command taking the item away hands the focus on from where it stood.
        target.addEventListener('focusin', event => {
            this.#focusedElement = event.target;
            this.#hold(this.#focusedMarker(event) ?? this.#markerAround(event.target));
        }, { signal });

        // Wherever the keys move, a marker taking the focus becomes the tab stop, and every marker a render draws joins the rest.
        if (moves) {
            target.addEventListener('focusin', event => {
                const marker = this.#focusedMarker(event);

                if (marker) {
                    this.#tabStop = marker;
                    this.#settleTabStop();
                }
            }, { signal });

            const drawing = new MutationObserver(() => {
                this.#followFocus();
                this.#settleTabStop();
            });
            drawing.observe(target, { childList: true, subtree: true });
            signal.addEventListener('abort', () => drawing.disconnect());
            this.#settleTabStop();
        }

        ownerDocument.addEventListener('pointerdown', () => this.#beginMove(), { capture: true, signal });
        ownerDocument.addEventListener('pointerup', event => {
            if (event.button !== 0) {
                this.#endMove();
            }
        }, { capture: true, signal });
        ownerDocument.addEventListener('pointercancel', () => this.#endMove(), { capture: true, signal });
        ownerDocument.addEventListener('click', event => {
            if (event.detail > 0) {
                this.#endMove();
            }
        }, { capture: true, signal });
        ownerDocument.addEventListener('keydown', event => {
            if (event.key === 'Tab') {
                this.#beginMove();
            }
        }, { capture: true, signal });
        ownerDocument.addEventListener('keyup', event => {
            if (event.key === 'Tab') {
                this.#endMove();
            }
        }, { capture: true, signal });
        target.addEventListener('focusout', event => {
            if (event.relatedTarget !== null) {
                if (!target.contains(event.relatedTarget)) {
                    this.#focusedElement = null;
                }

                return;
            }

            this.#focusedElement = null;
            this.#restoreLater();
        }, { signal });

        // WebKit drops the focus of an element taken away without a focusout, so a render removing the element holding it is seen here.
        const removal = new MutationObserver(() => {
            if (this.#focusedElement !== null && !this.#focusedElement.isConnected) {
                this.#focusedElement = null;
                this.#restoreLater();
            }
        });
        removal.observe(target, { childList: true, subtree: true });
        signal.addEventListener('abort', () => removal.disconnect());

        // A hold or a swipe ends as its finger travels, lifts or is taken by the browser, and the click its release raises and the
        // platform's own menu are the gesture's; a click from the keyboard or a script follows no release, so it stays its own.
        ownerDocument.addEventListener('pointermove', event => {
            this.#followHold(event);
            this.#followSwipe(event);
        }, { capture: true, passive: true, signal });
        ownerDocument.addEventListener('pointerup', event => {
            this.#endTap(event);
            this.#endGestures();
        }, { capture: true, signal });
        ownerDocument.addEventListener('pointercancel', () => this.#endGestures(), { capture: true, signal });
        ownerDocument.addEventListener('scroll', () => this.#cancelHold(), { capture: true, passive: true, signal });
        ownerDocument.addEventListener('click', event => {
            if (this.#suppressesGestureClick && event.detail > 0) {
                this.#suppressesGestureClick = false;
                event.preventDefault();
                event.stopImmediatePropagation();
            }
        }, { capture: true, signal });
        ownerDocument.addEventListener('pointerdown', event => {
            if (event.isPrimary) {
                this.#suppressesGestureClick = false;
            }
        }, { capture: true, signal });
        target.addEventListener('contextmenu', event => {
            if (this.#pendingHold !== null || this.#suppressesGestureClick) {
                event.preventDefault();
            }
        }, { signal });
        signal.addEventListener('abort', () => {
            this.#endGestures();
            this.#hideActions();
        });

        // A dialog or a popover a control inside an item opened hands the focus back to that control as it closes, which a command
        // confirmed there may have taken away with its item while the focus was outside the list.
        this.#heirRegistration = FocusHeirs.register(element => this.#handOn(element));

        if (this.#actionsSelector) {
            target.addEventListener('focusin', event => this.#returnFromActions(event), { signal });

            // The browser raises its own menu for the keys as well, which the actions opened in its place stand for; a press
            // or another key is the reader's next move, whose own menu is the browser's again.
            ownerDocument.addEventListener('contextmenu', event => {
                if (this.#suppressesContextMenu) {
                    this.#suppressesContextMenu = false;
                    event.preventDefault();
                    event.stopPropagation();
                }
            }, { capture: true, signal });
            ownerDocument.addEventListener('pointerdown', () => this.#suppressesContextMenu = false, { capture: true, signal });
            ownerDocument.addEventListener('keydown', event => {
                if (event.key !== 'F10' && event.key !== 'ContextMenu') {
                    this.#suppressesContextMenu = false;
                }
            }, { capture: true, signal });
        }

        // Every render may draw items, move the tab stop or enable a control, so the controls Tab reaches are settled again after each,
        // and as the focus moves; the tab indexes the gathering itself wrote settle nothing new.
        if (this.#gathersControls) {
            target.addEventListener('focusin', event => this.#focusItemOf(event), { signal });

            const gatherObserver = new MutationObserver(records => {
                if (!records.every(record => record.type === 'attributes' && this.#gathered.has(record.target))) {
                    this.#gatherControls();
                }
            });
            gatherObserver.observe(target, { childList: true, subtree: true, attributes: true, attributeFilter: ['tabindex', 'disabled'] });
            signal.addEventListener('abort', () => gatherObserver.disconnect());
            this.#gatherControls();
        }
    }

    dispose() {
        this.#cancelSeek();
        cancelAnimationFrame(this.#restoreFrame);
        this.#listenerAbort.abort();
        this.#heirRegistration.dispose();
        this.#registration.dispose();
        this.#releaseControls();
        this.#releaseMarkers([]);
    }

    /**
     * Lands the focus on the item a move asked of the owner reached, once the item at the position is drawn;
     * a request the reader has since moved on from, or one a newer request replaced, is let go.
     * @param {number} request The request the owner answers.
     * @param {number} position The position of the item reached.
     */
    focusItem(request, position) {
        if (this.#activeSeek?.request !== request) {
            return;
        }

        const { mode } = this.#activeSeek;
        this.#activeSeek = null;
        this.#whenDrawn(() => this.#markerAt(position), marker => {
            this.#focusMarker(marker, this.#markers());

            if (mode === 'select') {
                this.#setAnchor(marker);
            }
        });
    }

    /**
     * Brings the item a token names on screen once it is drawn and lands the focus on its marker, letting go of a move asked of the owner;
     * an item drawn with no marker, its view taking no focus on its items, is scrolled to alone, or takes the focus itself where it is
     * handed on from an origin.
     * @param {number} token The item's token.
     * @param {string | null} [origin] The selector naming the control the focus is handed on from, which it moves from only while it
     *   stands there or fell from there to the page's body.
     * @returns {Promise<boolean>} Whether the focus landed on the item, false where it wasn't drawn in time, a newer wait replaced this
     *   one, or the focus had left the origin.
     */
    revealItem(token, origin = null) {
        this.#cancelSeek();

        return new Promise(resolve => this.#whenDrawn(() => this.#itemWithToken(token), item => {
            if (origin !== null && !this.#holdsFocusFrom(origin)) {
                resolve(false);
                return;
            }

            const marker = this.#ownMarker(item);

            if (marker) {
                this.#focusMarker(marker, this.#markers());
            } else if (origin !== null) {
                this.#focusItemRoot(item);
            } else {
                item.scrollIntoView({ block: 'nearest' });
            }

            resolve(marker !== null || origin !== null);
        }, () => resolve(false)));
    }

    /** Lets go of a move asked of the owner, which the owner can no longer answer. */
    cancelSeek() {
        this.#cancelSeek();
    }

    /**
     * Has a press check the box of the item it lands on, or activate the item again, keeping the focus and the tab stop as they are.
     * @param {boolean} checks Whether a press checks.
     */
    setChecksOnPress(checks) {
        this.#checksOnPress = checks && !this.#selects;
    }

    #markers() {
        return [...this.#target.querySelectorAll(this.#markerSelector)];
    }

    #tokenOf(marker) {
        return Number(marker.getAttribute(this.#keyAttribute));
    }

    /** The marker the key was pressed on, when it is one of this list's; a key in a control inside an item is the control's. */
    #focusedMarker(event) {
        const { target } = event;

        return target instanceof Element && target.matches(this.#markerSelector) && this.#target.contains(target) ? target : null;
    }

    /** The marker of the item a selecting press lands on; a press on a native control or with Alt held selects nothing. */
    #pressedMarker(event) {
        const { target } = event;

        if (event.altKey || !(target instanceof Element) || target.closest(Controls.Interactive)) {
            return null;
        }

        return this.#markerIn(target);
    }

    /** The item an activating press lands on, when it carries a token; a press on a native control or on the item's own controls activates nothing. */
    #pressedItem(event) {
        const { target } = event;

        if (!(target instanceof Element) || target.closest(Controls.Interactive) || (this.#controlSelector && target.closest(this.#controlSelector))) {
            return null;
        }

        const item = target.closest(this.#itemSelector);

        return item && this.#target.contains(item) && this.#tokenOfItem(item) !== null ? item : null;
    }

    // An item's token comes from its own attribute where the list names one, else from its marker.
    #tokenOfItem(item) {
        const value = this.#itemKeyAttribute
            ? item.getAttribute(this.#itemKeyAttribute)
            : this.#ownMarker(item)?.getAttribute(this.#keyAttribute);

        return value == null || value === '' ? null : Number(value);
    }

    #activate(event) {
        const token = event.type === 'keydown' ? this.#tokenOf(this.#focusedMarker(event)) : this.#tokenOfItem(this.#pressedItem(event));
        tell(this.#owner, 'HandleActivateAsync', token);
    }

    // A press checks or unchecks the box the item it lands on draws, which the owner does where the item can be selected and activates
    // it otherwise, the focus landing on the box so the keys carry on from the item the pointer chose; an item that draws no box is
    // activated.
    #check(event) {
        const item = this.#pressedItem(event);
        const box = this.#markerIn(item);

        if (!box || box === item) {
            this.#activate(event);
            return;
        }

        this.#focusMarker(box, this.#markers());
        tell(this.#owner, 'HandleCheckAsync', this.#tokenOfItem(item));
    }

    /**
     * Has a finger or a pen resting on an item check it, or not, the focus and the tab stop left as they are.
     * @param {boolean} checks
     */
    setChecksOnHold(checks) {
        this.#checksOnHold = checks;

        if (!checks) {
            this.#cancelHold();
        }
    }

    // A finger or a pen resting on an item checks it once the hold elapses.
    #beginHold(event) {
        this.#cancelHold();

        const item = this.#pressedItem(event);
        const timer = setTimeout(() => this.#completeHold(), HoldDelay);
        this.#pendingHold = { pointerId: event.pointerId, x: event.clientX, y: event.clientY, item, timer };
    }

    // A press travelling farther than a tap may is a scroll or a swipe, never a hold.
    #followHold(event) {
        const hold = this.#pendingHold;

        if (hold !== null && event.pointerId === hold.pointerId && Math.hypot(event.clientX - hold.x, event.clientY - hold.y) > HoldTravel) {
            this.#cancelHold();
        }
    }

    #cancelHold() {
        if (this.#pendingHold !== null) {
            clearTimeout(this.#pendingHold.timer);
            this.#pendingHold = null;
        }
    }

    // The owner checks the held item, starting a selection where none was; the click the finger's release raises is the hold's.
    #completeHold() {
        const { item } = this.#pendingHold;
        this.#pendingHold = null;

        const token = item.isConnected ? this.#tokenOfItem(item) : null;

        if (token !== null) {
            this.#suppressesGestureClick = true;
            tell(this.#owner, 'HandleHoldAsync', token);
        }
    }

    #endGestures() {
        this.#cancelHold();
        this.#pendingSwipe = null;
    }

    #beginSwipe(event, isOnSwipedItem = false) {
        this.#pendingSwipe = { pointerId: event.pointerId, x: event.clientX, y: event.clientY, item: this.#pressedItem(event), isOnSwipedItem };
    }

    // A pointer lifted from an item showing its actions before it travelled far enough to swipe is a tap, which puts them
    // away, and the click its release raises is the tap's, so the item opens on the next press.
    #endTap(event) {
        const swipe = this.#pendingSwipe;

        if (swipe?.isOnSwipedItem && event.pointerId === swipe.pointerId) {
            this.#hideActions();
            this.#suppressesGestureClick = true;
        }
    }

    // A press travelling across its item farther than a tap may is a swipe, toward the item's inline start showing its actions and
    // back taking them away; one travelling up or down first is the page's scroll, and decides nothing.
    #followSwipe(event) {
        const swipe = this.#pendingSwipe;

        if (swipe === null || event.pointerId !== swipe.pointerId) {
            return;
        }

        const across = event.clientX - swipe.x;
        const along = event.clientY - swipe.y;

        if (Math.abs(along) > HoldTravel && Math.abs(along) >= Math.abs(across)) {
            this.#pendingSwipe = null;
            return;
        }

        if (Math.abs(across) < SwipeTravel) {
            return;
        }

        this.#pendingSwipe = null;
        this.#cancelHold();
        this.#suppressesGestureClick = true;

        const towardStart = getComputedStyle(swipe.item).direction === 'rtl' ? across > 0 : across < 0;

        if (towardStart) {
            this.#showActions(swipe.item);
        } else if (swipe.item === this.#swipedItem) {
            this.#hideActions();
        }
    }

    // One item at a time shows its actions, the root an item is drawn as carrying the mark; while it does, it stands foremost on the
    // input router, so Escape and a press away from it take them away wherever the focus is, ahead of any surface around the list.
    #showActions(item) {
        this.#hideActions();

        const root = this.#itemRootSelector ? item.closest(this.#itemRootSelector) ?? item : item;
        root.setAttribute(this.#swipedAttribute, '');
        this.#swipedItem = root;
        // Standing foremost, it takes the presses on the item too, so a finger swiping it back begins its swipe here, and any pointer
        // tapping it, away from a surface inside it that its actions opened, puts the actions away.
        const swipingBack = {
            action: 'selection.swipe-back',
            bindings: [{ type: 'pointerdown', button: 0, when: event => this.#pressedItem(event) !== null }],
            handle: event => {
                const surface = event.target.closest('[popover]');
                this.#beginSwipe(event, surface === null || !root.contains(surface));
            },
        };
        this.#swipedRegistration = register(root, { routes: [swipingBack], escape: 'dismiss', pressAway: 'pass-through', onDismiss: () => this.#hideActions() });
        this.#swipedRegistration?.activate();

        // A menu its actions opened takes Escape and a press away for itself while it stands open, so its closing, however it
        // closed, takes the mark away too.
        this.#swipedClosing = new MutationObserver(records => {
            if (records.some(record => record.oldValue === 'true' && record.target.getAttribute('aria-expanded') !== 'true')) {
                this.#hideActions();
            }
        });
        this.#swipedClosing.observe(root, { subtree: true, attributeFilter: ['aria-expanded'], attributeOldValue: true });
    }

    #hideActions() {
        const item = this.#swipedItem;
        const registration = this.#swipedRegistration;
        const closing = this.#swipedClosing;
        this.#swipedItem = null;
        this.#swipedRegistration = null;
        this.#swipedClosing = null;
        item?.removeAttribute(this.#swipedAttribute);
        registration?.dispose();
        closing?.disconnect();
    }

    // The marker holding the focus can stop being one while its item stays; the focus moves to the marker the item draws now.
    #followFocus() {
        const tabStop = this.#tabStop;

        if (!tabStop?.isConnected || tabStop.matches(this.#markerSelector) || tabStop !== this.#target.ownerDocument.activeElement) {
            return;
        }

        const marker = this.#markerIn(tabStop);

        if (marker) {
            this.#focusMarker(marker, this.#markers());
        }
    }

    #markerIn(node) {
        const item = node?.closest(this.#itemSelector);

        return item ? this.#ownMarker(item) : null;
    }

    // An item's marker is the one drawn inside it, or the item itself where it is its own.
    #ownMarker(item) {
        return item.matches(this.#markerSelector) ? item : item.querySelector(this.#markerSelector);
    }

    // The focus stands in the origin, or fell from it to the page's body, as it does when the origin leaves the layout holding it.
    #holdsFocusFrom(origin) {
        const focused = document.activeElement;

        return focused === null || focused === document.body || (this.#target.contains(focused) && focused.closest(origin) !== null);
    }

    // An item drawn with no marker takes the focus for the move alone, out of the Tab sequence, until the focus leaves it.
    #focusItemRoot(item) {
        const root = this.#itemRootSelector ? item.closest(this.#itemRootSelector) ?? item : item;

        if (!root.hasAttribute('tabindex')) {
            root.tabIndex = -1;
            root.addEventListener('blur', () => root.removeAttribute('tabindex'), { once: true, signal: this.#listenerAbort.signal });
        }

        root.focus({ preventScroll: true });
        root.scrollIntoView({ block: 'nearest' });
    }

    #itemOf(marker) {
        return marker.closest(this.#itemSelector) ?? marker;
    }

    #rangeTokens(from, to) {
        const markers = this.#markers();
        const fromIndex = markers.indexOf(from);
        const toIndex = markers.indexOf(to);

        if (fromIndex === -1 || toIndex === -1) {
            return [this.#tokenOf(to)];
        }

        // From the anchor to the item reached, which a selection of one item at most chooses alone.
        const tokens = markers.slice(Math.min(fromIndex, toIndex), Math.max(fromIndex, toIndex) + 1).map(marker => this.#tokenOf(marker));

        return fromIndex <= toIndex ? tokens : tokens.reverse();
    }

    #focusMarker(marker, markers) {
        this.#tabStop = marker;
        this.#releaseMarkers(markers);

        for (const candidate of markers) {
            this.#setMarkerTabIndex(candidate, candidate === marker ? 0 : -1);
        }

        marker.focus();
    }

    // The marker last focused stays the one tab stop while it is drawn, the marker its item draws now where it stopped being one, and
    // the first drawn marker stands in for it otherwise.
    #settleTabStop() {
        const markers = this.#markers();
        const lastTabStop = this.#tabStop?.isConnected && this.#target.contains(this.#tabStop) ? this.#tabStop : null;
        const stop = (lastTabStop && (markers.includes(lastTabStop) ? lastTabStop : this.#markerIn(lastTabStop))) ?? markers[0];
        this.#releaseMarkers(markers);

        for (const marker of markers) {
            this.#setMarkerTabIndex(marker, marker === stop ? 0 : -1);
        }
    }

    // A marker's place in the Tab sequence, written on it so an element that takes no focus of its own takes a press's, the tab index it
    // had kept to return to once it stops being a marker.
    #setMarkerTabIndex(marker, tabIndex) {
        if (!this.#indexed.has(marker)) {
            this.#indexed.set(marker, marker.getAttribute('tabindex'));
        }

        if (marker.getAttribute('tabindex') !== `${tabIndex}`) {
            marker.tabIndex = tabIndex;
        }
    }

    // An element no longer among the markers, an item that drew a box in its place above all, takes back the tab index it had, so it
    // leaves the Tab sequence it stood in as a marker.
    #releaseMarkers(all) {
        const markers = new Set(all);

        for (const [element, tabIndex] of this.#indexed) {
            if (!element.isConnected) {
                this.#indexed.delete(element);
            } else if (!markers.has(element)) {
                this.#indexed.delete(element);
                this.#restoreTabIndex(element, tabIndex);
            }
        }
    }

    /** The opener of the actions of the item the key was pressed on, its marker or itself; a key in a control inside the item is the control's. */
    #actionsOpener(event) {
        const { target } = event;

        if (!(target instanceof Element) || !this.#target.contains(target)) {
            return null;
        }

        const root = target.closest(this.#itemRootSelector);

        if (!root || !this.#target.contains(root) || (target !== root && !target.matches(this.#markerSelector))) {
            return null;
        }

        const opener = root.querySelector(this.#actionsSelector);

        return opener && !opener.matches(':disabled, [aria-disabled="true"]') ? opener : null;
    }

    #openActions(event) {
        const opener = this.#actionsOpener(event);

        if (!opener) {
            return;
        }

        event.preventDefault();
        this.#actionsReturn = { opener, origin: event.target };
        this.#suppressesContextMenu = true;
        opener.click();
    }

    // The actions hand the focus back to their opener as they close, which passes it on to where the key was pressed; the focus
    // reaching a marker or another item first means the reader went elsewhere.
    #returnFromActions(event) {
        const actionsReturn = this.#actionsReturn;
        const { target } = event;

        if (!actionsReturn || !(target instanceof Element)) {
            return;
        }

        if (target === actionsReturn.opener) {
            this.#actionsReturn = null;

            if (actionsReturn.origin.isConnected) {
                actionsReturn.origin.focus();
            }

            return;
        }

        const root = target.closest(this.#itemRootSelector);

        if (target.matches(this.#markerSelector) || (root && root !== actionsReturn.opener.closest(this.#itemRootSelector))) {
            this.#actionsReturn = null;
        }
    }

    // A control of another item taking the focus makes that item the one Tab reaches the controls of, its marker the tab stop.
    #focusItemOf(event) {
        const { target } = event;
        const root = target instanceof Element ? target.closest(this.#itemRootSelector) : null;
        const marker = root && this.#target.contains(root) ? this.#ownMarker(root) : null;

        if (marker && marker !== this.#tabStop && !target.matches(this.#markerSelector)) {
            this.#tabStop = marker;
            this.#settleTabStop();
        }

        this.#gatherControls();
    }

    /** The items whose controls Tab reaches: each holding a collection's tab stop, by its marker or itself, and the one holding the focus. */
    #activeRoots(roots) {
        const activeRoots = new Set(roots.filter(root => root.getAttribute('tabindex') === '0' || root.querySelector(`${this.#markerSelector}[tabindex="0"]`) !== null));
        const focusedElement = this.#target.ownerDocument.activeElement;
        const focusedRoot = focusedElement instanceof Element && this.#target.contains(focusedElement) ? focusedElement.closest(this.#itemRootSelector) : null;

        if (focusedRoot) {
            activeRoots.add(focusedRoot);
        }

        return activeRoots;
    }

    // Every item's controls but the active ones' leave the Tab sequence, each keeping the tab index it had to return to; while no item
    // holds a tab stop, Tab has no item to enter by, so every item's controls stay in the sequence.
    #gatherControls() {
        const roots = [...this.#target.querySelectorAll(this.#itemRootSelector)];
        const activeRoots = this.#activeRoots(roots);

        for (const [control, tabIndex] of this.#gathered) {
            const root = control.isConnected ? control.closest(this.#itemRootSelector) : null;

            if (!control.isConnected) {
                this.#gathered.delete(control);
            } else if (activeRoots.size === 0 || root === null || activeRoots.has(root)) {
                this.#gathered.delete(control);
                this.#restoreTabIndex(control, tabIndex);
            }
        }

        if (activeRoots.size === 0) {
            return;
        }

        for (const root of roots) {
            if (activeRoots.has(root)) {
                continue;
            }

            for (const control of root.querySelectorAll(Controls.Focusable)) {
                if (control !== root && !control.matches(this.#markerSelector) && control.closest(this.#itemRootSelector) === root && !this.#gathered.has(control)) {
                    this.#gathered.set(control, control.getAttribute('tabindex'));
                    control.tabIndex = -1;
                }
            }
        }
    }

    #releaseControls() {
        for (const [control, tabIndex] of this.#gathered) {
            if (control.isConnected) {
                this.#restoreTabIndex(control, tabIndex);
            }
        }

        this.#gathered.clear();
    }

    #restoreTabIndex(control, tabIndex) {
        if (tabIndex === null) {
            control.removeAttribute('tabindex');
        } else {
            control.setAttribute('tabindex', tabIndex);
        }
    }

    // The position an item carries in the owner's order, where the owner seeks.
    #positionOf(marker) {
        const value = this.#seeks ? this.#itemOf(marker).getAttribute(this.#positionAttribute) : null;

        return value == null || value === '' ? null : Number(value);
    }

    #setAnchor(marker) {
        this.#anchor = marker;
        this.#anchorPosition = this.#positionOf(marker);
    }

    // A range runs by position where the owner seeks, so an anchor scrolled out of the page still counts; by the markers drawn otherwise.
    #extendTo(marker, isAdditive) {
        const position = this.#positionOf(marker);

        if (this.#anchorPosition !== null && position !== null) {
            tell(this.#owner, 'HandleRangeSelectByPositionAsync', this.#anchorPosition, position, isAdditive);
            return;
        }

        // A range can span every item drawn, so its tokens cross through the transfer.
        tell(this.#owner, 'HandleRangeSelectAsync', Transfer.of(this.#rangeTokens(this.#anchor, marker)), isAdditive);
    }

    #select(event) {
        const marker = this.#pressedMarker(event);
        this.#cancelSeek();

        // The click lands focus on the item's marker, so the keys carry on from the item the pointer chose.
        this.#focusMarker(marker, this.#markers());

        const toggle = event.ctrlKey || event.metaKey;

        if (event.shiftKey && this.#anchor) {
            this.#extendTo(marker, toggle);
            return;
        }

        this.#setAnchor(marker);
        tell(this.#owner, 'HandleSelectAsync', this.#tokenOf(marker), toggle);
    }

    // Asks the owner for the list's first or last item, a request for the same end the same way still pending joining it rather
    // than asking again; one that selects otherwise replaces it.
    #seek(edge, mode) {
        const effectiveMode = mode === 'extend' && this.#anchorPosition === null ? 'select' : mode;

        if (this.#activeSeek?.edge === edge && this.#activeSeek.mode === effectiveMode) {
            return;
        }

        this.#cancelSeek();
        const request = ++this.#lastRequest;
        this.#activeSeek = { request, edge, mode: effectiveMode };
        tell(this.#owner, 'HandleSeekAsync', request, edge > 0, effectiveMode, effectiveMode === 'extend' ? this.#anchorPosition : null);
    }

    // The held item keeps the markers drawn either side of it, which stand in for it once it is gone, and the element it is drawn as,
    // which holds every control inside it.
    #hold(marker) {
        if (marker) {
            const markers = this.#markers();
            const index = markers.indexOf(marker);
            const next = index < 0 ? null : markers[index + 1] ?? null;
            const previous = index < 1 ? null : markers[index - 1];

            this.#heldMarker = {
                token: this.#tokenOf(marker),
                position: this.#positionOf(marker),
                item: this.#itemOf(marker),
                root: marker.closest(this.#itemRootSelector ?? this.#itemSelector),
                nextToken: next ? this.#tokenOf(next) : null,
                previousToken: previous ? this.#tokenOf(previous) : null,
            };
        } else {
            this.#heldMarker = null;
        }

        this.#readerMoved = false;
        this.#moveStart = null;
    }

    /** The marker of the item a node inside the list stands in, by the element the item is drawn as where the list names one. */
    #markerAround(node) {
        if (!(node instanceof Element)) {
            return null;
        }

        const root = node.closest(this.#itemRootSelector ?? this.#itemSelector);

        if (!root || !this.#target.contains(root)) {
            return null;
        }

        const item = root.matches(this.#itemSelector) ? root : root.querySelector(this.#itemSelector);

        return item ? this.#ownMarker(item) : null;
    }

    #markerWithToken(token) {
        return token === null ? null : this.#target.querySelector(`[${this.#keyAttribute}="${token}"]`);
    }

    /** The first control the list's empty state draws. */
    #emptyStateControl() {
        const emptyState = this.#emptyStateSelector ? this.#target.querySelector(this.#emptyStateSelector) : null;

        return emptyState ? [...emptyState.querySelectorAll(Controls.Focusable)].find(control => !control.disabled && control.tabIndex >= 0) ?? null : null;
    }

    // A press or a Tab may move the focus anywhere while it is handled, so a loss of focus meanwhile is the reader's.
    #beginMove() {
        this.#readerMoved = true;
        this.#moveStart = this.#target.ownerDocument.activeElement;
    }

    // An input whose handling left the focus on the element it began on moved nothing, so a later loss is not the reader's.
    #endMove() {
        if (this.#readerMoved && this.#moveStart !== null && this.#target.ownerDocument.activeElement === this.#moveStart) {
            this.#readerMoved = false;
        }

        this.#moveStart = null;
    }

    // Whether the focus has fallen to nothing rather than gone to something else.
    #isFocusLost() {
        const activeElement = this.#target.ownerDocument.activeElement;

        return !activeElement || activeElement === this.#target.ownerDocument.body;
    }

    // A focus that fell to nothing while the reader made no move is taken back once the render that dropped it has finished.
    #restoreLater() {
        const heldMarker = this.#heldMarker;

        if (heldMarker && !this.#readerMoved) {
            cancelAnimationFrame(this.#restoreFrame);
            this.#restoreFrame = requestAnimationFrame(() => {
                this.#restoreFrame = null;
                this.#restore(heldMarker);
            });
        }
    }

    // Only a focus that fell to nothing is taken back, onto the held item's heir once the render has drawn it.
    #restore(heldMarker) {
        if (this.#heldMarker !== heldMarker || this.#readerMoved || !this.#isFocusLost() || this.#stopWaiting) {
            return;
        }

        this.#whenDrawn(() => this.#findHeir(heldMarker), heir => {
            if (this.#heldMarker === heldMarker && !this.#readerMoved && this.#isFocusLost()) {
                this.#focusHeir(heir);
            }
        });
    }

    // The focus a closing dialog or popover hands back to a control of the held item, taken away with it, goes to the item's heir.
    #handOn(element) {
        const heldMarker = this.#heldMarker;

        if (!heldMarker?.root || heldMarker.root.isConnected || !heldMarker.root.contains(element)) {
            return false;
        }

        const heir = this.#findHeir(heldMarker);

        if (!heir) {
            return false;
        }

        this.#focusHeir(heir);
        return true;
    }

    /**
     * What takes the held item's focus: its marker drawn again, by token or by position, or the marker nearest it where it is drawn
     * without one; an item taken away hands it to the item after it, else the one before, else the first control of the empty state.
     */
    #findHeir(heldMarker) {
        return this.#markerWithToken(heldMarker.token)
            ?? (heldMarker.position === null ? null : this.#markerAt(heldMarker.position))
            ?? this.#nearestMarker(heldMarker.item)
            ?? this.#markerWithToken(heldMarker.nextToken)
            ?? this.#markerWithToken(heldMarker.previousToken)
            ?? this.#emptyStateControl();
    }

    #focusHeir(heir) {
        if (heir.matches(this.#markerSelector)) {
            this.#focusMarker(heir, this.#markers());
        } else {
            heir.focus();
        }
    }

    /** The marker nearest an item still drawn that no longer carries one, the next before the previous. */
    #nearestMarker(item) {
        if (!item.isConnected || !this.#target.contains(item) || this.#markerIn(item)) {
            return null;
        }

        const markers = this.#markers();

        return markers.find(marker => item.compareDocumentPosition(marker) & Node.DOCUMENT_POSITION_FOLLOWING)
            ?? markers.findLast(marker => item.compareDocumentPosition(marker) & Node.DOCUMENT_POSITION_PRECEDING)
            ?? null;
    }

    #markerAt(position) {
        return this.#markerIn(this.#target.querySelector(`[${this.#positionAttribute}="${position}"]`));
    }

    #cancelSeek() {
        this.#activeSeek = null;
        this.#stopWaiting?.();
        this.#stopWaiting = null;
    }

    // Hands over what the finder names once it is drawn, giving up after a while or when the reader moves on, which it tells the abandon
    // callback; a newer wait replaces this one, and this one's own end stops it alone.
    #whenDrawn(find, land, abandon = () => {}) {
        this.#stopWaiting?.();
        this.#stopWaiting = null;
        const found = find();

        if (found) {
            land(found);
            return;
        }

        const observer = new MutationObserver(() => {
            const drawn = find();

            if (drawn) {
                stop();
                land(drawn);
            }
        });
        const timer = setTimeout(() => giveUp(), SeekPatience);
        const stop = () => {
            observer.disconnect();
            clearTimeout(timer);

            if (this.#stopWaiting === giveUp) {
                this.#stopWaiting = null;
            }
        };
        const giveUp = () => {
            stop();
            abandon();
        };

        // An element a view draws again in place takes its new item's token and position as attributes.
        const attributeFilter = [this.#positionAttribute, this.#itemKeyAttribute, this.#keyAttribute].filter(name => name !== null);
        observer.observe(this.#target, { childList: true, subtree: true, attributes: true, attributeFilter });
        this.#stopWaiting = giveUp;
    }

    #itemWithToken(token) {
        return this.#itemKeyAttribute === null ? this.#markerWithToken(token) : this.#target.querySelector(`[${this.#itemKeyAttribute}="${token}"]`);
    }

    /** The items and the place the key would move the focused one to, the list's end to ask the owner for, or null where there is nowhere to go. */
    #planMove(event, { key, edge, target }) {
        // A key pressed on the list itself or within one of its items is the list's; one pressed in another
        // control inside the list, a header's button or a sidebar's row, is that control's own.
        if (event.target !== this.#target && !event.target.closest(this.#itemSelector)) {
            return null;
        }

        const markers = this.#markers();

        if (markers.length === 0) {
            return null;
        }

        // The focused marker names the current item; tabbing onto one leaves the roving tab index where it was.
        const focusedMarker = document.activeElement?.closest(this.#markerSelector);
        const currentIndex = focusedMarker ? markers.indexOf(focusedMarker) : -1;
        // The reading direction is the list's own, which the page's may differ from.
        const rightToLeft = getComputedStyle(this.#target).direction === 'rtl';
        const layout = new Layout(markers.map(marker => this.#itemOf(marker)), rightToLeft);
        // Home and End reach the whole list where the item stands alone in its row or the primary modifier asks for it.
        const isWholeList = edge !== undefined && (event.ctrlKey || event.metaKey || layout.standsAlone(currentIndex));

        if (isWholeList && this.#seeks) {
            return { edge, isWholeList };
        }

        const nextIndex = target(layout, currentIndex, isWholeList);
        const isEnd = key === 'Home' || key === 'End';

        return nextIndex === currentIndex && !isEnd ? null : { markers, nextMarker: markers[nextIndex], isWholeList };
    }

    // The move is planned again here, since a host's remap of the action replaces the binding and its predicate with it.
    #move(event, move) {
        const plan = this.#planMove(event, move);

        if (!plan) {
            return;
        }

        // Plain selects the item reached and the primary modifier moves the focus alone; Shift extends the range, with the
        // primary modifier too where the move reached the whole list's end. A list that does not select moves the focus alone.
        const isPrimaryHeld = event.ctrlKey || event.metaKey;
        const mode = !this.#selects ? 'focus' : event.shiftKey && (!isPrimaryHeld || plan.isWholeList) ? 'extend' : isPrimaryHeld ? 'focus' : 'select';

        if (plan.edge !== undefined && plan.markers === undefined) {
            this.#seek(plan.edge, mode);
            return;
        }

        this.#cancelSeek();
        const { markers, nextMarker } = plan;
        this.#focusMarker(nextMarker, markers);

        if (mode === 'focus') {
            return;
        }

        if (mode === 'extend' && this.#anchor) {
            this.#extendTo(nextMarker, false);
            return;
        }

        this.#setAnchor(nextMarker);
        tell(this.#owner, 'HandleSelectAsync', this.#tokenOf(nextMarker), false);
    }
}
