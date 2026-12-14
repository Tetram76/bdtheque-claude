#Requires -Version 7.3
<#
.SYNOPSIS
    Submits the consumption report of the session: its measured part and the judgement of the session.

.DESCRIPTION
    The report of a session (gestion-projet/gouvernance/releve-de-consommation.md) joins what
    scripts/Get-SessionConsumption.ps1 sums up of the records of the hook and the judgement the session wrote, a Markdown
    file with its five sections, whose form it checks first: the fields of each error and what imposed each useless
    reading are what the treatment gathers the reports by. It heads the report with the nature of the session, its
    tickets and its pull request, and adds what the pull request cost. The report is dispatched to the workflow
    .github/workflows/consumption-report.yml, which keeps it as an artifact for the weekly treatment: nothing is committed, nothing accumulates on an issue, and
    an artifact expires by itself.

    The dispatch goes through the REST API of GitHub (gh api), the only one the GitHub proxy of a cloud session lets
    through (documentation of Claude Code, Cloud environments). The report travels gzip-compressed and base64-encoded,
    within the 65,535 characters of the inputs of a workflow (documentation of GitHub, Workflow syntax). A dispatch that
    GitHub refuses is tried again (.github/scripts/GitHub.psm1): one accepted twice stores the report twice, which the
    treatment counts once, by its identifier.

    The report is kept in the consumption folder of the scratchpad, report.md; once dispatched, the names of the record
    files it covered are added to reported.txt, which the next report of the session leaves out, and the start of the
    report (report-start.txt) is removed, the next report starting with its own first summary. A failed dispatch leaves
    the records, and the start, to the next attempt.

.EXAMPLE
    ./scripts/Submit-SessionConsumption.ps1 -Scratchpad $scratchpad -Judgement "$scratchpad/judgement.md" -Kind chantier -Issue 12 -PullRequest 34
#>
[CmdletBinding()]
param(
    # The scratchpad folder of the session, whose consumption folder holds the records of the hook.
    [Parameter(Mandatory)] [string] $Scratchpad,
    # The judgement of the session, in Markdown, with its five sections.
    [Parameter(Mandatory)] [string] $Judgement,
    # What the session did, with or without a pull request: the reports of sessions of a same nature are compared
    # together. chantier: it carried out tickets; harnais: it ran a harness or changed a harness's tools; orchestrateur:
    # it orchestrated a batch; question: any other task, a request of the user without a ticket ending in a pull request
    # included.
    [Parameter(Mandatory)] [ValidateSet('chantier', 'harnais', 'orchestrateur', 'question')] [string] $Kind,
    # The tickets of its chantier (numbers, comma separated or not), required for a chantier: they tie the report to the
    # work it measures, which the branch no longer does once the session has cleaned it up.
    [string[]] $Issue = @(),
    # The pull request of the session, whatever its nature, whose cost (commits, runs of the CI, reviews of Codex) the report gives.
    [int] $PullRequest,
    [string] $Root = (git rev-parse --show-toplevel),
    [string] $UserHome = [Environment]::GetFolderPath('UserProfile'),
    # The largest input of a workflow, a little under the 65,535 characters GitHub accepts.
    [int] $MaxPayload = 65000
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'ConsumptionJudgement.psm1') -Force

# A submission the script refuses, for what the session can correct: each reason written as it is on the error output,
# and not as an exception, whose view PowerShell wraps to the width of the console, cutting the reason the session reads.
function Stop-Submission([string[]] $Reasons) {
    foreach ($reason in $Reasons) { [Console]::Error.WriteLine($reason) }
    exit 1
}

$Sections = '## Utile', '## Inutile', "## Découvert faute de l'avoir reçu", '## Induit en erreur', '## Détours'
$judgementText = [IO.File]::ReadAllText($Judgement).ReplaceLineEndings("`n")
$missing = @($Sections | Where-Object { $judgementText -notmatch "(?m)^$([regex]::Escape($_))\s*$" })
if ($missing) { Stop-Submission "The judgement lacks these sections: $($missing -join ', ')." }

$issues = @($Issue -split '[\s,]+' | Where-Object { $_ } | ForEach-Object { [int] ($_.TrimStart('#')) })
if ($Kind -eq 'chantier' -and -not $issues) { Stop-Submission 'The report of a chantier names its tickets: -Issue <numbers>.' }

