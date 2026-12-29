#Requires -Version 7
<#
.SYNOPSIS
    Lists the newer versions available for every technology the project uses, not only those of its code, the known
    vulnerabilities of its NuGet packages and the result of the daily security audit.

.DESCRIPTION
    Version watch of gestion-projet/depot/mises-a-jour-des-dependances.md, run by the agent when the treatment of the
    security harness is due, and by the daily security audit, which tells from the versions whether it is. It only reads
    official sources and changes nothing: the upgrade itself, with its review, is the agent's work.

    Covered: NuGet packages (Directory.Packages.props) and local .NET tools, .NET SDK and runtime
    images, PostgreSQL image, ZAP image of the pentest audit, GitHub Actions of the workflows; then, by their long-term
    support series only, PowerShell, Java, and Ubuntu, of the runners and of the Playwright image of the reference
    captures. VersionWatchCoverageTests fails for a version stated in the repository that this script does not read.
    Requires dotnet, git and an authenticated gh.
#>
[CmdletBinding()]
param(
    # Versions published more recently are flagged, not hidden: the update policy
    # (gestion-projet/depot/mises-a-jour-des-dependances.md) waits 7 days before taking them.
    [int] $MinimumAgeDays = 7,
    # File that also receives the versions, as a JSON array: what the daily security audit reads.
    [string] $Json
)

$ErrorActionPreference = 'Stop'
# Some fifty calls to services the repository does not control: a refusal now and then must not lose the whole watch.
$PSDefaultParameterValues = @{ 'Invoke-RestMethod:MaximumRetryCount' = 3; 'Invoke-RestMethod:RetryIntervalSec' = 5 }
Import-Module (Join-Path $PSScriptRoot 'DependencyUpdates.psm1') -Force
$root = Split-Path $PSScriptRoot -Parent
$now = [DateTimeOffset]::UtcNow

# The moment and the wait every line of the watch is measured against (New-Update).
$age = @{ Now = $now; MinimumAgeDays = $MinimumAgeDays }

function Get-NuGetPublished([string] $id, [string] $version) {
    # The SemVer 2.0.0 hive: the SemVer 1.0.0 one omits any version that depends on a SemVer 2.0.0
    # package (e.g. bunit 2.13.3), and answers 404 for it.
    (Invoke-RestMethod "https://api.nuget.org/v3/registration5-gz-semver2/$($id.ToLowerInvariant())/$($version.ToLowerInvariant()).json").published
}

$updates = [System.Collections.Generic.List[object]]::new()

# Reports the newest release of the major version in use, then, apart, the newest major version: a
# newer major kept aside (e.g. a .NET release that is not LTS) must not hide the fixes of the current one.
# $releases: objects with Version ([version]), Name (as written in the repository) and Published, or a
# scriptblock returning the publication date of a release, so that only the reported ones are looked up.
function Add-Update([string] $component, [string] $current, [version] $currentVersion, $releases) {
    $newer = @($releases | Where-Object { $_.Version -gt $currentVersion } | Sort-Object Version)
    $sameMajor = $newer | Where-Object { $_.Version.Major -eq $currentVersion.Major } | Select-Object -Last 1
    $newestMajor = $newer | Where-Object { $_.Version.Major -gt $currentVersion.Major } | Select-Object -Last 1
    foreach ($release in @($sameMajor, $newestMajor) | Where-Object { $_ }) {
        $published = if ($release.Published -is [scriptblock]) { & $release.Published } else { $release.Published }
        $updates.Add((New-Update $component $current $release.Name $currentVersion $release.Version $published @age))
    }
}

function Get-NuGetReleases([string] $id) {
    # GetNewClosure() runs the scriptblock in a dynamic module that does not see the script's functions:
    # the lookup is captured as a variable instead.
    $getPublished = ${function:Get-NuGetPublished}
    (Invoke-RestMethod "https://api.nuget.org/v3-flatcontainer/$($id.ToLowerInvariant())/index.json").versions |
        Where-Object { $_ -notmatch '-' } |
        ForEach-Object {
            $name = $_
            [pscustomobject]@{ Version = [version] $name; Name = $name; Published = { & $getPublished $id $name }.GetNewClosure() }
        }
}

