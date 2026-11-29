#Requires -Version 7.3
<#
.SYNOPSIS
    Writes the findings of the documentation audit in the tracking issue of its harness.

.DESCRIPTION
    Second step of .github/workflows/documentation-audit.yml (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md).
    The issue body is a state, not a history (gestion-projet/revue-tickets/issues.md): its description, the date of the
    last audit, the entries to fix between their markers. Rewriting it whole drops the date of the last treatment,
    which makes the next one due. The issue is open while an entry is listed.

    The run fails, hence notifies the user who created the workflow, when an entry absent from the previous list shows
    up, once; the first run sets the reference, nothing new.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Findings
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

function Invoke-Gh {
    # Reset first: a command that is not a native program, as gh may be in the tests, leaves it as it was.
    $global:LASTEXITCODE = 0
    $output = & gh @args
    if ($LASTEXITCODE -ne 0) { throw "gh $($args -join ' ') failed (exit code $LASTEXITCODE)." }
    $output
}

$current = @([IO.File]::ReadAllLines($Findings) | Where-Object { $_.Trim() })

Invoke-Gh label create documentation-audit --color 0E8A16 --description 'Documentation harness: tracking issue and tickets opened from it' --force
# Borne by the tracking issue of every harness, and by them only, whereas documentation-audit also groups the chantiers
# of the harness: the tracking issue is the one with both (gestion-projet/revue-tickets/issues.md).
Invoke-Gh label create harness --color 5319E7 --description 'Tracking issue of a harness, never any other ticket' --force
# Borne by every ticket created on an agent's own initiative, a tracking issue included.
Invoke-Gh label create agent --color BFD4F2 --description "Ticket created on an agent's own initiative, not on a request of the user" --force

$issues = @(Invoke-Gh issue list --label documentation-audit --label harness --state all --limit 1 --json 'number,body,state' | ConvertFrom-Json)
$new = @()
if ($issues) {
    $inside = $false
    $known = foreach ($line in $issues[0].body -split '\r?\n') {
        if ($line.Trim() -eq '<!-- list -->') { $inside = $true; continue }
        if ($line.Trim() -eq '<!-- end -->') { $inside = $false; continue }
        if ($inside -and $line.Trim() -and -not $line.Trim().StartsWith('```')) { $line.Trim() }
    }
    $new = @($current | Where-Object { $_ -cnotin @($known) })
}

$body = Join-Path ([IO.Path]::GetTempPath()) "documentation-audit-$([guid]::NewGuid().ToString('N')).md"
@(
    'Optimisation du `.speckit/` et d''`AGENTS.md` pour l''agent, leur principal lecteur, tenue à jour chaque semaine par le contrôle documentaire (`.github/workflows/documentation-audit.yml`, `gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md`) : lecture imposée à chaque conversation au-delà de son budget (`startup`), carte (`map`), concept du socle (`socle`) ou autre fichier (`size`) au-delà du sien, description trop longue (`description`). Les mesures sont dans le résumé de l''exécution du contrôle.'
    ''
    "Dernier contrôle : $([DateTime]::UtcNow.ToString('yyyy-MM-dd'))"
    ''
    '<!-- list -->'
    '```text'
    $current
    '```'
    '<!-- end -->'
) | ForEach-Object { "$_`n" } | Join-String | Set-Content -LiteralPath $body -NoNewline -Encoding utf8NoBOM
try {
    if ($issues) {
        $number = $issues[0].number
        $open = $issues[0].state -eq 'OPEN'
        Invoke-Gh issue edit $number --body-file $body
    }
    else {
        $open = $true
        # Only the initial title: the user may change it, the issue being found by its labels alone. The type of a
        # tracking issue is Task, set at its creation through the REST API.
        $number = Invoke-Gh api 'repos/{owner}/{repo}/issues' -f 'title=Harnais documentation : Optimisation du .speckit' -F "body=@$body" `
            -f type=Task -f 'labels[]=documentation-audit' -f 'labels[]=harness' -f 'labels[]=agent' --jq .number
    }
}
finally {
    Remove-Item -LiteralPath $body
}

# Open while an entry is listed: gh refuses to reopen an open issue, or to close a closed one.
if ($current -and -not $open) { Invoke-Gh issue reopen $number }
elseif (-not $current -and $open) { Invoke-Gh issue close $number }

if ($new) {
    'New entries:'
    $new | ForEach-Object { "  $_" }
    exit 1
}
