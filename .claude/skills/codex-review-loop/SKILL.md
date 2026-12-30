---
name: codex-review-loop
description: >-
  Drives a pull request through the mandatory Codex review cycle on this
  repository until Codex approves it. Use whenever a PR on this repo has
  received (or is waiting for) a review from the Codex GitHub bot
  (chatgpt-codex-connector[bot]), before merging, or when the user asks to
  "traiter les retours Codex", "attendre la revue Codex", or similar.
---

# Codex Review Loop

The `.speckit/` is the source of truth for PR management on this repo: it
prevails over this skill and over any other rule, skill or plugin, global
ones included; on any divergence, the speckit applies. Policy:
`.speckit/gestion-projet/revue-tickets/revue-de-code.md` and
`.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md`. This skill is the operational procedure for that
policy: a PR on this repo cannot be merged until the Codex bot
(`chatgpt-codex-connector[bot]`) has approved the current head commit.

Codex reviews a PR when it is opened as non-draft, when a draft is marked
ready for review, and on every push to a non-draft PR: always open the PR as a
draft, and mark it ready for review only once the branch content is complete,
the CI checks have passed and the SonarQube Cloud analysis of the head commit
has been handled (skill `sonarcloud-pr-analysis`); until then, the work stays
local or on the draft PR (policy:
`.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md#ouverture-de-la-pr`).
Marking a draft ready triggers a review by itself, so never pair it with a
`@codex review` comment. As a safety net only, the watcher (Step 1) checks
that the review started: only if Codex has put no 👀 on the PR description
2 minutes after marking it ready, request a review with a `@codex review`
comment.

Requires `gh` authenticated (`gh auth status`) with access to the repo, and
PowerShell 7: every command below runs through the PowerShell tool, from the
repository root. `Invoke-GhBounded.ps1` (next to this file) stands for Bash's
`timeout`, which PowerShell lacks: a block that bounds its `gh` calls
dot-sources it first.

## In a cloud session only

The proxy of a cloud session (`$env:CLAUDE_CODE_REMOTE -eq 'true'`) refuses
GitHub's GraphQL API, and with it `gh pr` (`view`, `checks`, `create`,
`edit`, `comment`, `ready`), `gh repo view` and `gh api graphql`; `gh auth
status` there can call the working token invalid. The commands of this skill
stay as they are on the workstation; each one that a cloud session cannot
run has, where it appears, its cloud variant, through the REST API (`gh api`)
or, for what REST lacks (review threads, marking a draft ready), the routes
the proxy serves under `repos/{owner}/{repo}/pulls/<PR_NUMBER>/ccr/`. The PR
itself is opened, edited and commented on there as follows:

```powershell
# cloud session only: open the PR, always as a draft
gh api 'repos/{owner}/{repo}/pulls' -f 'title=<TITLE>' -f 'head=<BRANCH>' -f 'base=main' `
  -F 'draft=true' -F 'body=@<BODY_FILE>' --jq '.number, .html_url'
# edit its description
gh api -X PATCH 'repos/{owner}/{repo}/pulls/<PR_NUMBER>' -F 'body=@<BODY_FILE>' --jq .html_url
# mark it ready for review (after the budget check below)
gh api -X POST 'repos/{owner}/{repo}/pulls/<PR_NUMBER>/ccr/ready_for_review'
# a top-level comment on the PR (a PR is an issue for this endpoint)
gh api 'repos/{owner}/{repo}/issues/<PR_NUMBER>/comments' -F 'body=@<BODY_FILE>' --jq '.created_at, .html_url'
```

## Codex budget cooldown — check before any trigger

Codex's usage has two quotas, shared by all PRs (policy:
`.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md#budget-de-codex-épuisé`):
one per **5-hour window**, which runs from the first overall use of Codex in
it, not from the first review of a given PR, and a **weekly** one, reset on
**Tuesday at 00:00**. Whether Codex reports an exhausted quota, and which one,
is unknown: its notices so far were a top-level comment, "You have reached your
Codex usage limits", that names no quota. So, before **every** act
that could trigger a review — creating a non-draft PR, marking a draft ready,
pushing to a non-draft PR, or posting any comment with an `@codex` mention
(Step 5 included) — run the check below. It reads the notices on every PR,
closed ones included, in one query:

