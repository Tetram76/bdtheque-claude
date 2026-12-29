#Requires -Version 7.3
<#
.SYNOPSIS
    Writes what the security audit found in the tracking issue of its harness, with what makes its treatment due.

.DESCRIPTION
    Last step of .github/workflows/security-audit.yml (gestion-projet/depot/mises-a-jour-des-dependances.md). The
    treatment costs a session of an agent: it is due only when there is something to apply or to examine, which this
    script establishes without any agent, by comparing the findings with the previous body of the issue:

    - a vulnerability absent from the previous list, or a correction that was not available yet;
    - the monthly upgrade, asked once per month, as soon as a version old enough is available;
    - a job of the audit that gave no result: nothing says then that there is nothing to treat.

    These points stay to treat until the agent takes them out of the issue, or they no longer hold. The lists they are
    compared with stay whole in the issue: a vulnerability without correction remains followed.

    A body that cannot be read as expected makes everything new, hence the treatment due, never the reverse.
#>
[CmdletBinding()]
param(
    # Folder of the results of the jobs: vulnerabilities-<source>.txt, corrections-<source>.txt and updates.json. A job
    # that failed left none.
    [Parameter(Mandatory)] [string] $Findings,
    # The vulnerabilities to notify, one per line; empty when none is new.
    [Parameter(Mandatory)] [string] $New,
    [DateTime] $Now = [DateTime]::UtcNow
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'GitHub.psm1') -Force

$label = 'security-audit'

# The lines of a result, or $null when its job gave none.
function Read-Finding([string] $Name) {
    $path = Join-Path $Findings $Name
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    , @([IO.File]::ReadAllLines($path) | Where-Object { $_.Trim() })
}

function Select-EntriesOf([string[]] $Entries, [string] $Prefix) {
    $Entries | Where-Object { $_.StartsWith($Prefix, [StringComparison]::Ordinal) }
}

# Ordinal, for an order that stays the same whatever the culture the script runs under.
function Get-SortedEntries([string[]] $Entries) {
    , [string[]] [Collections.Generic.SortedSet[string]]::new([string[]] @($Entries), [StringComparer]::Ordinal)
}

function Format-EntryList([string] $Start, [string] $End, [string[]] $Entries) {
    "<!-- $Start -->"
    '```text'
    $Entries
    '```'
    "<!-- $End -->"
}

Initialize-HarnessLabels $label B60205 'Security and dependency-updates harness: tracking issue and tickets opened from it'
$issue = Get-HarnessIssue $label
$body = $issue ? $issue.body : ''
$knownVulnerabilities = Get-ListedEntries $body
$knownCorrections = Get-ListedEntries $body corrections end-corrections

$failed = @()

$updates = $null
$updatesFile = Join-Path $Findings 'updates.json'
if (Test-Path -LiteralPath $updatesFile) { $updates = @(Get-Content -LiteralPath $updatesFile -Raw | ConvertFrom-Json) }
else { $failed += 'versions' }

# Each source, and the start of its entries: those of a job that failed are kept as they were, neither lost nor new
# again at the next run.
$sources = [ordered]@{ nuget = 'nuget '; actions = 'action '; api = 'image api:'; frontend = 'image frontend:'; db = 'image db:' }
# The repository corrects a vulnerability of an image by a newer image only: the official one of the database, or the
# base image of its own, which holds the .NET runtime. A package of their system is corrected by the rebuild of the same
# tag, which takes no upgrade; a NuGet package they hold is the matter of the NuGet audit. Another major version is a
# chantier of its own, not a correction.
$baseImages = @{ api = 'Image dotnet/aspnet'; frontend = 'Image dotnet/aspnet'; db = 'Image postgres*' }

