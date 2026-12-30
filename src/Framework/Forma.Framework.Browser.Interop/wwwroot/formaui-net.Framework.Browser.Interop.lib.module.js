// Brings to life, on a statically rendered page, what a component draws for a script to run or measure: a share menu's
// commands, a stepper's compact form and a reconnect notice's states while the page's circuit is down; shows a control's
// tooltip on every page, in a web view's too; and hears, from Blazor's start, the change a text field makes before its edits
// listen, as an Enter does, which the edits commit as they attach. Once they are installed, the document's root says so, for a
// check to wait on.
import { install as installReconnectNotice } from './scripts/components/ReconnectNotice.js';
import { install as installShareMenus } from './scripts/components/ShareMenu.js';
import { install as installSteppers } from './scripts/components/Stepper.js';
import { UnheardChanges } from './scripts/text/UnheardChanges.js';

// The attribute the document's root carries once the scripts are installed; a reader never sees it.
const InstalledAttribute = 'data-forma-installed';

export function beforeWebStart() {
    UnheardChanges.install();

    return tooltipsSettled;
}

export function afterWebStarted(blazor) {
    installShareMenus(blazor);
    installSteppers(blazor);
    installReconnectNotice(blazor);
    installTooltips().then(() => {
        markInstalled();

        // An enhanced navigation's response patches the root, the mark among what it takes away.
        blazor.addEventListener('enhancedload', markInstalled);
    });
}

// A web view starts Blazor through the initializers that came before the Web App's, and renders every page interactively.
export function beforeStart() {
    UnheardChanges.install();

    return tooltipsSettled;
}

export function afterStarted() {
    installTooltips().then(markInstalled);
}

// Loaded apart, so a host that can't serve a module the tooltip's script reaches still starts Blazor, the failure reported;
// and as the initializer loads, Blazor starting once the import settles, so the script is installed as Blazor starts, ready
// for a first tap.
const tooltips = import('./scripts/components/Tooltip.js');
const tooltipsSettled = Promise.allSettled([tooltips]);

function installTooltips() {
    return tooltips.then(module => module.install());
}

function markInstalled() {
    document.documentElement.setAttribute(InstalledAttribute, '');
}