- the last notice blocks for 5 hours; a review triggered meanwhile is refused
  **and restarts the 5-hour delay**, whichever PR triggers it;
- two successive notices of the current week 5 hours apart or more, with no
  sign of a Codex review since the first (no other Codex comment created or
  edited): the weekly quota is the exhausted one, which blocks until the next
  Tuesday.

```powershell
. .claude/skills/codex-review-loop/Invoke-GhBounded.ps1
$now = [DateTimeOffset]::UtcNow
$window = [timespan]::FromHours(5)
$paris = [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Paris')
$today = [TimeZoneInfo]::ConvertTime($now, $paris).Date
$tuesday = $today.AddDays(-(([int]$today.DayOfWeek + 5) % 7))
$weekStart, $weekEnd = $tuesday, $tuesday.AddDays(7) | ForEach-Object { [DateTimeOffset]::new($_, $paris.GetUtcOffset($_)) }
$since = (($now - $window), $weekStart | Sort-Object | Select-Object -First 1).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
# bound per policy « Calcul du délai maximal »: a week of comments, measured at 0.8 s, plus half
try {
  $comments = @(Invoke-GhBounded 1.2 'api', '--paginate', "repos/{owner}/{repo}/issues/comments?since=$since&per_page=100",
      '--jq', '.[]|select(.user.login=="chatgpt-codex-connector[bot]")|{created_at,updated_at,html_url,notice:(.body|test("usage limit";"i"))}' |
    ConvertFrom-Json | ForEach-Object {
      # explicit: ConvertFrom-Json only has -DateKind from PowerShell 7.5 on
      $_.created_at = [DateTimeOffset]$_.created_at; $_.updated_at = [DateTimeOffset]$_.updated_at; $_
    })
} catch { 'query failed: retry'; exit 1 }
$lastReview = $comments | Where-Object { -not $_.notice } | Sort-Object updated_at | Select-Object -Last 1
$notices = @($comments | Where-Object notice | Sort-Object created_at)
$unanswered = @($notices | Where-Object { $_.created_at -ge $weekStart -and (-not $lastReview -or $_.created_at -gt $lastReview.updated_at) })
$until = $null
if ($notices) { $until = $notices[-1].created_at + $window }
for ($i = 1; $i -lt $unanswered.Count; $i++) {
  if ($unanswered[$i].created_at - $unanswered[$i - 1].created_at -ge $window) { $until = $weekEnd }
}
if ($until -gt $now) {
  "blocked until $([TimeZoneInfo]::ConvertTime($until, $paris).ToString('yyyy-MM-dd HH:mm')) (Paris) — last notice: $($notices[-1].html_url)"
} elseif ($unanswered) {
  "read $($unanswered[-1].html_url): blocked until $($weekEnd.ToString('yyyy-MM-dd HH:mm')) (Paris) if it names the weekly quota, clear otherwise"
} else {
  "clear (no notice in force since $since)"
}
```

