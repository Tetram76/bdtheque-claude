#Requires -Version 7.3
<#
.SYNOPSIS
    Writes the findings of the documentation audit in the tracking issue of its harness.

.DESCRIPTION
    Second step of .github/workflows/documentation-audit.yml (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md),
    through Update-HarnessIssue (GitHub.psm1), which keeps the tracking issue: a state, not a history, open while an entry
    is listed.

    An entry absent from the previous list is written in the New file, once; the first run sets the reference, nothing
    new. The workflow's own notification job fails on it, hence notifies the user who created the workflow, while this
    step fails on a technical problem only: the user tells findings to treat from a failure at a glance.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Findings,
    # The entries to notify, one per line; empty when nothing is new.
    [Parameter(Mandatory)] [string] $New
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'GitHub.psm1') -Force

# Update-HarnessIssue returns its array whole (, $new): wrapping it in @() would make it one entry.
$newEntries = Update-HarnessIssue -Label documentation-audit -Color 0E8A16 `
    -LabelDescription 'Documentation harness: tracking issue and tickets opened from it' `
    -Title 'Harnais documentation : Optimisation du .speckit' `
    -Description 'Optimisation du `.speckit/` et d''`AGENTS.md` pour l''agent, leur principal lecteur, tenue à jour chaque semaine par le contrôle documentaire (`.github/workflows/documentation-audit.yml`, `gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md`) : lecture imposée à chaque conversation au-delà de son budget (`startup`), carte (`map`), concept du socle (`socle`) ou autre fichier (`size`) au-delà du sien, description trop longue (`description`). Les mesures sont dans le résumé de l''exécution du contrôle.' `
    -Entries @([IO.File]::ReadAllLines($Findings) | Where-Object { $_.Trim() })

[IO.File]::WriteAllLines($New, [string[]] $newEntries)
