// Closes the menus an enhanced navigation of Blazor leaves open (choix-implementation/socle/frontend/controles.md, menus en popover): a
// menu is a popover of the browser, and Blazor keeps the elements of the page it receives, their place in the top layer with
// them, so that an entry chosen in the menu of the administration led to its page under the menu still open (#610). Once a
// navigation has brought its page, the entry chosen has served: the page is shown without the menu.
document.addEventListener("DOMContentLoaded", () =>
    window.Blazor?.addEventListener("enhancedload", () =>
        document.querySelectorAll("[popover]:popover-open").forEach(menu => menu.hidePopover())));

// Gives the focus, as a menu opens, to its first element that serves: its search, or else its first entry, never the cross that
// closes it (visuel/charte-graphique/convivialite-et-efficacite.md, decision of the user, #860). The browser leaves it on the
// button, gives it back to it when the menu closes, and shows it by its own rule. The event of a popover does not bubble: it is
// caught on its way down, for any menu, one inserted later included.
document.addEventListener("toggle", event => {
    const menu = event.target;
    if (event.newState !== "open" || !menu.matches("[popover]:popover-open") || menu.contains(document.activeElement))
        return;

    [...menu.querySelectorAll("input, a[href], button:not([data-menu-close])")].find(element => element.checkVisibility())?.focus();
}, true);
