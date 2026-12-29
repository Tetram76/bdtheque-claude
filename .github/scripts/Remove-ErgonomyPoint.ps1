#Requires -Version 7.3
<#
.SYNOPSIS
    Removes from the tracking issue of the ergonomics harness the point of a ticket that has just been closed.

.DESCRIPTION
    The points of that harness are the open tickets of its follow-ups, each on its own line, "- #<number> <title>"
    (gestion-projet/revue-tickets/issues.md, tracking issues of the harnesses). Run by
    .github/workflows/ticket-upkeep.yml whenever a ticket is closed, whoever closes it. Only that line changes: the rest
    of the description, the date of its last treatment first, is written back as it was read. A ticket the tracking
    issue does not list changes nothing.

.EXAMPLE
    ./.github/scripts/Remove-ErgonomyPoint.ps1 -Issue 857
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [int] $Issue
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GitHub.psm1') -Force

$found = @(Invoke-Gh issue list --label ergonomy-audit --label harness --state all --limit 1 --json 'number,body' | ConvertFrom-Json)
if (-not $found) { throw 'No tracking issue of the ergonomics harness (labels ergonomy-audit and harness).' }
$tracking = $found[0]

# The whole line, its end included, whatever that end is: the other lines keep theirs.
$body = $tracking.body -replace "(?m)^[-*] #$Issue\b.*(?:\n|\z)", ''
if ($body -ceq $tracking.body) {
    "The tracking issue #$($tracking.number) has no point for ticket #$Issue."
    return
}

$file = New-TemporaryFile
try {
    [IO.File]::WriteAllText($file.FullName, $body, [Text.UTF8Encoding]::new($false))
    Invoke-Gh issue edit $tracking.number --body-file $file.FullName | Out-Null
}
finally {
    Remove-Item -LiteralPath $file.FullName
}
"Point of ticket #$Issue removed from the tracking issue #$($tracking.number)."
