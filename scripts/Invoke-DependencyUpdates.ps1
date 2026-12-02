#Requires -Version 7
<#
.SYNOPSIS
    Runs the version watch in GitHub Actions and prints its result.

.DESCRIPTION
    Version watch of gestion-projet/depot/mises-a-jour-des-dependances.md, for a session that cannot date the releases
    of the actions itself: a cloud session's proxy refuses the GitHub API of any repository but its own, which
    Get-DependencyUpdates.ps1 needs for those dates. The workflow .github/workflows/dependency-updates.yml runs the same
    script where that API answers; this one dispatches it with a request of its own, which the workflow writes in the
    title of its run, waits for that run and prints the watch from the log of its job: a run of another dispatch, on
    another branch or for another session, is never read. Only the REST API of the repository itself is called, which
    the proxy lets through.
#>
[CmdletBinding()]
param(
    # The branch whose scripts the workflow runs.
    [string] $Ref = 'main',
    # The job takes about a minute; GitHub took up to ten minutes to create a run during an incident (2026-12-02).
    [int] $TimeoutSeconds = 900,
    [int] $PollSeconds = 20
)

$ErrorActionPreference = 'Stop'
$workflow = '.github/workflows/dependency-updates.yml'

# The run of this dispatch, found by the request in its title (run-name of the workflow), then followed by its id. The
# list filtered by workflow or branch lags behind the full one (seen on 2026-12-02), so the full list is read here.
function Find-WatchRun([string] $Title) {
    $runs = gh api 'repos/{owner}/{repo}/actions/runs?per_page=30' --jq '.workflow_runs'
    if ($LASTEXITCODE -ne 0) { throw "Listing the workflow runs failed with exit code $LASTEXITCODE." }
    @($runs | ConvertFrom-Json) | Where-Object { $_.path -eq $workflow -and $_.display_title -eq $Title } | Select-Object -First 1
}

function Get-WatchRun([long] $Id) {
    $run = gh api "repos/{owner}/{repo}/actions/runs/$Id"
    if ($LASTEXITCODE -ne 0) { throw "Reading run $Id failed with exit code $LASTEXITCODE." }
    $run | ConvertFrom-Json
}

$request = [guid]::NewGuid().ToString('N')
gh api -X POST 'repos/{owner}/{repo}/actions/workflows/dependency-updates.yml/dispatches' -f "ref=$Ref" -f "inputs[request]=$request"
if ($LASTEXITCODE -ne 0) { throw "Dispatching the version watch failed with exit code $LASTEXITCODE." }

$deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
$run = $null
while ($true) {
    $run = if ($run) { Get-WatchRun $run.id } else { Find-WatchRun "Dependency updates $request" }
    if ($run -and $run.status -eq 'completed') { break }
    if ([DateTimeOffset]::UtcNow -ge $deadline) {
        $state = if ($run) { "run $($run.id) is $($run.status)" } else { 'no run was created' }
        throw "The version watch did not finish within $TimeoutSeconds seconds: $state."
    }
    Start-Sleep -Seconds $PollSeconds
}

$job = gh api "repos/{owner}/{repo}/actions/runs/$($run.id)/jobs" --jq '.jobs[0].id'
if ($LASTEXITCODE -ne 0) { throw "Reading the job of run $($run.id) failed with exit code $LASTEXITCODE." }
$log = gh api "repos/{owner}/{repo}/actions/jobs/$job/logs"
if ($LASTEXITCODE -ne 0) { throw "Reading the log of job $job failed with exit code $LASTEXITCODE." }
# Each line of the log starts with its timestamp.
$lines = @($log -split '\r?\n' | ForEach-Object { $_ -replace '^\S+Z ', '' })

if ($run.conclusion -ne 'success') {
    $lines | Write-Output
    throw "The version watch run $($run.id) ended with $($run.conclusion)."
}

# The watch between the markers that the workflow writes around it.
$start = [array]::IndexOf($lines, '--- version watch ---')
$end = [array]::IndexOf($lines, '--- end of version watch ---')
if ($start -lt 0 -or $end -lt $start) { throw "The log of job $job holds no version watch between its markers." }
# A range of PowerShell runs backwards when its end comes first: an empty watch prints nothing.
if ($end -gt $start + 1) { $lines[($start + 1)..($end - 1)] | Write-Output }
