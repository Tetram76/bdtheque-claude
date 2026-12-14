#Requires -Version 7.4
<#
.SYNOPSIS
    Watches one pull request until Codex's review of its head reaches a state to act on, and says which (exit: …).

.DESCRIPTION
    The watcher of the skill codex-review-loop (SKILL.md, « Watching »), run in the background, one per pull request.
    Its two time thresholds are separate parameters, because a 👍 is a state and a review or a comment is an event:

    - LastTriggerAt, the last act that asked Codex for a review of the head: a 👍 dated after it approves the head.
      It moves only with a new trigger (push, opening as non-draft, marking as ready, `@codex review` comment).
    - HandledUntil, the end of the handling of the last Codex event: older reviews and comments are not feedback
      any more. It moves at every re-arm that follows handled feedback, without moving LastTriggerAt.

.EXAMPLE
    pwsh -File .claude/skills/codex-review-loop/Watch-CodexReview.ps1 -PullRequest 812 -LastTriggerAt 2026-12-14T10:02:11Z -HeadSha 4ebfbc45b686c2300be4467755a5b5e5dc0721ac

    First watch after a push: HeadAt and HandledUntil default to LastTriggerAt.

.EXAMPLE
    pwsh -File .claude/skills/codex-review-loop/Watch-CodexReview.ps1 -PullRequest 812 -LastTriggerAt 2026-12-14T10:02:11Z -HeadSha 4ebfbc45b686c2300be4467755a5b5e5dc0721ac -HandledUntil 2026-12-14T10:09:40Z

    Re-arm after reading feedback with nothing to fix: only HandledUntil moves, the 👍 threshold stays.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [int] $PullRequest,

    # The push of the head commit, the PR's opening as non-draft or its marking as ready for review, or the last
    # `@codex review` comment (its created_at).
    [Parameter(Mandatory)] [DateTimeOffset] $LastTriggerAt,

    # The PR's head commit at LastTriggerAt.
    [Parameter(Mandatory)] [ValidatePattern('^[0-9a-f]{40}$')] [string] $HeadSha,

    # When HeadSha was first submitted to Codex: equal to LastTriggerAt, except after a `@codex review` on the same
    # head, which keeps it.
    [DateTimeOffset] $HeadAt = $LastTriggerAt,

    # Codex events (reviews, comments) older than this were already handled.
    [DateTimeOffset] $HandledUntil = $LastTriggerAt
)

$ErrorActionPreference = 'Stop'

# A 👍 says nothing about which commit it approves: Codex removes its 👍 and puts 👀 when a review starts, then answers
# with a 👍 or a review. So a 👍 is trusted for the head only if the head has not moved and no review of an older head
# — started before HeadAt — is still running: such a review's 👍 would arrive after the trigger yet be about an older
# commit. A review started after HeadAt is about the head, even before a later request on the same head.
# A failed query (expired auth, network, rate limit) must never be read as data — "0 events" or "PR not open": every
# query is checked, a failure is retried, and a lasting one ends the watcher with its own reason.
# Every gh call is bounded: measured at 0.9 s at most, so 1.3 s (policy: « Calcul du délai maximal »); a hung call
# counts as a failed query.
. (Join-Path $PSScriptRoot 'Invoke-GhBounded.ps1')

function Format-GitHubTime([DateTimeOffset] $Time) { $Time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") }
$triggerText = Format-GitHubTime $LastTriggerAt
$headText = Format-GitHubTime $HeadAt
$handledText = Format-GitHubTime $HandledUntil

# Counts matches across ALL pages (an endpoint returns at most 100 items per page, and reviews come oldest first): the
# --jq filter must be per-page safe.
function Measure-GitHubItem([string] $Endpoint, [string] $Filter) {
    @(Invoke-GhBounded 1.3 'api', '--paginate', "${Endpoint}?per_page=100", '--jq', $Filter).Count
}

# "<state> <head> <checks> <pending>" of the PR. Workstation: `gh pr view`'s statusCheckRollup. Cloud session (GraphQL
# refused): the same through REST, the head's check runs and commit statuses; its calls measured at 0.94 s at most
# from a cloud session, so 1.4 s.
$cloud = $env:CLAUDE_CODE_REMOTE -eq 'true'
function Get-PullRequestState {
    if (-not $cloud) {
        return Invoke-GhBounded 1.3 'pr', 'view', "$PullRequest", '--json', 'state,headRefOid,statusCheckRollup',
            '-q', '"\(.state) \(.headRefOid) \(.statusCheckRollup|length) \([.statusCheckRollup[]|select(.status!="COMPLETED")]|length)"'
    }
    $state, $sha = "$(Invoke-GhBounded 1.4 'api', "repos/{owner}/{repo}/pulls/$PullRequest", '--jq',
        '"\(if .merged then "MERGED" elif .state == "closed" then "CLOSED" else "OPEN" end) \(.head.sha)"')" -split ' '
    # fewer than 100 check runs per commit (16 on this repo's CI): one page
    $runs, $runsPending = "$(Invoke-GhBounded 1.4 'api', "repos/{owner}/{repo}/commits/$sha/check-runs?per_page=100", '--jq',
        '"\(.total_count) \([.check_runs[]|select(.status != "completed")]|length)"')" -split ' '
    $statuses, $statusesPending = "$(Invoke-GhBounded 1.4 'api', "repos/{owner}/{repo}/commits/$sha/status", '--jq',
        '"\(.statuses|length) \([.statuses[]|select(.state == "pending")]|length)"')" -split ' '
    "$state $sha $([int]$runs + [int]$statuses) $([int]$runsPending + [int]$statusesPending)"
}

