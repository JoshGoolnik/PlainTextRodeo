// Draws the Mermaid diagrams in the Markdown preview. Markdig turns a ```mermaid block into <pre class="mermaid">, holding the diagram's source text.
// Runs after mermaid.min.js, and only on pages that have a diagram (see MarkdownPreviewPage)
mermaid.initialize({
    // Each diagram is drawn below, so that an error in one can be shown in its place
    startOnLoad: false,
    // Diagram text can come from anywhere. Strict mode strips HTML from it and turns off click handlers
    securityLevel: "strict",
    // Without this, Mermaid adds its own error picture to the bottom of the page
    suppressErrorRendering: true,
    fontFamily: '"Segoe UI", system-ui, sans-serif'
});

(async () => {
    let number = 0;
    for (const source of document.querySelectorAll('pre[class~="mermaid" i]')) {
        number++;
        try {
            const { svg } = await mermaid.render(`rodeo-diagram-${number}`, source.textContent);
            const diagram = document.createElement("div");
            diagram.className = "diagram";
            diagram.innerHTML = svg;
            source.replaceWith(diagram);
        } catch (error) {
            // Leave the source where it is and explain the problem above it. This happens a lot while a diagram is being typed
            const message = document.createElement("div");
            message.className = "diagram-error";
            message.textContent = `This diagram has an error. ${error?.message ?? error}`;
            source.before(message);
        }
    }
})();
