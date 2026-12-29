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
    (scripts/consumption-parts.json), its cost by model, effort level and mode, and each pull request with its
    complexity, milestone and cost on GitHub, as its latest report gives them. With -PreviousCostData, those data
    complete the ones a previous treatment wrote, each report once.

    Those data soon exceed what the agent can read back from the artifact in one answer: they are also written
    compressed, beside the JSON, in as many documents as the database of the artifact needs (<name>.archive-<n>.json),
    which -PreviousCostData reads as that database gives them back.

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
    # 30 days, the analysis covers the whole project. Either the JSON, or the documents of its archive, one per line.
    [string] $PreviousCostData
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'ConsumptionJudgement.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'ConsumptionCost.psm1') -Force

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

# The reports that give neither the mode nor the effort level were priced from the list of this day: a model released
# since was missing from it, and counted at the price of another version.
$UndatedPriceList = '2026-12-02'
$CostRow = '^\| `(?<model>[^`]+)`(?<subagent> \(sous-agents\))?(?: \| (?<speed>[a-z]+) \| (?<effort>[a-z]+))?' +
    ' \| \d+ \| (?<input>\d+) \| (?<write5m>\d+) \| (?<write1h>\d+) \| (?<read>\d+) \| (?<output>\d+) \| (?<searches>\d+) \| (?<cost>[\d.]+) \|$'

# The cost of a report by model, effort level and mode, as its table gives it, "Published" being the cost the report
# gives and "cost" the one the analysis keeps: another one only for a row counted at the price of another version, priced
# again from its tokens. A row without a price has no cost to break down.
function Get-ModelCost([string] $section, [string] $date, [hashtable] $prices) {
    $invariant = [Globalization.CultureInfo]::InvariantCulture
    foreach ($line in $section -split "`n") {
        if ($line -notmatch $CostRow) { continue }
        $row = $Matches
        $published = [decimal]::Parse($row['cost'], $invariant)
        $name = Get-PricedModel $row['model'] $prices
        $cost = $published
        if (-not $row['speed'] -and $name -and [string]::CompareOrdinal($prices.models[$name][0].from, $UndatedPriceList) -gt 0) {
            $repriced = Get-MessageCost -Prices $prices -Message ([pscustomobject]@{
                    Model = $name; At = [DateTimeOffset]::Parse($date, $invariant); Speed = 'standard'; Geography = ''
                    Input = [long] $row['input']; Write5m = [long] $row['write5m']; Write1h = [long] $row['write1h']
                    Read = [long] $row['read']; Output = [long] $row['output']; WebSearches = [long] $row['searches']
                })
            if ($null -ne $repriced) { $cost = [Math]::Round($repriced, 2, [MidpointRounding]::AwayFromZero) }
        }
        [pscustomobject]@{
            Published = $published
            Entry = [ordered]@{
                model = $name ? $name : $row['model']; subagent = [bool] $row['subagent']
                effort = $row['effort'] ?? 'medium'; speed = $row['speed'] ?? 'standard'; cost = $cost
            }
        }
    }
}

# The breakdown of a cost no table gives, that of a report no longer accessible: the model nearly all of them ran on, at
# the default level and in the default mode.
function Get-DefaultModelCost($cost) {
    if ($cost) { [ordered]@{ model = 'claude-opus-5-5'; subagent = $false; effort = 'medium'; speed = 'standard'; cost = $cost } }
}

# The largest text of a document of the archive: the database of the artifact refuses one beyond 256 KB.
$ArchivePartLength = 200000

