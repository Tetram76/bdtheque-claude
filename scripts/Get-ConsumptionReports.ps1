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

    With -CostData, it also writes, as JSON, the data of the analysis of the cost in dollars the treatment keeps in its
    artifact: each report with its nature, tickets, pull request, estimated cost and the part of it the report itself
    took, the files the cost was shared between with their technical layer and functional part
    (scripts/consumption-parts.json), and each pull request with its complexity, milestone and cost on GitHub, as its
    latest report gives them. With -PreviousCostData, those data
    complete the ones a previous treatment wrote, each report once.

.EXAMPLE
    ./scripts/Get-ConsumptionReports.ps1 -Since 2026-11-23 -Output "$scratchpad/reports.md" -CostData "$scratchpad/costs.json"
#>
[CmdletBinding()]
param(
    # The first day whose reports are gathered.
    [Parameter(Mandatory)] [datetime] $Since,
    # The file the reports are written in.
    [Parameter(Mandatory)] [string] $Output,
    # The file the data of the analysis of the cost in dollars are written in, as JSON.
    [string] $CostData,
    # The data a previous treatment wrote, which those of the reports gathered now complete: the reports expire after
    # 30 days, the analysis covers the whole project.
    [string] $PreviousCostData
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'ConsumptionJudgement.psm1') -Force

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
    $named = [Collections.Generic.HashSet[string]]::new()
    foreach ($item in Get-JudgementItems $report '## Induit en erreur') {
        $source = Get-ItemField $item 'Source'
        if (-not $source) { continue }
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

# The lines of a section of a report, from its heading to the next one.
function Get-Section([string] $report, [string] $heading) {
    $match = [regex]::Match($report, '(?ms)^' + [regex]::Escape($heading) + '\s*$(?<body>.*?)(?=^#|\z)')
    if ($match.Success) { $match.Groups['body'].Value }
}

# A field of a report, "- <name> : <value>" on a line of its own, $null when absent.
function Get-ReportField([string] $text, [string] $name) {
    if ($text -match "(?m)^- $([regex]::Escape($name)) : (?<value>.+?)\s*$") { $Matches['value'] }
}

if ($CostData) {
    $axes = Get-Content (Join-Path $PSScriptRoot 'consumption-parts.json') -Raw | ConvertFrom-Json
    function Get-Axis($rules, [string] $path, [string] $default) {
        $rule = $rules | Where-Object { $path -match "(?i)$($_.pattern)" } | Select-Object -First 1
        if ($rule) { $rule.name } else { $default }
    }
    $invariant = [Globalization.CultureInfo]::InvariantCulture
    # The data of the previous treatments first, which a report gathered again replaces.
    $sessions = [ordered]@{}
    $pulls = [ordered]@{}
    if ($PreviousCostData) {
        $previous = Get-Content $PreviousCostData -Raw | ConvertFrom-Json
        foreach ($session in @($previous.sessions)) { $sessions[$session.id] = $session }
        foreach ($pullRequest in @($previous.pullRequests)) { $pulls["$($pullRequest.number)"] = $pullRequest }
    }
    foreach ($report in $reports) {
        $text = $report.ReplaceLineEndings("`n")
        # The fields of the head of the report, before its first section: the judgement has fields of its own, such as
        # the nature of an error.
        $head = ($text -split '(?m)^## ', 2)[0]
        $pull = if ((Get-ReportField $head 'Pull Request') -match '^#(?<n>\d+)') { [int] $Matches['n'] }
        $cost = if ($text -match '(?m)^Coût estimé : (?<cost>[\d.]+) USD') { [decimal]::Parse($Matches['cost'], $invariant) }
        # The part of that cost the report itself took, which the treatment sets against that of the work.
        $reportCost = if ($text -match '(?m)^Coût du relevé : (?<cost>[\d.]+) USD') { [decimal]::Parse($Matches['cost'], $invariant) }
        $files = @(foreach ($line in (Get-Section $text '### Répartition du coût entre fichiers') -split "`n") {
                if ($line -match '^\| `(?<path>[^`]+)` \| \d+ \| (?<cost>[\d.]+) \|$') {
                    [ordered]@{
                        path = $Matches['path']; cost = [decimal]::Parse($Matches['cost'], $invariant)
                        layer = Get-Axis $axes.layers $Matches['path'] $axes.defaultLayer
                        part = Get-Axis $axes.parts $Matches['path'] $axes.defaultPart
                    }
                }
            })
        $id = Get-ReportField $head 'Relevé'
        $date = Get-ReportField $head 'Date'
        $sessions[$id] = [ordered]@{
            id = $id; date = $date; kind = Get-ReportField $head 'Nature'; environment = Get-ReportField $head 'Environnement'
            issues = @([regex]::Matches("$(Get-ReportField $head 'Tickets')", '#(\d+)') | ForEach-Object { [int] $_.Groups[1].Value })
            pullRequest = $pull; cost = $cost; reportCost = $reportCost; files = $files
        }
        # The pull request as its latest report gives it, the reports going from the oldest; a report whose cost of
        # the pull request was unavailable leaves the previous state.
        $section = Get-Section $text '### Coût de la Pull Request'
        if ($pull -and $section -and ($complexity = Get-ReportField $section 'Complexité') -match '^(?<files>\d+) fichier\(s\) modifié\(s\), \+(?<added>\d+) / -(?<removed>\d+)') {
            $runs = Get-ReportField $section 'Exécutions du CI'
            $pulls["$pull"] = [ordered]@{
                number = $pull; date = $date; title = Get-ReportField $section 'Titre'; milestone = Get-ReportField $section 'Jalon'
                changedFiles = [int] $Matches['files']; additions = [int] $Matches['added']; deletions = [int] $Matches['removed']
                commits = [int] (Get-ReportField $section 'Commits')
                ciRuns = if ($runs -match '^(?<runs>\d+), dont (?<failures>\d+)') { [int] $Matches['runs'] } else { 0 }
                ciFailures = if ($runs -match '^(?<runs>\d+), dont (?<failures>\d+)') { [int] $Matches['failures'] } else { 0 }
                codexReviews = [int] (Get-ReportField $section 'Revues de Codex avec retours')
                state = ([regex]::Match($section, '(?m)^- (Fusionnée|Fermée sans fusion|Ouverte)')).Groups[1].Value
            }
        }
    }
    $data = [ordered]@{ sessions = @($sessions.Values); pullRequests = @($pulls.Values) }
    [IO.File]::WriteAllText($CostData, ($data | ConvertTo-Json -Depth 6))
}
"$($reports.Count) relevé(s) depuis le $($Since.ToString('yyyy-MM-dd')) dans $Output, $($sources.Count) source(s) d'erreur citée(s)."
