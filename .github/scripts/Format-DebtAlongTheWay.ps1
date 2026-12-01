#Requires -Version 7.3
<#
.SYNOPSIS
    Writes the sections of the debt along the way of the quality tracking issue, each entry dated from the day the
    weekly audit first saw it: overdue, along the way, deferred.

.DESCRIPTION
    Run by the report job of .github/workflows/quality-audit.yml (gestion-projet/depot/controle-qualite-hebdomadaire.md).
    The debt along the way is fixed by the chantiers that change its files anyway (gestion-projet/depot/dette-qualite-au-fil-de-l-eau.md);
    an entry none of them fixed within a month is overdue, and treated in a session dedicated to it. Each line starts
    with the date the audit first saw its entry, carried over from the previous description: today for a new entry, or
    one whose line has no date. An entry deferred to a ticket, set aside explicitly by the merge of the pull request that
    deferred it (Remove-QualityDebt.ps1), stays set aside while its ticket is open, so that nobody treats it by mistake;
    its ticket closed and the entry still found, it is to treat again, from the date it was first seen.

    -Debt holds the entries along the way the audit finds this run, one per line, in the order to write them;
    -Previous the previous description of the tracking issue, none at the first run.

.EXAMPLE
    ./.github/scripts/Format-DebtAlongTheWay.ps1 -Debt debt.txt -Previous previous.md -Output along-the-way.md
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $Debt,

    [string] $Previous,

    [Parameter(Mandatory)]
    [string] $Output,

    # The day of the run, in UTC; given by the tests.
    [datetime] $Today = [datetime]::UtcNow.Date
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'QualityDebt.psm1') -Force

$previousBody = if ($Previous) { [IO.File]::ReadAllText($Previous) } else { '' }
$known = @{}
foreach ($line in Get-DebtLines $previousBody) {
    if (-not $known.ContainsKey($line.Entry)) { $known[$line.Entry] = $line }
}

$todayText = $Today.ToString('yyyy-MM-dd')
$openTickets = @{}
$overdue = [Collections.Generic.List[string]]::new()
$along = [Collections.Generic.List[string]]::new()
$deferred = [Collections.Generic.List[string]]::new()
foreach ($entry in [IO.File]::ReadAllLines($Debt) | Where-Object { $_ }) {
    $line = $known[$entry]
    $since = if ($line -and $line.Since) { $line.Since } else { $todayText }
    $ticket = if ($line) { $line.Ticket } else { $null }
    if ($ticket -and -not $openTickets.ContainsKey($ticket)) {
        $openTickets[$ticket] = (Invoke-Gh issue view $ticket --json state --jq .state) -eq 'OPEN'
    }
    if ($ticket -and $openTickets[$ticket]) {
        $deferred.Add("$since #$ticket $entry")
    }
    elseif ([datetime]::ParseExact($since, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture).AddMonths(1) -le $Today) {
        $overdue.Add("$since $entry")
    }
    else {
        $along.Add("$since $entry")
    }
}

function Format-Section([string] $Title, [string] $Text, [string] $Start, [string] $End, [string[]] $Lines) {
    "## $Title"
    ''
    $Text
    ''
    $Start
    '```text'
    $Lines
    '```'
    $End
}

$sections = @(
    Format-Section 'Hors délai' "Écarts de style et mutants survivants qu'aucun chantier n'a corrigés dans le mois qui a suivi leur premier relevé, ni reportés : traités dans une session dédiée." '<!-- overdue -->' '<!-- end-overdue -->' $overdue
    ''
    Format-Section "Au fil de l'eau" "Écarts de style et mutants survivants, même nouveaux : corrigés quand un chantier modifie de toute façon le fichier concerné. Chaque entrée est précédée de la date de son premier relevé." '<!-- list -->' '<!-- end -->' $along
    ''
    Format-Section 'Reportées' "Entrées écartées volontairement, chacune avec le ticket qui porte sa correction : ni un chantier ni la session dédiée aux entrées hors délai ne les traitent tant que ce ticket est ouvert." '<!-- deferred -->' '<!-- end-deferred -->' $deferred
)
[IO.File]::WriteAllText($Output, ($sections -join "`n") + "`n", [Text.UTF8Encoding]::new($false))
