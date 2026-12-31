---
name: chantiers-paralleles
description: >-
  Runs a batch of chantiers in parallel on this repository, each in its own
  session, in the cloud first or else on the machine, to complete the current
  milestone first: picks them
  among all its open tickets (within the user's scope, if any) in the order of
  priority of the .speckit, the current milestone's tickets first, linking tickets on close subjects into one chantier,
  briefs each session with what is specific to the batch only, never how to
  do its work, relays the user's instructions to the sessions, evaluates the
  resources of the machine before each
  launch, starts a session per chantier and starts the next one each time a
  pull request of the batch is merged. Use when the user asks to run the next
  chantiers « en parallèle » / « en // », to launch a batch of chantiers, asks
  for the next chantier (« chantier suivant », a batch of one chantier), or
  when a session of a running batch reports a merge.
---

# Chantiers en parallèle

The `.speckit/` is the source of truth:
`.speckit/gestion-projet/gouvernance/chantiers-en-parallele.md`, and
`.speckit/gestion-projet/gouvernance/sessions-d-un-lot.md` for what the
sessions do in their own right. **Read them again, in full, before step 1**:
this skill only orders its steps and gives the
commands, it adds no rule. This session is the **orchestrator**: it
chooses, measures, launches and reports. It **orchestrates, it does not stand
in for the sessions**: what belongs to a chantier's session (code, heavy
runs, analysis of its test results, actions on its pull request: review,
merge, closing, questions to the user) is done by that session. It forwards
to that session a question of the user about the chantier (`SendMessage`);
when a session waits for the user, it tells the user which one, and never
asks nor sums up the question in its place. It **never** runs the treatment
of a harness itself, whichever harnesses are due (below).

A request for **the next chantier**, singular (« chantier suivant »), is a
**batch of one chantier**: this session is its orchestrator, the number of
chantiers of the batch is one (never ask it), and every other rule of a
batch applies, harnesses included.

The orchestrator **never commits**, so it has **no branch and no worktree**:
it works from the main checkout, read-only (`gh`, `git fetch`,
`git worktree list`) apart from fast-forwarding it to `origin/main` after
each merge of a session (step 4), and never runs `git switch` there, other
sessions using it. If this session was opened in a worktree (`git rev-parse --show-toplevel`
under `.claude/worktrees/`), say so to the user in your first message; when
the session is archived, its worktree and branch are removed like a
chantier's (step 4, cleanup).

A batch serves to **complete the current milestone first**: the current
milestone has priority, it is not exclusive. Its chantiers are chosen among
all the open tickets, that milestone's tickets before the others (step 2.2). The user may also **restrict the candidates to a scope** (a list
of tickets, a label, a screen, a part of the plan…): take the latest scope the
user gave in this conversation; only the tickets within it are candidates.

## 1. The batch

- A batch is **always run in parallel**, never one chantier after the other
  by choice: **on the machine, 3 at once at most**, the harness sessions
  included (below), fewer only when the resources (step 2.3)
  or a dependency between chantiers require it. **In the cloud, no maximum**
  (« Aucun maximum dans le cloud » of the concept), wherever the
  orchestrator itself runs: each session there has its own container, so none
  waits for a place; launch every due harness session and every chantier meant for the cloud together, except those that
  independence or a dependency holds back (step 2.2), launched as soon as the
  merge they wait for is done. Never ask the user how many
  at once. Keeping that maximum is **your** responsibility, however a
  session starts (launched by you, or by the user from one of your
  proposals): never propose more sessions than there are free places, and
  as soon as you find the limit exceeded, bring the batch back within it
  yourself. All that is said below of places holds on the machine only.
- The user gives the **number of chantiers** of the batch; never assume it.
  If never given, ask for it **only after** step 2.2: once every candidate is
  identified and ranked (dependencies and independence checked), present the
  ranked candidates and the dropped ones, then ask how many chantiers the
  batch counts — never before, the user deciding from that ranking. **Once
  the user has settled it, it does not change** and you never ask again:
  nothing that happens during the batch (a chantier split, a ticket created,
  a harness) modifies it; only the user may, on their own initiative.
- **A chantier split afterwards is a chantier made lighter**, not replaced: it
  keeps its place in the batch and still counts for one, reduced to the
  sub-ticket carried out first. The other sub-tickets **never** take its
  place nor add to the number of the batch: they only become potential
  chantiers, candidates like any open ticket (step 2.2).
