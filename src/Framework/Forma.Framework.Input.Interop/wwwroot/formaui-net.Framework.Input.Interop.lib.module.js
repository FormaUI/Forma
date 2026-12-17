// Installs the input router as Blazor starts: it holds, from the page's start, each key a text field or a scope names for its routes
// until its scope registers, so a key pressed as the page becomes interactive reaches the route it was meant for, and publishes to
// the page the entry the host's policy and routes reach it through, ahead of the first render that shows a Forma component.

export function beforeWebStart() {
    return routerSettled;
}

// A web view starts Blazor through the initializers that came before the Web App's.
export function beforeStart() {
    return routerSettled;
}

// Loaded apart, so a host that can't serve the router still starts Blazor, the failure reported; and as the initializer loads,
// Blazor starting once the import settles, so the router is installed before any component is drawn interactive.
const routerSettled = import('./scripts/InputRouter.js')
    .then(module => module.install())
    .catch(error => console.error('Forma couldn\'t install its input router, so Blazor starts without it.', error));
