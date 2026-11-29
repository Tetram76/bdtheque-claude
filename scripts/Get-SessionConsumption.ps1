#Requires -Version 7.3
<#
.SYNOPSIS
    Sums up what the session consumed, from the records of the hook of the repository.

.DESCRIPTION
    The hook .claude/hooks/Write-ConsumptionRecord.ps1 records each tool call, batch of tool calls, turn and compaction
    of the session in the
    consumption folder of its scratchpad. This script sums those records up, as the measured part of the consumption
    report of the session (gestion-projet/gouvernance/releve-de-consommation.md):

    - each call, in the group of what the session was made to read (Imposé: the .speckit, the instructions, the
      technical documentation) or of what it had to find out by itself (Découvert), with the tokens its result is
      estimated at, 2.5 bytes each (the ratio measured on the .speckit,
      gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md), and those tokens times the requests to the
      model that followed it while it stayed in the context, every one of which reads it again;
    - the heaviest results, the files read again without having been changed in between, the tokens of the subagents;
    - for the first report of the session, the instructions loaded at its start that a file holds.

    A report covers the records that no previous report of the session covered (reported.txt, the names of the record
    files each submission of scripts/Submit-SessionConsumption.ps1 included). The report is published: the home folder of the user, and the name it holds,
    is replaced by '~' wherever it appears.

.EXAMPLE
    ./scripts/Get-SessionConsumption.ps1 -Scratchpad $scratchpad
