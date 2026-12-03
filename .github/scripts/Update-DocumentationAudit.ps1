#Requires -Version 7.3
<#
.SYNOPSIS
    Writes the findings of the documentation audit in the tracking issue of its harness.

.DESCRIPTION
    Second step of .github/workflows/documentation-audit.yml (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md),
    through Update-HarnessIssue (GitHub.psm1), which keeps the tracking issue: a state, not a history, open while an entry
    is listed.

    The run fails, hence notifies the user who created the workflow, when an entry absent from the previous list shows
    up, once; the first run sets the reference, nothing new.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Findings
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'GitHub.psm1') -Force

$new = Update-HarnessIssue -Label documentation-audit -Color 0E8A16 `
    -LabelDescription 'Documentation harness: tracking issue and tickets opened from it' `
    -Title 'Harnais documentation : Optimisation du .speckit' `
    -Description 'Optimisation du `.speckit/` et d''`AGENTS.md` pour l''agent, leur principal lecteur, tenue à jour chaque semaine par le contrôle documentaire (`.github/workflows/documentation-audit.yml`, `gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md`) : lecture imposée à chaque conversation au-delà de son budget (`startup`), carte (`map`), concept du socle (`socle`) ou autre fichier (`size`) au-delà du sien, description trop longue (`description`). Les mesures sont dans le résumé de l''exécution du contrôle.' `
    -Entries @([IO.File]::ReadAllLines($Findings) | Where-Object { $_.Trim() })

if ($new) {
    'New entries:'
    $new | ForEach-Object { "  $_" }
    exit 1
}
