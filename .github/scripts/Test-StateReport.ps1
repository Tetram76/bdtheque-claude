#Requires -Version 7.3
<#
.SYNOPSIS
    Checks the state report of an interrupted chantier and puts the verdict on the head commit of its pull request.

.DESCRIPTION
    The form of the report is fixed by its template, in
    gestion-projet/gouvernance/interruption-et-reprise-d-un-chantier.md: this script reads it there, so that the template
    and its check never differ. Run by .github/workflows/state-report.yml each time a comment that is the report, or was,
    is published, edited or deleted: whatever changed, and whoever did it, what is judged is the report the pull request
    now holds, the last one of the owner, so that no verdict outlives its report.

    The verdict is the commit status "State report" (choix-implementation/outillage/rapport-d-etat.md): success, or failure
    with the faults. A faulty report is not a failure of this script, which only fails without a verdict to give.

.EXAMPLE
    ./.github/scripts/Test-StateReport.ps1 -PullRequest 921 -Run https://github.com/<owner>/<repo>/actions/runs/<id>
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [int] $PullRequest,

    # The address of the run, whose log gives every fault.
    [Parameter(Mandatory)]
    [string] $Run,

    [string] $Template = (Join-Path $PSScriptRoot '../../.speckit/gestion-projet/gouvernance/interruption-et-reprise-d-un-chantier.md')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GitHub.psm1') -Force

$marker = '<!-- state-report -->'
# The longest description GitHub takes for a commit status.
$longestDescription = 140

function Read-Template([string] $Path) {
    $lines = [Collections.Generic.List[string]]::new()
    foreach ($line in Get-Content -LiteralPath $Path | ForEach-Object Trim) {
        if ($lines.Count -and $line -eq '```') { return , $lines.ToArray() }
        if ($lines.Count -or $line -eq $marker) { $lines.Add($line) }
    }
    throw "No template of the state report in $Path."
}

# The titles of the report and the lines under each, blank ones left out. The fences of a code block are no content: an
# empty block says nothing. What it holds is only content, since an exact message, or a command, may look like a title or an
# entry: it keeps a leading space, which no other line has.
function Get-Section([string[]] $Lines) {
    $section = $null
    $inCode = $false
    foreach ($line in $Lines | ForEach-Object Trim) {
        if ($line -match '^(```[^`]*|~~~.*)$') { $inCode = -not $inCode; continue }
        if (-not $inCode -and $line -match '^#{2,3} (?<title>.+)$') {
            if ($section) { $section }
            $section = [pscustomobject]@{ Title = $Matches.title; Lines = [Collections.Generic.List[string]]::new() }
        }
        elseif ($section -and $line) { $section.Lines.Add($inCode ? " $line" : $line) }
    }
    if ($section) { $section }
}

# What follows "- <label> :", on the same line or, for a block, on the next one; $null when there is nothing.
function Get-Value([object] $Section, [string] $Label) {
    $start = "- $Label :"
    for ($i = 0; $i -lt $Section.Lines.Count; $i++) {
        if (-not $Section.Lines[$i].StartsWith($start)) { continue }
        $value = $Section.Lines[$i].Substring($start.Length).Trim()
        if ($value) { return $value.Trim('`') }
        if ($i + 1 -lt $Section.Lines.Count -and -not $Section.Lines[$i + 1].StartsWith('- ')) { return $Section.Lines[$i + 1] }
    }
    $null
}

function Get-TitleFault([object[]] $Expected, [object[]] $Found) {
    $titles = @($Expected | ForEach-Object Title)
    $foundTitles = @($Found | ForEach-Object Title)
    $missing = @($titles | Where-Object { $_ -cnotin $foundTitles })
    $missing | ForEach-Object { "missing section: $_" }
    if (-not $missing -and ($titles -join "`n") -cne ($foundTitles -join "`n")) { 'sections added or out of order' }
}

function Get-ContentFault([object[]] $Expected, [object[]] $Found) {
    foreach ($model in $Expected | Where-Object { $_.Lines.Count }) {
        $section = $Found | Where-Object Title -CEQ $model.Title | Select-Object -First 1
        if (-not $section) { continue }
        if (-not $section.Lines.Count) { "empty section: $($model.Title)"; continue }
        foreach ($line in $model.Lines) {
            if ($line -match '^- (?<label>[^<:]+) : ' -and -not (Get-Value $section $Matches.label)) {
                "missing in $($model.Title): $($Matches.label)"
            }
        }
    }
}

function Get-PlaceholderFault([string[]] $Form, [string[]] $Report) {
    $text = $Report -join "`n"
    [regex]::Matches($Form -join "`n", '<[^!>][^>]*>').Value | Select-Object -Unique | Where-Object { $text.Contains($_) } |
        ForEach-Object { "left as in the template: $_" }
}

# What only the session had is lost with its container: the report is worth what was pushed.
function Get-PullRequestFault([object[]] $Found, [object] $Current) {
    if (-not $Current.draft) { 'pull request is not a draft' }

    $marks = $Found | Where-Object Title -CEQ 'Repères' | Select-Object -First 1
    if (-not $marks) { return }
    $branch = Get-Value $marks 'Branche'
    if ($branch -and $branch -cne $Current.ref) { "branch is not that of the pull request: $($Current.ref)" }
    $commit = Get-Value $marks 'Dernier commit poussé'
    if ($commit -and -not ($commit -match '^[0-9a-f]{7,40}$' -and $Current.sha.StartsWith($commit))) {
        "commit is not the head of the pull request: $($Current.sha.Substring(0, 8))"
    }
}

$form = Read-Template $Template
$ownReports = ".[] | select(.author_association == `"OWNER`" and (.body | startswith(`"$marker`"))) | {body} | tojson"
$reports = @(Invoke-Gh api --paginate "repos/{owner}/{repo}/issues/$PullRequest/comments?per_page=100" --jq $ownReports)
$current = Invoke-Gh api "repos/{owner}/{repo}/pulls/$PullRequest" --jq '{ref: .head.ref, sha: .head.sha, draft}' | ConvertFrom-Json

$faults = @(
    if ($reports) {
        $report = ($reports[-1] | ConvertFrom-Json).body -split '\r?\n'
        $expected = @(Get-Section $form)
        $found = @(Get-Section $report)
        Get-TitleFault $expected $found
        Get-ContentFault $expected $found
        Get-PlaceholderFault $form $report
        Get-PullRequestFault $found $current
    }
    else { 'no state report' }
)
$description = $faults ? $faults -join '; ' : 'complete'
"State report of pull request #${PullRequest}: $description"

if ($description.Length -gt $longestDescription) { $description = $description.Substring(0, $longestDescription - 1) + '…' }
Invoke-Gh api "repos/{owner}/{repo}/statuses/$($current.sha)" -f 'context=State report' -f "state=$($faults ? 'failure' : 'success')" `
    -f "description=$description" -f "target_url=$Run" --silent | Out-Null