# NuGet packages: central package management gives one version per package (Directory.Packages.props).
([xml] (Get-Content (Join-Path $root 'Directory.Packages.props') -Raw)).Project.ItemGroup.PackageVersion |
    Where-Object { $_ } |
    ForEach-Object { Add-Update "NuGet $($_.Include)" $_.Version $_.Version (Get-NuGetReleases $_.Include) }

# Local .NET tools (dotnet-tools.json).
$tools = (Get-Content (Join-Path $root 'dotnet-tools.json') -Raw | ConvertFrom-Json).tools
foreach ($tool in $tools.PSObject.Properties) {
    Add-Update "dotnet tool $($tool.Name)" $tool.Value.version $tool.Value.version (Get-NuGetReleases $tool.Name)
}

# .NET images: the official release metadata gives the latest runtime and SDK of the channel, with
# their release date; the next channel is listed so that a new LTS shows up.
$dockerfile = Get-Content (Join-Path $root 'docker/api/Dockerfile') -Raw
$sdk = [regex]::Match($dockerfile, 'dotnet/sdk:(\d+\.\d+\.\d+)').Groups[1].Value
$runtime = [regex]::Match($dockerfile, 'dotnet/aspnet:(\d+\.\d+\.\d+)').Groups[1].Value
$channel = ([version] $runtime).ToString(2)
$release = Invoke-RestMethod "https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/$channel/releases.json"
if ([version] $release.'latest-sdk' -gt [version] $sdk) {
    $updates.Add((New-Update 'Image dotnet/sdk' $sdk $release.'latest-sdk' $sdk $release.'latest-sdk' $release.'latest-release-date' @age))
}
if ([version] $release.'latest-release' -gt [version] $runtime) {
    $updates.Add((New-Update 'Image dotnet/aspnet' $runtime $release.'latest-release' $runtime $release.'latest-release' $release.'latest-release-date' @age))
}
(Invoke-RestMethod 'https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/releases-index.json').'releases-index' |
    Where-Object { [version] $_.'channel-version' -gt [version] $channel -and $_.'release-type' -eq 'lts' -and $_.'support-phase' -ne 'preview' } |
    ForEach-Object {
        $updates.Add((New-Update ".NET $($_.'channel-version') (LTS)" $runtime $_.'latest-release' $runtime $_.'latest-release' $_.'latest-release-date' @age))
    }

# PostgreSQL image: same Alpine flavour, newest patch of the current major and newest major.
$compose = Get-Content (Join-Path $root 'docker-compose.yml') -Raw
$pgTag = [regex]::Match($compose, 'image:\s*postgres:(\S+)').Groups[1].Value
$pgVersion = [version] ($pgTag -replace '-alpine.*$', '')
$pgTags = (Invoke-RestMethod 'https://hub.docker.com/v2/repositories/library/postgres/tags?page_size=100&name=-alpine&ordering=last_updated').results |
    Where-Object { $_.name -match '^(\d+\.\d+)-alpine(\d+\.\d+)$' } |
    ForEach-Object { [pscustomobject]@{ Name = $_.name; Version = [version] $Matches[1]; Alpine = [version] $Matches[2]; Updated = $_.last_updated } }
$pgTags |
    Where-Object { $_.Version -gt $pgVersion } |
    Group-Object { $_.Version.Major -eq $pgVersion.Major } |
    ForEach-Object {
        $best = $_.Group | Sort-Object Version, Alpine -Descending | Select-Object -First 1
        $updates.Add((New-Update 'Image postgres' $pgTag $best.Name $pgVersion $best.Version $best.Updated @age))
    }
$pgAlpine = [version] ($pgTag -replace '^.*-alpine', '')
$newerAlpine = $pgTags | Where-Object { $_.Version -eq $pgVersion -and $_.Alpine -gt $pgAlpine } | Sort-Object Alpine -Descending | Select-Object -First 1
if ($newerAlpine) {
    $updates.Add((New-Update 'Image postgres (Alpine)' $pgTag $newerAlpine.Name $pgAlpine $newerAlpine.Alpine $newerAlpine.Updated @age))
}

