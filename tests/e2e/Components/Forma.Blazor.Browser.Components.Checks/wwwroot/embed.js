// A hosting service's script, which counts the times a page loads it and, as a service's does, replaces each post's markup
// with the post it renders, there and on each scan the page asks for again.
window.formaEmbedLoads = (window.formaEmbedLoads ?? 0) + 1;

window.instgrm = {
    Embeds: {
        process() {
            for (const post of document.querySelectorAll('blockquote.check-post')) {
                const rendered = document.createElement('div');
                rendered.className = 'check-embed';
                rendered.textContent = post.textContent;
                post.replaceWith(rendered);
            }
        },
    },
};

window.instgrm.Embeds.process();
