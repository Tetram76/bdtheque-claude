#Requires -Version 7
<#
.SYNOPSIS
    The releases that Get-DependencyUpdates.ps1 reads for the version watch, and the lines it reports.

.DESCRIPTION
    Version watch of gestion-projet/depot/mises-a-jour-des-dependances.md. The releases of an action and their commits
    are read by git rather than by the GitHub API: a cloud session's proxy lets git read any public repository, but its
    gh reaches the API of the session's own repository only, so the watch would stop there at the first action. Only
    their publication dates need the API: unreadable there, they are unknown, never guessed.
#>

$ErrorActionPreference = 'Stop'

function Get-ActionReleases {
    <#
    The releases of an action: its vX.Y.Z tags, each with the commit it designates, the one an annotated tag peels to
    (its ^{} line) rather than the tag object itself, which is never the commit a workflow pins.
    #>
    param([string] $Repository)
    $lines = git ls-remote --tags "https://github.com/$Repository.git"
    if ($LASTEXITCODE -ne 0) { throw "Action ${Repository}: git ls-remote failed with exit code $LASTEXITCODE." }
    $commits = @{}
    foreach ($line in $lines) {
        $sha, $ref = $line -split '\t'
        if ($ref -match '^refs/tags/(v\d+\.\d+\.\d+)(\^\{\})?$' -and ($Matches[2] -or -not $commits.ContainsKey($Matches[1]))) {
            $commits[$Matches[1]] = $sha
        }
    }
    $getPublished = ${function:Get-ActionPublished}
    foreach ($tag in $commits.Keys) {
        $name = $tag
        [pscustomobject]@{
            Version   = [version] $name.Substring(1)
            Name      = $name
            Commit    = $commits[$name]
            Published = { & $getPublished $Repository $name }.GetNewClosure()
        }
    }
}

function Get-ActionPublished {
    <#
    The publication date of a release, which only its GitHub release gives: the date of a tag, or of its commit, says
    when the object was made, not when the version was published, and can be years older (git for-each-ref, taggerdate
    and committerdate). Where the API cannot be read (a cloud session's proxy refuses the API of any other repository)
    or the tag has no release, the date is unknown: $null, which New-Update never takes for an old date.
    #>
    param([string] $Repository, [string] $Tag)
    $published = gh api "repos/$Repository/releases/tags/$Tag" --jq '.published_at' 2>$null
    if ($LASTEXITCODE -ne 0 -or -not $published) {
        Write-Warning "Action ${Repository}: the publication date of $Tag cannot be read (release API refused, or no release)."
        return $null
    }
    $published
}

function Get-UpdateKind {
    param([version] $Current, [version] $Latest)
    if ($Latest.Major -ne $Current.Major) { 'major' }
    elseif ($Latest.Minor -ne $Current.Minor) { 'minor' }
    else { 'patch' }
}

function New-Update {
    <#
    A line of the watch. TooRecent tells whether the version was published less than $MinimumAgeDays ago, which the
    update policy waits before taking it; an unknown publication date gives 'unknown', never $false: a version that may
    have been published yesterday is not one that waited long enough.
    #>
    param(
        [string] $Component, [string] $Current, [string] $Latest, [version] $CurrentVersion, [version] $LatestVersion,
        $Published, [DateTimeOffset] $Now, [int] $MinimumAgeDays
    )
    [pscustomobject]@{
        Component = $Component
        Current   = $Current
        Latest    = $Latest
        Kind      = Get-UpdateKind $CurrentVersion $LatestVersion
        Published = if ($Published) { ([DateTimeOffset] $Published).ToString('yyyy-MM-dd') } else { '' }
        TooRecent = if ($Published) { ($Now - [DateTimeOffset] $Published).TotalDays -lt $MinimumAgeDays } else { 'unknown' }
    }
}

function New-SeriesUpdate {
    <#
    A line of the watch for a technology of which the repository states only the series (e.g. PowerShell 7.4, Java 21):
    the environment that provides it brings its patches, so only a newer series calls for a change of the repository.
    Returns nothing when the series in use is the latest one, or ahead of it.
    #>
    param(
        [string] $Component, [string] $CurrentSeries, [string] $Latest, [string] $LatestSeries,
        $Published, [DateTimeOffset] $Now, [int] $MinimumAgeDays
    )
    # [version] refuses a major version alone.
    $currentVersion, $latestVersion = $CurrentSeries, $LatestSeries | ForEach-Object { [version] ($_ -match '\.' ? $_ : "$_.0") }
    if ($latestVersion -gt $currentVersion) {
        New-Update $Component $CurrentSeries $Latest $currentVersion $latestVersion $Published -Now $Now -MinimumAgeDays $MinimumAgeDays
    }
}

function ConvertFrom-UbuntuMetaRelease {
    <#
    The long-term support releases of Ubuntu, oldest first, from the list its own upgrade tool reads
    (changelogs.ubuntu.com/meta-release-lts): one block of "Key: value" lines per release. Name is the code name, which
    the tags of some images bear instead of the version; the version loses its point release, which no tag bears.
    #>
    param([string] $Content)
    $releases = foreach ($block in $Content -split '(?:\r?\n){2,}') {
        if ($block -match '(?m)^Dist: (\S+)') {
            $name = $Matches[1]
            if ($block -notmatch '(?m)^Version: (\d+\.\d+)') { throw "Ubuntu ${name}: no version in the list of the releases." }
            $version = $Matches[1]
            if ($block -notmatch '(?m)^Date: \w+, (.+?) UTC') { throw "Ubuntu ${name}: no date in the list of the releases." }
            [pscustomobject]@{
                Name      = $name
                Version   = $version
                # Not ParseExact: the months are abbreviated or not, the hours on one digit or two.
                Published = [DateTimeOffset]::Parse($Matches[1], [cultureinfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::AssumeUniversal)
                Supported = $block -match '(?m)^Supported: 1'
            }
        }
    }
    if (-not ($releases | Where-Object Supported)) { throw 'No supported Ubuntu LTS in the list of the releases.' }
    $releases | Sort-Object { [version] $_.Version }
}

Export-ModuleMember -Function Get-ActionReleases, Get-ActionPublished, New-Update, New-SeriesUpdate, ConvertFrom-UbuntuMetaRelease
