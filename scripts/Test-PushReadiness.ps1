#Requires -Version 7.4
<#
.SYNOPSIS
    Before a push, checks what the CI or the review would refuse, and lists what is left to do.

.DESCRIPTION
    The deterministic checks of the push (choix-implementation/outillage/cycle-d-une-pull-request.md): everything
    committed, branch up to date, concepts that govern the changed files, impact on the technical documentation, quality
    debt of the changed files, entry of log.md, maps true to the descriptions, no mention of Codex in the texts, and,
    on a pull request ready for review, whose push triggers a review, no review running and no exhausted quota.

    It writes nothing but the remote-tracking branch it fetches. Exit code 0 only when every check could be made and is
    favourable; the concepts are only listed, the script not knowing what the agent read.

.EXAMPLE
    ./scripts/Test-PushReadiness.ps1

.EXAMPLE
    pwsh -File scripts/Test-PushReadiness.ps1 body.md points.md
    With the texts about to be published: the description of the pull request, in which the quality debt is looked for
    in place of the published one, and a comment.
#>
# Every bare argument is a text, never the base.
[CmdletBinding(PositionalBinding = $false)]
param(
    # Files that hold the texts about to be published on GitHub.
    [Parameter(ValueFromRemainingArguments)] [string[]] $Text = @(),

    # Remote branch the pull request is merged into.
    [ValidatePattern('^[^/]+/.+$')] [string] $Base = 'origin/main'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Import-Module (Join-Path $PSScriptRoot 'PullRequestCycle.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/QualityDebt.psm1') -Force
# Messages of commits and names of files, in French, whatever the code page of the console.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$root = git rev-parse --show-toplevel
$checks = [Collections.Generic.List[object]]::new()

$checks.Add((Invoke-Check 'Everything committed' {
            $pending = @(git -C $root status --porcelain)
            if ($pending) { New-CheckResult 'to do' (@('changes that the push would leave out') + $pending) }
            else { New-CheckResult ok 'the working copy is clean' }
        }))

$checks.Add((Invoke-Check 'Branch up to date' {
            $remote, $branch = $Base -split '/', 2
            git -C $root fetch --quiet $remote $branch
            $behind = [int] (git -C $root rev-list --count "HEAD..$Base")
            if ($behind) { New-CheckResult 'to do' "$behind commit(s) of $Base to integrate" } else { New-CheckResult ok "holds $Base" }
        }))

$mergeBase = git -C $root merge-base $Base HEAD
# As the CI compares them, a moved file counting at its old path as at its new one.
$changed = @(
    git -C $root -c core.quotePath=false diff --name-only --no-renames $mergeBase
    git -C $root -c core.quotePath=false ls-files --others --exclude-standard
) | Where-Object { $_ } | Sort-Object -Unique

$checks.Add((Invoke-Check 'Concepts to have read' {
            Push-Location $root
            try { $listing = @(& (Join-Path $PSScriptRoot 'Get-SpeckitConcepts.ps1') -Base $Base) } finally { Pop-Location }
            # The files under each concept are left out: Get-SpeckitConcepts.ps1 gives them.
            $concepts = @($listing | Select-Object -Skip 1 | Where-Object { -not $_.StartsWith('  ') })
            New-CheckResult info (@($concepts ? "$($concepts.Count) concept(s) govern the changed files" : 'none governs a changed file') + $concepts)
        }))

$checks.Add((Invoke-Check 'Technical documentation' {
            try { & (Join-Path $PSScriptRoot 'Get-TechnicalDocumentationImpact.ps1') -Base $Base -Root $root -Check 6>$null }
            catch {
                if ($_.Exception.Message -notmatch '^These pages describe') { throw }
                return New-CheckResult 'to do' $_.Exception.Message
            }
            New-CheckResult ok 'every page concerned is changed, or a commit says why not'
        }))

$checks.Add((Invoke-Check 'log.md' {
            if (-not ($changed | Where-Object { $_.StartsWith('.speckit/') -and $_ -ne '.speckit/log.md' })) {
                return New-CheckResult ok 'the .speckit is unchanged'
            }
            $added = @(git -C $root diff $mergeBase -- .speckit/log.md | Where-Object { $_ -match '^\+\* ' })
            if ($added) { New-CheckResult ok "$($added.Count) entry(ies) added" }
            else { New-CheckResult 'to do' 'the .speckit changes without an entry in .speckit/log.md' }
        }))

# The description in the header of a document, as its map must repeat it.
function Get-Description([string] $path) {
    foreach ($line in [IO.File]::ReadLines($path) | Select-Object -First 30) {
        if ($line -match "^description: '(?<text>.*)'\s*$") { return $Matches['text'].Replace("''", "'") }
        if ($line -match '^description: (?<text>.+?)\s*$') { return $Matches['text'] }
    }
}

$checks.Add((Invoke-Check 'Maps' {
            $deviations = foreach ($bundle in '.speckit', 'docs/tech') {
                $folder = Join-Path $root $bundle
                if (-not (Test-Path $folder)) { continue }
                foreach ($group in Get-ChildItem $folder -Recurse -Force -File -Filter *.md | Where-Object Name -NotIn 'index.md', 'log.md' | Group-Object DirectoryName) {
                    $map = Join-Path $group.Name 'index.md'
                    $name = [IO.Path]::GetRelativePath($root, $map).Replace('\', '/')
                    if (-not (Test-Path $map)) { "${name}: missing"; continue }
                    $entries = @{}
                    foreach ($line in [IO.File]::ReadLines($map)) {
                        if ($line -match '^\* \[[^\]]+\]\((?<path>[^)]+)\)(?: - (?<text>.*?))?\s*$') { $entries[$Matches['path']] = $Matches['text'] }
                    }
                    foreach ($document in $group.Group) {
                        if (-not $entries.ContainsKey($document.Name)) { "${name}: $($document.Name) is not listed" }
                        elseif ($entries[$document.Name] -cne (Get-Description $document.FullName)) { "${name}: not the description of $($document.Name)" }
                    }
                }
            }
            if ($deviations) { New-CheckResult 'to do' (@('to align on the headers of the documents') + $deviations) }
            else { New-CheckResult ok 'each document is listed with its description' }
        }))

# The open pull request of the branch, $null before its creation. Read once; a failure is told by each check that needs it.
$pullRequest = $null; $pullRequestFailure = $null
try {
    $branch = git -C $root branch --show-current
    if (-not $branch) { throw 'no branch is checked out' }
    $open = @(Get-GitHubItem "repos/{owner}/{repo}/pulls?state=open&head={owner}:$([uri]::EscapeDataString($branch))" '{number,title,body,draft}')
    if ($open) { $pullRequest = $open[0] }
}
catch { $pullRequestFailure = "the pull request of the branch could not be read: $($_.Exception.Message)" }
function Assert-PullRequestRead { if ($pullRequestFailure) { throw $pullRequestFailure } }

$checks.Add((Invoke-Check 'Quality debt' {
            Assert-PullRequestRead
            $issue = @(Get-GitHubItem 'repos/{owner}/{repo}/issues?labels=quality-audit,harness&state=all' '{number,body}')
            if (-not $issue) { throw 'no tracking issue of the quality harness (labels quality-audit and harness)' }
            $debt = @(Get-DebtAlongTheWay $issue[0].body | Where-Object { (Get-EntryFile $_) -in $changed })
            if (-not $debt) { return New-CheckResult ok 'none on a changed file' }
            $drafts = @($Text | ForEach-Object { Get-Content -LiteralPath $_ -Raw } | Where-Object { $_ -match '<!-- quality-debt -->' })
            $description = $drafts ? ($drafts -join "`n") : $pullRequest ? $pullRequest.body : ''
            $handled = @(Get-HandledDebt $description | ForEach-Object Entry)
            $missing = @($debt | Where-Object { $_ -cnotin $handled })
            if ($missing) { New-CheckResult 'to do' (@('to handle, then say in the description of the pull request (fixed, rejected or deferred #<ticket>)') + $missing) }
            else { New-CheckResult ok "$($debt.Count) entry(ies), each handled in the description" }
        }))

$checks.Add((Invoke-Check 'No mention of Codex' {
            Assert-PullRequestRead
            $found = @(
                foreach ($commit in git -C $root rev-list "$Base..HEAD") {
                    if (Test-CodexMention ((git -C $root show --no-patch --format=%B $commit) -join "`n")) { "the message of $($commit.Substring(0, 7))" }
                }
                if ($pullRequest -and (Test-CodexMention "$($pullRequest.title)`n$($pullRequest.body)")) { "the pull request #$($pullRequest.number)" }
                foreach ($path in $Text) { if (Test-CodexMention (Get-Content -LiteralPath $path -Raw)) { $path } }
            )
            if ($found) { New-CheckResult 'to do' (@('it starts a paid task; remove it from') + $found) } else { New-CheckResult ok 'none' }
        }))

$checks.Add((Invoke-Check 'Codex' {
            Assert-PullRequestRead
            if (-not $pullRequest) { return New-CheckResult ok 'no pull request yet: open it as a draft' }
            if ($pullRequest.draft) { return New-CheckResult ok "#$($pullRequest.number) is a draft: the push triggers no review" }
            if (Test-CodexReaction $pullRequest.number 'eyes') { return New-CheckResult 'to do' 'a review is running: wait for its verdict' }
            Get-CodexBudget
        }))

if (-not (Write-CheckReport $checks 'Ready to push.' 'Not ready to push')) { exit 1 }
