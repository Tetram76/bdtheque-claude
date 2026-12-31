#Requires -Version 7.4
<#
.SYNOPSIS
    After the merge of a pull request, posts the closing comment of each ticket it closes, locks the tickets and the pull
    request, and deletes its branch from the repository.

.DESCRIPTION
    The agent writes the closing comments, one file per ticket, named <ticket>.md, in one folder
    (gestion-projet/revue-tickets/cloture-d-un-ticket.md); the script does the rest. The tickets are those the description
    closes by a keyword, and those of the files. Everything is checked before anything is written: pull request merged,
    a comment for each ticket, each ticket closed, no mention of Codex.

    It may be run again after a failure: what is already done is left as it is, a comment already posted included.

    Left to the session: its local branch and its worktree, which a script run from them cannot remove, the parent
    ticket whose last sub-ticket is closed, and the consumption report.

.EXAMPLE
    ./scripts/Complete-PullRequest.ps1 -PullRequest 920 -Comments <scratchpad>/closing

.EXAMPLE
    ./scripts/Complete-PullRequest.ps1 -PullRequest 919
    A pull request that closes no ticket.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [int] $PullRequest,

    # Folder of the closing comments, <ticket>.md.
    [string] $Comments
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'PullRequestCycle.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1')

$pull = Get-PullRequest $PullRequest
if (-not $pull.merged) { throw "The pull request #$PullRequest is not merged." }

$files = @{}
if ($Comments) {
    foreach ($file in Get-ChildItem -LiteralPath $Comments -File -Filter *.md) {
        if ($file.BaseName -notmatch '^\d+$') { throw "$($file.Name): a closing comment is named <ticket>.md." }
        $files[[int] $file.BaseName] = $file.FullName
    }
}
# The keywords of GitHub (documentation, « Linking a pull request to an issue »), which the .speckit requires in the
# description; the REST API, the only one of a cloud session, does not give the tickets a pull request closes.
$closed = @([regex]::Matches("$($pull.body)", '(?i)\b(?:close[sd]?|fix(?:e[sd])?|resolve[sd]?):?\s+#(?<number>\d+)\b') |
        ForEach-Object { [int] $_.Groups['number'].Value })
$tickets = @($closed + $files.Keys | Sort-Object -Unique)

$bodies = @{}
$problems = @(foreach ($number in $tickets) {
        if (-not $files.ContainsKey($number)) { "#${number}: no closing comment ($number.md)"; continue }
        $bodies[$number] = (Get-Content -LiteralPath $files[$number] -Raw) ?? ''
        if (-not $bodies[$number].Trim()) { "#${number}: its closing comment is empty" }
        if (Test-CodexMention $bodies[$number]) { "#${number}: its closing comment holds the mention of Codex" }
        $issue = (Invoke-Gh api "repos/{owner}/{repo}/issues/$number" --jq '{state,pull:(.pull_request != null)}') | ConvertFrom-Json
        if ($issue.pull) { "#${number}: it is a pull request, not a ticket" }
        elseif ($issue.state -ne 'closed') { "#${number}: it is still open" }
    })
if ($problems) { throw "Nothing was written:`n$($problems -join "`n")" }

function Lock-Conversation([int] $Number) {
    if ((Invoke-Gh api "repos/{owner}/{repo}/issues/$Number" --jq .locked) -eq 'true') { return 'already locked' }
    Invoke-Gh api -X PUT "repos/{owner}/{repo}/issues/$Number/lock" -f lock_reason=resolved --silent | Out-Null
    'locked'
}
# GitHub gives a body back with its own line endings, and without the blanks around it.
function Get-ComparableText([string] $Body) { $Body.ReplaceLineEndings("`n").Trim() }

foreach ($number in $tickets) {
    $posted = @(Get-GitHubItem "repos/{owner}/{repo}/issues/$number/comments" '{body}' |
            Where-Object { (Get-ComparableText $_.body) -ceq (Get-ComparableText $bodies[$number]) })
    # A single attempt: a comment refused after GitHub took it would be posted twice. The next run looks for it first.
    if (-not $posted) { Invoke-GhOnce api "repos/{owner}/{repo}/issues/$number/comments" -F "body=@$($files[$number])" --silent | Out-Null }
    # The lock comes after the comment, the last contribution to the ticket.
    "#${number}: closed, comment $($posted ? 'already posted' : 'posted'), $(Lock-Conversation $number)"
}

$branch = $pull.head.ref
$branchState = if (-not $pull.head.repo -or $pull.head.repo.full_name -ne $pull.base.repo.full_name) { 'of another repository, left' }
else {
    # Matched by prefix, hence the exact comparison; empty, instead of an error, when GitHub has already deleted it.
    $ref = @((Invoke-Gh api "repos/{owner}/{repo}/git/matching-refs/heads/$branch" --jq '[.[]|{ref,sha:.object.sha}]') -join "`n" | ConvertFrom-Json) |
        Where-Object ref -CEQ "refs/heads/$branch"
    if (-not $ref) { 'already deleted' }
    elseif ($ref.sha -ne $pull.head.sha) { $null }
    else {
        Invoke-Gh api -X DELETE "repos/{owner}/{repo}/git/refs/heads/$branch" --silent | Out-Null
        'deleted'
    }
}
"#${PullRequest}: merged as $($pull.merge_commit_sha), $(Lock-Conversation $PullRequest)"
if (-not $branchState) { throw "The branch $branch holds commits that the pull request does not: it is kept, to examine." }
"${branch}: $branchState"
