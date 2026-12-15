#Requires -Version 7.3
<#
.SYNOPSIS
    Measures what the .speckit and AGENTS.md cost to read, and lists what exceeds its budget.

.DESCRIPTION
    First step of .github/workflows/documentation-audit.yml (gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md).
    The agent reads AGENTS.md, the map (the index.md of the root, of its folders and of gestion-projet/) and the socle at
    every conversation, then the maps of the other subfolders and the concepts that its chantier touches: what each costs
    is measured by its size in bytes, which the tokens of its reading follow. The run writes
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

# Entries a treatment rejected as not relevant (controle-documentaire-hebdomadaire.md, rejet), each with its reason; one
# judged at a size is to judge again once its file outgrows it.
$rejected = @{
    'size .speckit/log.md' = @{
        Reason = 'A journal, read by its head only, where an entry is added (maintenance-du-speckit.md): its size costs no session.'
    }
    'socle .speckit/gestion-projet/gouvernance/regles-de-travail-de-l-agent.md' = @{
        UpTo = 10000
        Reason = 'Every session applies all of it (checking before asserting, resources and duration of a command, handover, language).'
    }
    'socle .speckit/gestion-projet/gouvernance/gouvernance-documentaire.md' = @{
        UpTo = 9000
        Reason = 'Every session applies all of it (primacy of the .speckit, role of the agent, who decides on the content).'
    }
    'size .speckit/gestion-projet/gouvernance/chantiers-en-parallele.md' = @{
        UpTo = 33000
        Reason = 'Read by the orchestrator alone, who applies all of it (batch, harnesses, brief, its role, choice of chantiers, resources); what the sessions of a batch do is in sessions-d-un-lot.md.'
    }
}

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
# Every file of the scope is measured. Only the Markdown files, concepts, maps and journals, have an OKF header and a
# budget, and their tokens an estimate: the other files (mockups and their scripts) are content the user decides on,
# which the treatment cannot shrink, and the ratio of bytes per token was measured on Markdown only.
$paths = @(Join-Path $Root 'AGENTS.md') + @(Get-ChildItem $speckit -Recurse -File | ForEach-Object FullName)
$files = foreach ($path in $paths) {
    $markdown = [IO.Path]::GetExtension($path) -eq '.md'
    $header = if ($markdown) { Get-Header ([IO.File]::ReadAllText($path)) } else { [pscustomobject]@{ Socle = $false; Description = '' } }
    [pscustomobject]@{
        Path = [IO.Path]::GetRelativePath($Root, $path).Replace('\', '/')
        Markdown = $markdown
        Map = [IO.Path]::GetFileName($path) -eq 'index.md'
        # The map read at every conversation: that of the root, of its folders and of gestion-projet/, which rules every
        # chantier; the map of another subfolder is read when the chantier touches its subject (AGENTS.md).
        Mandatory = [IO.Path]::GetRelativePath($speckit, [IO.Path]::GetDirectoryName($path)).Replace('\', '/') -match '^(\.|[^/]+|gestion-projet/.+)$'
        Socle = $header.Socle
        Description = $header.Description
        # On disk: the bytes a reading takes in, whatever the encoding of the file.
        Bytes = [int] (Get-Item -LiteralPath $path).Length
    }
}

$agents = @($files | Where-Object Path -EQ 'AGENTS.md')
$map = @($files | Where-Object { $_.Map -and $_.Mandatory })
$socle = @($files | Where-Object Socle)
$markdown = @($files | Where-Object Markdown)
$others = @($files | Where-Object { -not $_.Markdown })
# Measure-Object gives no Sum for an empty list, which strict mode refuses to read.
function Get-Sum($items) { if (@($items).Count) { [int] ($items | Measure-Object Bytes -Sum).Sum } else { 0 } }
function Get-Tokens([int] $Bytes) { [int] [math]::Round($Bytes / $bytesPerToken) }
$startup = (Get-Sum $agents) + (Get-Sum $map) + (Get-Sum $socle)

$entries = [Collections.Generic.List[string]]::new()
if ($startup -gt $StartupBudget) { $entries.Add('startup') }
foreach ($file in $files | Where-Object Markdown) {
    # A map and a concept of the socle are read at every conversation: both have the budget of the socle, which any
    # map keeps, being a list of descriptions only.
    $entry = if ($file.Map -and $file.Bytes -gt $SocleBudget) { "map $($file.Path)" }
    elseif ($file.Socle -and $file.Bytes -gt $SocleBudget -and $file.Bytes -le $ConceptBudget) { "socle $($file.Path)" }
    elseif ($file.Bytes -gt $ConceptBudget) { "size $($file.Path)" }
    $rejection = if ($entry) { $rejected[$entry] }
    $stillRejected = $rejection -and (-not $rejection.ContainsKey('UpTo') -or $file.Bytes -le $rejection.UpTo)
    if ($entry -and -not $stillRejected) { $entries.Add($entry) }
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
    "| Fichiers Markdown ($(@($markdown).Count) fichiers) | $(Get-Sum $markdown) | $(Get-Tokens (Get-Sum $markdown)) | $ConceptBudget par fichier |"
    "| Autres fichiers ($(@($others).Count) fichiers) | $(Get-Sum $others) | — | |"
    ''
    '| Fichier | Octets | Tokens estimés |'
    '| --- | ---: | ---: |'
    $files | Sort-Object Bytes -Descending | Select-Object -First 20 | ForEach-Object {
        "| ``$($_.Path)`` | $($_.Bytes) | $(if ($_.Markdown) { Get-Tokens $_.Bytes } else { '—' }) |"
    }
    ''
)
$report | Add-Content -LiteralPath $Summary -Encoding utf8
$report
[IO.File]::WriteAllText($Findings, ($sorted | ForEach-Object { "$_`n" }) -join '')
$sorted