# ZAP image of the pentest audit (.github/pentest/compose.yaml): tagged X.Y.Z on GHCR as each vX.Y.Z release of its
# repository, whose publication date is that of the image.
$zapTag = [regex]::Match((Get-Content (Join-Path $root '.github/pentest/compose.yaml') -Raw), 'image:\s*ghcr\.io/zaproxy/zaproxy:(\d+\.\d+\.\d+)').Groups[1].Value
Add-Update 'Image zaproxy' $zapTag $zapTag (Get-ActionReleases 'zaproxy/zaproxy')

# GitHub Actions: each action is pinned to the commit of an exact release of its repository, named in a
# comment. A commit that is no longer the one of its release stops the watch: the comment would lie. An action of
# a folder of its repository (e.g. actions/cache/restore) is watched as its repository.
Get-ChildItem (Join-Path $root '.github/workflows') -Filter *.yml |
    Select-String -Pattern 'uses:\s*([\w.-]+/[\w.-]+)(?:/[\w./-]+)?@([0-9a-f]{40}) # v(\d+\.\d+\.\d+)' |
    ForEach-Object { [pscustomobject]@{ Repo = $_.Matches[0].Groups[1].Value; Commit = $_.Matches[0].Groups[2].Value; Version = $_.Matches[0].Groups[3].Value } } |
    Sort-Object Repo, Commit, Version -Unique |
    ForEach-Object {
        $releases = @(Get-ActionReleases $_.Repo)
        $released = ($releases | Where-Object Name -EQ "v$($_.Version)").Commit
        if ($released -ne $_.Commit) {
            throw "Action $($_.Repo): commit $($_.Commit) is not the one of v$($_.Version) ($released)."
        }
        Add-Update "Action $($_.Repo)" "v$($_.Version)" $_.Version $releases
    }

# The distinct versions that the versioned files state for a technology. None found stops the watch: the way the
# repository states it has changed, and the technology would silently leave the watch. poc/ is no part of the project.
function Get-DeclaredVersion([string] $technology, [string] $pattern, [string[]] $pathspec) {
    $files = git -C $root ls-files -- $pathspec
    if ($LASTEXITCODE -ne 0) { throw "${technology}: git ls-files failed with exit code $LASTEXITCODE." }
    # Filtered here: git ls-files returns nothing for ':(exclude)poc' next to a pattern under another folder.
    $versions = @($files | Where-Object { $_ -notlike 'poc/*' } | ForEach-Object { Join-Path $root $_ } | Where-Object { Test-Path -LiteralPath $_ } |
            ForEach-Object { Select-String -LiteralPath $_ -Pattern $pattern } |
            ForEach-Object { $_.Matches[0].Groups[1].Value } | Sort-Object -Unique)
    if (-not $versions) { throw "${technology}: no version found in the repository." }
    $versions
}

# PowerShell: each script states the series it requires, and runs on the one its environment provides (runner, SDK
# image, workstation). Only the long-term support releases count, as for .NET.
$powerShell = Invoke-RestMethod 'https://aka.ms/pwsh-buildinfo-lts'
$powerShellVersion = $powerShell.ReleaseTag.TrimStart('v')
Get-DeclaredVersion 'PowerShell' '^#Requires -Version (\d+(?:\.\d+)?)\s*$' '*.ps1', '*.psm1' |
    ForEach-Object { New-SeriesUpdate 'PowerShell (LTS)' $_ $powerShellVersion ([version] $powerShellVersion).ToString(2) $powerShell.ReleaseDate @age } |
    ForEach-Object { $updates.Add($_) }

# Java of the SonarQube Cloud scanner, installed by the workflows from Eclipse Temurin.
$javaSeries = (Invoke-RestMethod 'https://api.adoptium.net/v3/info/available_releases').most_recent_lts
$java = @(Invoke-RestMethod "https://api.adoptium.net/v3/assets/feature_releases/$javaSeries/ga?architecture=x64&os=linux&image_type=jdk&vendor=eclipse&page_size=1")[0]
Get-DeclaredVersion 'Java' 'java-version:\s*"?(\d+)' '.github/workflows/*.yml' |
    ForEach-Object { New-SeriesUpdate 'Java (LTS)' $_ ($java.release_name -replace '^jdk-', '') $javaSeries $java.timestamp @age } |
    ForEach-Object { $updates.Add($_) }

