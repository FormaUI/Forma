// Holds, from the page's start, each key a text field names for its routes until the field's scope registers, so a key pressed
// as the page becomes interactive reaches the route it was meant for.

export function beforeWebStart() {
    return routerSettled;
}

// A web view starts Blazor through the initializers that came before the Web App's.
export function beforeStart() {
    return routerSettled;
}

// Loaded apart, so a host that can't serve the router still starts Blazor, the failure reported; and as the initializer loads,
// Blazor starting once the import settles, so the hold is installed before any field is drawn interactive.
const router = import('./scripts/InputRouter.js');
const routerSettled = Promise.allSettled([router.then(module => module.install())]);
