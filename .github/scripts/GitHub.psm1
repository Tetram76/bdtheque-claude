#Requires -Version 7.3
<#
.SYNOPSIS
    The calls to GitHub of the scripts of the harnesses and of the ticket upkeep, through gh.

.DESCRIPTION
    Shared by the quality debt along the way (QualityDebt.psm1, gestion-projet/depot/dette-qualite-au-fil-de-l-eau.md),
    the ticket upkeep (Remove-ErgonomyPoint.ps1 and Sync-PullRequestTickets.ps1,
    choix-implementation/outillage/tenue-des-tickets.md), the documentation audit (Update-DocumentationAudit.ps1,
    gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md) and the pentest audit (Update-PentestAudit.ps1,
    gestion-projet/depot/test-d-intrusion-hebdomadaire.md), the last two through Update-HarnessIssue, which keeps a
    tracking issue with a single list of entries. The security audit (Update-SecurityAudit.ps1,
    gestion-projet/depot/mises-a-jour-des-dependances.md), whose issue has several lists, shares what that one is made
    of: Get-HarnessIssue, Get-ListedEntries and Set-HarnessIssue.

    A call that fails throws: a listing made without the issue or the pull request would read as "nothing to do", the
    very failure a harness exists to prevent. GitHub refuses a call now and then (504 Gateway Timeout), which a second
    attempt passes (PR #695): Invoke-Gh tries a call three times, some seconds apart, for a read or a write that a new
    attempt repeats without harm (a whole description rewritten, a label created with --force, an issue reopened).
    Invoke-GhOnce makes a single attempt, for a write that a new attempt would repeat (an issue created): a
    creation refused after GitHub made it would be made twice.
#>
Set-StrictMode -Version Latest

# gh writes UTF-8, which PowerShell decodes with this encoding: the entries of the harnesses hold non-ASCII text (→) that
# must be read as the issues and the descriptions hold it.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$script:Attempts = 3
$script:RetryDelay = [int]($env:GITHUB_RETRY_SECONDS ?? 10)

function Invoke-GhAttempts([int] $Attempts, [object[]] $Arguments) {
    $call = $Arguments -join ' '
    for ($attempt = 1; ; $attempt++) {
        $failure = $null
        try {
            # Reset first: a command that is not a native program, as gh may be in the tests, leaves it as it was.
            $global:LASTEXITCODE = 0
            $output = & gh @Arguments
            if ($LASTEXITCODE -eq 0) { return $output }
            $failure = "exit code $LASTEXITCODE"
        }
        catch { $failure = $_.Exception.Message }
        if ($attempt -ge $Attempts) { throw "gh $call failed ($failure), $attempt attempts." }
        Write-Warning "gh $call failed ($failure), attempt $attempt of $Attempts; trying again."
        Start-Sleep -Seconds $script:RetryDelay
    }
}

function Invoke-Gh { Invoke-GhAttempts $script:Attempts $args }

function Invoke-GhOnce { Invoke-GhAttempts 1 $args }

# The labels of a tracking issue, created or updated in place.
function Initialize-HarnessLabels([string] $Label, [string] $Color, [string] $Description) {
    Invoke-Gh label create $Label --color $Color --description $Description --force | Out-Null
    # Borne by the tracking issue of every harness, and by them only, whereas the label of a harness also groups its
    # chantiers: the tracking issue is the one with both.
    Invoke-Gh label create harness --color 5319E7 --description 'Tracking issue of a harness, never any other ticket' --force | Out-Null
    # Borne by every ticket created on an agent's own initiative, a tracking issue included.
    Invoke-Gh label create agent --color BFD4F2 --description "Ticket created on an agent's own initiative, not on a request of the user" --force | Out-Null
}

# The entries a tracking issue lists, between the markers of a list, without the fence of their block.
function Get-ListedEntries([string] $Body, [string] $Start = 'list', [string] $End = 'end') {
    $inside = $false
    $entries = foreach ($line in $Body -split '\r?\n' | ForEach-Object Trim) {
        if ($line -eq "<!-- $Start -->") { $inside = $true }
        elseif ($line -eq "<!-- $End -->") { $inside = $false }
        elseif ($inside -and $line -and -not $line.StartsWith('```')) { $line }
    }
    , @($entries)
}

# The tracking issue of a harness (number, body, state), found by its two labels, never by its title, which the user may
# change; $null when there is none yet.
function Get-HarnessIssue([string] $Label) {
    Invoke-Gh issue list --label $Label --label harness --state all --limit 1 --json 'number,body,state' |
        ConvertFrom-Json | Select-Object -First 1
}

function Set-HarnessIssue {
    <#
    .SYNOPSIS
        Rewrites the whole body of the tracking issue of a harness, created when there is none yet.

    .DESCRIPTION
        The issue is never closed (gestion-projet/revue-tickets/issues.md): one found closed is reopened.
    #>
    param(
        # As Get-HarnessIssue returns it.
        [Parameter(Mandatory)] [AllowNull()] [object] $Issue,
        [Parameter(Mandatory)] [string] $Label,
        [Parameter(Mandatory)] [string] $Title,
        [Parameter(Mandatory)] [AllowEmptyString()] [string[]] $Lines
    )

    $body = Join-Path ([IO.Path]::GetTempPath()) "$Label-$([guid]::NewGuid().ToString('N')).md"
    $Lines | ForEach-Object { "$_`n" } | Join-String | Set-Content -LiteralPath $body -NoNewline -Encoding utf8NoBOM
    try {
        if ($Issue) {
            Invoke-Gh issue edit $Issue.number --body-file $body | Out-Null
        }
        else {
            # Only the initial title: the user may change it. The type of a tracking issue is Task, set at its creation
            # through the REST API, which gh issue create cannot.
            Invoke-GhOnce api 'repos/{owner}/{repo}/issues' -f "title=$Title" -F "body=@$body" `
                -f type=Task -f "labels[]=$Label" -f 'labels[]=harness' -f 'labels[]=agent' --jq .number | Out-Null
        }
    }
    finally {
        Remove-Item -LiteralPath $body
    }

    # The state is set, which an issue reopened meanwhile (by .github/workflows/harness-tracking-issue.yml) takes
    # harmlessly, where gh issue reopen would fail. A refusal only warns: the entries are written, hence known at the next
    # run, which tries again; failing here would lose the notification of the new ones.
    if ($Issue -and $Issue.state -ne 'OPEN') {
        try { Invoke-Gh api -X PATCH "repos/{owner}/{repo}/issues/$($Issue.number)" -f state=open --silent | Out-Null }
        catch { Write-Warning "The tracking issue #$($Issue.number) could not be set open: $($_.Exception.Message)" }
    }
}

function Update-HarnessIssue {
    <#
    .SYNOPSIS
        Writes the entries of a harness in its tracking issue, and returns those absent from the previous list.

    .DESCRIPTION
        The tracking issue of a harness with a single list of entries (gestion-projet/revue-tickets/issues.md): found by
        the label of the harness and harness, never by its title, which the user may change. Its body is a state, not a
        history: the description, the date of the last run, the entries between their markers. Rewriting it whole drops
        the date of the last treatment, which makes the next one due. The issue is never closed, even with no entry
        left: one found closed is reopened. The first run, without issue, sets the reference: nothing is new.
    #>
    param(
        [Parameter(Mandatory)] [string] $Label,
        [Parameter(Mandatory)] [string] $Color,
        [Parameter(Mandatory)] [string] $LabelDescription,
        [Parameter(Mandatory)] [string] $Title,
        [Parameter(Mandatory)] [string] $Description,
        [string[]] $Entries = @()
    )

    Initialize-HarnessLabels $Label $Color $LabelDescription

    $issue = Get-HarnessIssue $Label
    # Always an array: an if statement unrolls its output, which would turn an empty list into $null. The array is then
    # returned whole (, $new), never unrolled by the pipeline: the caller gets a string[], empty when nothing is new.
    [string[]] $new = @(if ($issue) { $Entries | Where-Object { $_ -cnotin (Get-ListedEntries $issue.body) } })

    Set-HarnessIssue -Issue $issue -Label $Label -Title $Title -Lines @(
        $Description
        ''
        "Dernier contrôle : $([DateTime]::UtcNow.ToString('yyyy-MM-dd'))"
        ''
        '<!-- list -->'
        '```text'
        $Entries
        '```'
        '<!-- end -->'
    )

    , $new
}

Export-ModuleMember -Function Invoke-Gh, Invoke-GhOnce, Initialize-HarnessLabels, Get-HarnessIssue, Get-ListedEntries, Set-HarnessIssue,
    Update-HarnessIssue
