// A long text cut to a few lines, which unfolds in its place (a value of a merge, visuel/fusion/fusion-de-deux-fiches.md, #819):
// only the browser knows whether the text is cut, so the element marks itself as clamped when its text overflows, which shows
// the button that unfolds it. It measures the text again when its width changes, once the first loading of fonts is laid out,
// and after an enhanced navigation (as a folding row, fold-row.js). Unfolded, it keeps its mark: folded again, the text is cut
// as before. The script marks the element: it inserts no node into the page Blazor rendered.

function measure(element) {
    if ("expanded" in element.dataset)
        return;
    const text = element.querySelector("[data-long]");
    if (!text)
        return;
    if (text.scrollHeight > text.clientHeight + 1)
        element.dataset.clamped = "";
    else
        delete element.dataset.clamped;
}

customElements.define("app-clamp-text", class extends HTMLElement {
    connectedCallback() {
        // Once the renderer that inserted the element has also inserted its content.
        queueMicrotask(() => {
            if (!this.isConnected)
                return;
            if (!this.wired) {
                this.wired = true;
                let width = 0;
                new ResizeObserver(entries => {
                    const current = entries.at(-1).contentRect.width;
                    if (current !== width) {
                        width = current;
                        measure(this);
                    }
                }).observe(this);
            }
            measure(this);
        });
    }
});

document.addEventListener("DOMContentLoaded", () =>
    window.Blazor?.addEventListener("enhancedload", () => document.querySelectorAll("app-clamp-text").forEach(measure)));

document.fonts?.addEventListener("loadingdone", () => document.querySelectorAll("app-clamp-text").forEach(measure), { once: true });