- Count the places taken: a chantier whose pull request is not merged yet,
  and each harness session until every harness given to it is done (its
  pull request merged included). A harness never counts in the number of
  chantiers of the batch (below), but its session takes a place.
- Give a sub-ticket (the one the lighter chantier is reduced to, or one
  chosen later) to the session that split its ticket only if that session's
  context suits it (what it knows serves the sub-ticket, and its conversation
  is not too loaded to carry it end to end — read it with `get_session` /
  `list_events`): then send it the brief with `SendMessage`. Otherwise start a
  new session (step 3).

## Harnesses: never counted as chantiers, run as one

The harnesses due when work resumes (`harnais-a-la-reprise-du-travail.md`:
version survey, quality, ergonomics, documentation and consumption
treatments) are
handled during the batch, but are **not counted as chantiers of the batch**:
never in the order of priority, never counted in the number of chantiers the
user set. They are **run as a chantier**, though: each harness session
**takes one of the places** of the chantiers run at once — it counts in the
maximum of 3, from its launch until every harness given to it is done, its
pull request merged included; once freed, its place is filled like a
chantier's.

- **Checked once for the batch, by the orchestrator alone**, at its start:
  read each tracking ticket (labels `security-audit`, `quality-audit`,
  `ergonomy-audit`, `documentation-audit`, `consumption-audit`, each with
  `harness`) and decide from `harnais-a-la-reprise-du-travail.md` which are
  due. **Never run a harness treatment yourself**, even for a batch of one
  chantier, and all the less when harnesses of different natures are due.
  **Never group them all in one session**:
  - **one session per harness that may have to modify the repository**,
    through the pull request it opens itself (below: version survey,
    quality, documentation and consumption treatments), even if its
    treatment ends with no pull request; title `Harnais <harness> <week or
    date>`;
  - **one single session for the harnesses that only catalogue the problems
    they identify as tickets**, without modifying the repository (ergonomics
    check); title `Harnais tickets <week or date>`.

  Each is launched like a chantier's (step 3, resources evaluated, in one of
  the places). **Harness sessions take the free places first**, at the start
  of the batch and at every freed place: launch the due harness sessions
  still waiting for a place, then the chantiers; its brief names the harnesses given to it and is otherwise a
  chantier's brief (step 3); no chantier session checks or runs them.
- **A pull request opened by a harness itself** (monthly or security version
  bump, corrections of the quality, documentation or consumption
  treatment), with no ticket of its own, is part of that harness: its
  session carries it to the merge; it is not a
  chantier of the batch. It counts for the **independence** of the chantiers
  (step 2.2): a chantier touching the same files waits for its merge.
- **Follow-up tickets**: each harness session follows the rule on creating
  tickets (`.speckit/gestion-projet/revue-tickets/issues.md`, « Décision de
  créer un ticket »): what a harness treatment can fix is fixed in its pull
  request. What it does open as a ticket (consistency gap, the check having
  no pull request; major version bump of the stack, its review of the
  existing code included; improvement too big for a bump's pull request;
  deferred quality entry) is a ticket like any other: a candidate like any
  open ticket.
- Besides its place, its heavy runs count in the resources (step 2.3) like
  any session's.

## 2. Before each launch — every time, never reused

