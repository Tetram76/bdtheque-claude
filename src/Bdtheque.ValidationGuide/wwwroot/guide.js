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

  // A step is seen once its screen has been opened at both widths, on the version in validation. What the user opened on
  // the version before stays seen for a step that shows nothing changed since; a step to review is opened again.
  const widths = { wide: "sur grand écran", phone: "à la largeur d'un smartphone" };
  const carryOver = () => {
    if (!guide.baseCommit) return;
    for (const step of guide.steps.filter((step) => !step.review)) {
      const opened = record.steps[step.state]?.opened ?? {};
      for (const width of Object.keys(widths)) {
        if (opened[width] === guide.baseCommit) opened[width] = guide.commit;
      }
    }
    save(record);
  };
  const openedWidths = (entry) => Object.keys(widths).filter((width) => entry?.opened?.[width] === guide.commit);
  const isSeen = (entry) => openedWidths(entry).length === Object.keys(widths).length;

  // A step: its remark, kept as it is typed, and the button that erases it, to write it again, shown while there is one.
  const followStep = (state) => {
    const entry = entryOf(state);
    const remark = document.querySelector("[data-remark]");
    const erase = document.querySelector("[data-erase-remark]");
    const reviewRemark = document.querySelector(".review-remark");
    const showErase = () => erase?.toggleAttribute("hidden", !hasRemark(entry));
    if (remark) {
      remark.value = entry.text ?? "";
      remark.addEventListener("input", () => {
        entry.text = remark.value;
        entry.commit = guide.commit;
        save(record);
        reviewRemark?.setAttribute("hidden", "");
        showErase();
        showProgress();
      });
    }
    erase?.addEventListener("click", () => {
      delete entry.text;
      delete entry.commit;
      save(record);
      remark.value = "";
      reviewRemark?.setAttribute("hidden", "");
      showErase();
      showProgress();
      remark.focus();
    });
    showErase();
    if (fromAnotherVersion(entry)) reviewRemark?.removeAttribute("hidden");
  };

  // Beside each button of a step, whether its screen was opened at that width on the version in validation: the user goes
  // back and forth between the steps, and judges a width at times over a while, without having to remember which one is done.
  const showOpened = () => {
    const opened = openedWidths(record.steps[guide.step]);
    document.querySelectorAll("[data-opened]").forEach((mark) => {
      const seen = opened.includes(mark.dataset.opened);
      mark.textContent = seen ? "✓ vu sur cette version" : "pas encore vu sur cette version";
      mark.classList.toggle("seen", seen);
    });
  };

  // The real screen, in a window of the width to look at it in: a window of its own, the frontend refusing to be framed.
  // Its opening is what makes the step seen at that width.
  const openInWindow = (button) => {
    button.addEventListener("click", (event) => {
      event.preventDefault();
      const entry = entryOf(guide.step);
      entry.opened ??= {};
      entry.opened[button.dataset.window] = guide.commit;
      save(record);
      showOpened();
      showProgress();
      const features = `popup,width=${button.dataset.width},height=${button.dataset.height}`;
      const opened = window.open(button.href, button.target, features);
      if (opened) opened.focus();
      else window.location.assign(button.href);
    });
  };

  // A step of the path: with a remark, seen, or to review because what it shows changed since the version before.
  const changed = new Set(guide.steps.filter((step) => step.review).map((step) => step.state));
  const markOf = (state) => {
    const entry = record.steps[state];
    if (fromAnotherVersion(entry)) return { mark: "review", text: "à revoir (remarque sur une version précédente)" };
    if (hasRemark(entry)) return { mark: "remark", text: "remarque notée" };
    if (isSeen(entry)) return { mark: "seen", text: "vue" };
    const opened = openedWidths(entry);
    if (opened.length > 0) return { mark: "partial", text: `vue ${widths[opened[0]]} seulement` };
    return changed.has(state)
      ? { mark: "changed", text: "à revoir : ce qu'elle montre a changé" }
      : { mark: "", text: "pas encore vue" };
  };

  // A word in the plural from two on, as French has it; and a count with its noun: « 1 remarque », « 2 remarques ».
  const plural = (count, word) => (count > 1 ? `${word}s` : word);
  const counted = (count, noun) => `${count} ${plural(count, noun)}`;

  // The state of the whole path, on every step and on the recap: each step marked, and what is seen and noted out of the
  // whole.
  const showProgress = () => {
    document.querySelectorAll("[data-progress] [data-state]").forEach((item) => {
      const { mark, text } = markOf(item.dataset.state);
      const link = item.querySelector("a");
      item.className = mark;
      link.dataset.screen ??= link.title;
      link.title = `${link.dataset.screen} : ${text}`;
      link.setAttribute("aria-label", link.title);
    });
    const count = document.querySelector("[data-progress-count]");
    if (!count) return;
    const seen = guide.steps.filter((step) => isSeen(record.steps[step.state])).length;
    const remarks = guide.steps.filter((step) => hasRemark(record.steps[step.state])).length;
    const noted = remarks === 0 ? "aucune remarque" : counted(remarks, "remarque");
    count.textContent = `${counted(seen, "étape")} sur ${guide.steps.length} ${plural(seen, "vue")} aux deux largeurs · ${noted}.`;
  };

  // The text of the recap: the remarks step by step, or the explicit validation of the theme when there is none.
  const recapLines = (remarks, unseen) => {
    if (remarks.length > 0) {
      const lines = [`Remarques sur le thème « ${guide.name} » (version ${guide.commit}) :`, ""];
      for (const step of remarks) {
        const entry = record.steps[step.state];
        const version = fromAnotherVersion(entry) ? ` (remarque faite sur la version ${entry.commit})` : "";
        lines.push(`Étape ${step.number} — ${step.screen}${version} :`, entry.text.trim(), "");
      }
      return lines;
    }
    if (unseen.length === 0) {
      return [
        `Je valide le thème « ${guide.name} » (version ${guide.commit}) : j'ai ouvert les ${guide.steps.length} étapes du guide aux deux largeurs, sans remarque.`,
      ];
    }
    return [`Thème « ${guide.name} » (version ${guide.commit}) : parcours inachevé, aucune remarque pour l'instant.`];
  };

  // A button that copies a text of the page: the recap, or a command to run.
  const copyOnClick = (button) => {
    button.addEventListener("click", async () => {
      const target = document.getElementById(button.dataset.copy);
      const text = target.value ?? target.textContent;
      // Selected as well, for a copy by the keyboard where the browser refuses the clipboard to the page.
      if (target.select) target.select();
      else window.getSelection().selectAllChildren(target);
      const copied = document.querySelector(`[data-copied="${button.dataset.copy}"]`);
      try {
        await navigator.clipboard.writeText(text);
        copied.textContent = "Copié.";
      } catch {
        copied.textContent = "Le navigateur refuse la copie : le texte est sélectionné, copiez-le au clavier.";
      }
      copied.removeAttribute("hidden");
    });
  };

  const writeRecap = (recap) => {
    const remarks = guide.steps.filter((step) => hasRemark(record.steps[step.state]));
    const unseen = guide.steps.filter((step) => !isSeen(record.steps[step.state]));
    const lines = recapLines(remarks, unseen);
    if (unseen.length > 0) {
      const names = unseen.map((step) => `${step.number} (${step.screen})`).join(", ");
      lines.push("", `Étapes non ouvertes aux deux largeurs sur cette version : ${names}.`);
      const warning = document.querySelector(".unseen");
      warning.textContent = `Vous n'avez pas encore ouvert aux deux largeurs, sur cette version, ${unseen.length === 1 ? "l'étape" : "les étapes"} ${names} : une validation demande le parcours entier.`;
      warning.removeAttribute("hidden");
    }
    recap.value = lines.join("\n").trimEnd();
  };

  carryOver();
  if (guide.step) followStep(guide.step);
  if (guide.step) showOpened();
  document.querySelectorAll("[data-window]").forEach(openInWindow);
  document.querySelectorAll("[data-copy]").forEach(copyOnClick);
  showProgress();
  const recap = document.getElementById("recap");
  if (recap) writeRecap(recap);
})();