$bot = '.user.login=="chatgpt-codex-connector[bot]"'
# approving receipt naming the head: its "Reviewed commit" (abbreviated SHA) must be a prefix of the head; a receipt
# about an older commit is ordinary feedback to read, never an approval
$receipt = '((.body|test("codex-review-receipt")) and (.body|test("find any major issues"))
  and (([.body|match("Reviewed commit:[*]+ `([0-9a-f]{7,40})`").captures[0].string][0] // "")
  as $s | $s != "" and ("' + $HeadSha + '"|startswith($s))))'
# The "Codex Review Summary" table: one comment per PR, created at its first review and then edited in place, which
# reports a review's progress ("Running", "Completed") and asks for nothing. Its findings, if any, come as a review.
$summary = '(.body|test("<!-- codex-pull-request-review-summary -->"))'
$issueComments = "repos/{owner}/{repo}/issues/$PullRequest/comments"
$reactions = "repos/{owner}/{repo}/issues/$PullRequest/reactions"

# A review starts when Codex puts its 👀: none 2 minutes after the trigger is a review that did not start; no verdict
# 10 minutes after the 👀 is a stuck Codex. The first 👀 seen is remembered, Codex removing it when it concludes. A 👀
# of the head that a stuck review left in place when the review was requested again (one 👀 at most per account)
# starts the requested review at the request: it has its own 10 minutes.
$trigger = $LastTriggerAt.ToUnixTimeSeconds(); $started = $null
$reason = 'timeout'; $fails = 0; $sawOld = $false; $head = $null
foreach ($i in 1..18) {
    try {
        # /issues/<number>/comments = the PR's own conversation comments (a PR is an issue for the API), not a ticket's
        $up = Measure-GitHubItem $reactions ".[]|select(.content==""+1"" and $bot and .created_at>=""$triggerText"")"
        $old = Measure-GitHubItem $reactions ".[]|select(.content==""eyes"" and $bot and .created_at<""$headText"")"
        $rv = Measure-GitHubItem "repos/{owner}/{repo}/pulls/$PullRequest/reviews" ".[]|select($bot and .submitted_at>=""$handledText"")"
        $cm = Measure-GitHubItem "repos/{owner}/{repo}/pulls/$PullRequest/comments" ".[]|select($bot and .created_at>=""$handledText"")"
        $ic = Measure-GitHubItem $issueComments ".[]|select($bot and .created_at>=""$handledText"" and ($receipt|not) and ($summary|not))"
        $rc = Measure-GitHubItem $issueComments ".[]|select($bot and $receipt)"
        $eyes = Invoke-GhBounded 1.3 'api', '--paginate', "${reactions}?per_page=100",
                '--jq', ".[]|select(.content==""eyes"" and $bot and .created_at>=""$headText"")|.created_at" |
            Sort-Object | Select-Object -First 1
        $sp = Get-PullRequestState
    }
    catch {
        $fails++; "GitHub query failed ($fails in a row): $_"
        if ($fails -ge 5) { $reason = 'GitHub queries keep failing'; break }
        Start-Sleep -Seconds 60; continue
    }
    $fails = 0; $st, $head, $checks, $pending = "$sp" -split ' '; $checks = [int]$checks; $pending = [int]$pending
    "thumbs=$up receipt=$rc old_review=$old reviews=$rv inline=$cm issue=$ic state=$st head=$($head.Substring(0, 7)) checks=$checks pending=$pending"
    if ($rv -ne 0 -or $cm -ne 0 -or $ic -ne 0) { $reason = 'new Codex feedback'; break }
    if ($st -ne 'OPEN') { $reason = "PR $st"; break }
    if ($head -ne $HeadSha) { $reason = 'head changed'; break }
    # a receipt names the commit it approves: no need to tie it to the head through the review's course, unlike the 👍
    if ($rc -ne 0 -and $checks -gt 0 -and $pending -eq 0) { $reason = 'approved, CI done'; break }
    # a review of an older head is still running: keep watching, and remember it — the 👍 that ends it is about that
    # older head
    if ($old -ne 0) { $sawOld = $true; Start-Sleep -Seconds 60; continue }
    if ($sawOld) { $reason = 'earlier review ended'; break }
    # approval is terminal only once CI has run: checks registered (an empty rollup means CI has not started, not that
    # it is done) and all completed
    if ($up -ne 0 -and $checks -gt 0 -and $pending -eq 0) { $reason = 'approved, CI done'; break }
    # an approval waiting for CI is a verdict: neither timer applies
    if ($up -eq 0 -and $rc -eq 0) {
        $now = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
        if ($null -eq $started -and $eyes) {
            $started = [DateTimeOffset]::Parse($eyes, [cultureinfo]::InvariantCulture).ToUnixTimeSeconds()
            if ($started -lt $trigger) { $started = $trigger }
        }
        if ($null -eq $started -and $now - $trigger -ge 120) { $reason = 'review not started'; break }
        if ($null -ne $started -and $now - $started -ge 600) { $reason = 'Codex stuck'; break }
    }
    Start-Sleep -Seconds 60
}
"exit: $reason"
if (-not $cloud) {
    Invoke-GhBounded 1.3 'pr', 'view', "$PullRequest", '--json', 'statusCheckRollup',
        '-q', '[.statusCheckRollup[]|"\(.name) \(.status) \(.conclusion)"]'
}
else {
    # final CI conclusions of the head last seen (the watched one if none was read)
    $ci = if ($head) { $head } else { $HeadSha }
    Invoke-GhBounded 1.4 'api', "repos/{owner}/{repo}/commits/$ci/check-runs?per_page=100",
        '--jq', '.check_runs[]|"\(.name) \(.status) \(.conclusion)"'
    Invoke-GhBounded 1.4 'api', "repos/{owner}/{repo}/commits/$ci/status", '--jq', '.statuses[]|"\(.context) \(.state)"'
}
