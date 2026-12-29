---
name: validation-fonctionnelle
description: >-
  Drives the functional validation of a chantier the user decides on (screens,
  behaviours, content of `fonctionnel/` or `visuel/`, as the session establishes
  from what its pull request delivers) on this repository. Use as soon as the
  code of such a chantier is written and its local checks pass — before any
  other step (reference captures, PR description polish, marking the PR ready)
  — and whenever the user gives feedback on a version under validation.
---

# Validation fonctionnelle

The `.speckit/` is the source of truth:
`.speckit/gestion-projet/revue-tickets/validation-fonctionnelle.md`, and
`.speckit/choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md`, and, for the validation of a
theme, `.speckit/choix-implementation/deploiement/guide-de-validation-d-un-theme.md`. **Read
them again, in
full, before step 1**: this skill only orders their steps, it adds no rule.

The one way the user validates what they see: the version of the draft pull
request, launched on their machine by `scripts/Start-Validation.ps1`. Never
anything else in its place — no screenshots sent in the conversation, no
browser of the agent, no reference captures shown as a validation.

## Steps, in this order

1. **Content complete, local checks green** → commit and push the branch, and
   open the pull request **as a draft** (template of `Tetram76/.github`, public: read
   anonymously, never attached to the session nor asked of the user,
   `gestion-projet/depot/conventions-de-commit.md`), right
   away. Do not wait for the reference captures: they come after the
   validation (step 5), and a capture failure of the CI does not prevent it.
2. **Load the validation data the screen needs** (`Bdtheque.ValidationData`),
   if the chantier adds cases, in the same draft.
3. **Ask for the validation**, in one message, as the first of these two sections
   prescribes:
   - screen by screen, what is new or changed, the state or case to observe,
     the address and the width where to observe it; what does not change;
   - **every command**, complete and ready to copy, each in its own block, in
     the order the user runs them: `git pull` (scripts of `main`),
     `pwsh ./scripts/Start-Validation.ps1 -PullRequest <number>` (with
     `-Empty` when the screen needs it, `-PaleCoverSpotlight` when it is to be
     judged on the pale cover of the day in « La couverture du jour »),
     `pwsh ./scripts/Stop-Validation.ps1`.
     Never refer to an earlier message nor to the documentation.
   Then wait: nothing else on the chantier until the user answers.
4. **Each feedback** → fixed in the draft PR (code, tests), pushed at once,
   then step 3 again with the new head commit. **No reference capture** in
   between: the capture failures of the CI on the draft are expected, and are
   not fixed until step 5.
5. **Explicit validation of the head commit** → only then the reference
   captures of the screens the chantier changes are updated, in the themes
   that matter (`scripts/Test-Captures.ps1 -Update -Filter <name>`, which filters
   on the names of the tests, not of the reference files: a screen of
   `ScreenCaptureTests`, `admin-logout`; a class without its `CaptureTests`
   suffix, `AdminHome`; a theme; the CI compares all the others), the SonarQube
   Cloud analysis is handled, and the PR is marked « ready for review »
   (`codex-review-loop`).

A question of the user about this procedure is answered by quoting the
`.speckit/` sections above, never by inventing another way.
