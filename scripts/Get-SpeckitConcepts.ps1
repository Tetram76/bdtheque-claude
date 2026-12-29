#Requires -Version 7.3
<#
.SYNOPSIS
    Lists the concepts of the .speckit that govern the files a branch changes.

.DESCRIPTION
    The .speckit is read through its map, never in full (AGENTS.md, reading rules): before each push, the concepts
    whose applies_to covers a changed file must have been read. This script lists them, from the files changed since
    the branch left the base branch, uncommitted and untracked changes included, each with the changed files it
    governs. A changed concept is a changed file like any other: the concept whose applies_to covers the .speckit
    (gestion-projet/gouvernance/maintenance-du-speckit.md) governs it.

    The listing is text, a concept per line followed by its files, one per line: it is read by agents, whose output is
    never a console, and a table left to the formatting of the host is cut to the width of a console, or not written
    at all without one.

    A concept that governs no existing code has no applies_to: it is found through the map, never by this script.

.EXAMPLE
    ./scripts/Get-SpeckitConcepts.ps1

.EXAMPLE
    ./scripts/Get-SpeckitConcepts.ps1 -Base origin/main
#>
[CmdletBinding()]
param(
    # Branch the changes are compared with.
    [string] $Base = 'origin/main'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'DocumentationMap.psm1')

$root = git rev-parse --show-toplevel
$mergeBase = git -C $root merge-base $Base HEAD
$changed = @(
    git -C $root diff --name-only $mergeBase
    git -C $root ls-files --others --exclude-standard
) | Where-Object { $_ } | Sort-Object -Unique

$concepts = @(Get-GoverningDocument $root $changed | Where-Object { $_.Path.StartsWith('.speckit/') })

# An empty listing would read as "nothing to read" as well as "nothing written": the absence is said.
if (-not $concepts) {
    'No concept governs a changed file.'
    return
}
'Concepts that govern a changed file (each to read before pushing):'
foreach ($entry in $concepts) {
    $entry.Path.Substring('.speckit/'.Length)
    $entry.Files | ForEach-Object { "  $_" }
}
