#Requires -Version 7.4
<#
.SYNOPSIS
    Checks what a pull request must meet before it is marked ready for review, or before it is merged.

.DESCRIPTION
    The deterministic conditions of the two moments (choix-implementation/outillage/cycle-d-une-pull-request.md), all read
    on the head commit: no conflict, checks present and passed, SonarQube Cloud analysis without open finding and with its
    quality gate passed; then, before the review, the branch up to date and the budget of Codex; before the merge, the
    approval of Codex. It writes nothing. Exit code 0 only when every condition could be read and is met.

    Left to the agent: the judgement of the findings, listed here, and what no tool knows, such as the validation of the
    user or the exit of the policy for a false positive on signatures.

.EXAMPLE
    ./scripts/Test-PullRequestReadiness.ps1 -PullRequest 920 -For Review

.EXAMPLE
    ./scripts/Test-PullRequestReadiness.ps1 -PullRequest 920 -For Merge
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [int] $PullRequest,
    [Parameter(Mandatory)] [ValidateSet('Review', 'Merge')] [string] $For
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'PullRequestCycle.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1')

$sonar = 'https://sonarcloud.io/api'
$project = 'Tetram76_bdtheque-claude'

# Public project: no token. curl, on the workstation as in a cloud session, tries IPv4 and IPv6 together, where .NET waits
# for the failure of the first.
function Get-Sonar([string] $Endpoint) {
    $global:LASTEXITCODE = 0
    $answer = curl --silent --show-error --fail --max-time 60 --retry 2 "$sonar/$Endpoint" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "SonarQube Cloud could not be read: $answer" }
    $answer -join "`n" | ConvertFrom-Json
}

$pull = Get-PullRequest $PullRequest
# Every other condition would be read on a pull request that has none left to meet.
if ($pull.merged -or $pull.state -ne 'open') { throw "The pull request #$PullRequest is not open." }
$head = $pull.head.sha
$checks = @(
    Invoke-Check 'Pull request' {
        if ($For -eq 'Merge' -and $pull.draft) { New-CheckResult 'to do' 'it is a draft' }
        else { New-CheckResult ok "open, head $($head.Substring(0, 7))" }
    }

    Invoke-Check 'Conflict' {
        # GitHub computes it in the background after a change, and answers null meanwhile.
        $current = $pull
        for ($attempt = 1; $null -eq $current.mergeable -and $attempt -le 5; $attempt++) {
            Start-Sleep -Seconds ($env:GITHUB_RETRY_SECONDS ?? 3)
            $current = Get-PullRequest $PullRequest
        }
        if ($null -eq $current.mergeable) { throw 'GitHub has not computed it yet' }
        if ($current.head.sha -ne $head) { throw 'the head commit changed meanwhile' }
        if ($current.mergeable) { New-CheckResult ok 'none' }
        else { New-CheckResult 'to do' "with $($pull.base.ref): GitHub runs no check until it is resolved" }
    }

    if ($For -eq 'Review') {
        Invoke-Check 'Branch up to date' {
            $behind = [int] (Invoke-Gh api "repos/{owner}/{repo}/compare/$([uri]::EscapeDataString($pull.base.ref))...$head" --jq .behind_by)
            if ($behind) { New-CheckResult 'to do' "$behind commit(s) of $($pull.base.ref) to integrate" }
            else { New-CheckResult ok "holds $($pull.base.ref)" }
        }
    }

    Invoke-Check 'Checks' {
        $answer = (Invoke-Gh api "repos/{owner}/{repo}/commits/$head/check-runs?per_page=100" `
                --jq '{total:.total_count,runs:[.check_runs[]|{id,name,status,conclusion}]}') -join "`n" | ConvertFrom-Json
        if ($answer.total -gt @($answer.runs).Count) { throw "$($answer.total) check runs, of which $(@($answer.runs).Count) were read" }
        # The Ruleset names the checks: one that never came is as blocking as one that failed.
        $required = @(Invoke-Gh api "repos/{owner}/{repo}/rules/branches/$([uri]::EscapeDataString($pull.base.ref))" `
                --jq '.[]|select(.type=="required_status_checks")|.parameters.required_status_checks[].context')
        if (-not $required) { throw 'the Ruleset names no required check' }
        # A check run again keeps its earlier runs: the last one counts.
        $last = @($answer.runs | Group-Object name | ForEach-Object { $_.Group | Sort-Object id | Select-Object -Last 1 })
        $statuses = @((Invoke-Gh api "repos/{owner}/{repo}/commits/$head/status" --jq '[.statuses[]|{context,state}]') -join "`n" | ConvertFrom-Json)
        $left = @(
            $required | Where-Object { $_ -cnotin @($last.name) + @($statuses | ForEach-Object context) } | ForEach-Object { "missing: $_" }
            foreach ($run in $last) {
                $kind = $run.name -cin $required ? '' : ' (not required)'
                if ($run.status -ne 'completed') { "running: $($run.name)$kind" }
                elseif ($run.conclusion -notin 'success', 'neutral', 'skipped') { "$($run.conclusion): $($run.name)$kind" }
            }
            $statuses | Where-Object state -NE 'success' | ForEach-Object { "$($_.state): $($_.context)" }
        )
        if ($left) { New-CheckResult 'to do' (@('not all passed') + $left) }
        else { New-CheckResult ok "$($last.Count) passed, the $($required.Count) required ones among them" }
    }

    Invoke-Check 'SonarQube Cloud' {
        $analysis = (Get-Sonar "project_pull_requests/list?project=$project").pullRequests | Where-Object key -EQ "$PullRequest"
        if (-not $analysis -or $analysis.commit.sha -ne $head) { return New-CheckResult 'to do' 'the head commit is not analysed yet' }
        $scope = "pullRequest=$PullRequest"
        $gate = (Get-Sonar "qualitygates/project_status?projectKey=$project&$scope").projectStatus
        $issues = Get-Sonar "issues/search?componentKeys=$project&$scope&resolved=false&ps=500"
        $hotspots = Get-Sonar "hotspots/search?projectKey=$project&$scope&status=TO_REVIEW&ps=500"
        $place = { param($finding) "$($finding.component -replace '^[^:]+:'):$($finding.PSObject.Properties['line']?.Value)" }
        $left = @(
            if ($gate.status -ne 'OK') {
                "quality gate $($gate.status)"
                $gate.conditions | Where-Object status -NE 'OK' | ForEach-Object { "  $($_.metricKey) $($_.PSObject.Properties['actualValue']?.Value) (threshold $($_.errorThreshold))" }
            }
            if ($issues.total) { "$($issues.total) open issue(s)" }
            $issues.issues | ForEach-Object { "  $($_.key) $($_.rule) $($_.severity) $(& $place $_) $($_.message)" }
            if ($hotspots.paging.total) { "$($hotspots.paging.total) hotspot(s) to review" }
            $hotspots.hotspots | ForEach-Object { "  $($_.key) $($_.ruleKey) $($_.vulnerabilityProbability) $(& $place $_) $($_.message)" }
        )
        if ($left) { New-CheckResult 'to do' (@('analysis of the head commit to handle') + $left) }
        else { New-CheckResult ok 'gate passed, no open finding' }
    }

    if ($For -eq 'Review') { Invoke-Check 'Codex budget' { Get-CodexBudget } }
    else { Invoke-Check 'Codex approval' { Get-CodexApproval $PullRequest $head } }
)

$moment = $For -eq 'Review' ? 'be marked ready for review' : 'be merged'
if (-not (Write-CheckReport $checks "Nothing read here prevents it to $moment." "Not ready to $moment")) { exit 1 }