# Ubuntu, of the runners, and of the Playwright image of the reference captures, whose tag bears its code name; the
# version of Playwright itself is the one of its NuGet package.
$ubuntuReleases = ConvertFrom-UbuntuMetaRelease (Invoke-RestMethod 'https://changelogs.ubuntu.com/meta-release-lts')
$ubuntu = $ubuntuReleases | Where-Object Supported | Select-Object -Last 1
Get-DeclaredVersion 'Ubuntu of the runners' 'runs-on:\s*ubuntu-(\d+\.\d+)' '.github/workflows/*.yml' |
    ForEach-Object { New-SeriesUpdate 'Runner ubuntu (LTS)' $_ $ubuntu.Version $ubuntu.Version $ubuntu.Published @age } |
    ForEach-Object { $updates.Add($_) }
foreach ($name in Get-DeclaredVersion 'Ubuntu of the Playwright image' 'playwright/dotnet:v\S+-([a-z]+)"' 'scripts/*.ps1') {
    $used = $ubuntuReleases | Where-Object Name -EQ $name
    if (-not $used) { throw "Image playwright/dotnet: '$name' is no Ubuntu LTS." }
    New-SeriesUpdate 'Image playwright/dotnet (Ubuntu)' $used.Version $ubuntu.Version $ubuntu.Version $ubuntu.Published @age |
        ForEach-Object { $updates.Add($_) }
}

if ($Json) { ConvertTo-Json -InputObject @($updates) | Set-Content -LiteralPath $Json -Encoding utf8NoBOM }
$updates | Sort-Object Kind, Component | Format-Table -AutoSize | Out-String -Width 200 | Write-Output

# Known vulnerabilities of NuGet packages, transitive ones included. GitHub's dependency graph cannot
# serve here: it does not read the versions of Directory.Packages.props (central package management).
$vulnerable = dotnet list (Join-Path $root 'Bdtheque.slnx') package --vulnerable --include-transitive --format json | ConvertFrom-Json
$nugetVulnerabilities = $vulnerable.projects.frameworks |
    ForEach-Object { @($_.topLevelPackages) + @($_.transitivePackages) } |
    Where-Object { $_ } |
    ForEach-Object {
        $package = $_
        $package.vulnerabilities | ForEach-Object {
            [pscustomobject]@{ Package = $package.id; Version = $package.resolvedVersion; Severity = $_.severity; Advisory = $_.advisoryurl }
        }
    } |
    Sort-Object Package, Advisory -Unique
if (-not $nugetVulnerabilities) {
    Write-Output 'Vulnerable NuGet packages: none'
}
else {
    Write-Output "Vulnerable NuGet packages: $(@($nugetVulnerabilities).Count)"
    $nugetVulnerabilities | Format-Table -AutoSize | Out-String -Width 200 | Write-Output
}

# Daily security audit (security-audit.yml): every known vulnerability of the NuGet packages, of the
# images and of the actions, kept in its tracking issue whether or not the repository is being worked on.
# The tracking issue bears both security-audit, which also groups the chantiers of the harness, and harness.
$audit = gh run list --workflow security-audit.yml --branch main --limit 1 --json conclusion,createdAt,url | ConvertFrom-Json
if ($LASTEXITCODE -ne 0) { throw "Reading the runs of the security audit failed with exit code $LASTEXITCODE." }
if (-not $audit) {
    Write-Output 'Daily security audit: no run yet'
}
else {
    Write-Output "Daily security audit: $($audit[0].conclusion) ($($audit[0].createdAt.ToString('yyyy-MM-dd'))) $($audit[0].url)"
    # The REST API, not gh issue list: that one goes through GraphQL, which a cloud session's proxy refuses.
    $issue = gh api 'repos/{owner}/{repo}/issues?labels=security-audit,harness&state=all&per_page=1' | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw "Reading the tracking issue of the security audit failed with exit code $LASTEXITCODE." }
    if ($issue) {
        $known = [regex]::Match($issue[0].body, '(?s)<!-- list -->\s*```text\r?\n(.*?)```').Groups[1].Value.Trim()
        Write-Output "Known vulnerabilities ($($issue[0].state), $($issue[0].html_url)):"
        Write-Output $(if ($known) { $known } else { 'none' })
    }
}
