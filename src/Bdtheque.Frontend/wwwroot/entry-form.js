// After a saving refused, what is to correct is brought into view (visuel/saisie-album/contenu.md): the first field to correct,
// which gets the focus, in the middle of the screen, out of reach of the save bar fixed at its bottom, rather than a field
// whose value it only clashes with (data-error-related); without one, the error presented above the form, which the user, at
// the bottom of the form, would not see. A control that aria-invalid does not apply to (the removal of the tag of a record
// created on the spot, which the saving refused) is marked by data-error-focus, as is the first button of a group of radio
// buttons in error, which itself takes no focus. The same for the fields of a side panel, saved from its circuit as an entry
// form is, and for the values asked by the replay of a saved search, launched without some of them.
export function revealProblem(entryForm) {
    const invalid = ":is(.entry-form-body, .side-panel-body, .criteria-replay) "
        + ":is([aria-invalid='true']:not([role='radiogroup']), [data-error-focus])";
    const field = entryForm.querySelector(`${invalid}:not([data-error-related] *)`) ?? entryForm.querySelector(invalid);
    const target = field ?? entryForm.querySelector("[role='alert']");
    if (!target)
        return;
    target.scrollIntoView({ block: "center" });
    field?.focus({ preventScroll: true });
}

// The first field of the form gets the focus on arrival (choix-implementation/socle/frontend/structure.md, decision of the
// user, #716), once the circuit has rendered the form again: the field the prerendered page had focused is replaced then.
// From wherever the arrival left the focus (the title, after an enhanced navigation; the button of the menu of the
// administration, that the menu gives it back to as it closes; nowhere), never away from a control of the form the user has
// reached meanwhile. The first control of the blocks that holds a datum: a text, a list, a choice drawn by the application.
export function focusFirstField(entryForm) {
    if (entryForm.querySelector("form")?.contains(document.activeElement))
        return;
    entryForm.querySelector(".entry-form-blocks :is(input:not([type='hidden']), select, textarea, button[role='combobox']):not(:disabled)")
        ?.focus();
}