1. **Tickets and pull requests, now**:

   ```bash
   gh issue list --state open --limit 200 --json number,title,milestone,labels
   gh pr list --state open --json number,title,isDraft,headRefName,labels
   ```

   In a cloud session (`CLAUDE_CODE_REMOTE=true`), whose proxy refuses
   GraphQL, hence `gh issue` and `gh pr`, the same through REST (pages read
   one by one, `--paginate` being able to stop after the first; the issues
   endpoint also returns the pull requests, left out here):

   ```bash
   for page in $(seq 1 20); do
     out=$(gh api "repos/Tetram76/bdtheque-claude/issues?state=open&per_page=100&page=$page" \
       --jq 'length, (.[]|select(.pull_request == null)|"#\(.number) \(.title) [\(.milestone.title // "no milestone")] \([.labels[].name]|join(","))")') \
       || { echo 'query failed: retry'; break; }
     printf '%s\n' "$out" | tail -n +2
     [ "$(printf '%s\n' "$out" | head -n 1)" -lt 100 ] && break
   done
   gh api 'repos/Tetram76/bdtheque-claude/pulls?state=open&per_page=100' \
     --jq '.[]|"#\(.number) draft=\(.draft) \(.head.ref) \(.title) \([.labels[].name]|join(","))"'
   ```

   **Tickets created by the sessions of the batch** — the orchestrator never
   relies on a note alone to know them; it reads them on GitHub:
   - the sub-tickets of every ticket of the batch, launched or not:
     `gh api repos/Tetram76/bdtheque-claude/issues/<n>/sub_issues --jq '.[] | "#\(.number) \(.state) \(.title)"'`;
   - the tickets opened since the batch started (a problem a session
     reported, a review point deferred to a ticket):
     `gh issue list --state open --search "created:>=<start date of the batch>" --json number,title,milestone`
     (cloud session: `gh api -X GET search/issues -f q='repo:Tetram76/bdtheque-claude is:issue is:open created:>=<start date of the batch>' -f per_page=100 --jq '.items[]|"#\(.number) \(.title) [\(.milestone.title // "no milestone")]"'`).

   Each of them is only a candidate of step 2, like any other ticket (except
   the sub-ticket a split chantier is reduced to, already in the batch, step
   1): none changes the number of chantiers of the batch.