`blocked` → read the notice: if it names the exhausted quota, or its reset,
that prevails over the computed end. Do none of those acts: open the PR as a
draft (drafts are out of Codex's scope, so pushing to one is fine), keep
commits local or on a draft, and tell the user when the delay ends. A failed
query is not `clear`: retry. `read` → the 5 hours are over, but no review has
run since a notice of the week: only its text tells whether the weekly quota
is the exhausted one. `clear` does not prove that quota is left, since
Codex may stay silent: a review that does not start, even requested again, is
handled by Step 1. This check overrides every other step of this skill that
triggers Codex.

Placeholder convention below: `{owner}` / `{repo}` are literal — `gh api`
auto-expands them from the current repo in REST endpoint paths only. In
PowerShell, a path that holds them is always quoted: unquoted, PowerShell
reads `{owner}` as a script block, and `gh` fails ("parameter command has
already been specified"). Every
`<ANGLE_BRACKET>` placeholder (`<PR_NUMBER>`, `<COMMENT_ID>`, `<THREAD_ID>`)
is **not** auto-expanded anywhere (REST path, GraphQL body, or `-F`/`-f`
value) and must be substituted with a real value before running the
command.

## Loop

Repeat until Codex approves the current head commit (or the
signature-false-positive exit applies, see "Exit"):

```text
1. Wait for Codex on the current head commit (watcher, Step 1).
2. If Codex approved it (👍, or an approving receipt naming it) and CI has
   completed, stop — see "Exit".
3. Otherwise, for each unresolved review thread from Codex:
   a. Cross-check the finding (see "Cross-check" below). If valid,
      establish its root cause — which may lie outside the diff and outside
      the PR's objective — then confront the finding as a whole (what it
      raises, its cause and its fix) with the PR's objective (see "Scope"
      below).
   b. If the whole finding is within the PR's objective, or outside it but
      within reach and reasonable: fix it at the root (never a band-aid), in
      one dedicated commit. Only if this PR really cannot carry the fix: defer
      it (ticket, or note in the implementation plan — see "Scope") — never
      patched over in this PR.
4. If any fix commits were made, push them — do not reply to or resolve any
   thread until the push has succeeded.
5. For each thread processed in step 3 (i.e. steps a/b):
   c. Reply to the thread (fix applied, fix deferred with its ticket or plan note, or
      justified rejection), rate the Codex comment (👍/👎).
   d. Resolve the thread.
6. If commits were pushed, go to 1 (Codex re-reviews automatically).
```

**Codex approves the head commit in one of two ways** (policy:
`.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md`), often without posting any review:

- the **👍 reaction** on the PR description — it names no commit, so the
  watcher ties it to the head through the review's course (trigger time, head
  unchanged, no older review still running);
- an **approving receipt**: a top-level comment marked
  `<!-- codex-review-receipt:v1 -->` that reads "Codex Review: Didn't find any
  major issues" and whose `**Reviewed commit:**` (an abbreviated SHA) is a
  prefix of the head SHA. A receipt naming an older commit approves nothing.

The watcher (Step 1) checks for both every cycle.

### Watching (mandatory, applies to every step that waits)

Nothing notifies the session when Codex approves (bare 👍, and the approving
receipt is not systematic), so waiting is done by a **live watcher**, never by
intention. Rules (policy: `.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md#cycle`, «
Surveillance
active obligatoire »):

- **One background watcher per PR** (`run_in_background`), never one script
  shared by several PRs: a shared script exits on the first PR's signal and
  silently stops watching the others.
- It exits only on a terminal state of **its** PR: new feedback from Codex
  (review, inline or top-level comment other than an approving receipt for the
  head or the "Codex Review Summary" table), PR merged/closed, approval of the head — the 👍 from
  `chatgpt-codex-connector[bot]` dated after `<LAST_TRIGGER_AT>`, or an
  approving receipt naming the head — once every CI check has completed — at least one check registered, an empty rollup being
  CI not started (the merge needs both) —, a change of the PR's head commit,
  the end of a Codex review started before `<LAST_TRIGGER_AT>` (it keeps
  watching while that review runs; its verdict is about an older head, so
  its 👍 never counts as approval), GitHub queries failing 5 times in a
  row, a review not started — no 👀 2 minutes after
  `<LAST_TRIGGER_AT>` —, a stuck Codex — no verdict 10 minutes after the 👀
  that started the review (policy:
  `.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md#cycle`, « Revue non démarrée », « Codex
  bloqué ») —, or timeout (18 minutes, e.g. CI never completing after an
  approval). The timeout follows the policy's computation
  (`.speckit/gestion-projet/gouvernance/regles-de-travail-de-l-agent.md`,
  « Calcul du délai maximal »): the longest legitimate wait is 12 minutes —
  a review starts within 2 minutes of its trigger and concludes within 10,
  while the CI, started by the same trigger, runs in parallel and takes 6 to
  10 minutes —, plus at most half of it. Reaching it means something is
  wrong. Re-derive it whenever those durations change. It prints why
  (`exit: …`) and the final CI conclusions.
- Any other top-level Codex comment (e.g. "You have reached your Codex usage
  limits", which no review follows; a receipt naming an older commit) only
  hands control back so it gets read — except the "Codex Review Summary"
  table, which the watcher ignores (below); it
  is **never** an approval — only the 👍 and the approving receipt naming the
  head are.
- Never say "I'm watching" without a running watcher, and never end a turn
  with a pending PR that has none. A suspended PR — Codex usage limit, a
  review still not started or stuck after a new review request, timeout, or
  GitHub queries that keep failing (see Step 1) — is not pending:
  it gets no watcher. When a watcher ends: handle the state, then **re-arm**
  one for every PR still pending before handing back, with `-HandledUntil`
  set to the time the event was handled and `-LastTriggerAt` unchanged unless
  a new trigger was made.

The watcher is `Watch-CodexReview.ps1`, next to this file. Its two time
thresholds are separate parameters, because a 👍 is a *state* and a review or
a comment is an *event*; moving one never moves the other:

- `-LastTriggerAt`: the push of the head commit, the PR's opening as non-draft
  or its marking as ready for review, or the last `@codex review` comment
  (Step 5), its `created_at`. A 👍 dated after it approves the current head,
  and stays true. It changes **only with a new trigger**.
- `-HandledUntil`: Codex events (reviews, comments) older than this were
  already handled. Omitted, it is `-LastTriggerAt`. When re-arming without a
  new trigger (e.g. after reading feedback with nothing to fix while the 👍 or
  CI is still awaited), pass the time you finished handling, and keep
  `-LastTriggerAt` as it was: moving it too would discard a 👍 Codex already
  gave, and an unchanged `-HandledUntil` would end every new watcher at once on
  the same event.
- `-HeadSha`: the PR's head commit at `-LastTriggerAt`
  (`gh pr view <PR_NUMBER> --json headRefOid -q .headRefOid`; cloud session:
  `gh api 'repos/{owner}/{repo}/pulls/<PR_NUMBER>' --jq .head.sha`).
- `-HeadAt`: when `-HeadSha` was first submitted to Codex: its push, the PR's
  opening as non-draft or its marking as ready for review. Omitted, it is
  `-LastTriggerAt`; after a `@codex review` on the same head (Step 1, a review
  not started or a stuck Codex; Step 5), pass the original one, which the
  request keeps.

```powershell
# first watch after a trigger
pwsh -File .claude/skills/codex-review-loop/Watch-CodexReview.ps1 -PullRequest <PR_NUMBER> `
  -LastTriggerAt <LAST_TRIGGER_AT> -HeadSha <HEAD_SHA>
# re-arm after handled feedback, no new trigger: only -HandledUntil moves
pwsh -File .claude/skills/codex-review-loop/Watch-CodexReview.ps1 -PullRequest <PR_NUMBER> `
  -LastTriggerAt <LAST_TRIGGER_AT> -HeadSha <HEAD_SHA> -HandledUntil <HANDLED_UNTIL>
```

The "Codex Review Summary" table — one top-level comment per PR, marked
`<!-- codex-pull-request-review-summary -->`, created at its first review and
then edited in place to report its progress ("Running", "Completed") — asks
for nothing: the watcher ignores it. Codex's findings come as a review, inline
comments or another top-level comment, which all end the watcher.

### Step 1 — Wait for Codex

Codex reacts with 👀 within seconds; within a few minutes it either approves
the head commit — with a bare 👍, or with an approving receipt naming it,
often without posting any review — or posts a review with findings. So never wait for a review to appear: run the watcher
above, `<LAST_TRIGGER_AT>` being the push just made (Step 3), the PR's
opening as non-draft or its marking as ready for review, or, on a cycle
entered from Step 5 without a new push, the `@codex review` comment's
`created_at`. Then act on its exit reason:

- `approved, CI done` → "Exit" (if a CI check failed, handle it first: the
  merge needs it green).
- `new Codex feedback` → if it opened review threads: Step 2. Anything else
  (a top-level comment, or a review without threads): read it. A usage-limit
  message **suspends** the PR: no review is coming until Codex's budget is
  back, so tell the user and stop — no watcher, and no `@codex review`, which
  would be refused and restart the 5-hour cooldown (see "Codex budget
  cooldown"); resume only when the user asks, once the cooldown is over. Feedback
  reporting nothing to fix: re-arm with `-HandledUntil` set to now,
  `-LastTriggerAt` unchanged, and keep waiting for the approval — never answer it with `@codex review`, which would pay
  for a needless extra review.
- `head changed` (someone pushed) → re-arm with that push as the new
  `-LastTriggerAt`, and the new head as `-HeadSha` (`-HeadAt` and
  `-HandledUntil` omitted).
- `earlier review ended` (a push landed while Codex was reviewing an older
  head; the watcher waited for that review to finish) → request a review of
  the current head with a top-level `@codex review` comment and re-arm with
  that comment as `-LastTriggerAt`, keeping `-HeadAt`: Codex does not start a new review on its own for a
  push made during one. If that older review left feedback instead, the
  watcher exits on `new Codex feedback`: handle it (Step 2) first.
- `PR MERGED` / `PR CLOSED` → tell the user and stop.
- `review not started` (no 👀 2 minutes after the trigger) or
  `Codex stuck` (no verdict 10 minutes after the 👀) → if the trigger was not
  already a request made for one of these reasons, run the budget check,
  request a review of the head with a top-level `@codex review` comment and
  re-arm with that comment as `-LastTriggerAt`, keeping `-HeadAt` (the head is the
  same: a 👀 the stuck review left is that of the head). If it was, the PR is **suspended**
  (below); for a review not started, tell the user that a Codex quota may be
  exhausted, never that it is, and when each is reset at the latest (5 hours,
  next Tuesday 00:00).
- `timeout` (e.g. Codex approved but CI never completed),
  `GitHub queries keep failing`, or a suspended PR → tell the user and stop,
  with no watcher (a new one would only wait in vain); resume only when the
  user asks.

A PR can carry a stale 👍 from an earlier head, or a 👍/comment/review from a
human or an unrelated bot whose login happens to contain "codex" (a
collaborator called e.g. `codex-fan`, or another integration). The watcher
handles the first case (trigger time, head commit, review started before the
trigger), and every identity check in
this skill — the watcher's queries and the thread filter in Step 2 —
matches the **exact** bot login rather than a substring, so none of them can
be satisfied by an unrelated account. The exact string differs by API: REST
endpoints (reviews, reactions, comments — used by the watcher) report bot
accounts as `chatgpt-codex-connector[bot]`, the login named in
`.speckit/gestion-projet/`; GraphQL's `author.login` on review thread
comments (Step 2) reports the same bot without the `[bot]` suffix, as
`chatgpt-codex-connector` — a documented inconsistency between GitHub's REST
and GraphQL representations of App bots, confirmed against this PR's live
data.

### Step 2 — List threads and make fixes

List review threads and their resolution state:

```powershell
gh api graphql -f query='
query{
  repository(owner:"<OWNER>",name:"<REPO>"){
    pullRequest(number:<PR_NUMBER>){
      reviewThreads(first:100){
        pageInfo{ hasNextPage endCursor }
        nodes{
          id
          isResolved
          comments(first:1){
            nodes{ databaseId author{login} body path line startLine diffHunk }
          }
        }
      }
    }
  }
}'
```

(`<OWNER>`/`<REPO>` can be read from `gh repo view --json owner,name`.)

**Cloud session** (GraphQL refused): the proxy's route gives each thread its
state and the ids of its comments, the first one read through REST; it
replaces the query above and the login filter below, applied here on the
REST login:

```powershell
$threads = gh api 'repos/{owner}/{repo}/pulls/<PR_NUMBER>/ccr/review_threads' | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw 'query failed: retry' }
foreach ($thread in @($threads | Where-Object { -not $_.resolved })) {
  $first = gh api "repos/{owner}/{repo}/pulls/comments/$($thread.comment_ids[0])" | ConvertFrom-Json
  if ($LASTEXITCODE -ne 0) { throw 'query failed: retry' }
  if ($first.user.login -ceq 'chatgpt-codex-connector[bot]') {
    $first | Select-Object id, path, line, original_line, body, diff_hunk
  }
}
```

There, `<COMMENT_ID>` and `<THREAD_ID>` are both the first comment's `id`:
the proxy resolves a thread by it (Step 4).
`reviewThreads` is capped at 100 per page. If `pageInfo.hasNextPage` is
`true`, re-run the query with `reviewThreads(first:100, after:"<endCursor>")`
and merge every page's `nodes` before filtering — otherwise threads beyond
the first 100 are silently skipped.

Filter to threads where `isResolved == false` and the first comment's
`author.login` is exactly `chatgpt-codex-connector` (see the login-format
note under Step 1 for why this differs from the REST-reported
`chatgpt-codex-connector[bot]`). An unrelated reviewer or bot whose login
merely contains "codex" must not match here: Step 4 replies to and resolves
every thread this filter selects, so a false match would auto-resolve a
non-Codex reviewer's actual feedback.

For each such thread, `path`/`line`/`diffHunk` locate the finding in the diff
when the comment `body` doesn't repeat it.

**a. Cross-check** — never apply a finding blindly, and never take it at face
value just because it sounds plausible. Codex reviews the diff only: it knows
neither the project context (`.speckit/`, architecture, settled choices) nor
the PR's objective, so its findings are indications to confront with both —
never instructions to follow to the letter. Codex can go very deep into detail;
depth alone is not validity. The bar is a **user-proof** application, not
code that survives every theoretical or adversarial twist.

- Does it contradict or align with `.speckit/` (functional rules, data
  model, technical constraints, project governance)?
- Is it factually correct (Codex can hallucinate; verify against the real
  diff/code)? **If the finding makes a claim about a command, API, or tool
  behavior, that claim must be tested empirically (run it) or checked against
  its official documentation — never accepted on reasoning alone.** A wrong
  fix to a wrong finding just produces another finding next cycle.
- **Is the scenario possible in this app's real context?** Reject findings
  whose premise requires misuse, impossible inputs, or execution paths that
  users (or this app's legitimate callers) cannot reach. The code is
  application-scoped — not a public or shared library — so do not harden for
  reuse, arbitrary embedding, or abuse outside the app's threat model and UX.
- **Is the scenario user-relevant?** Legitimate user mistakes, confusing
  flows, and real integration boundaries count; hypothetical edge cases that
  only matter if someone deliberately misuses or "breaks" the API do not.
- Does the fix's cost (complexity, readability, time) justify the benefit?

When rejecting a finding on these grounds, state clearly in the Step 4 reply
*why* the scenario is out of scope (not possible, not user-relevant, or
disproportionate) — not merely "won't fix".

**Scope** — mandatory once a finding is judged valid and its root cause
established (policy:
`.speckit/gestion-projet/revue-tickets/revue-codex-bloquante.md#traiter-un-retour`,
steps 2–3): Codex does not know the PR's objective, so a valid finding is not
automatically fixed in this PR. What is confronted with the objective is the
**finding as a whole** — what it raises, its root cause and its fix — not
the flagged lines: a symptom inside the diff can come from a cause, or call
for a fix, outside the PR's scope.

- **Whole finding within the PR's objective**: fix it here (step b).
- **Outside it** — by what it raises, its cause or its fix — even when the
  symptom is in the diff: still **fix it here** whenever the fix is within
  reach and stays reasonable, even a little outside the PR's objective, and
  say so in the PR description (policy:
  `.speckit/gestion-projet/revue-tickets/issues.md#décision-de-créer-un-ticket`).
  Defer it only when this PR really cannot carry it: a fix too big for it, a
  decision that belongs to the user, or an unmet dependency. A deferred fix is
  never lost, and never replaced by a local patch in this PR that leaves the
  cause in place. Where it is traced depends on the phase of the
  implementation plan (`.speckit/suivi-implementation/`) it belongs to:
  - **already finished phase**: a ticket;
  - **phase already broken down into work items**: the open ticket of the
    work item it belongs to, or else a new ticket;
  - **phase not yet broken down**: no ticket — add a note on that phase in
    `suivi-implementation/`, so the point is planned when the phase is
    broken down.
- A deferred finding is still a valid one: rate it 👍, and reply with the
  ticket or plan note that carries its fix.

Codex reviews the diff, so its findings are naturally scoped to the lines it
looked at — but the same class of mistake often recurs elsewhere in the same
file (e.g. the same command pattern reused with a different endpoint). Before
fixing, scan the whole file/scope for other instances of the same issue, not
just the one flagged. Fixing only the exact spot Codex pointed at, while an
identical problem remains a few lines away, guarantees another round trip.

That scan finds *other instances of the same surface pattern*, which is not
the same question as *why the pattern exists at all*. Before writing the
fix, ask whether the finding is a symptom of a broader design weakness
rather than an isolated mistake — e.g. repeated identity-matching bugs across
a file may mean the design lacks a single source of truth for "is this
Codex", not just several places that each need their string tightened. A
locally-correct patch that leaves that weakness in place is a band-aid: it
satisfies this one finding while leaving the file structurally prone to
producing the next one. When the fix is only a band-aid, prefer addressing
the underlying weakness directly (e.g. factor the repeated check into one
place referenced everywhere, or restructure the flawed step), even if that
means a larger change than the finding alone would suggest.

**b. If the finding is valid and, as a whole, within the PR's objective — or
outside it but within reach and reasonable** (see "Scope"), fix it — and every other instance of the same
underlying issue found by the scan above, and the deeper weakness if one was
identified — in one dedicated commit per underlying finding (do not batch
multiple *unrelated* findings into one commit, but do not split one finding's
holistic fix across several either). Keep track of each thread's
`<COMMENT_ID>` / `<THREAD_ID>` (from Step 2's query) and its outcome (fixed,
with which commit — deferred, with which ticket or plan note — or rejected, with why) for
Step 4. Do **not** reply to or
resolve threads yet.

### Step 3 — Push, before any reply or resolution

Never push while a Codex review is running — its 👀 is on the PR:

```powershell
# same all-page counting as the watcher; the exit code is checked, so that a
# failed query fails the command instead of printing a misleading 0
$eyes = gh api --paginate 'repos/{owner}/{repo}/issues/<PR_NUMBER>/reactions?per_page=100' `
  --jq '.[]|select(.content=="eyes" and .user.login=="chatgpt-codex-connector[bot]")'
if ($LASTEXITCODE -ne 0) { throw 'query failed: retry' }
@($eyes).Count
```

If the command fails, whether a review is running is unknown: do not push,
retry the check.

If this is `> 0`, wait for the verdict first (watcher): a push made during a
review gets no review of its own, and the 👍 that ends the running review
would wrongly look like an approval of the new head.

Nor while the Codex budget cooldown is running (see "Codex budget cooldown").

If any fix commits were made in Step 2, push them now, and confirm the push
succeeded (e.g. check the command's exit status and that the remote ref
advanced) before moving on. If a dedicated fix commit exists locally but the
push is rejected or interrupted (branch advanced remotely, credentials or
network failure, etc.), replying to and resolving the corresponding thread
next would close the conversation on the remote PR while the fix is not
actually present there. So: resolve the push failure (retry, rebase, etc.)
and confirm success before proceeding to Step 4 — never reply to or resolve a
thread on the strength of a commit that isn't confirmed pushed.

### Step 4 — Reply and resolve

For each thread identified in Step 2:

**c. Reply to the thread** — always, whether accepted, deferred or rejected
(`<COMMENT_ID>` is the `databaseId` of the thread's first comment, from
Step 2's query):

```powershell
# single-quoted here-string: backticks and $ in the reply stay literal
$body = @'
<reply: what was fixed, which ticket or plan note carries the deferred fix, or why the finding was rejected>
'@
gh api 'repos/{owner}/{repo}/pulls/<PR_NUMBER>/comments/<COMMENT_ID>/replies' -f "body=$body"
```

Never write the literal text `@codex` inside this reply. Per Codex's GitHub
integration, any `@codex` mention followed by anything other than exactly
`review` starts a cloud task using the PR as context (i.e. an unwanted fix
attempt) — only the dedicated top-level PR comment in Step 5, containing
exactly `@codex review` and nothing else, should ever contain that mention.
The same holds for the PR description and every other comment, even when the
mention is quoted, in backticks or used to describe a rule: search each text
for it (`Select-String`) right before `gh pr create` / `gh pr edit` / `gh pr comment` / `gh api`
(in a cloud session, their `gh api` variants: "In a cloud session only").
In chat with the user, never type it either (policy:
`.speckit/gestion-projet/gouvernance/budget-ia.md`, « Mention de Codex »).

**c'. Rate Codex's comment** — always, as Codex asks in every comment: 👍
(`+1`) if the finding was useful, 👎 (`-1`) if not:

```powershell
gh api 'repos/{owner}/{repo}/pulls/comments/<COMMENT_ID>/reactions' -f 'content=+1'
```

**d. Resolve the thread**, once its reply is posted:

```powershell
gh api graphql -f query='
mutation{
  resolveReviewThread(input:{threadId:"<THREAD_ID>"}){ thread{ isResolved } }
}'
```

(`<THREAD_ID>` is the thread's `id` — the opaque GraphQL node id from Step 2,
not the comment's `databaseId`.)

Cloud session (GraphQL refused), with the first comment's `id` from Step 2:

```powershell
gh api -X POST 'repos/{owner}/{repo}/pulls/<PR_NUMBER>/ccr/comments/<THREAD_ID>/resolve'
```

### Step 5 — Loop or request re-review

If fix commits were made (and pushed in Step 3), return to Step 1: Codex
re-reviews automatically on new commits pushed to the PR branch.

If no fix commit was made in this cycle — every finding was rejected or deferred, all
threads were already resolved, or Step 2 found no unresolved Codex thread at
all (yet Step 1 still found no approval) — Codex will **not** re-review on
its own: replying to and resolving threads doesn't trigger it, only a new
commit or an explicit request does. In every one of these cases, post a PR
comment containing exactly `@codex review` to request a fresh pass, record
that comment's `created_at` as the new `-LastTriggerAt` (Step 1 needs it
to recognize the next review as actually new, rather than re-matching the
same review this cycle already found insufficient), keep `-HeadAt` (the head
is unchanged), then return to Step 1.
If that still produces no new review and nothing changed, stop and report
the situation to the user instead of looping forever.

**Signature false positive.** Codex may report unsigned commits. If GitHub
shows the commits as "Verified", it is a false positive: handle it like any
rejected finding (justified reply, 👎, resolve), consider that Codex has
nothing else to report, and request a fresh pass with `@codex review`. At most
**3** such requests: if Codex still raises only that same false positive, with
no other comment, see "Exit".

### Exit

The Codex gate is satisfied once Codex has approved the current head commit
(👍, or an approving receipt naming it). Merging still requires the CI checks to also pass (see
`.speckit/gestion-projet/revue-tickets/regle-de-merge-non-regression-porte-de-qualite-et-revue-codex-obligatoires.md`).

Exception: after 3 requests where Codex repeated only a verified signature
false positive (see Step 5) with no other comment, the PR is considered
validated by Codex even without an approval.
