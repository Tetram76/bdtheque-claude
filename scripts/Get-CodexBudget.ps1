#Requires -Version 7.4
<#
.SYNOPSIS
    Says whether a review of Codex may be triggered now, or until when an exhausted quota forbids it.

.DESCRIPTION
    To run before a comment that requests a review (skill codex-review-loop); the two other acts that trigger one are
    covered by their own script, a push by Test-PushReadiness.ps1, the end of a draft by Test-PullRequestReadiness.ps1.
    Exit code 0 only when nothing forbids it. No notice does not prove that quota is left: Codex may stay silent.

.EXAMPLE
    ./scripts/Get-CodexBudget.ps1
#>
[CmdletBinding()]
param(
    # The time the delays are compared with.
    [DateTimeOffset] $Now = [DateTimeOffset]::UtcNow
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'PullRequestCycle.psm1') -Force

$check = Invoke-Check 'Codex budget' { Get-CodexBudget $Now }
if (-not (Write-CheckReport $check 'A review may be triggered.' 'Trigger no review')) { exit 1 }
