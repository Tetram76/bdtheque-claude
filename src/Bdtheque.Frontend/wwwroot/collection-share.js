// The part « dont… » of the phrase of the albums in the collection (Components/Lists/CollectionAlbumCount.razor), on its own
// line in a column cell whose row is already high enough for it, on one line otherwise (visuel/listes/principes-communs.md,
// partie « dont… » à la ligne). Only the browser knows the height of a row, which the theme, the width and the other cells of
// the row decide: the row is measured with the phrase on one line, then with its part on its own line, which it keeps only
// where the row is no higher. A column says it is one by the property --collection-count-column, which its page sets in its
// layout in columns; elsewhere, the phrase holds on one line. Measured again when the width of the row changes, once the first
// loading of fonts is laid out, which changes the height of the lines, and after an enhanced navigation (as a folded row,
// fold-row.js). The script marks the phrase: it inserts no node into the page Blazor rendered.

function place(phrase) {
    delete phrase.dataset.shareLine;
    const row = phrase.closest("[role='row']");
    if (!row || getComputedStyle(phrase).getPropertyValue("--collection-count-column").trim() !== "1")
        return;
    const height = row.getBoundingClientRect().height;
    phrase.dataset.shareLine = "";
    if (row.getBoundingClientRect().height > height)
        delete phrase.dataset.shareLine;
}

customElements.define("app-collection-count", class extends HTMLElement {
    connectedCallback() {
        // Once the renderer that inserted the element has also inserted its content.
        queueMicrotask(() => {
            if (!this.isConnected)
                return;
            const row = this.closest("[role='row']");
            if (!this.wired && row) {
                this.wired = true;
                let width = 0;
                new ResizeObserver(entries => {
                    const current = entries.at(-1).contentRect.width;
                    if (current !== width) {
                        width = current;
                        place(this);
                    }
                }).observe(row);
            }
            place(this);
        });
    }
});

// An enhanced navigation of Blazor gives each element the attributes of the page it receives, which marks no phrase: the
// phrases it keeps are measured again.
document.addEventListener("DOMContentLoaded", () =>
    window.Blazor?.addEventListener("enhancedload", () => document.querySelectorAll("app-collection-count").forEach(place)));

document.fonts?.addEventListener("loadingdone", () => document.querySelectorAll("app-collection-count").forEach(place), { once: true });