# The data as documents of the archive, written beside the file they come from.
function Write-CostArchive([string] $file) {
    $bytes = [IO.File]::ReadAllBytes($file)
    $compressed = [IO.MemoryStream]::new()
    $gzip = [IO.Compression.GZipStream]::new($compressed, [IO.Compression.CompressionLevel]::SmallestSize)
    # The compression stream owns the one it writes to, and closes it with itself: its bytes stay readable.
    try { $gzip.Write($bytes) } finally { $gzip.Dispose() }
    $text = [Convert]::ToBase64String($compressed.ToArray())
    $parts = [int] [Math]::Ceiling($text.Length / $ArchivePartLength)
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    $base = [IO.Path]::Combine([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($file)), [IO.Path]::GetFileNameWithoutExtension($file))
    # The parts of a previous run, more numerous, would be taken for those of this one.
    Remove-Item "$base.archive-*.json"
    foreach ($part in 1..$parts) {
        $start = ($part - 1) * $ArchivePartLength
        $document = [ordered]@{
            part = $part; parts = $parts; sha256 = $hash
            gzip = $text.Substring($start, [Math]::Min($ArchivePartLength, $text.Length - $start))
        }
        [IO.File]::WriteAllText("$base.archive-$part.json", ($document | ConvertTo-Json -Compress))
    }
}

# The data a file holds, as JSON or as the documents of their archive. An incomplete archive would lose the reports of
# the previous treatments, most of them expired: it is refused.
function Read-CostData([string] $file) {
    $text = [IO.File]::ReadAllText($file)
    if ($text -notmatch '"gzip"\s*:') { return $text | ConvertFrom-Json }
    $documents = @($text -split '\r?\n' | Where-Object { $_.Trim() } | ForEach-Object { ($_ | ConvertFrom-Json).data } | Sort-Object part)
    if ($documents.Count -ne $documents[0].parts) { throw "Only $($documents.Count) of the $($documents[0].parts) parts of the archive are in $file" }
    $compressed = [IO.MemoryStream]::new([Convert]::FromBase64String(-join $documents.gzip))
    $gzip = [IO.Compression.GZipStream]::new($compressed, [IO.Compression.CompressionMode]::Decompress)
    $content = [IO.MemoryStream]::new()
    try { $gzip.CopyTo($content) } finally { $gzip.Dispose(); $content.Dispose() }
    $bytes = $content.ToArray()
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ne $documents[0].sha256) {
        throw "The archive does not give back the data it was made from, its parts not being all of the same treatment: $file"
    }
    [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
}

if ($CostData) {
    $prices = Get-ModelPrice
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
        $previous = Read-CostData $PreviousCostData
        foreach ($session in @($previous.sessions)) {
            if (-not $session.PSObject.Properties['models']) { $session | Add-Member models @(Get-DefaultModelCost $session.cost) }
            $sessions[$session.id] = $session
        }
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
        $rows = @(if ($null -ne $cost) { Get-ModelCost (Get-Section $text '### Coût estimé') $date $prices })
        $models = @($rows ? $rows.Entry : (Get-DefaultModelCost $cost))
        $correction = [decimal] 0
        foreach ($row in $rows) { $correction += $row.Entry.cost - $row.Published }
        # What the report derived from its cost, its own part and the share of each file, follows in proportion: it gives
        # no detail by model.
        if ($correction) {
            $ratio = if ($cost) { ($cost + $correction) / $cost } else { 1 }
            $cost += $correction
            if ($null -ne $reportCost) { $reportCost = [Math]::Round($reportCost * $ratio, 2, [MidpointRounding]::AwayFromZero) }
            foreach ($file in $files) { $file.cost = [Math]::Round($file.cost * $ratio, 2, [MidpointRounding]::AwayFromZero) }
        }
        $sessions[$id] = [ordered]@{
            id = $id; date = $date; kind = Get-ReportField $head 'Nature'; environment = Get-ReportField $head 'Environnement'
            issues = @([regex]::Matches("$(Get-ReportField $head 'Tickets')", '#(\d+)') | ForEach-Object { [int] $_.Groups[1].Value })
            pullRequest = $pull; cost = $cost; reportCost = $reportCost; files = $files; models = $models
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
    Write-CostArchive $CostData
}
"$($reports.Count) relevé(s) depuis le $($Since.ToString('yyyy-MM-dd')) dans $Output, $($sources.Count) source(s) d'erreur citée(s)."