#>
[CmdletBinding()]
param(
    # The scratchpad folder of the session, whose consumption folder holds the records of the hook.
    [Parameter(Mandatory)] [string] $Scratchpad,
    # The working copy of the session.
    [string] $Root = (git rev-parse --show-toplevel),
    # The home folder of the user, where Claude Code keeps the instructions and the memory of the user.
    [string] $UserHome = [Environment]::GetFolderPath('UserProfile'),
    # The names of the record files the report covers, as the submission fixed them; by default, every record no
    # previous report covered.
    [string[]] $RecordFiles
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# The report is French text: written as UTF-8, whatever the code page of the console.
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$BytesPerToken = 2.5
$folder = Join-Path $Scratchpad 'consumption'
$rootPath = [IO.Path]::GetFullPath($Root).TrimEnd('\', '/')
$homePath = [IO.Path]::GetFullPath($UserHome).TrimEnd('\', '/')

function Get-Field($object, [string] $name) {
    if ($object.PSObject.Properties[$name]) { $object.$name }
}

function Get-Tokens([long] $bytes) { [long] [Math]::Round($bytes / $BytesPerToken, [MidpointRounding]::AwayFromZero) }

# The home folder, written with either separator, replaced by '~'.
function Hide-Home([string] $text) {
    $pattern = ($homePath -split '[\\/]' | ForEach-Object { [regex]::Escape($_) }) -join '[\\/]'
    [regex]::Replace($text, $pattern, '~', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
}

# A target as a cell of a Markdown table: on one line, no code span nor column broken.
function Format-Cell([string] $text) {
    $text = (Hide-Home $text).Replace('`', "'").Replace('|', '\|')
    if ($text.Length -gt 120) { $text = $text.Substring(0, 119) + '…' }
    "``$text``"
}

# The path of a file the tool designates, relative to the working copy ('/' separated), or $null outside of it.
function Get-RelativePath([string] $target) {
    if (-not $target -or -not [IO.Path]::IsPathRooted($target)) { return $null }
    $relative = [IO.Path]::GetRelativePath($rootPath, [IO.Path]::GetFullPath($target)).Replace('\', '/')
    if ($relative.StartsWith('..') -or [IO.Path]::IsPathRooted($relative)) { return $null }
    $relative
}

$socle = @{}
function Test-Socle([string] $relative) {
    if (-not $socle.ContainsKey($relative)) {
        $file = Join-Path $rootPath $relative
        $socle[$relative] = (Test-Path $file -PathType Leaf) -and
            (Select-String -Path $file -Pattern '^tags:.*\bsocle\b' -Quiet)
    }
    $socle[$relative]
}

# The category of a file read: what the project makes the session read, or what it found out by itself.
function Get-ReadCategory([string] $target) {
    $relative = Get-RelativePath $target
    if ($null -eq $relative) { return 'Découvert', 'Fichiers hors du dépôt' }
    if ($relative -match '^\.speckit/(.+/)?index\.md$') { return 'Imposé', 'Carte du .speckit' }
    if ($relative -match '^\.speckit/') {
        if (Test-Socle $relative) { return 'Imposé', 'Socle du .speckit' }
        return 'Imposé', 'Concepts du chantier (.speckit)'
    }
    if ($relative -match '^(AGENTS|CLAUDE)\.md$|^\.claude/') { return 'Imposé', 'Instructions du dépôt' }
    if ($relative -match '^docs/tech/') { return 'Imposé', 'Documentation technique' }
    if ($relative -match '^(src|tests)/') { return 'Découvert', 'Code et tests' }
    'Découvert', 'Autres fichiers du dépôt'
}

# The category of a command, by the program it runs.
function Get-CommandCategory([string] $command) {
    $program = ($command -split '\s+', 2)[0]
    $category = @{ 'gh' = 'Commandes gh'; 'git' = 'Commandes git'; 'dotnet' = 'Commandes dotnet' }[$program]
    'Découvert', ($category ?? 'Autres commandes')
}

function Get-Category($record) {
    $tool = [string] (Get-Field $record 'tool')
    $target = [string] (Get-Field $record 'target')
    if (Get-Field $record 'agentId') { return 'Sous-agents', "Appels d'outils des sous-agents" }
    switch -Regex ($tool) {
        '^(Read|NotebookRead)$' { return Get-ReadCategory $target }
        '^(Edit|Write|NotebookEdit)$' { return 'Écrit', 'Écritures' }
        '^(Grep|Glob)$' { return 'Découvert', 'Recherches' }
        '^(Bash|PowerShell)$' { return Get-CommandCategory $target }
        '^(WebFetch|WebSearch)$' { return 'Découvert', 'Web' }
        '^(Agent|Task)$' { return 'Découvert', 'Sous-agents (résultat)' }
        '^Skill$' { return 'Imposé', 'Skills' }
        '^mcp__' { return 'Découvert', 'Outils MCP' }
        default { return 'Découvert', 'Autres outils' }
    }
}

# Files of instructions Claude Code loads at the start of a session, with those they import ('@path').
function Get-InstructionFiles {
    $files = [Collections.Generic.List[string]]::new()
    function Add-File([string] $path) {
        if (-not (Test-Path $path -PathType Leaf)) { return }
        $full = [IO.Path]::GetFullPath($path)
        if ($files.Contains($full)) { return }
        $files.Add($full)
        foreach ($line in [IO.File]::ReadLines($full)) {
            if ($line -match '^@(?<import>\S+)\s*$') {
                $import = $Matches['import'] -replace '^~', $homePath
                Add-File ([IO.Path]::Combine((Split-Path $full), $import))
            }
        }
    }
    Add-File (Join-Path $rootPath 'CLAUDE.md')
    Add-File (Join-Path $rootPath 'AGENTS.md')
    Get-ChildItem (Join-Path $rootPath '.claude/rules') -Recurse -Filter *.md -ErrorAction SilentlyContinue | ForEach-Object { Add-File $_.FullName }
    Add-File (Join-Path $homePath '.claude/CLAUDE.md')
    Get-ChildItem (Join-Path $homePath '.claude/rules') -Recurse -Filter *.md -ErrorAction SilentlyContinue | ForEach-Object { Add-File $_.FullName }
    $files
}

# The memory of the project: ~/.claude/projects/<project>/memory/MEMORY.md, <project> being the path of the main working
# copy, each character neither a letter nor a digit replaced by '-' (documentation of Claude Code, Sessions).
function Get-MemoryFile {
    $commonDir = git -C $rootPath rev-parse --path-format=absolute --git-common-dir 2>$null
    $main = if ($LASTEXITCODE -eq 0 -and $commonDir) { Split-Path ([IO.Path]::GetFullPath($commonDir)) } else { $rootPath }
    $project = $main -replace '[^A-Za-z0-9]', '-'
    Join-Path $homePath ".claude/projects/$project/memory/MEMORY.md"
}

'## Relevé chiffré'
''
$files = @(if (Test-Path $folder) { Get-ChildItem $folder -Filter *.json })
if (-not $files) {
    "Relevé chiffré indisponible : aucun enregistrement du hook de relevé dans $(Format-Cell $folder)."
    return
}

# What a report covers is decided by the files there at its submission, never by the time of a record: a hook still
# running then writes its record afterwards, with the time it started at, and that record belongs to the next report.
$reportedList = Join-Path $folder 'reported.txt'
$first = -not (Test-Path $reportedList)
$reported = [Collections.Generic.HashSet[string]]::new([string[]] @(if (-not $first) { Get-Content $reportedList }))
$restricted = $PSBoundParameters.ContainsKey('RecordFiles')
$files = @($files | Where-Object { -not $reported.Contains($_.Name) -and (-not $restricted -or $_.Name -in $RecordFiles) })
$records = @($files | ForEach-Object { Get-Content $_.FullName -Raw | ConvertFrom-Json } | Sort-Object { $_.at })

# Requests to the model that read a result again: every request sends the whole context. A request follows each batch
# of tool calls (PostToolBatch, "before the next model call") and starts each turn (UserPromptSubmit), according to the
# documentation of Claude Code (Hooks, hook lifecycle); a compaction replaces the context by its summary, so what was
# read before it is read no more. The turn still in progress when the report is made counts as far as it went.
# The size of a result is that of what the model received, which its batch gives (PostToolBatch); the size the call
# recorded itself, from its structured output or its error, stands for a call that no batch gives.
$received = @{}
$batchAt = @{}
foreach ($batch in $records | Where-Object event -EQ 'PostToolBatch') {
    foreach ($result in @(Get-Field $batch 'results')) {
        if ($result -and $result.id) { $received[$result.id] = [long] $result.bytes; $batchAt[$result.id] = $batch.at }
    }
}
# The hooks run in the background, side by side: a record is not written in the order of the events. A call belongs
# just before the batch it is part of, whatever the time its record was written at, so that the request after the
# batch reads its result; any other record keeps its own time.
$records = @($records | Sort-Object {
        $id = Get-Field $_ 'toolUseId'
        if ($id -and $batchAt.ContainsKey($id)) { $batchAt[$id] + '0' } else { $_.at + '1' }
    })
function Get-ReceivedBytes($record) {
    $id = Get-Field $record 'toolUseId'
    if ($id -and $received.ContainsKey($id)) { $received[$id] } else { [long] (Get-Field $record 'bytes') }
}

$requestsAfter = 0
$calls = [Collections.Generic.List[object]]::new()
for ($i = $records.Count - 1; $i -ge 0; $i--) {
    $record = $records[$i]
    # A request or a compaction of a subagent concerns its own context, never that of the session.
    $ofSession = -not (Get-Field $record 'agentId')
    switch ($record.event) {
        { $_ -in 'PostToolBatch', 'UserPromptSubmit' } { if ($ofSession) { $requestsAfter++ } }
        'SessionStart' { if ($ofSession -and (Get-Field $record 'source') -eq 'compact') { $requestsAfter = 0 } }
        { $_ -in 'PostToolUse', 'PostToolUseFailure' } {
            $group, $category = Get-Category $record
            $tokens = Get-Tokens (Get-ReceivedBytes $record)
            $requests = if ($group -eq 'Sous-agents') { 0 } else { $requestsAfter }
            $calls.Insert(0, [pscustomobject]@{
                    Record = $record; Group = $group; Category = $category; Tokens = $tokens; Requests = $requests
                })
        }
    }
}
$ofSessionRecords = @($records | Where-Object { -not (Get-Field $_ 'agentId') })
$turnCount = @($ofSessionRecords | Where-Object event -EQ 'UserPromptSubmit').Count
$batchCount = @($ofSessionRecords | Where-Object event -EQ 'PostToolBatch').Count
$compactions = @($ofSessionRecords | Where-Object { $_.event -eq 'SessionStart' -and (Get-Field $_ 'source') -eq 'compact' }).Count
$failures = @($records | Where-Object event -EQ 'error').Count

"$($calls.Count) appels d'outils, $turnCount tour(s), $($turnCount + $batchCount) requête(s) au modèle, $compactions compactage(s) depuis $(if ($first) { 'le début de la session' } else { 'le relevé précédent' })."
"Tokens estimés à $($BytesPerToken.ToString([Globalization.CultureInfo]::GetCultureInfo('fr-FR'))) octets par token ; « tokens × requêtes » : ce que la session a relu de chaque résultat, à chaque requête au modèle qui l'a suivi tant qu'il est resté dans son contexte."
if ($failures) { ''; "$failures enregistrement(s) du hook en échec : ce relevé est incomplet." }
# Without a single batch recorded, the requests are unknown, not absent: the product would read as nothing read again.
if ($calls.Count -and -not $batchCount) { ''; "Aucune fin de lot d'appels relevée (évènement PostToolBatch) : les requêtes au modèle, et les « tokens × requêtes », ne sont pas mesurées." }

if ($first) {
    ''
    '### Instructions chargées au démarrage'
    ''
    '| Fichier | Octets | Tokens estimés |'
    '| --- | ---: | ---: |'
    $memory = Get-MemoryFile
    foreach ($file in @(Get-InstructionFiles) + @(if (Test-Path $memory) { $memory })) {
        $bytes = (Get-Item $file).Length
        $name = if ($file -eq $memory) { '~/.claude/projects/<projet>/memory/MEMORY.md' }
        elseif ($relative = Get-RelativePath $file) { $relative }
        else { (Hide-Home $file).Replace('\', '/') }
        "| ``$name`` | $bytes | $(Get-Tokens $bytes) |"
    }
    ''
    "Non mesuré : l'invite système, les définitions des outils, la liste des skills et le contexte qu'ajoutent les hooks, que Claude Code ne donne à aucun script."
}

''
'### Par catégorie'
''
'| Groupe | Catégorie | Appels | Tokens estimés | Tokens × requêtes |'
'| --- | --- | ---: | ---: | ---: |'
$order = @{ 'Imposé' = 0; 'Découvert' = 1; 'Écrit' = 2; 'Sous-agents' = 3 }
$calls | Group-Object Group, Category | ForEach-Object {
    [pscustomobject]@{
        Group = $_.Group[0].Group; Category = $_.Group[0].Category; Count = $_.Count
        Tokens = ($_.Group | Measure-Object Tokens -Sum).Sum
        Weight = ($_.Group | ForEach-Object { $_.Tokens * $_.Requests } | Measure-Object -Sum).Sum
    }
} | Sort-Object { $order[$_.Group] }, { - $_.Tokens } | ForEach-Object {
    "| $($_.Group) | $($_.Category) | $($_.Count) | $($_.Tokens) | $($_.Weight) |"
}

''
'### Résultats les plus lourds'
''
'| Cible | Catégorie | Tokens estimés | Requêtes qui l''ont relu |'
'| --- | --- | ---: | ---: |'
$calls | Where-Object Group -NE 'Sous-agents' | Sort-Object { - $_.Tokens } | Select-Object -First 15 | ForEach-Object {
    $target = [string] (Get-Field $_.Record 'target')
    $shown = if ($relative = Get-RelativePath $target) { $relative } else { $target }
    "| $(Format-Cell $shown) | $($_.Category) | $($_.Tokens) | $($_.Requests) |"
}

# The lines a Read covers, [first, last + 1): from its offset (the first line by default), as many as its limit, 2000 by
# default, as the Read tool of Claude Code describes them.
function Get-ReadRange($record) {
    $offset = [long] (Get-Field $record 'offset'); $limit = [long] (Get-Field $record 'limit')
    $first = [Math]::Max($offset, 1); if ($limit -le 0) { $limit = 2000 }
    [long[]] @($first, ($first + $limit))
}

# The lines of a range already in a set of ranges.
function Measure-Overlap([long[]] $range, $ranges) {
    $covered = 0; $from = $range[0]
    foreach ($known in $ranges | Sort-Object { $_[0] }) {
        $start = [Math]::Max($from, $known[0]); $end = [Math]::Min($range[1], $known[1])
        if ($end -gt $start) { $covered += $end - $start; $from = $end }
    }
    $covered
}

# Lines of a file read again although the session did not change it in between: they were already in the context.
# Only the overlap counts, in proportion of the lines read: the rest of a file whose output was cut was never read.
''
'### Relectures'
''
$reads = [ordered]@{}
$rereadings = [Collections.Generic.List[object]]::new()
foreach ($call in $calls | Where-Object Group -NE 'Sous-agents') {
    $target = [string] (Get-Field $call.Record 'target')
    $key = ([IO.Path]::IsPathRooted($target) ? [IO.Path]::GetFullPath($target) : $target).ToLowerInvariant()
    switch -Regex ([string] (Get-Field $call.Record 'tool')) {
        '^(Edit|Write|NotebookEdit)$' { $reads.Remove($key) }
        '^Read$' {
            $range = Get-ReadRange $call.Record
            if (-not $reads.Contains($key)) {
                $reads[$key] = [pscustomobject]@{ Target = $target; Count = 0; Tokens = 0; Ranges = [Collections.Generic.List[object]]::new() }
                $rereadings.Add($reads[$key])
            }
            $entry = $reads[$key]
            $overlap = Measure-Overlap $range $entry.Ranges
            $entry.Count++
            $entry.Tokens += [long] [Math]::Round($call.Tokens * $overlap / ($range[1] - $range[0]), [MidpointRounding]::AwayFromZero)
            $entry.Ranges.Add($range)
        }
    }
}
$reread = @($rereadings | Where-Object { $_.Count -gt 1 -and $_.Tokens -gt 0 })
if ($reread) {
    '| Cible | Lectures | Tokens estimés des relectures |'
    '| --- | ---: | ---: |'
    foreach ($entry in $reread | Sort-Object { - $_.Tokens }) {
        $shown = if ($relative = Get-RelativePath $entry.Target) { $relative } else { $entry.Target }
        "| $(Format-Cell $shown) | $($entry.Count) | $($entry.Tokens) |"
    }
}
else { 'Aucune.' }

# A failed call is a detour: its error entered the context like any result.
''
'### Appels en échec'
''
$failed = @($calls | Where-Object { $_.Record.event -eq 'PostToolUseFailure' -and $_.Group -ne 'Sous-agents' })
if ($failed) {
    '| Cible | Catégorie | Tokens estimés |'
    '| --- | --- | ---: |'
    foreach ($call in $failed) {
        $target = [string] (Get-Field $call.Record 'target')
        $shown = if ($relative = Get-RelativePath $target) { $relative } else { $target }
        "| $(Format-Cell $shown) | $($call.Category) | $($call.Tokens) |"
    }
}
else { 'Aucun.' }

$subagents = @($calls | Where-Object { Get-Field $_.Record 'subagentTokens' })
if ($subagents) {
    ''
    '### Sous-agents'
    ''
    '| Description | Tokens de sa dernière requête | Appels d''outils |'
    '| --- | ---: | ---: |'
    foreach ($call in $subagents) {
        "| $((Hide-Home ([string] (Get-Field $call.Record 'target'))).Replace('|', '\|')) | $(Get-Field $call.Record 'subagentTokens') | $(Get-Field $call.Record 'subagentToolUses') |"
    }
    ''
    "Les tokens d'un sous-agent ne sont que ceux de sa dernière requête au modèle : Claude Code ne donne à aucun hook le total de son déroulé, réservé à sa télémétrie OpenTelemetry. Ses appels d'outils, eux, portent sur tout son déroulé."
}
