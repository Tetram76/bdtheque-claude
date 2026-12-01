#Requires -Version 7.3
<#
.SYNOPSIS
    Removes from the quality tracking issue the entries that the pull request merged by a commit of main fixed or
    rejected, and sets aside the ones it deferred.

.DESCRIPTION
    The tracking issue is a state, not a history: an entry whose treatment is acquired, once the pull request that fixes
    it or carries its rejection is merged, is removed at once (gestion-projet/revue-tickets/issues.md, tracking issues of
    the harnesses). Run by .github/workflows/quality-debt.yml on every push to main, this step reads the description of
    the merged pull request and removes the entries it marks "fixed" or "rejected". An entry it marks "deferred #<ticket>"
    stays until the pull request that fixes it, but set aside explicitly in the section of the deferred entries with its
    ticket, the date it was first seen kept: neither a chantier nor the session dedicated to the overdue entries treats it
    by mistake (gestion-projet/depot/dette-qualite-au-fil-de-l-eau.md). Only those lines change, the description being
    read just before it is written.

    GitHub replaces a description whole and supports no conditional write: the workflow runs the removals one after
    the other. A removal and the rewrite of the weekly audit can still overlap, the last write putting back what the
    other removed; the next audit, which rewrites the description from what it still finds, drops such an entry.

.EXAMPLE
    ./.github/scripts/Remove-QualityDebt.ps1 -Commit 0559e003b6e9e5048371ca912be01269db0110cb
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Commit
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'QualityDebt.psm1') -Force

$pullRequests = @(Invoke-Gh api "repos/{owner}/{repo}/commits/$Commit/pulls" --jq '.[] | select(.merged_at != null) | .number')
if (-not $pullRequests) {
    "No merged pull request for $Commit."
    return
}
$body = (Invoke-Gh api "repos/{owner}/{repo}/pulls/$($pullRequests[0])" --jq '.body // ""') -join "`n"
$handled = @(Get-HandledDebt $body)
$done = @($handled | Where-Object State -In 'fixed', 'rejected' | ForEach-Object Entry)
$deferrals = @{}
$handled | Where-Object State -Like 'deferred #*' | ForEach-Object { $deferrals[$_.Entry] = $_.State.Substring('deferred #'.Length) }

$issue = Get-TrackingIssue
$lines = $issue.body -split '\r?\n'
$sections = @{ '<!-- overdue -->' = 'overdue'; '<!-- list -->' = 'along'; '<!-- deferred -->' = 'deferred' }
$ends = '<!-- end-overdue -->', '<!-- end -->', '<!-- end-deferred -->'
if (-not ($lines | Where-Object { $_.Trim() -eq '<!-- deferred -->' }) -and $deferrals.Count) {
    # A description the audit has not yet written with the section of the deferred entries: nowhere to set them aside.
    Write-Warning "The tracking issue #$($issue.number) has no section of the deferred entries: the deferred ones stay where they are."
    $deferrals = @{}
}

$result = [Collections.Generic.List[string]]::new()
$removed = [Collections.Generic.List[string]]::new()
$setAside = [Collections.Generic.List[string]]::new()
$moved = [Collections.Generic.List[string]]::new()
$deferredFence = -1
$section = $null
foreach ($line in $lines) {
    $trimmed = $line.Trim()
    if ($sections.ContainsKey($trimmed)) { $section = $sections[$trimmed] }
    elseif ($trimmed -in $ends) {
        # The closing fence of the section of the deferred entries, before which the newly deferred ones go.
        if ($section -eq 'deferred') { $deferredFence = $result.Count - 1 }
        $section = $null
    }
    elseif ($section -and $trimmed -and -not $trimmed.StartsWith('```')) {
        $debt = ConvertFrom-DebtLine $trimmed
        if ($debt.Entry -in $done) { $removed.Add($debt.Entry); continue }
        if ($deferrals.ContainsKey($debt.Entry)) {
            $since = $debt.Since ?? [datetime]::UtcNow.ToString('yyyy-MM-dd')
            $deferred = "$since #$($deferrals[$debt.Entry]) $($debt.Entry)"
            $setAside.Add($deferred)
            if ($section -eq 'deferred') { $result.Add($deferred) } else { $moved.Add($deferred) }
            continue
        }
    }
    elseif (-not $section -and $trimmed -in $done) { $removed.Add($trimmed); continue }
    $result.Add($line)
}
if ($moved.Count) { $result.InsertRange($deferredFence, $moved) }

$changed = ($result -join "`n") -ne ($lines -join "`n")
if (-not $changed) {
    "Pull request #$($pullRequests[0]) changes no entry of the tracking issue #$($issue.number)."
    return
}

$file = New-TemporaryFile
try {
    [IO.File]::WriteAllText($file.FullName, ($result -join "`n"), [Text.UTF8Encoding]::new($false))
    Invoke-Gh issue edit $issue.number --body-file $file.FullName | Out-Null
}
finally {
    Remove-Item $file.FullName
}
if ($removed.Count) {
    "Removed from the tracking issue #$($issue.number), as handled by pull request #$($pullRequests[0]):"
    $removed | ForEach-Object { "  $_" }
}
if ($setAside.Count) {
    "Set aside in the tracking issue #$($issue.number), as deferred by pull request #$($pullRequests[0]):"
    $setAside | ForEach-Object { "  $_" }
}