2. **Candidates**: open tickets only, none invented; drop those already in
   progress (a pull request, a session of the batch), except a chantier on
   stand-by (label `needs-local`): its open pull request does not make it in
   progress, it is the first candidate when you can start a session on
   the machine, and is not one otherwise. A sub-ticket ranks as
   its parent ticket would (a sub-ticket of a plan ticket is a plan
   chantier) and depends on the sub-tickets its parent orders before it.
   Order them:
   chantiers on stand-by, any milestone (a chantier begun is finished before
   another is started) → CI stabilization (a flaky test, an intermittent failure — not an
   optimization, any milestone) → plan of
   `.speckit/suivi-implementation/` **in** the milestone of the next version →
   the other tickets of that milestone → plan chantiers outside that milestone
   (another milestone or none) → the other tickets outside it. The current
   milestone has priority, it is not exclusive: a ticket outside it is a
   candidate like any open ticket, planned the same way, **after** those of
   the current milestone. A harness is never a candidate (above).

   **Scope of the user**, if given: keep only the tickets within it, and the
   sub-tickets of those tickets. It adds to the criteria above and to the
   checks below, never lifts them, except for the tickets the user names
   explicitly. A ticket created during the batch outside the scope is not a
   candidate. When the extent of the scope is ambiguous, ask the user before
   ranking.

   Then, **for each candidate you consider, in that order, you check yourself
   both conditions below** — never one without the other, never left to the
   chantier's session or to the user. Read the **whole body** of the ticket,
   and its line in `.speckit/suivi-implementation/` with the paragraph that
   introduces it when it is a plan ticket:
   - **Independence**: it does not touch the same files as a chantier in
     progress, or as the open pull request of a harness (same screen, theme,
     workflow, test base).
   - **Dependencies**: every precondition that the ticket or its plan line
     sets is met. A dependency is **any** precondition, not only another
     chantier: a prerequisite ticket not merged yet, a sub-ticket its parent
     orders before it, a published version, a production deployment
     (`.speckit/journal-evenements.md`), a calendar (« sans objet avant… »,
     « à réaliser avant… », a « Calendrier » section). A ticket with an unmet
     precondition is **not a candidate**, whatever its rank, even when the
     plan lists it (e.g. #267, « sans objet avant la première mise en
     production »).

   Drop each candidate that fails either check, and go on to the next one.

   **Linked tickets**: among the candidates kept, you may link tickets on
   close subjects into **one chantier** — overlapping tickets (same files,
   same component) are good ones to link, instead of dropping one for
   independence until the other is merged. For a group:
   - check independence (against the chantiers in progress and a harness
     pull request) and dependencies for **each** of its tickets, not only
     one: a ticket failing either check is not a candidate and joins no
     group;
   - keep the **volume of changes** of the group « raisonnable »: its pull
     request stays contained enough to be reviewed and validated in one go —
     it may carry more changes than a single ticket, never so much that its
     review or functional validation gets hard; a group that would exceed it
     is reduced, the tickets taken out staying chantiers of their own;
   - its single pull request **fully handles each** of its tickets, as if
     each had its own pull request — a derogation to « un ticket, une PR »
     the user wants: no reference ticket, no associated ticket; the pull
     request cites every ticket with a closing keyword, and each is closed,
     commented and locked at the merge (`suivi-par-tickets.md`, tickets
     reliés; `lien-entre-pull-requests-et-issues.md`);
   - it is one chantier: one session, one place, one in the number of the
     batch, ranked as the best ranked of its tickets.
   **Environment of each session** (« Environnement d'une session » of the
   concept), chantier or harness: you choose it, never the user. **Cloud
   first**; the machine only when the chantier depends on something a
   limitation of the cloud environment prevents (security, tools, access…).
   These limitations change over time: check them now, against what the
   ticket requires (official documentation of the cloud environments of
   Claude Code, configuration of the environment, recent finding of a cloud
   session), never from memory nor from an earlier choice. A limitation the
   chantier does not meet, or that the repository already works around in the
   cloud, is no reason to use the machine; neither is the functional
   validation. The maximum of 3 still holds for the sessions of the machine.

   **Never propose a chantier you will not be able to start** (« Seulement ce
   que l'orchestrateur pourra lancer » of the concept): establish the
   environment of each candidate before presenting any ranking or selection.
   When you run in a cloud session, a chantier that depends on the machine is
   not a candidate: it appears only among the dropped ones, with the
   limitation. Waiting for a free place on the machine drops nothing.
3. **Resources, now**, for the sessions meant for the machine, every command
   bounded in time. On the user's Windows
   machine (PowerShell):

   ```powershell
   $os = Get-CimInstance Win32_OperatingSystem
   "RAM free GB: $([math]::Round($os.FreePhysicalMemory/1MB,1))"
   "CPU load %: $((Get-CimInstance Win32_Processor | Measure-Object LoadPercentage -Average).Average)"
   Get-PSDrive -PSProvider FileSystem | Where-Object Used | ForEach-Object { "$($_.Name): free $([math]::Round($_.Free/1GB,1)) GB" }
   $j = Start-Job { docker info --format '{{.NCPU}} cpu / {{.MemTotal}} mem / {{.ContainersRunning}} running'; docker ps --format '{{.Names}} {{.Status}}' }
   if (Wait-Job $j -Timeout 20) { Receive-Job $j } else { 'docker: no answer in 20 s'; Stop-Job $j }; Remove-Job $j -Force
   ```

   When the orchestrator runs in a **cloud session** (« Orchestrateur dans
   une session cloud » of the concept), each session of the batch has its own
   container: measure the resources there, under Linux, and not on the
   machine of the user:

   ```bash
   nproc; free -g | head -2; df -h . | tail -1
   timeout 20 docker info --format '{{.NCPU}} cpu / {{.MemTotal}} mem / {{.ContainersRunning}} running' || echo 'docker: no answer in 20 s'
   ```

   The functional validation does not depend on where a session runs: the
   user launches the version of the pull request on their machine
   (`scripts/Start-Validation.ps1 -PullRequest <n>`), one version at a time,
   which stays the shared resource of the batch.

   In the cloud, these figures do not limit the number of sessions (step 1).
   On the machine, decide from them how many chantiers more fit, within the maximum
   of 3 at once (each harness session, while it runs, taking one), beside the
   heavy runs in progress (end-to-end tests, captures, `bdtheque-validation-*`
   containers of the functional validation), and launch that many of the
   candidates (step 3) — every free place filled. If none fits, do not
   launch: tell the user which resource holds it back.
4. **Present the whole selection to the user**, before starting any session
   (step 3), at every pass of step 2 — the first launch and each freed
   place. Never only the chantiers launched now: without the whole
   selection, the user cannot confirm the number of chantiers of the batch.
   In French, as a table or a list:
   - the scope the user set, if any;
   - the number of chantiers of the batch the user set, and how many the
     selection counts, never more;
   - each selected chantier: all its tickets (`#<n>` and title of each), rank in the order of
     priority, state — done (PR merged), in progress (its PR), launched now,
     or to come, with what it waits for (a free place, a dependency: name
     it). The ones to come are the current choice, which the next pass may
     change;
   - the environment of each session launched now or to come, cloud or
     machine, and for the machine the limitation of the cloud that requires
     it;
   - each harness session, when harnesses are due: the harnesses it handles,
     its state and the place it takes, outside the number of chantiers of
     the selection;
   - the candidates dropped, each with its reason (independence, dependency,
     environment you cannot start),
     and the shortfall when the selection counts fewer chantiers than the
     batch for lack of candidates.

   Then launch (step 3) without waiting, and without asking for the number
   again: the user has settled it (step 1).

## 3. Launch

One session per chantier, in the environment chosen at step 2.2, title
`#<n> <ticket title>`:

- **from the machine**: `start_session`, `initiation: "user_asked"`,
  `context: "fresh"`, with `target: "cloud"` for the cloud (the user's
  standing rule « Le cloud d'abord » is the request for the cloud this tool
  asks for; the session starts from `main`), or `use_worktree: true` for the
  machine. Keep the session id it returns. If the cloud start is refused,
  establish the cause and tell the user;
- **from a cloud session**, where `start_session` is absent: `create_session`
  (Claude Code Remote), the brief as its `prompt`; the session gets its own
  container. A chantier that needs the machine cannot be started from there,
  and was dropped at step 2.2.

**Chantier resumed on the machine** after an interruption in the cloud:
fetch its pushed branch first and start the session from it, then remove the
label. Its brief adds only the pull request to complete and the link of the
state report:

```powershell
git fetch origin <branch>:<branch>    # then start_session with source_branch: "<branch>"
gh issue edit <n> --remove-label needs-local
```

The brief tells the session **only what is specific to the batch and that it
cannot find by itself** (« Brief d'une session » of the concept). It never
tells it how to do its work: the session applies `AGENTS.md` and the
`.speckit/` by itself (reading the map, the core and what its chantier
requires; pull request, review, validation and closing rules). So the brief
gives **no list of concepts** (not even « the main ones », which a session
takes for the scope of its reading), **copies no rule** of the `.speckit/`
and says nothing of how to carry out the chantier. Written in French, the
brief (`prompt`, and `background` for the rest) holds:

- its ticket and its title, or every ticket of a group of linked tickets;
  for a harness session, the harness or harnesses given to it;
- the orchestrator's session id, and the session ids of the other sessions
  of the batch;
- the other chantiers in progress (by ticket, pull request and session id)
  and the files they may share with this one;
- the harnesses, kept apart: which are due and which session runs each
  (with its pull request, if any), or that none is due;
- the resources measured at this launch and how they are shared (e.g. how to
  start Docker on this machine, a heavy run in progress elsewhere);
- the pointer to `.speckit/gestion-projet/gouvernance/sessions-d-un-lot.md`
  for what the sessions of a batch do in their own right (notifications,
  tickets submitted to the orchestrator, exchanges, watches), never a copy
  of it.

**FORBIDDEN in a brief** (« INTERDIT dans un brief » of the concept) — never,
not in its text, not in its title, not in the session's title:

- a **solution**, a method or a lead (e.g. « API REST au lieu de GraphQL »);
- the **scope** of what the session changes: files, lines or passages to
  handle, even « to check and complete », or code and scripts cited as a
  model;
- a **decision that belongs to the session** on its chantier or its ticket
  (e.g. removing a point of the ticket at the merge);
- a list of concepts, a rule of the `.speckit/` copied, or any other
  instruction on how to carry out the chantier.

The ticket says what is asked; how to answer it is the session's alone. The
same holds for anything the orchestrator says of a chantier: never describe
it by a solution in messages to the other sessions, never present its brief
to the user as instructions given to the session.

Tell the user, in one line per chantier, which ticket started and why it was
chosen before the others; the whole selection was presented at step 2.4.

## 4. While the batch runs

- **Relay, never instruct**: the orchestrator relays the user's instructions
  to the sessions (`SendMessage`) and helps the sessions communicate with
  each other (e.g. a session id, a shared file, a heavy run to coordinate).
  When a session cannot message another one (a cloud session and a session
  of the machine), you are the relay, whether it messages you or only
  writes the message in its own conversation: forward the message at once, its meaning unchanged, naming the session it comes from,
  and the reply the same way.
  It sends them no instruction of its own on how to do their work, not even
  after an incident: never a copy of a rule of the `.speckit/`, nor a list of
  concepts to read.
- **Nothing more for a session already struggling to finish** (« Rien de
  plus à une session qui a déjà du mal à finir son travail » of the
  concept): **only** a session that already has trouble finishing the work
  it was given (long-running, several compactions…) gets nothing unrelated
  to that work — a rule of the user to record, or any other unrelated task,
  goes to another session of the batch. Any other session is not concerned:
  what the user gives during the batch goes to the pull request of a
  chantier of the batch **even if unrelated to that chantier**; start a new
  session for it only if every chantier session of the batch already has
  trouble finishing its work (« Ce que l'utilisateur donne pendant un lot,
  toujours consigné » of the concept).
- **Responsible, make sure nothing is forgotten** (« Responsable, il veille
  à ce que rien ne soit oublié » of the concept): for what the orchestrator
  is responsible for without doing it itself (a session's consumption
  report, the cleanup of a finished chantier, tickets submitted), as soon as
  it notes something missing, it asks the session for it **in the same
  turn**, then checks it is done — never just noting the absence and
  waiting.
- **Check every session at each wake-up** (« Contrôle périodique de chaque
  session, par l'orchestrateur » of the concept): relaunching a session of
  the batch that stopped wrongly is the orchestrator's job; never rely on
  luck nor on the end-of-turn notes alone. As long as a session of the batch
  is not finished, end **every** turn with a wake-up armed, a background
  command (PowerShell tool, `run_in_background: true`, which re-invokes this
  session when it exits; never a foreground wait):
  - **on the machine**, for its sessions that run there, the watch of the
    activity of the sessions, given the
    working folder (`cwd` of `list_sessions` with `linked: true`) of every
    session of the batch not finished, this session left out, and the time
    read at the start of your last check of the sessions (below). It ends
    only when one of them becomes inactive after that time (turn ended, or
    silent in the middle of a turn), even before the watch starts, or after
    30 minutes; a session already inactive at that time, which you judged,
    stays out until it writes again:

    ```powershell
    ./scripts/Watch-BatchSessions.ps1 -Worktree '<cwd of session 1>', '<cwd of session 2>' -Since '<time read at the start of the check>'
    ```

    It judges nothing: it names the inactive sessions, you judge each from
    its last message (below). Whenever the sessions to watch change (a
    session launched, a handover, a session archived), stop the running
    watch (`TaskStop`) and run it again on the updated list. It only knows a
    session by its own worktree: one sharing the main checkout with you is
    checked at the end of the watch only;
  - **for sessions in the cloud**, whose files are out of reach, whether you
    run on the machine or in a cloud session (`CLAUDE_CODE_REMOTE=true`), a
    wait of 5 minutes (`Start-Sleep -Seconds 300` in PowerShell):

    ```bash
    sleep 300
    ```

  Arm a single one of each kind at a time, both when the batch has sessions
  in both environments: when a message or a note wakes you before it,
  leave it running, unless the sessions to watch changed. At each wake-up,
  first read the time (`Get-Date -AsUTC -Format o`), the `-Since` of the
  next watch: a session that stops while you check the others, or before
  the watch starts, is then still reported. Then, for **every** session of
  the batch (`list_sessions` with `linked: true`; a cloud session may be
  missing from it: read it by its id with `list_events` of
  `claude-code-remote`; every session messages you as it starts,
  « Communication vérifiée au début de chaque session » of the concept: if
  that message is missing at your first check, look for the reason in its
  events. A session that cannot message you never asks the user for that
  authorization: never wait for its notification, find in its
  events and on GitHub what it would have told you — end, abandonment,
  interruption, blocking problem, wait for the user, ticket submitted to you,
  message to relay —
  and act on it as on a message):
  - its state (`get_session`): working, idle, waiting for the user, archived;
  - what it last did or announced (`list_events`, its latest events): what it
    waits for, if anything;
  - its pull request on GitHub (`gh pr view <pr> --json isDraft,state,statusCheckRollup,updatedAt`;
    cloud session: `gh api repos/Tetram76/bdtheque-claude/pulls/<pr>`).

  A session idle while it waits neither for a decision of the user nor for an
  external signal (a run, a CI check, the Codex review, the SonarQube Cloud
  analysis, a message it needs) is asked **in the same turn** to resume its
  chantier (`SendMessage`), then checked again at the next wake-up. Report to
  the user only what changed (a session relaunched, a place freed). Once no
  session of the batch is left unfinished, arm no more wake-up.
- **State of GitHub, watched by the orchestrator alone** (« État de GitHub,
  surveillé par l'orchestrateur seul » of the concept): on a difficulty of
  GitHub (`https://www.githubstatus.com/api/v2/summary.json`), the
  orchestrator tells the sessions, watches the state itself, and tells them
  when it is restored; a session told so does not watch it itself. The
  difficulty may come from a session: when a session reports a problem of
  GitHub, the orchestrator checks the state of GitHub, tells the other
  sessions, watches it, and tells all of them when it is restored; the
  session that reported does not watch it itself.
- **A message may be read very late, or lost** (« Messages lus tard, voire
  perdus » of the concept): a successful `SendMessage` only says it reached
  the session, not that it was read; silence is neither a reply nor an
  agreement. Never expect an immediate reply, never wait for one
  indefinitely: go on with what does not depend on it; the sender may also
  decide to do without the reply, when it can; wait for a needed reply
  within a bounded delay, then check the real state (GitHub,
  `get_session` / `list_events` of the session), and do without the reply
  if it can, or send the message again if still needed. **Before waiting
  for a reply, or sending a message again, check the state of the
  recipient session** (`get_session`): an archived or deleted session never
  reads a message nor replies to it; do not wait for it, send it nothing
  more, check the real state (GitHub) and do without the reply, or turn to
  whoever can answer (the orchestrator, the user). It is **paramount**
  that the sessions, the orchestrator included, take into account the
  messages they receive, and answer them as soon as possible when needed:
  read a message received as soon as possible and, if it asks for a reply,
  reply as soon as possible. This implies **pauses during long tasks**: a
  turn that chains several long tasks may exceed the reading delay of a
  message, which is then lost, and a pending message may have an impact on
  the work in progress, which it would be counter-productive to carry
  through to the end and then redo to take the message into account; never
  chain several long tasks in one turn
  without a pause that lets the session read the messages it received.
- Each message or note of a session of the batch: report it to the user in a
  line or two, with the links of its pull request; never fabricate its
  result. A message is the session's report, not a proof: check on GitHub
  what it announces (cleanup, tickets created) before acting on it. The notes
  the app relays at the end of a session's turn do not always say whether the
  chantier is over, and an archived session sends none: when a session goes
  quiet, check its pull request on GitHub.
- A note from a harness session: once every harness given to it is done,
  check its trace in the body of each tracking ticket
  (`gh issue view <n> --json body`; cloud session:
  `gh api repos/Tetram76/bdtheque-claude/issues/<n> --jq .body`), a ticket for each follow-up, and its
  pull request merged, cleaned as below; then archive the session and leave
  the tracking tickets open. Its place is then free: back to step 2, like
  after a merge. Its follow-up tickets join the candidates (step 2.1).
- A session of the batch (chantier or harness) that ends after merging
  something into `main`: **update your copy of `main` first** (« Orchestrateur
  mis à jour de `main` après chaque fusion d'une session » of the concept);
  checking the merge on GitHub does not update it:

  ```bash
  before=$(git rev-parse HEAD)
  git fetch origin main && git merge --ff-only origin/main
  git diff --name-only "$before" HEAD -- .speckit/ AGENTS.md   # what the merge changed
  ```

  A refused fast-forward is never worked around by switching branches:
  establish its cause and report it to the user. Of the files listed, read
  again, in full, **only those an action of yours depends on, before that
  action** (« relecture après modification » of `AGENTS.md`): the choice of
  the next chantiers, the selection presented and the cleanup check rest on
  the updated `.speckit/`, so a changed concept or map they use
  (`chantiers-en-parallele.md`, `sessions-d-un-lot.md`, the plan of `.speckit/suivi-implementation/`,
  the rules on tickets, versions or cleanup…) is read again before them. A
  changed concept no action of yours depends on (a screen, a business rule,
  an implementation choice) is **not** read again: the chantier sessions
  read what their own work requires. Then go on with the cleanup check and
  step 2.
- A note that reports a merged (or abandoned) pull request: **make sure the
  session cleaned up behind itself** (« Ménage des sessions, responsabilité
  de l'orchestrateur » of the concept), before launching the next chantier.
  Check the real state, not the note: ticket, branches and worktree below,
  and anything else it left on the way (temporary artifact of a decision
  mock-up: `Artifact` `list`; scheduled task: `list_triggers`). As soon as
  something is missing, ask the session for it **in the same turn**, then
  check it is done; finish yourself only what the session can no longer do:

  ```bash
  # gh issue/pr view do not expose the lock: the REST API does (a PR is an issue there)
  gh api repos/Tetram76/bdtheque-claude/issues/<n> --jq '"#\(.number) \(.state) locked=\(.locked) reason=\(.active_lock_reason) comments=\(.comments)"'
  gh api repos/Tetram76/bdtheque-claude/issues/<pr> --jq '"#\(.number) \(.state) locked=\(.locked) reason=\(.active_lock_reason)"'
  git ls-remote --heads origin <branch>   # empty: remote branch deleted
  git branch --list <branch>              # empty: local branch deleted
  git worktree list                       # the session's worktree, until archived
  ```

  **Before archiving, make sure the session sent up its consumption report**
  (« Relevé de consommation remonté avant l'archivage » of the concept): its
  end note gives the report id; check that a successful run of the workflow
  that keeps it followed:

  ```bash
  gh api 'repos/Tetram76/bdtheque-claude/actions/workflows/consumption-report.yml/runs?per_page=20' --jq '.workflow_runs[] | "\(.created_at) \(.status) \(.conclusion)"'
  ```

  If not, ask the session for it **in the same turn**, never just noting
  its absence and waiting, and archive only once it is sent up; a
  session that cannot publish it any more is reported to the user, with the
  cause, before archiving. An archived session publishes nothing more.

  Then archive the session (`archive_session`, reason « PR #<pr> merged »),
  unless the app already did. When you cannot archive it yourself
  (`archive_session` fails, as for a cloud session started from the machine),
  ask the session to archive itself (`SendMessage`), once the checks above
  are done: from you, this request has the same value as from the user, who
  is not asked to do it. Then check that it is archived: every finished session is,
  on the machine or in the cloud. Archiving does not always remove its worktree,
  and the app reuses worktree folders for new sessions (a folder's name says
  nothing of its chantier): after it, a worktree of `git worktree list` that
  is the `cwd` of no running session (`list_sessions`) and has nothing
  uncommitted is removed (`git worktree remove`, then `git worktree prune`);
  a local branch with no commit missing from `origin/main`
  (`git rev-list --count origin/main..<branch>` is 0, or its pull request is
  squash-merged) is deleted with `git branch -D`.
  Report to the user in one line what was cleaned.
- A session in the cloud **stopped by a limitation of its environment**
  (« Chantier interrompu dans le cloud, repris sur le poste » of the
  concept): its state report is checked by the CI, never by you (« Rapport
  contrôlé par le CI » of `interruption-et-reprise-d-un-chantier.md`). Read the verdict on the
  head commit of the pull request:

  ```powershell
  $head = gh api 'repos/Tetram76/bdtheque-claude/pulls/<pr>' --jq .head.sha
  gh api "repos/Tetram76/bdtheque-claude/commits/$head/status" --jq '[.statuses[] | select(.context == "State report") | "\(.state): \(.description)"] | first // "no verdict"'
  ```

  Only `success` lets the session be archived, the chantier be put on
  stand-by or be resumed. On `failure` or `no verdict`,
  ask the session **in the same turn** for a report the CI accepts, then read
  the verdict again; go no further without it.

  Archive it (consumption report checked, below; its branch and pull request
  stay), then start the session that resumes the chantier on the machine
  (step 3) if you can now: you run on the machine, a place is free and the
  resources allow it. Otherwise put the chantier on **stand-by**, and tell
  the user, with the limitation; it is resumed at a later pass of step 2, by
  you or by the orchestrator of another batch:

  ```bash
  # REST, so that it also runs in a cloud session; <n>: the ticket, or the pull request of a chantier without a ticket
  gh api -X POST repos/Tetram76/bdtheque-claude/issues/<n>/labels -f 'labels[]=needs-local'
  ```
- A ticket a session submits before creating it, or a problem it reports:
  never turn it into a ticket yourself. Check that no chantier of the batch
  in progress already handles it (if one does, tell that chantier's session,
  with `SendMessage`, and no ticket is created); otherwise, if the session
  really cannot fix it in its pull request (`issues.md`, « Décision de créer
  un ticket »), agree, and the session creates it. A problem the **user**
  reports stays a ticket.
- A note that reports a split or a new ticket: tell the user which tickets
  join the candidates (within the user's scope, if any); they are planned at the next pass of step 2 (now, if a
  place is free), after checking them on GitHub (step 2.1).
- A merge (a note, or `main` that moved) frees a place: back to step 2 —
  tickets, candidates **and resources** read again, the selection presented
  again — then step 3, unasked,
  until the number of chantiers of the batch is reached.
