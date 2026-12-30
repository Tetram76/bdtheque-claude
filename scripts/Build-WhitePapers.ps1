#Requires -Version 7.6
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
$layoutFolder = Join-Path $PSScriptRoot 'white-papers'
$papers = @(Get-ChildItem $folder -Filter *.md -File)

function Get-PackageCache { $env:NUGET_PACKAGES ? $env:NUGET_PACKAGES : (Join-Path $HOME '.nuget/packages') }

# DocFX prints with a browser it drives through Node.js, which the project does not install: the one Playwright brings to
# the tests serves.
function Get-PlaywrightNode {
    [xml] $packages = Get-Content (Join-Path $root 'Directory.Packages.props') -Raw
    $version = $packages.SelectSingleNode("//PackageVersion[@Include='Microsoft.Playwright']").Version
    $architecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    $platform = $IsWindows ? 'win32_x64/node.exe' : $IsMacOS ? "darwin-$architecture/node" : "linux-$architecture/node"
    $node = Join-Path (Get-PackageCache) "microsoft.playwright/$version/.playwright/node/$platform"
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
    $months = 'janvier|février|mars|avril|mai|juin|juillet|août|septembre|octobre|novembre|décembre'
    $text.Replace('$', '\$') -replace "(?<=\d) (?=\d{3}\b|%|\\\$|sur \d|($months)\b)|(?<=\d sur) (?=\d)| (?=[:;!?»](\s|$))|(?<=«) ", [string] [char] 0xA0 |
        Convert-Apostrophe
}

# Many Markdown viewers drop an HTML list, not a line break: a cell holds its bullets as text, which would lose their
# indent on paper.
function Convert-CellList([string] $text) {
    $item = '• (?:(?!<br/>| \|).)+'
    [regex]::Replace($text, "(?:<br/>)?(?<items>$item(?:<br/>$item)*)(?:<br/>)?", {
        param($match)
        '<ul>' + (-join ($match.Groups['items'].Value -split '<br/>' | ForEach-Object { "<li>$($_.Substring(2))</li>" })) + '</ul>'
    })
}

filter Convert-Apostrophe { $_ -replace "(?<=\p{L})'(?=\p{L})", [string] [char] 0x2019 }

$configuration = @{
    build = @{
        content = @(@{ files = @('**/*.md', '**/toc.yml') })
        resource = @(@{ files = @('**/*.svg') })
        template = @('default', 'modern', 'template')
        globalMetadata = @{ _lang = 'fr'; _disableContribution = $true; _disableNextArticle = $true }
    }
}

# The cover, then the contents and the history of versions, which the Markdown keeps in its first lines.
function Convert-Layout([string] $text, [int[]] $pages) {
    $front = [regex]::Match($text, '(?s)\A# (?<title>[^\n]+)\n\n(?<subtitle>\*\*[^\n]+\*\*)\n\n(?<audience>\*[^\n]+\*)\n\n(?<note>> [^\n]+)\n\n(?<history>## [^\n]+\n\n(?:\|[^\n]+\n)+)\n(?=## )')
    if (-not $front.Success) { throw 'The first lines of the white paper no longer have the form its cover is made from.' }
    $edition = [regex]::Match($front.Groups['history'].Value, '\n\| (?<version>\d+) \| (?<date>[^|]+) \|')

    $headings = [Collections.Generic.List[object]]::new()
    $body = [regex]::Replace($text.Substring($front.Length), '(?m)^(?<level>###?) (?<label>.+)$', {
        param($match)
        $headings.Add([pscustomobject] @{ Chapter = $match.Groups['level'].Length -eq 2; Label = $match.Groups['label'].Value })
        "$($match.Groups['level'].Value) <span id=""s$($headings.Count)""></span>$($match.Groups['label'].Value)"
    })
    $contents = for ($i = 0; $i -lt $headings.Count; $i++) {
        $page = $i -lt $pages.Count ? $pages[$i] : 0
        "<li$($headings[$i].Chapter ? ' class="chapter"' : '')><a href=""#s$($i + 1)"">$($headings[$i].Label)<span class=""dots""></span>$page</a></li>"
    }
    $cover = @"
<div class="cover">
<img src="cover.svg" alt="">
<div class="kicker">Livre blanc</div>
<div class="edition">Version $($edition.Groups['version'].Value) – $($edition.Groups['date'].Value)</div>
<div class="title">

# $($front.Groups['title'].Value)

$($front.Groups['subtitle'].Value)

$($front.Groups['audience'].Value)

</div>
</div>
"@
    $opening = @"
<style>@page { @top-right { content: "$($front.Groups['title'].Value)"; } }</style>
<div class="front">
<h2>Sommaire</h2>
<ol class="contents">
$($contents -join "`n")
</ol>

$($front.Groups['history'].Value)
$($front.Groups['note'].Value)

</div>
"@
    [pscustomobject] @{ Cover = $cover; Text = "$opening`n`n$body"; Headings = $headings }
}