# The fields the treatment gathers the errors by, each on a line of its own, and the natures of a source
# (gestion-projet/gouvernance/releve-de-consommation.md).
$ErrorFields = 'Source', 'Nature', "Règle qui aurait dû l'éviter", 'Coût'
$Natures = 'fausse ou périmée', 'ambiguë', 'contradictoire', 'manquante', 'trompeuse', "inadaptée à l'environnement", "propre à l'agent"
$Imposers = '(socle|carte|renvoi|instructions|hook|choix|moment\s*:[^\]]+|applies_to\s*:[^\]]+)'
$faults = [Collections.Generic.List[string]]::new()
foreach ($item in Get-JudgementItems $judgementText '## Induit en erreur') {
    $name = ($item -split "`n")[0]
    $lacking = @($ErrorFields | Where-Object { $null -eq (Get-ItemField $item $_) })
    if ($lacking) { $faults.Add("The error '$name' lacks, each on a line of its own: $($lacking -join ', ').") }
    $nature = Get-ItemField $item 'Nature'
    if ($nature -and -not ($Natures | Where-Object { $nature.StartsWith($_, [StringComparison]::OrdinalIgnoreCase) })) {
        $faults.Add("The nature '$nature' of the error '$name' is none of: $($Natures -join ', ').")
    }
}
foreach ($item in Get-JudgementItems $judgementText '## Inutile') {
    if ($item -notmatch "^- \[$Imposers\]") {
        $faults.Add("The useless reading '$(($item -split "`n")[0].Substring(2))' does not start with what imposed it, [socle], [carte], [moment : <moment>], [applies_to : <file>], [renvoi], [instructions], [hook] or [choix].")
    }
}
if ($faults) { Stop-Submission $faults }

$folder = Join-Path $Scratchpad 'consumption'
New-Item -ItemType Directory -Force $folder | Out-Null
# The record files the report covers, fixed before summing up: the hook keeps recording in the background meanwhile,
# and a record written after this list goes to the next report, whatever its time.
$reportedList = Join-Path $folder 'reported.txt'
$reported = [Collections.Generic.HashSet[string]]::new([string[]] @(if (Test-Path $reportedList) { Get-Content $reportedList }))
$included = @(Get-ChildItem $folder -Filter *.json | ForEach-Object Name | Where-Object { -not $reported.Contains($_) })
# The requests to the model the report prices, which no next report prices again once it is dispatched.
$pricing = Join-Path $folder 'pricing.txt'
Remove-Item $pricing -ErrorAction SilentlyContinue
$summary = & (Join-Path $PSScriptRoot 'Get-SessionConsumption.ps1') -Scratchpad $Scratchpad -Root $Root -UserHome $UserHome -RecordFiles $included -PricedList $pricing

# A duration as hours and minutes.
function Format-Duration([TimeSpan] $span) { "$([int] [Math]::Floor($span.TotalHours)) h $($span.ToString('mm')) min" }

# What the pull request of the chantier cost, from GitHub, by its REST API, the only one a cloud session can call: what
# an error costs is a commit, a run of the CI and a review of Codex more. GitHub out of reach, the report still goes, as
# it matters more, and says so.
function Get-PullRequestCost([int] $number) {
    '### Coût de la Pull Request'
    ''
    try {
        $pull = (Invoke-Gh api "repos/{owner}/{repo}/pulls/$number") -join "`n" | ConvertFrom-Json
        $reviews = @((Invoke-Gh api "repos/{owner}/{repo}/pulls/$number/reviews?per_page=100" --paginate --slurp) -join "`n" |
                ConvertFrom-Json | ForEach-Object { $_ } | Where-Object { $_.user.login -eq 'chatgpt-codex-connector[bot]' })
        $branch = [Uri]::EscapeDataString($pull.head.ref)
        $runs = @((Invoke-Gh api "repos/{owner}/{repo}/actions/workflows/ci.yml/runs?event=pull_request&branch=$branch&per_page=100" --paginate --slurp) -join "`n" |
                ConvertFrom-Json | ForEach-Object { $_.workflow_runs })
    }
    catch {
        "Coût de la Pull Request indisponible : $($_.Exception.Message)"
        return
    }
    $opened = [DateTimeOffset] $pull.created_at
    if ($pull.merged_at) { "- Fusionnée $(Format-Duration (([DateTimeOffset] $pull.merged_at) - $opened)) après son ouverture" }
    elseif ($pull.state -eq 'closed') { "- Fermée sans fusion $(Format-Duration (([DateTimeOffset] $pull.closed_at) - $opened)) après son ouverture" }
    else { "- Ouverte depuis $(Format-Duration ([DateTimeOffset]::UtcNow - $opened))" }
    # What the treatment relates the cost of the pull request to: its complexity, and the phase of the plan its
    # milestone stands for (gestion-projet/gouvernance/traitement-des-releves-de-consommation.md).
    "- Titre : $($pull.title)"
    "- Jalon : $(if ($pull.PSObject.Properties['milestone'] -and $pull.milestone) { $pull.milestone.title } else { 'aucun' })"
    "- Complexité : $($pull.changed_files) fichier(s) modifié(s), +$($pull.additions) / -$($pull.deletions) ligne(s)"
    "- Commits : $($pull.commits)"
    "- Exécutions du CI : $($runs.Count), dont $(@($runs | Where-Object conclusion -EQ 'failure').Count) en échec"
    "- Revues de Codex avec retours : $($reviews.Count)"
}

$id = [Guid]::NewGuid().ToString('N')
$environment = if ($env:CLAUDE_CODE_REMOTE -eq 'true') { 'cloud' } else { 'poste' }
Push-Location $Root
try { $cost = @(if ($PullRequest) { ''; Get-PullRequestCost $PullRequest }) }
finally { Pop-Location }
$report = @(
    '# Relevé de consommation d''une session'
    ''
    "- Relevé : $id"
    "- Date : $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))"
    "- Nature : $Kind"
    "- Tickets : $(if ($issues) { ($issues | ForEach-Object { "#$_" }) -join ', ' } else { '—' })"
    "- Pull Request : $(if ($PullRequest) { "#$PullRequest" } else { '—' })"
    "- Environnement : $environment"
    ''
    $summary
    $cost
    ''
    $judgementText.TrimEnd()
) -join "`n"
# The report is published: the home folder of the user is replaced by '~' in the judgement as in the summary.
$homePattern = ([IO.Path]::GetFullPath($UserHome).TrimEnd('\', '/') -split '[\\/]' | ForEach-Object { [regex]::Escape($_) }) -join '[\\/]'
$report = [regex]::Replace($report, $homePattern, '~', [Text.RegularExpressions.RegexOptions]::IgnoreCase) + "`n"

$copy = Join-Path $folder 'report.md'
[IO.File]::WriteAllText($copy, $report)

$compressed = [IO.MemoryStream]::new()
$gzip = [IO.Compression.GZipStream]::new($compressed, [IO.Compression.CompressionLevel]::SmallestSize)
try {
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes($report)
    $gzip.Write($bytes, 0, $bytes.Length)
}
finally { $gzip.Dispose() }
$payload = [Convert]::ToBase64String($compressed.ToArray())
if ($payload.Length -gt $MaxPayload) {
    Stop-Submission "The report takes $($payload.Length) characters once compressed, more than the $MaxPayload a workflow accepts; shorten the judgement. The report is kept in $copy."
}

$body = Join-Path $folder 'dispatch.json'
[IO.File]::WriteAllText($body, (@{ ref = 'main'; inputs = @{ report = $payload } } | ConvertTo-Json -Compress))
Push-Location $Root
try {
    Invoke-Gh api --method POST 'repos/{owner}/{repo}/actions/workflows/consumption-report.yml/dispatches' --input $body | Out-Null
}
catch { throw "The report could not be dispatched ($($_.Exception.Message)); it is kept in $copy." }
finally {
    Pop-Location
    Remove-Item $body -ErrorAction SilentlyContinue
}

if ($included) { [IO.File]::AppendAllLines($reportedList, [string[]] $included) }
Remove-Item (Join-Path $folder 'report-start.txt') -ErrorAction SilentlyContinue
if (Test-Path $pricing) {
    [IO.File]::AppendAllLines((Join-Path $folder 'priced.txt'), [IO.File]::ReadAllLines($pricing))
    Remove-Item $pricing
}
"Report $id dispatched; a copy is kept in $copy."
