#Requires -Version 7.3
<#
.SYNOPSIS
    Gives a pull request the labels and the milestone of the ticket, or of the linked tickets, it closes.

.DESCRIPTION
    A pull request bears the labels of the tickets it closes and follows their changes
    (gestion-projet/revue-tickets/lien-entre-pull-requests-et-issues.md), and the milestone of its ticket, or, for linked
    tickets, the one of the current version (gestion-projet/depot/rattachement-a-un-jalon.md). Run by
    .github/workflows/ticket-upkeep.yml for a pull request whose description may have changed (-PullRequest), or for each
    open pull request that closes a ticket whose labels or milestone changed (-Issue).

    What the user put on the pull request is never removed: a label, or a milestone, is removed or replaced only when the
    last event that put it is of the workflow itself. The sessions of the agents act under the account of the user, so
    they leave the labels and the milestone of such a pull request to the workflow. Only what differs is written.

.EXAMPLE
    ./.github/scripts/Sync-PullRequestTickets.ps1 -PullRequest 882
.EXAMPLE
    ./.github/scripts/Sync-PullRequestTickets.ps1 -Issue 856
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, ParameterSetName = 'PullRequest')]
    [int] $PullRequest,

    [Parameter(Mandatory, ParameterSetName = 'Issue')]
    [int] $Issue
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'GitHub.psm1') -Force

# The login under which the events of GITHUB_TOKEN appear.
$workflowActor = 'github-actions[bot]'

$closingPullRequestsQuery = @'
query($owner: String!, $repo: String!, $number: Int!) {
  repository(owner: $owner, name: $repo) {
    nameWithOwner
    issue(number: $number) {
      closedByPullRequestsReferences(first: 50) { nodes { number state repository { nameWithOwner } } }
    }
  }
}
'@

$closedTicketsQuery = @'
query($owner: String!, $repo: String!, $number: Int!) {
  repository(owner: $owner, name: $repo) {
    nameWithOwner
    pullRequest(number: $number) {
      milestone { number title }
      labels(first: 100) { nodes { name } }
      closingIssuesReferences(first: 50) {
        nodes {
          number
          repository { nameWithOwner }
          milestone { number title }
          labels(first: 100) { nodes { name } }
        }
      }
    }
  }
}
'@

function Get-RepositoryData([string] $Query, [int] $Number) {
    $answer = Invoke-Gh api graphql -f "query=$Query" -F 'owner={owner}' -F 'repo={repo}' -F "number=$Number"
    ($answer | ConvertFrom-Json).data.repository
}

# GitHub links tickets and pull requests across repositories: the numbers, the labels and the milestones of another
# repository are not those of this one.
function Select-OwnReference([object] $Repository, [object[]] $References) {
    $References | Where-Object { $_.repository.nameWithOwner -eq $Repository.nameWithOwner }
}

# The open milestone of the lowest version, a milestone being closed when its version is published.
function Get-CurrentMilestone {
    Invoke-Gh api 'repos/{owner}/{repo}/milestones?state=open&per_page=100' |
        ConvertFrom-Json |
        Sort-Object { [version] $_.title.TrimStart('v') } |
        Select-Object -First 1
}

function Get-TicketMilestone([object[]] $Tickets) {
    $milestones = @($Tickets | ForEach-Object milestone | Where-Object { $_ })
    if (-not $milestones) { return $null }
    if ($Tickets.Count -eq 1) { return $milestones[0] }
    Get-CurrentMilestone
}

# The events that put a label or a milestone on the pull request, oldest first.
function Get-PutEvents([int] $Number) {
    $filter = '.[] | select(.event == "labeled" or .event == "milestoned") | {event, name: (.label.name // .milestone.title), actor: .actor.login} | tojson'
    Invoke-Gh api --paginate "repos/{owner}/{repo}/issues/$Number/events?per_page=100" --jq $filter | ConvertFrom-Json
}

function Test-PutByWorkflow([object[]] $Events, [string] $Kind, [string] $Name) {
    $last = $Events | Where-Object { $_.event -eq $Kind -and $_.name -eq $Name } | Select-Object -Last 1
    $null -ne $last -and $last.actor -eq $workflowActor
}

function Sync-PullRequest([int] $Number) {
    $repository = Get-RepositoryData $closedTicketsQuery $Number
    $current = $repository.pullRequest
    $tickets = @(Select-OwnReference $repository $current.closingIssuesReferences.nodes)

    $labels = @($current.labels.nodes | ForEach-Object name)
    $expected = @($tickets | ForEach-Object { $_.labels.nodes } | ForEach-Object name | Sort-Object -Unique)
    $missing = @($expected | Where-Object { $_ -notin $labels })
    $surplus = @($labels | Where-Object { $_ -notin $expected })

    $milestone = Get-TicketMilestone $tickets
    $milestoneDiffers = ${milestone}?.number -ne $current.milestone?.number

    $putEvents = @(if ($surplus -or ($milestoneDiffers -and $current.milestone)) { Get-PutEvents $Number })
    $removed = @($surplus | Where-Object { Test-PutByWorkflow $putEvents 'labeled' $_ })
    $changesMilestone = $milestoneDiffers -and
        (-not $current.milestone -or (Test-PutByWorkflow $putEvents 'milestoned' $current.milestone.title))

    $path = "repos/{owner}/{repo}/issues/$Number"
    if ($missing) {
        $fields = @($missing | ForEach-Object { '-f'; "labels[]=$_" })
        Invoke-Gh api "$path/labels" @fields --silent | Out-Null
    }
    foreach ($label in $removed) {
        Invoke-Gh api -X DELETE "$path/labels/$([uri]::EscapeDataString($label))" --silent | Out-Null
    }
    if ($changesMilestone) {
        Invoke-Gh api -X PATCH $path -F "milestone=$(${milestone}?.number ?? 'null')" --silent | Out-Null
    }

    $changes = @(
        $missing | ForEach-Object { "label $_ added" }
        $removed | ForEach-Object { "label $_ removed" }
        if ($changesMilestone) { "milestone $(${milestone}?.title ?? 'none')" }
    )
    "Pull request #${Number}: $($changes ? $changes -join ', ' : 'nothing to change')."
}

if ($PSCmdlet.ParameterSetName -eq 'PullRequest') {
    Sync-PullRequest $PullRequest
    return
}

$repository = Get-RepositoryData $closingPullRequestsQuery $Issue
$closing = @(Select-OwnReference $repository $repository.issue.closedByPullRequestsReferences.nodes | Where-Object state -EQ 'OPEN')
if (-not $closing) { "No open pull request closes ticket #$Issue." }
foreach ($node in $closing) { Sync-PullRequest $node.number }