# Chromium cannot print the page a link leads to: the numbers of the contents are read in a first PDF, by the library
# DocFX itself carries, headings being the only text of their size.
function Find-Page([string] $pdf, [object[]] $headings) {
    $document = [UglyToad.PdfPig.PdfDocument]::Open($pdf)
    try {
        $titles = foreach ($page in $document.GetPages()) {
            -join ($page.Letters | Where-Object PointSize -GE 13 | ForEach-Object Value) | ConvertTo-Comparable
        }
    }
    finally { $document.Dispose() }
    # After the cover and the contents.
    $current = 3
    foreach ($heading in $headings) {
        $label = $heading.Label | ConvertTo-Comparable
        while ($current -le $titles.Count -and -not $titles[$current - 1].Contains($label)) { $current++ }
        if ($current -gt $titles.Count) { throw "Heading not found in ${pdf}: $($heading.Label)" }
        $current
    }
}

# Letters and digits alone in a cloud session: its fallback fonts give the punctuation back as other characters.
$ignored = if ($env:CLAUDE_CODE_REMOTE -eq 'true') { '[^\p{Lu}\p{Ll}\p{Nd}]' } else { '\s' }
filter ConvertTo-Comparable { $_.Normalize([Text.NormalizationForm]::FormKC) -creplace $ignored }

$staging = Join-Path ([IO.Path]::GetTempPath()) "bdtheque-white-papers-$PID"
$previousNode = $env:PLAYWRIGHT_NODEJS_PATH
Push-Location $root
try {
    New-Item -ItemType Directory $staging | Out-Null
    # The diagrams wear the style of those of the technical documentation.
    Copy-Item (Join-Path $root 'docs/tech/template') (Join-Path $staging 'template') -Recurse
    Copy-Item (Join-Path $layoutFolder 'print.css') (Join-Path $staging 'template/public/main.css')
    [IO.File]::WriteAllText((Join-Path $staging 'docfx.json'), ($configuration | ConvertTo-Json -Depth 5))

    if (-not (Get-Command node -ErrorAction Ignore)) { $env:PLAYWRIGHT_NODEJS_PATH = Get-PlaywrightNode }
    dotnet tool restore
    $docfx = (Get-Content (Join-Path $root 'dotnet-tools.json') -Raw | ConvertFrom-Json).tools.docfx.version
    Add-Type -Path (Join-Path (Get-PackageCache) "docfx/$docfx/tools/net8.0/any/UglyToad.PdfPig.dll")
    $site = Join-Path $staging 'site'

    # DocFX makes a PDF per table of contents, hence a folder per paper.
    foreach ($paper in $papers) {
        $copy = (New-Item -ItemType Directory (Join-Path $staging $paper.BaseName)).FullName
        Get-ChildItem $folder -Directory | Copy-Item -Destination $copy -Recurse
        foreach ($figure in Get-ChildItem $copy -Filter *.svg -File -Recurse) {
            [IO.File]::WriteAllText($figure.FullName, ([IO.File]::ReadAllText($figure.FullName) | Convert-Apostrophe))
        }
        Copy-Item (Join-Path $layoutFolder 'cover.svg') $copy
        [IO.File]::WriteAllLines((Join-Path $copy 'toc.yml'), [string[]] @(
            'pdf: true', "pdfFileName: $($paper.BaseName).pdf", 'pdfPrintBackground: true', 'pdfFooterTemplate: "<span></span>"',
            "pdfCoverPage: $($paper.BaseName)/cover.html", 'items:', '- name: Livre blanc', "  href: $($paper.Name)"))
    }

    $pages = @{}
    foreach ($pass in 1..2) {
        $layouts = @{}
        foreach ($paper in $papers) {
            $name = $paper.BaseName
            # Nothing unfolds on paper.
            $text = (Convert-CellList (Convert-Typography (Convert-Link (Read-Source $paper.Name)))).Replace('<details>', '<details open>')
            $layouts[$name] = Convert-Layout $text ($pages[$name] ?? @())
            [IO.File]::WriteAllText((Join-Path $staging "$name/$($paper.Name)"), $layouts[$name].Text)
            [IO.File]::WriteAllText((Join-Path $staging "$name/cover.md"), $layouts[$name].Cover)
        }
        dotnet tool run docfx build (Join-Path $staging 'docfx.json') --output $site --warningsAsErrors --disableGitFeatures
        dotnet tool run docfx pdf (Join-Path $staging 'docfx.json') --output $site
        foreach ($name in $papers.BaseName) {
            $found = @(Find-Page (Join-Path $site "$name/$name.pdf") $layouts[$name].Headings)
            if ($pass -eq 2 -and (Compare-Object $found $pages[$name] -SyncWindow 0)) { throw "The contents of $name do not give its pages." }
            $pages[$name] = $found
        }
    }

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
