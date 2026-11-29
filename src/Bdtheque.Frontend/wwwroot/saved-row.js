// The row of the record just saved, which its list signals (visuel/listes/principes-communs.md, fiche enregistrée), brought
// into view in the middle of the screen once the list is received: on a page of fifty rows, it could be far below the fold.
// The browser alone knows where the row lies; the server, which places the list on the page of the record, marks its entry
// (SavedMark), and no link of the list carries the mark further, so that the list is scrolled to it only on its return.
function reveal() {
    document.querySelector(".saved-mark")?.closest("[role='row']")?.scrollIntoView({ block: "center" });
}

// After a first load as after an enhanced navigation of Blazor, which the return from an entry form saved in its circuit is.
document.addEventListener("DOMContentLoaded", () => {
    reveal();
    window.Blazor?.addEventListener("enhancedload", reveal);
});
