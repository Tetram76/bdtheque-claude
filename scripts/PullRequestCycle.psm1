#Requires -Version 7.4
<#
.SYNOPSIS
    What the scripts of the cycle of a pull request share: the outcome of a check, the reading of GitHub through its REST
    API, and what Codex says of its budget and of its reviews.

.DESCRIPTION
    Used by scripts/Test-PushReadiness.ps1, scripts/Test-PullRequestReadiness.ps1, scripts/Get-CodexBudget.ps1 and
    scripts/Complete-PullRequest.ps1 (choix-implementation/outillage/cycle-d-une-pull-request.md).

    A check that cannot be read is never favourable: whatever its body throws gives the state 'unreadable', and only a
    report whose checks are all 'ok' or 'info' is ready.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Invoke-Gh fails on a call that still fails after its attempts, instead of returning nothing.
Import-Module (Join-Path $PSScriptRoot '../.github/scripts/GitHub.psm1')

$script:Codex = 'chatgpt-codex-connector[bot]'

function New-CheckResult {
    param(
        [Parameter(Mandatory)] [ValidateSet('ok', 'to do', 'unreadable', 'info')] [string] $State,
        [Parameter(Mandatory)] [string[]] $Detail
    )
    [pscustomobject]@{ Name = $null; State = $State; Detail = $Detail }
}

# Runs a check, whose body returns one New-CheckResult.
function Invoke-Check([string] $Name, [scriptblock] $Body) {
    try {
        $result = & $Body
        if (@($result).Count -ne 1 -or -not $result.State) { throw 'the check gave no single outcome' }
    }
    catch { $result = New-CheckResult unreadable $_.Exception.Message }
    $result.Name = $Name
    $result
}

# Writes the outcome of the checks, one per line followed by its details, then the conclusion; returns whether all are
# favourable. Written to the information stream: the return value stays alone on the output.
function Write-CheckReport([object[]] $Check, [string] $Ready, [string] $NotReady) {
    foreach ($entry in $Check) {
        Write-Host "[$($entry.State)] $($entry.Name): $($entry.Detail[0])"
        $entry.Detail | Select-Object -Skip 1 | ForEach-Object { Write-Host "    $_" }
    }
    $left = @($Check | Where-Object State -In 'to do', 'unreadable')
    Write-Host ($left ? "$NotReady ($($left.Name -join ', '))" : $Ready)
    -not $left
}

# Every item of a list of the REST API. Paged here rather than by gh --paginate, which stops at the first page without a
# word behind the proxy of a cloud session.
function Get-GitHubItem([string] $Endpoint, [string] $Fields) {
    $separator = $Endpoint.Contains('?') ? '&' : '?'
    for ($page = 1; ; $page++) {
        $items = @((Invoke-Gh api "$Endpoint${separator}per_page=100&page=$page" --jq "[.[]|$Fields]") -join "`n" | ConvertFrom-Json)
        $items
        if ($items.Count -lt 100) { return }
    }
}

function Get-PullRequest([int] $Number) {
    (Invoke-Gh api "repos/{owner}/{repo}/pulls/$Number") -join "`n" | ConvertFrom-Json
}

# The mention of Codex starts a paid task wherever it is written on GitHub (gestion-projet/gouvernance/budget-ia.md).
function Test-CodexMention([string] $Text) { $Text -match '@codex' }

function Get-CodexComment([string] $Endpoint) {
    Get-GitHubItem $Endpoint '{login:.user.login,created_at,updated_at,html_url,body}' | Where-Object login -CEQ $script:Codex
}

# Whether Codex left a reaction (+1, eyes) on the description of a pull request.
function Test-CodexReaction([int] $Number, [string] $Content) {
    [bool] @(Get-GitHubItem "repos/{owner}/{repo}/issues/$Number/reactions" '{login:.user.login,content}' |
            Where-Object { $_.login -ceq $script:Codex -and $_.content -eq $Content })
}

<#
.SYNOPSIS
    Whether an exhausted quota of Codex forbids to trigger a review now: 'ok', or 'to do' with the end of the delay.

.DESCRIPTION
    Two quotas, shared by all the pull requests, closed ones included
    (gestion-projet/revue-tickets/revue-codex-bloquante.md, « Budget de Codex épuisé »): the last notice blocks for
    5 hours; two successive notices of the week 5 hours apart or more, without any sign of a review since the first,
    tell that the weekly quota is the exhausted one, reset on Tuesday at 00:00 in Paris.
