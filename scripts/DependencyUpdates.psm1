#Requires -Version 7
<#
.SYNOPSIS
    The GitHub Actions of the version watch, as Get-DependencyUpdates.ps1 reads them.

.DESCRIPTION
    Version watch of gestion-projet/depot/mises-a-jour-des-dependances.md. The releases of an action are read by git
    rather than by the GitHub API: a cloud session's proxy lets git read any public repository, but its gh reaches the
    API of the session's own repository only, so the watch would stop there at the first action.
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
    The date a release appeared in its repository: the date of its annotated tag, else of the commit its lightweight tag
    designates, fetched alone without its files. Without the API, it is the closest date to the publication of the
    release: a release is only published on an existing tag, so this date may precede it, never follow it.
    #>
    param([string] $Repository, [string] $Tag)
    $local = Join-Path ([System.IO.Path]::GetTempPath()) "dependency-updates-$([guid]::NewGuid().ToString('N'))"
    try {
        git init --quiet --bare $local
        git -C $local fetch --quiet --depth=1 --filter=tree:0 --no-tags "https://github.com/$Repository.git" "+refs/tags/${Tag}:refs/tags/$Tag"
        if ($LASTEXITCODE -ne 0) { throw "Action ${Repository}: fetching $Tag failed with exit code $LASTEXITCODE." }
        $date = git -C $local for-each-ref --format='%(if)%(taggerdate)%(then)%(taggerdate:iso-strict)%(else)%(committerdate:iso-strict)%(end)' "refs/tags/$Tag"
        # Without a date, the release would pass for an old one (New-Update): it would escape the wait of 7 days.
        if (-not $date) { throw "Action ${Repository}: no date for $Tag." }
        $date
    }
    finally {
        Remove-Item $local -Recurse -Force -ErrorAction SilentlyContinue
    }
}

Export-ModuleMember -Function Get-ActionReleases, Get-ActionPublished
