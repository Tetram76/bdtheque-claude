#Requires -Version 7.4
<#
.SYNOPSIS
    Builds the PDF of each white paper (docs/livre-blanc) from its Markdown.

.DESCRIPTION
    To run after any change of a white paper or of its figures: both formats reach main together
    (gestion-projet/depot/livres-blancs.md). DocFX, the local .NET tool of the technical documentation, renders the text,
    its figures and its Mermaid diagrams, on a copy of the sources (choix-implementation/outillage/pdf-des-livres-blancs.md).

    What each PDF was built from is recorded in pdf-fingerprints.json, which WhitePaperPdfTests compares with the text.

.EXAMPLE
    ./scripts/Build-WhitePapers.ps1
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$repositoryUrl = 'https://github.com/Tetram76/bdtheque-claude/blob/main'
$root = Split-Path $PSScriptRoot -Parent
$folder = Join-Path $root 'docs/livre-blanc'
$papers = @(Get-ChildItem $folder -Filter *.md -File)

# DocFX prints with a browser it drives through Node.js, which the project does not install: the one Playwright brings to
# the tests serves.
function Get-PlaywrightNode {
    [xml] $packages = Get-Content (Join-Path $root 'Directory.Packages.props') -Raw
    $version = $packages.SelectSingleNode("//PackageVersion[@Include='Microsoft.Playwright']").Version
    $cache = $env:NUGET_PACKAGES ? $env:NUGET_PACKAGES : (Join-Path $HOME '.nuget/packages')
    $architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    $platform = $IsWindows ? 'win32_x64/node.exe' : $IsMacOS ? "darwin-$architecture/node" : "linux-$architecture/node"
    $node = Join-Path $cache "microsoft.playwright/$version/.playwright/node/$platform"
    if (-not (Test-Path $node)) { dotnet restore (Join-Path $root 'tests/Bdtheque.Documentation.Tests') | Out-Host }
    $node
}

function Read-Source([string] $path) {
    [IO.File]::ReadAllText((Join-Path $folder $path)).Replace("`r`n", "`n")
}

function Get-Fingerprint([byte[]] $content) {
    [Convert]::ToHexStringLower([Security.Cryptography.SHA256]::HashData($content))
}

# A PDF is read away from the repository: a link to one of its files leads to GitHub, only the figures stay relative.
function Convert-Link([string] $text) {
    [regex]::Replace($text, '(?<!!)\[(?<label>[^\]]*)\]\((?<href>[^)\s]+)\)', {
        param($match)
        $href = $match.Groups['href'].Value
        if ($href -match '^([a-z]+:|#)') { return $match.Value }
        $parts = $href.Split('#', 2)
        $target = [IO.Path]::GetRelativePath($root, [IO.Path]::GetFullPath((Join-Path $folder $parts[0]))).Replace('\', '/')
        $anchor = if ($parts.Count -eq 2) { "#$($parts[1])" } else { '' }
        "[$($match.Groups['label'].Value)]($repositoryUrl/$target$anchor)"
    })
}

# Two dollar amounts in a paragraph would be read as the bounds of a formula, and a number would be cut from its unit, or
# a word from its French punctuation, at the end of a line.
function Convert-Typography([string] $text) {
    $text.Replace('$', '\$') -replace '(?<=\d) (?=\d{3}\b|%|\\\$)| (?=[:;!?»](\s|$))|(?<=«) ', [string] [char] 0xA0
}

$configuration = @{
    build = @{
        content = @(@{ files = @('**/*.md', '**/toc.yml') })
        resource = @(@{ files = @('**/*.svg') })
        template = @('default', 'modern', 'template')
        globalMetadata = @{ _lang = 'fr'; _disableContribution = $true; _disableNextArticle = $true }
    }
}

# A figure, a row or a heading is never cut from what it belongs to; the padding keeps the right borders on the page.
$style = @'
@page { size: A4; }
@media print {
  h1, h2, h3, h4, summary { break-after: avoid; }
  img, tr, pre, .mermaid, blockquote { break-inside: avoid; }
  tbody tr:last-child { break-before: avoid; }
  p { orphans: 3; widows: 3; }
  p:has(+ p > img) { break-after: avoid; }
  article { padding-right: 2px; }
}
'@

$staging = Join-Path ([IO.Path]::GetTempPath()) "bdtheque-white-papers-$PID"
$previousNode = $env:PLAYWRIGHT_NODEJS_PATH
Push-Location $root
try {
    New-Item -ItemType Directory $staging | Out-Null
    # The diagrams wear the style of those of the technical documentation.
    Copy-Item (Join-Path $root 'docs/tech/template') (Join-Path $staging 'template') -Recurse
    [IO.File]::WriteAllText((Join-Path $staging 'template/public/main.css'), $style)
    [IO.File]::WriteAllText((Join-Path $staging 'docfx.json'), ($configuration | ConvertTo-Json -Depth 5))

    # DocFX makes a PDF per table of contents, hence a folder per paper.
    foreach ($paper in $papers) {
        $name = $paper.BaseName
        $copy = (New-Item -ItemType Directory (Join-Path $staging $name)).FullName
        Get-ChildItem $folder -Directory | Copy-Item -Destination $copy -Recurse
        # Nothing unfolds on paper.
        $text = (Convert-Typography (Convert-Link (Read-Source $paper.Name))).Replace('<details>', '<details open>')
        [IO.File]::WriteAllText((Join-Path $copy $paper.Name), $text)
        [IO.File]::WriteAllLines((Join-Path $copy 'toc.yml'), [string[]] @(
            'pdf: true', "pdfFileName: $name.pdf", 'pdfPrintBackground: true', 'items:', '- name: Livre blanc', "  href: $($paper.Name)"))
    }

    if (-not (Get-Command node -ErrorAction Ignore)) { $env:PLAYWRIGHT_NODEJS_PATH = Get-PlaywrightNode }
    $site = Join-Path $staging 'site'
    dotnet tool restore
    dotnet tool run docfx build (Join-Path $staging 'docfx.json') --output $site --warningsAsErrors --disableGitFeatures
    dotnet tool run docfx pdf (Join-Path $staging 'docfx.json') --output $site

    $fingerprints = [ordered] @{}
    foreach ($paper in $papers) {
        $name = $paper.BaseName
        $pdf = Join-Path $folder "$name.pdf"
        Copy-Item (Join-Path $site "$name/$name.pdf") $pdf
        $text = Read-Source $paper.Name
        $figures = [regex]::Matches($text, '!\[[^\]]*\]\((?<path>[^)\s]+)\)') | ForEach-Object { Read-Source $_.Groups['path'].Value }
        $fingerprints[$name] = [ordered] @{
            sources = Get-Fingerprint ([Text.Encoding]::UTF8.GetBytes($text + (-join $figures)))
            pdf = Get-Fingerprint ([IO.File]::ReadAllBytes($pdf))
        }
        Write-Host "PDF: $pdf"
    }
    [IO.File]::WriteAllText((Join-Path $folder 'pdf-fingerprints.json'), ($fingerprints | ConvertTo-Json).Replace("`r`n", "`n") + "`n")
}
finally {
    Pop-Location
    $env:PLAYWRIGHT_NODEJS_PATH = $previousNode
    if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
}
