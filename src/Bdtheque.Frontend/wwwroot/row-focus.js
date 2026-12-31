// The field of a row opened in its list to be changed (a genre, Components/Pages/Admin/AdminGenres.razor) takes the focus each
// time it opens, and again once its saving is refused (visuel/saisie-album/controles.md, focus à l'arrivée). Its autofocus is
// enough for the first row only: the browser applies it once in the life of a document, and FocusOnNavigate gives the focus
// after a navigation to another path, when a row opens on the path of its list.
function focusRow() {
    document.querySelector("form[role='row'] [autofocus]")?.focus();
}

// After an enhanced navigation of Blazor only: on the load of a document, autofocus does it.
document.addEventListener("DOMContentLoaded", () => window.Blazor?.addEventListener("enhancedload", focusRow));
