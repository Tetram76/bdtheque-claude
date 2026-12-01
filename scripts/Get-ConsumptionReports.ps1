#Requires -Version 7.3
<#
.SYNOPSIS
    Gathers in one file the consumption reports the sessions submitted since a date.

.DESCRIPTION
    Each report a session submits (scripts/Submit-SessionConsumption.ps1) is kept as an artifact by the workflow
    .github/workflows/consumption-report.yml. The weekly treatment of the consumption harness
    (gestion-projet/gouvernance/traitement-des-releves-de-consommation.md) reads them together: this script downloads
    those created since the given date, and not yet expired, and writes them in one file, oldest first, each once (a
    dispatch GitHub accepted twice stores the same report twice, under the same identifier), after the table of the
    sources of error they name.

.EXAMPLE
    ./scripts/Get-ConsumptionReports.ps1 -Since 2026-11-23 -Output "$scratchpad/reports.md"
#>
[CmdletBinding()]
param(
    # The first day whose reports are gathered.
    [Parameter(Mandatory)] [datetime] $Since,
    # The file the reports are written in.
    [Parameter(Mandatory)] [string] $Output
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1') -Force

$pages = (Invoke-Gh api 'repos/{owner}/{repo}/actions/artifacts?per_page=100' --paginate --slurp) -join "`n" | ConvertFrom-Json
$artifacts = @($pages | ForEach-Object { $_.artifacts } |
        Where-Object { $_.name.StartsWith('consumption-report-') -and -not $_.expired -and [datetime] $_.created_at -ge $Since } |
        Sort-Object { [datetime] $_.created_at })

$download = Join-Path ([IO.Path]::GetTempPath()) "consumption-reports-$([Guid]::NewGuid().ToString('N'))"
$seen = [Collections.Generic.HashSet[string]]::new()
$reports = [Collections.Generic.List[string]]::new()
try {
    foreach ($artifact in $artifacts) {
        $folder = Join-Path $download $artifact.name
        Invoke-Gh run download $artifact.workflow_run.id --name $artifact.name --dir $folder | Out-Null
        foreach ($file in Get-ChildItem $folder -Filter *.md) {
            $report = [IO.File]::ReadAllText($file.FullName).TrimEnd()
            $id = if ($report -match '(?m)^- Relevé : (?<id>\S+)') { $Matches['id'] } else { $artifact.name }
            if ($seen.Add($id)) { $reports.Add($report) }
        }
    }
}
finally { Remove-Item $download -Recurse -Force -ErrorAction SilentlyContinue }

# The sources the reports name as having led a session into error (the field "Source :" of each item of their section
# "Induit en erreur"), with the reports and the errors that name each: the first step of the analysis, a source several
# sessions name being corrected first.
$sources = @{}
foreach ($report in $reports) {
    $section = [regex]::Match($report.ReplaceLineEndings("`n"), '(?ms)^## Induit en erreur\s*$(?<body>.*?)(?=^## |\z)').Groups['body'].Value
    $named = [Collections.Generic.HashSet[string]]::new()
    foreach ($match in [regex]::Matches($section, '(?m)^\s*-\s*Source\s*:\s*(?<source>.+?)\s*$')) {
        $source = $match.Groups['source'].Value
        if (-not $sources.ContainsKey($source)) { $sources[$source] = [pscustomobject]@{ Source = $source; Reports = 0; Errors = 0 } }
        $sources[$source].Errors++
        if ($named.Add($source)) { $sources[$source].Reports++ }
    }
}
$table = @(
    "# Sources d'erreur citées"
    ''
    if ($sources.Count) {
        '| Source | Relevés | Erreurs |'
        '| --- | ---: | ---: |'
        $sources.Values | Sort-Object { - $_.Reports }, { - $_.Errors }, Source | ForEach-Object {
            "| $($_.Source.Replace('|', '\|')) | $($_.Reports) | $($_.Errors) |"
        }
    }
    else { 'Aucune source nommée par un champ « Source : ».' }
) -join "`n"

[IO.File]::WriteAllText($Output, (@($table) + $reports -join "`n`n---`n`n") + "`n")
"$($reports.Count) relevé(s) depuis le $($Since.ToString('yyyy-MM-dd')) dans $Output, $($sources.Count) source(s) d'erreur citée(s)."
