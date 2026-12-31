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
3. **Create the validation page** (section below; not for a theme, which has
   its guide), then **ask for the validation**, in one message, as the first of
   these two sections prescribes:
   - the link of the page, which holds screen by screen what is new or changed,
     the state or case to observe, the address and the width where to observe
     it; and what does not change;
   - **every command**, complete and ready to copy, each in its own block, in
     the order the user runs them: `git pull` (scripts of `main`),
     `pwsh ./scripts/Start-Validation.ps1 -PullRequest <number>` (with
     `-Empty` when the screen needs it, `-PaleCoverSpotlight` when it is to be
     judged on the pale cover of the day in « La couverture du jour »),
     `pwsh ./scripts/Stop-Validation.ps1`.
     Never refer to an earlier message nor to the documentation.
   Then wait: nothing else on the chantier until the user answers.
4. **Each feedback** → arrives one at a time, while the user goes on judging:
   fixed in the draft PR (code, tests), pushed at once, then the page is updated
   with the new head commit (section below), and the commands given again.
   **No reference capture** in between: the capture failures of the CI on the
   draft are expected, and are not fixed until step 5.
5. **Explicit validation of a commit**, the one the user launched, which the
   message of the page names: never the pull request, nor the commits pushed
   since, which the user has probably not seen. When a later commit still has
   points to validate, which the message says, the validation is not over: wait
   for the next phase. Compare it with the head
   (`git diff <commit> <head>`): any difference visible on screen goes back to
   step 3. Otherwise → only then the reference
   captures of the screens the chantier changes are updated, in the themes
   that matter (`scripts/Test-Captures.ps1 -Update -Filter <name>`, which filters
   on the names of the tests, not of the reference files: a screen of
   `ScreenCaptureTests`, `admin-logout`; a class without its `CaptureTests`
   suffix, `AdminHome`; a theme; the CI compares all the others), the SonarQube
   Cloud analysis is handled, and the PR is marked « ready for review »
   (`codex-review-loop`).

## Validation page

`validation-page.html`, beside this file, is the same for every pull request;
what belongs to one is in `points.json`, published beside it:

```json
{ "pullRequest": 910, "title": "recherche avancée", "startOptions": "",
  "screens": [ { "title": "…", "where": "how to reach the screen", "path": "/",
    "points": [ { "id": "stable-id", "title": "…", "action": "À faire", "expected": "Vous devez voir",
                  "before": "optional", "themes": true, "since": "optional commit",
                  "changes": [ { "since": "commit", "expected": "…" } ] } ] } ] }
```

`startOptions` holds the options of `Start-Validation.ps1` (`-Empty`…); `themes`,
optional, adds a link per theme. Few points per screen, each a single thing to do
and to see, in plain French. The page presents each point as it is in the
commit the user launched: `since` is the commit that adds the point (none for a
point of the first listed commit); `changes`, oldest first, gives the fields
(`title`, `action`, `expected`, `before`) that a later commit makes different.
Never rewrite the text of a point for a new commit: add a change, since the user
may still be judging the earlier one.

- **Create**, with the tools of the `claude-artifacts` server: `publish_files`
  with the page as `index.html` and `points.json` (title « Validation PR
  <number> »), then `declare_capabilities` with `db`, `comments` and `assets`.
  The artifact is private; never share it.
- **List the commits** the user may have launched, in the document `run/commits`
  of the database (`db_write`): `{ "list": ["bf2e842"] }`, short hashes, oldest
  first. The user picks theirs in the page, which is locked without this list.
- **Receive**: a problem arrives as a comment, `[PR <n>, <commit>] <screen> /
  <point> (<id>) : <text> [captures : <asset ids>]`. Read each capture with
  `read_asset`, and answer in the thread. The state of every point is in the
  collection `points` (`db_list`), by commit: `{ "states": { "bf2e842": "ko" },
  "remarks": [ … ] }`, each `ok`, `ko`, `todo` or `fixed`, which holds until the
  next commit that has one; a point without a document has not been judged. The commit launched is in `run/current`.
- **After a fix is pushed**: at once, first add the new commit at the end of
  `run/commits`, never replacing the others; then mark the point, and every
  validated one the fix may have touched, by a `merge` (`db_write`) of
  `{ "states": { "<new commit>": "fixed" } }`, which leaves their state on the
  earlier commits. An open page follows without being reloaded. If the commit
  adds a point or changes what one says, publish `points.json` again, with
  `since` or `changes` naming it.
- **Delete** the artifact (`delete_artifact`, which the user confirms) once the
  pull request is merged or abandoned.

A question of the user about this procedure is answered by quoting the
`.speckit/` sections above, never by inventing another way.