$vulnerabilities = @()
$corrections = @()
foreach ($source in $sources.Keys) {
    $prefix = $sources[$source]
    $found = Read-Finding "vulnerabilities-$source.txt"
    if ($null -eq $found) {
        $failed += $source
        $found = @(Select-EntriesOf $knownVulnerabilities $prefix)
    }
    $vulnerabilities += $found

    if (-not $baseImages.ContainsKey($source)) {
        $available = Read-Finding "corrections-$source.txt"
    }
    elseif ($null -eq $updates) {
        $available = $null
    }
    else {
        $available = @(if ($found) {
                $updates | Where-Object { $_.Component -like $baseImages[$source] -and $_.Kind -ne 'major' } |
                    ForEach-Object { "$prefix $(($_.Component -split ' ')[1]) $($_.Latest)" }
            })
    }
    $corrections += $null -eq $available ? @(Select-EntriesOf $knownCorrections $prefix) : $available
}
$vulnerabilities = Get-SortedEntries $vulnerabilities
$corrections = Get-SortedEntries $corrections

# A version whose age is unknown ('unknown', no boolean) is no more retained than a recent one.
$upgradeAvailable = @($updates | Where-Object { $_ -and $_.TooRecent -is [bool] -and -not $_.TooRecent }).Count -gt 0
$month = $Now.ToString('yyyy-MM', [cultureinfo]::InvariantCulture)
$asked = [regex]::Match($body, '(?m)^Dernière montée mensuelle demandée : (\d{4}-\d{2})\s*$').Groups[1].Value
$askNow = $upgradeAvailable -and [string]::CompareOrdinal($month, $asked) -gt 0
if ($askNow) { $asked = $month }

[string[]] $newVulnerabilities = @($vulnerabilities | Where-Object { $_ -cnotin $knownVulnerabilities })
# Without its section, nothing says what was treated: every point is to examine.
$readable = $body.Contains('<!-- to-treat -->') -and $body.Contains('<!-- end-to-treat -->')
$pending = Get-ListedEntries $body to-treat end-to-treat
[string[]] $toTreat = @(
    $failed | ForEach-Object { "check $_ failed" }
    $corrections | Where-Object { -not $readable -or $_ -cnotin $knownCorrections -or "correction $_" -cin $pending } |
        ForEach-Object { "correction $_" }
    $vulnerabilities | Where-Object { -not $readable -or $_ -cin $newVulnerabilities -or "vulnerability $_" -cin $pending } |
        ForEach-Object { "vulnerability $_" }
    if ($askNow) { "upgrade $month" }
    elseif ($upgradeAvailable -or $null -eq $updates) { $pending | Where-Object { $_ -cmatch '^upgrade \d{4}-\d{2}$' } }
)

Set-HarnessIssue -Issue $issue -Label $label -Title 'Harnais sécurité : Vulnérabilités connues' -Lines @(
    'Vulnérabilités connues des technologies du dépôt et montée de version mensuelle, suivies chaque jour par le contrôle de sécurité (`.github/workflows/security-audit.yml`, `gestion-projet/depot/mises-a-jour-des-dependances.md`). Chaque vulnérabilité est corrigée dès qu''une correction est disponible.'
    ''
    "Dernier contrôle : $($Now.ToString('yyyy-MM-dd', [cultureinfo]::InvariantCulture))"
    if ($asked) { "Dernière montée mensuelle demandée : $asked" }
    ''
    '## À traiter'
    ''
    'Ce qui rend le traitement dû : vulnérabilité nouvelle (`vulnerability`), correction devenue disponible (`correction`), montée mensuelle attendue (`upgrade`), relevé en échec (`check`). Chaque point est retiré une fois traité.'
    ''
    Format-EntryList to-treat end-to-treat $toTreat
    ''
    '## Corrections disponibles'
    ''
    'Versions plus récentes qui peuvent corriger une vulnérabilité connue.'
    ''
    Format-EntryList corrections end-corrections $corrections
    ''
    '## Vulnérabilités connues'
    ''
    'Toutes les vulnérabilités connues, qu''une correction soit disponible ou non.'
    ''
    Format-EntryList list end $vulnerabilities
)

[IO.File]::WriteAllLines($New, $newVulnerabilities)
