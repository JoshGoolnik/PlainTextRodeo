// Updates the Markdown preview without reloading the page, and draws its Mermaid diagrams.
// A page with a diagram loads this straight after mermaid.min.js (see MarkdownPreviewPage). On any other page scripts are switched off,
// so MarkdownPreview runs it from outside the page instead
(() => {
    const diagramSelector = 'pre[class~="mermaid" i]';
    // Found once, at the start, because HTML in the Markdown such as <img name="body"> can hide document.body later on
    const body = document.body;
    let updateNumber = 0;
    let diagramNumber = 0;
    let updatesInProgress = 0;

    if (window.mermaid) {
        mermaid.initialize({
            // Each diagram is drawn below, so that an error in one can be shown in its place
            startOnLoad: false,
            // Diagram text can come from anywhere. Strict mode strips HTML from it and turns off click handlers
            securityLevel: "strict",
            // Without this, Mermaid adds its own error picture to the page
            suppressErrorRendering: true,
            fontFamily: '"Segoe UI", system-ui, sans-serif'
        });
    }

    const hasDiagram = node => node.nodeType === Node.ELEMENT_NODE && (node.matches(diagramSelector) || node.querySelector(diagramSelector) !== null);

    // A block with a diagram in it no longer looks like the HTML it came from once it's drawn, so draw() keeps the original to compare with
    const isSame = (shown, wanted) => (shown.rodeoSource ?? shown).isEqualNode(wanted);

    // Returns a copy of a block with its diagrams drawn. Markdig turns a ```mermaid block into <pre class="mermaid">, holding the diagram's source text
    async function draw(block) {
        if (!window.mermaid || !hasDiagram(block)) {
            return block;
        }

        // Inside a <div>, so that a block which is itself a diagram has a parent and can be replaced
        const result = document.createElement("div");
        result.append(block.cloneNode(true));
        result.rodeoSource = block;
        for (const source of result.querySelectorAll(diagramSelector)) {
            // Mermaid needs somewhere in the page to measure text. This is outside the body, so the comparison in show() never sees it
            const workspace = document.createElement("div");
            workspace.style.cssText = "position: fixed; left: 24px; right: 24px; top: 0; visibility: hidden";
            document.documentElement.append(workspace);
            try {
                const { svg } = await mermaid.render(`rodeo-diagram-${++diagramNumber}`, source.textContent, workspace);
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
            } finally {
                workspace.remove();
            }
        }
        return result;
    }

    // Changes the page to show this HTML. Blocks that are the same at the start and end are left alone, so the page stays where it was scrolled to,
    // pictures don't reload and diagrams aren't redrawn. Returns true if it could be done
    function show(html) {
        // If document.body was already hidden, the page has to be loaded again
        if (!(body instanceof HTMLBodyElement)) {
            return false;
        }

        const template = document.createElement("template");
        template.innerHTML = html;
        const shown = [...body.childNodes];
        const wanted = [...template.content.childNodes];
        const shortest = Math.min(shown.length, wanted.length);
        let start = 0;
        while (start < shortest && isSame(shown[start], wanted[start])) {
            start++;
        }
        let end = 0;
        while (end < shortest - start && isSame(shown[shown.length - 1 - end], wanted[wanted.length - 1 - end])) {
            end++;
        }

        replace(shown.slice(start, shown.length - end), wanted.slice(start, wanted.length - end), shown[shown.length - end] ?? null);
        return true;
    }

    // Takes some blocks off the page and puts others in their place, before the block given (or at the end if that's null)
    async function replace(oldBlocks, newBlocks, before) {
        const number = ++updateNumber;
        // Draw first and swap afterwards, so the page never shows a diagram's source while it's being drawn.
        // Without a diagram there's no "await", so the page has changed by the time show() returns
        if (newBlocks.some(hasDiagram)) {
            updatesInProgress++;
            try {
                const drawn = [];
                for (const block of newBlocks) {
                    drawn.push(await draw(block));
                    if (number !== updateNumber) {
                        // The text has changed again in the meantime, and that update is replacing these blocks itself
                        return;
                    }
                }
                newBlocks = drawn;
            } finally {
                updatesInProgress--;
            }
        }

        for (const block of oldBlocks) {
            block.remove();
        }
        for (const block of newBlocks) {
            body.insertBefore(block, before);
        }
    }

    // The page arrives with its text in place but its diagrams not drawn
    const firstBlocks = [...body.childNodes];
    const firstDrawing = firstBlocks.some(hasDiagram) ? replace(firstBlocks, firstBlocks, null) : Promise.resolve();

    // Straight away, and again once the diagrams are drawn, because the page may be too short until then
    function scrollToPosition(top) {
        scrollTo(0, top);
        firstDrawing.then(() => scrollTo(0, top));
    }

    // The HTML of the page as it is now, for exporting. Null if there are still diagrams to draw
    const getHtml = () => updatesInProgress === 0 ? body.innerHTML : null;

    window.rodeoPreview = { show, scrollToPosition, getHtml };
})();
