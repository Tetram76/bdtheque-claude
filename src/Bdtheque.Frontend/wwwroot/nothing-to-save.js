// The form of a record entered in a page rendered statically, without a circuit (a genre, Components/Pages/Admin/AdminGenres.razor),
// is sent only once what it holds differs from what was read (visuel/saisie-album/contenu.md, rien à enregistrer): its button is
// disabled while its field holds the text it was read with (data-read, empty for a new record), which also keeps Enter from
// sending it. After a saving that failed, nothing was saved and it can be sent again whatever it holds: the field then has no
// data-read. Followed as the field is typed in, which the server cannot do; the server renders the button as the page starts.
// Without this script, nothing could be saved: Blazor, which sends the form, needs one all the same.
function follow(field) {
    field.form?.querySelectorAll("button[type='submit']").forEach(button => button.disabled = field.value === field.dataset.read);
}

function followAll() {
    document.querySelectorAll("input[data-read]").forEach(follow);
}

document.addEventListener("input", event => {
    if (event.target instanceof HTMLInputElement && event.target.matches("input[data-read]"))
        follow(event.target);
}, true);

// A text the browser restores by itself, going back in its history, comes without any input. After a first load as after an
// enhanced navigation of Blazor, which replaces the row, and keeps a button already in the page.
window.addEventListener("pageshow", followAll);
document.addEventListener("DOMContentLoaded", () => window.Blazor?.addEventListener("enhancedload", followAll));
