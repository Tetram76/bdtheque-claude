#Requires -Version 7.3
<#
.SYNOPSIS
    Gathers in one file the consumption reports the sessions submitted since a date.

.DESCRIPTION
    Each report a session submits (scripts/Submit-SessionConsumption.ps1) is kept as an artifact by the workflow
    .github/workflows/consumption-report.yml. The weekly treatment of the consumption harness
    (gestion-projet/gouvernance/traitement-des-releves-de-consommation.md) reads them together: this script downloads
    those created since the given date, and not yet expired, and writes them in one file, oldest first, each once (a
    dispatch GitHub accepted twice stores the same report twice, under the same identifier).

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

[IO.File]::WriteAllText($Output, ($reports -join "`n`n---`n`n") + "`n")
"$($reports.Count) relevé(s) depuis le $($Since.ToString('yyyy-MM-dd')) dans $Output."