#>
function Get-CodexBudget([DateTimeOffset] $Now = [DateTimeOffset]::UtcNow) {
    $window = [timespan]::FromHours(5)
    $paris = [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Paris')
    $today = [TimeZoneInfo]::ConvertTime($Now, $paris).Date
    $tuesday = $today.AddDays( - (([int] $today.DayOfWeek + 5) % 7))
    $weekStart, $weekEnd = $tuesday, $tuesday.AddDays(7) | ForEach-Object { [DateTimeOffset]::new($_, $paris.GetUtcOffset($_)) }
    $since = ($Now - $window), $weekStart | Sort-Object | Select-Object -First 1
    $format = { param($time) [TimeZoneInfo]::ConvertTime($time, $paris).ToString('yyyy-MM-dd HH:mm') + ' (Paris)' }

    $comments = @(Get-CodexComment "repos/{owner}/{repo}/issues/comments?since=$($since.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"))" |
            ForEach-Object {
                [pscustomobject]@{
                    Created = [DateTimeOffset] $_.created_at; Updated = [DateTimeOffset] $_.updated_at; Url = $_.html_url
                    IsNotice = $_.body -match 'usage limit'
                }
            })
    $notices = @($comments | Where-Object IsNotice | Sort-Object Created)
    if (-not $notices) { return New-CheckResult ok 'no notice of an exhausted quota in force' }
    $lastReview = $comments | Where-Object IsNotice -EQ $false | Sort-Object Updated | Select-Object -Last 1
    $unanswered = @($notices | Where-Object { $_.Created -ge $weekStart -and (-not $lastReview -or $_.Created -gt $lastReview.Updated) })
    $until = $notices[-1].Created + $window
    for ($i = 1; $i -lt $unanswered.Count; $i++) {
        if ($unanswered[$i].Created - $unanswered[$i - 1].Created -ge $window) { $until = $weekEnd }
    }
    if ($until -gt $Now) {
        return New-CheckResult 'to do' "blocked until $(& $format $until), unless the notice names another end: $($notices[-1].Url)"
    }
    if ($unanswered) {
        return New-CheckResult 'to do' ("read $($unanswered[-1].Url): blocked until $(& $format $weekEnd) if it names the weekly quota, " +
            'clear otherwise')
    }
    New-CheckResult ok 'the last notice is over, and Codex has reviewed since'
}

<#
.SYNOPSIS
    Whether Codex approved a commit of a pull request.

.DESCRIPTION
    Two forms (gestion-projet/revue-tickets/revue-codex-bloquante.md): a conclusion that names the commit, or a 👍, which
    names none. The 👍 counts only when the summary Codex keeps on the pull request says that its last completed review,
    without finding, is of that very commit: without it, nothing read here ties the 👍 to the commit.
#>
function Get-CodexApproval([int] $Number, [string] $Sha) {
    $comments = @(Get-CodexComment "repos/{owner}/{repo}/issues/$Number/comments")
    $review = $comments | ForEach-Object { if ($_.body -match '<!-- codex-review-state:v1 (?<state>\{.*\}) -->') { ($Matches['state'] | ConvertFrom-Json).code_review } } |
        Select-Object -Last 1
    $ofHead = $review -and $review.commit_sha -eq $Sha
    if ($ofHead -and $review.status -eq 'completed' -and $review.has_any_findings) {
        return New-CheckResult 'to do' 'the review of the head commit has findings'
    }
    $conclusion = $comments | Where-Object {
        $_.body -match 'codex-review-receipt' -and $_.body -match 'find any major issues' -and
        $_.body -match 'Reviewed commit:\*+ `(?<commit>[0-9a-f]{7,40})`' -and $Sha.StartsWith($Matches['commit'])
    }
    if ($conclusion) { return New-CheckResult ok 'the conclusion of Codex names the head commit' }
    if (Test-CodexReaction $Number 'eyes') { return New-CheckResult 'to do' 'a review is running' }
    if ($ofHead -and $review.status -eq 'completed' -and $review.has_any_findings -eq $false -and (Test-CodexReaction $Number '+1')) {
        return New-CheckResult ok '👍 of Codex, whose last completed review is of the head commit'
    }
    New-CheckResult 'to do' ("no approval of the head commit $($Sha.Substring(0, 7)); last review: " +
        ($review ? "$("$($review.commit_sha)".PadRight(7).Substring(0, 7)) $($review.status)" : 'none'))
}

Export-ModuleMember -Function New-CheckResult, Invoke-Check, Write-CheckReport, Get-GitHubItem, Get-PullRequest, Test-CodexMention,
    Test-CodexReaction, Get-CodexBudget, Get-CodexApproval
