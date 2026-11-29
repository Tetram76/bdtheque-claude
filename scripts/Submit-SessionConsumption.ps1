#Requires -Version 7.3
<#
.SYNOPSIS
    Submits the consumption report of the session: its measured part and the judgement of the session.

.DESCRIPTION
    The report of a session (gestion-projet/gouvernance/releve-de-consommation.md) joins what
    scripts/Get-SessionConsumption.ps1 sums up of the records of the hook and the judgement the session wrote, a Markdown
    file with its five sections. The report is dispatched to the workflow .github/workflows/consumption-report.yml,
    which keeps it as an artifact for the weekly treatment: nothing is committed, nothing accumulates on an issue, and
    an artifact expires by itself.

    The dispatch goes through the REST API of GitHub (gh api), the only one the GitHub proxy of a cloud session lets
    through (documentation of Claude Code, Cloud environments). The report travels gzip-compressed and base64-encoded,
    within the 65,535 characters of the inputs of a workflow (documentation of GitHub, Workflow syntax). A dispatch that
    GitHub refuses is tried again (.github/scripts/GitHub.psm1): one accepted twice stores the report twice, which the
    treatment counts once, by its identifier.

    The report is kept in the consumption folder of the scratchpad, report.md; once dispatched, the names of the record
    files it covered are added to reported.txt, which the next report of the session leaves out. A failed dispatch leaves
    the records to the next report.

.EXAMPLE
    ./scripts/Submit-SessionConsumption.ps1 -Scratchpad $scratchpad -Judgement "$scratchpad/judgement.md"
#>
[CmdletBinding()]
param(
    # The scratchpad folder of the session, whose consumption folder holds the records of the hook.
    [Parameter(Mandatory)] [string] $Scratchpad,
    # The judgement of the session, in Markdown, with its five sections.
    [Parameter(Mandatory)] [string] $Judgement,
    [string] $Root = (git rev-parse --show-toplevel),
    [string] $UserHome = [Environment]::GetFolderPath('UserProfile'),
    # The largest input of a workflow, a little under the 65,535 characters GitHub accepts.
    [int] $MaxPayload = 65000
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1') -Force

$Sections = '## Utile', '## Inutile', "## Découvert faute de l'avoir reçu", '## Induit en erreur', '## Détours'
$judgementText = [IO.File]::ReadAllText($Judgement)
$missing = @($Sections | Where-Object { $judgementText -notmatch "(?m)^$([regex]::Escape($_))\s*$" })
if ($missing) { throw "The judgement lacks these sections: $($missing -join ', ')." }

$folder = Join-Path $Scratchpad 'consumption'
New-Item -ItemType Directory -Force $folder | Out-Null
# The record files the report covers, fixed before summing up: the hook keeps recording in the background meanwhile,
# and a record written after this list goes to the next report, whatever its time.
$reportedList = Join-Path $folder 'reported.txt'
$reported = [Collections.Generic.HashSet[string]]::new([string[]] @(if (Test-Path $reportedList) { Get-Content $reportedList }))
$included = @(Get-ChildItem $folder -Filter *.json | ForEach-Object Name | Where-Object { -not $reported.Contains($_) })
$summary = & (Join-Path $PSScriptRoot 'Get-SessionConsumption.ps1') -Scratchpad $Scratchpad -Root $Root -UserHome $UserHome -RecordFiles $included

$id = [Guid]::NewGuid().ToString('N')
$branch = git -C $Root branch --show-current 2>$null
$environment = if ($env:CLAUDE_CODE_REMOTE -eq 'true') { 'cloud' } else { 'poste' }
$report = @(
    '# Relevé de consommation d''une session'
    ''
    "- Relevé : $id"
    "- Date : $([DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ'))"
    "- Branche : $(if ($LASTEXITCODE -eq 0 -and $branch) { $branch } else { '—' })"
    "- Environnement : $environment"
    ''
    $summary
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
    throw "The report takes $($payload.Length) characters once compressed, more than the $MaxPayload a workflow accepts; shorten the judgement. The report is kept in $copy."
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
"Report $id dispatched; a copy is kept in $copy."
