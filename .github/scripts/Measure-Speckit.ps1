#Requires -Version 7.3
<#
.SYNOPSIS
    Measures what the .speckit and AGENTS.md cost to read, and lists what exceeds its budget.

.DESCRIPTION
    First step of .github/workflows/documentation-audit.yml (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md).
    The agent reads AGENTS.md, the map (every index.md) and the socle at every conversation, then the concepts of its
    chantier: what each costs is measured by its size in bytes, which the tokens of its reading follow. The run writes
    one entry per point to fix, its kind then its file, never a size, which changes with every edit: an entry stays
    the same from week to week.

      startup              the mandatory reading of a conversation exceeds its budget
      map <file>           a map exceeds the budget of the socle, read at every conversation as the socle is
      socle <file>         a concept of the socle exceeds the budget of the socle
      size <file>          any other file exceeds the budget of a concept
      description <file>   the description of a concept, the line of the map that presents it, is too long

    The sizes themselves go to the summary, a Markdown table, the run's own report.

.EXAMPLE
    ./.github/scripts/Measure-Speckit.ps1 -Findings findings.txt -Summary $env:GITHUB_STEP_SUMMARY
#>
[CmdletBinding()]
param(
    # Root of the repository.
    [string] $Root = (Get-Location).Path,
    [Parameter(Mandatory)] [string] $Findings,
    [Parameter(Mandatory)] [string] $Summary,
    # Budgets in bytes (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md, budgets).
    [int] $StartupBudget = 150000,
    [int] $ConceptBudget = 20000,
    [int] $SocleBudget = 8000,
    # In characters: a description is one line of the map, which every conversation reads in full.
    [int] $DescriptionLimit = 400
)

# Bytes per token of the bundle, measured with the token counting endpoint of the Anthropic API under the tokenizer of
# claude-opus-5-5 (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md, outillage): the tokens of the summary
# are an estimate from it.
$bytesPerToken = 2.5

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The OKF header of a concept: is it of the socle, and its description, quotes of YAML undone.
function Get-Header([string] $Text) {
    $lines = $Text -split '\r?\n'
    $socle = $false; $description = ''
    if ($lines[0] -ne '---') { return [pscustomobject]@{ Socle = $socle; Description = $description } }
    foreach ($line in $lines | Select-Object -Skip 1) {
        if ($line -eq '---') { break }
        if ($line -match '^tags:\s*\[(?<tags>[^\]]*)\]') { $socle = ($Matches['tags'] -split ',' | ForEach-Object Trim) -contains 'socle' }
        if ($line -match "^description:\s*'(?<text>.*)'\s*$") { $description = $Matches['text'].Replace("''", "'") }
    }
    [pscustomobject]@{ Socle = $socle; Description = $description }
}

$speckit = Join-Path $Root '.speckit'
$paths = @(Join-Path $Root 'AGENTS.md') + @(Get-ChildItem $speckit -Recurse -File -Filter *.md | ForEach-Object FullName)
$files = foreach ($path in $paths) {
    $text = [IO.File]::ReadAllText($path)
    $header = Get-Header $text
    [pscustomobject]@{
        Path = [IO.Path]::GetRelativePath($Root, $path).Replace('\', '/')
        Map = [IO.Path]::GetFileName($path) -eq 'index.md'
        Socle = $header.Socle
        Description = $header.Description
        Bytes = [Text.Encoding]::UTF8.GetByteCount($text)
    }
}

$agents = @($files | Where-Object Path -EQ 'AGENTS.md')
$map = @($files | Where-Object Map)
$socle = @($files | Where-Object Socle)
function Get-Sum($items) { [int] ($items | Measure-Object Bytes -Sum).Sum }
function Get-Tokens([int] $Bytes) { [int] [math]::Round($Bytes / $bytesPerToken) }
$startup = (Get-Sum $agents) + (Get-Sum $map) + (Get-Sum $socle)

$entries = [Collections.Generic.List[string]]::new()
if ($startup -gt $StartupBudget) { $entries.Add('startup') }
foreach ($file in $files) {
    # A map and a concept of the socle are read at every conversation: both have the budget of the socle.
    if ($file.Map -and $file.Bytes -gt $SocleBudget) { $entries.Add("map $($file.Path)") }
    elseif ($file.Socle -and $file.Bytes -gt $SocleBudget -and $file.Bytes -le $ConceptBudget) { $entries.Add("socle $($file.Path)") }
    elseif ($file.Bytes -gt $ConceptBudget) { $entries.Add("size $($file.Path)") }
    if ($file.Description.Length -gt $DescriptionLimit) { $entries.Add("description $($file.Path)") }
}
$sorted = [string[]] $entries.ToArray()
[Array]::Sort($sorted, [StringComparer]::Ordinal)

$report = @(
    '## Coût de lecture du `.speckit/` et d''`AGENTS.md`'
    ''
    "Tokens estimés à $bytesPerToken octets par token."
    ''
    '| Lecture | Octets | Tokens estimés | Budget en octets |'
    '| --- | ---: | ---: | ---: |'
    "| ``AGENTS.md`` | $(Get-Sum $agents) | $(Get-Tokens (Get-Sum $agents)) | |"
    "| Carte ($($map.Count) ``index.md``) | $(Get-Sum $map) | $(Get-Tokens (Get-Sum $map)) | |"
    "| Socle ($($socle.Count) concepts) | $(Get-Sum $socle) | $(Get-Tokens (Get-Sum $socle)) | $SocleBudget par concept |"
    "| Lecture imposée | $startup | $(Get-Tokens $startup) | $StartupBudget |"
    "| Tout le périmètre ($(@($files).Count) fichiers) | $(Get-Sum $files) | $(Get-Tokens (Get-Sum $files)) | $ConceptBudget par fichier |"
    ''
    '| Fichier | Octets | Tokens estimés |'
    '| --- | ---: | ---: |'
    $files | Sort-Object Bytes -Descending | Select-Object -First 20 | ForEach-Object { "| ``$($_.Path)`` | $($_.Bytes) | $(Get-Tokens $_.Bytes) |" }
    ''
)
$report | Add-Content -LiteralPath $Summary -Encoding utf8
$report
[IO.File]::WriteAllText($Findings, ($sorted | ForEach-Object { "$_`n" }) -join '')
$sorted
