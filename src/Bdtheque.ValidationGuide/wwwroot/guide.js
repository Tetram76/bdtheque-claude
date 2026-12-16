// The script of the guide of validation of a theme: it keeps the remarks of the user in the browser, one set per theme, opens
// the screens in windows of their width, and writes the recap. Nothing leaves the browser but what the user copies.
"use strict";

(() => {
  const source = document.getElementById("guide-data");
  if (!source) return;
  const guide = JSON.parse(source.textContent);
  const storageKey = `bdtheque-guide:${guide.theme}`;

  const load = () => {
    try {
      return JSON.parse(localStorage.getItem(storageKey)) ?? { steps: {} };
    } catch {
      return { steps: {} };
    }
  };
  const save = (record) => localStorage.setItem(storageKey, JSON.stringify(record));
  const record = load();
  record.steps ??= {};
  const entryOf = (state) => (record.steps[state] ??= {});
  const hasRemark = (entry) => (entry?.text ?? "").trim().length > 0;
  const fromAnotherVersion = (entry) => hasRemark(entry) && entry.commit && entry.commit !== guide.commit;

  // A step: its remark, kept as it is typed, and the step marked as seen.
  if (guide.step) {
    const entry = entryOf(guide.step);
    entry.seen = guide.commit;
    save(record);
    const remark = document.querySelector("[data-remark]");
    if (remark) {
      remark.value = entry.text ?? "";
      remark.addEventListener("input", () => {
        entry.text = remark.value;
        entry.commit = guide.commit;
        save(record);
      });
    }
    if (fromAnotherVersion(entry)) document.querySelector(".review-remark")?.removeAttribute("hidden");
  }

  // The real screen, in a window of the width to look at it in: a window of its own, the frontend refusing to be framed.
  for (const button of document.querySelectorAll("[data-window]")) {
    button.addEventListener("click", (event) => {
      event.preventDefault();
      const features = `popup,width=${button.dataset.width},height=${button.dataset.height}`;
      const opened = window.open(button.href, button.target, features);
      if (opened) opened.focus();
      else window.location.assign(button.href);
    });
  }

  // The list of the steps: those seen, those with a remark, those to review.
  for (const item of document.querySelectorAll("[data-theme-steps] [data-state]")) {
    const entry = record.steps[item.dataset.state];
    const mark = item.querySelector(".mark");
    if (!mark || !entry) continue;
    if (fromAnotherVersion(entry)) mark.textContent = "à revoir (remarque sur une version précédente)";
    else if (hasRemark(entry)) mark.textContent = "remarque notée";
    else if (entry.seen) mark.textContent = "vue";
  }

  // The recap: the remarks step by step, or the explicit validation of the theme when there is none.
  const recap = document.getElementById("recap");
  if (recap) {
    const remarks = guide.steps.filter((step) => hasRemark(record.steps[step.state]));
    const unseen = guide.steps.filter((step) => !record.steps[step.state]?.seen);
    const lines = [];
    if (remarks.length > 0) {
      lines.push(`Remarques sur le thème « ${guide.name} » (version ${guide.commit}) :`, "");
      for (const step of remarks) {
        const entry = record.steps[step.state];
        const version = fromAnotherVersion(entry) ? ` (remarque faite sur la version ${entry.commit})` : "";
        lines.push(`Étape ${step.number} — ${step.screen}${version} :`, entry.text.trim(), "");
      }
    } else if (unseen.length === 0) {
      lines.push(
        `Je valide le thème « ${guide.name} » (version ${guide.commit}) : j'ai parcouru les ${guide.steps.length} étapes du guide, sans remarque.`,
      );
    } else {
      lines.push(`Thème « ${guide.name} » (version ${guide.commit}) : parcours inachevé, aucune remarque pour l'instant.`);
    }
    if (unseen.length > 0) {
      const names = unseen.map((step) => `${step.number} (${step.screen})`).join(", ");
      lines.push("", `Étapes non ouvertes : ${names}.`);
      const warning = document.querySelector(".unseen");
      warning.textContent = `Vous n'avez pas encore ouvert ${unseen.length === 1 ? "l'étape" : "les étapes"} ${names} : une validation demande le parcours entier.`;
      warning.removeAttribute("hidden");
    }
    recap.value = lines.join("\n").trimEnd();

    document.querySelector("[data-copy]")?.addEventListener("click", async () => {
      // Selected as well, for a copy by the keyboard where the browser refuses the clipboard to the page.
      recap.select();
      const copied = document.querySelector(".copied");
      try {
        await navigator.clipboard.writeText(recap.value);
        copied.textContent = "Copié.";
      } catch {
        copied.textContent = "Le navigateur refuse la copie : le texte est sélectionné, copiez-le au clavier.";
      }
      copied.removeAttribute("hidden");
    });
  }
})();
