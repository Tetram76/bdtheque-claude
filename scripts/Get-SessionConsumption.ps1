#Requires -Version 7.3
<#
.SYNOPSIS
    Sums up what the session consumed, from the records of the hook of the repository.

.DESCRIPTION
    The hook .claude/hooks/Write-ConsumptionRecord.ps1 records each tool call, batch of tool calls, turn and compaction
    of the session in the
    consumption folder of its scratchpad. This script sums those records up, as the measured part of the consumption
    report of the session (gestion-projet/gouvernance/releve-de-consommation.md):

    - each call, in the group of what the session was made to read (Imposé: the .speckit, read by any tool, in any
      worktree, or in a copy a command made of it, the instructions, the technical documentation) or of what it had to
      find out by itself (Découvert), with the tokens its result is estimated at, 2.5 bytes each for a text (the ratio
      measured on the .speckit, gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md) and by its pixels for
      an image, and those tokens times the requests to the model that followed it while it stayed in the context,
      every one of which reads it again;
    - the model, the time the records cover, the heaviest results and the longest calls, the files read again without
      having been changed in between, the tokens of the subagents;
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
# The main working copy, that of the session being possibly one of its worktrees: a file the session read in the one
# is a file of the repository as much as in the other.
$commonDir = git -C $rootPath rev-parse --path-format=absolute --git-common-dir 2>$null
$mainPath = if ($LASTEXITCODE -eq 0 -and $commonDir) { Split-Path ([IO.Path]::GetFullPath($commonDir)) } else { $rootPath }

function Get-Field($object, [string] $name) {
    if ($object.PSObject.Properties[$name]) { $object.$name }
}

function Get-Tokens([long] $bytes) { [long] [Math]::Round($bytes / $BytesPerToken, [MidpointRounding]::AwayFromZero) }

# The home folder, written with either separator, replaced by '~'.
function Hide-Home([string] $text) {
    $pattern = ($homePath -split '[\\/]' | ForEach-Object { [regex]::Escape($_) }) -join '[\\/]'
    [regex]::Replace($text, $pattern, '~', [Text.RegularExpressions.RegexOptions]::IgnoreCase)
}

# The images a call returned, none for a record without any.
function Get-Images($record) { @(Get-Field $record 'images' | Where-Object { $_ }) }

# A target as a cell of a Markdown table: on one line, no code span nor column broken.
function Format-Cell([string] $text) {
    $text = ((Hide-Home $text) -replace '\s+', ' ').Trim().Replace('`', "'").Replace('|', '\|')
    if ($text.Length -gt 120) { $text = $text.Substring(0, 119) + '…' }
    "``$text``"
}

# The target of a call as a cell, relative to the repository when it is a file of it; the tool between parentheses for
# a call without target, which would leave the row impossible to tell apart.
function Format-Target($record) {
    $target = [string] (Get-Field $record 'target')
    if (-not $target) { return Format-Cell "($(Get-Field $record 'tool'))" }
    Format-Cell ((Get-RelativePath $target) ?? $target)
}

# The path of a file the tool designates, relative to the repository ('/' separated), or $null outside of it. A file of
# a worktree of the repository (.claude/worktrees/<name>/), often removed before the report, is the file of the
# repository it is a copy of.
function Get-RelativePath([string] $target) {
    if (-not $target -or -not [IO.Path]::IsPathRooted($target)) { return $null }
    $full = [IO.Path]::GetFullPath($target)
    foreach ($base in $rootPath, $mainPath) {
        $relative = [IO.Path]::GetRelativePath($base, $full).Replace('\', '/')
        if ($relative.StartsWith('..') -or [IO.Path]::IsPathRooted($relative)) { continue }
        while ($relative -match '^\.claude/worktrees/[^/]+/(?<file>.+)$') { $relative = $Matches['file'] }
        return $relative
    }
    $null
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

# The category of the .speckit files a command only reads (cat, Get-Content…), $null for any other command: a session
# that reads the .speckit by a command reads what it is made to read, as much as by the Read tool. A command that also
# names a file outside of the .speckit is a command like any other.
$ReadingCommand = '(?i)(^|[\s;&|(])(cat|head|tail|sed|less|more|type|gc|Get-Content)(?=\s)'
$ChangeDirectory = '(?i)(^|[;&]\s*)(cd|Set-Location|Push-Location|sl)\s+(-Path\s+)?[''"]?(?<dir>[^\s''";&|]+)[''"]?'
$Redirection = '(?i)(\d?>>?|\|\s*(Out-File|Set-Content|Add-Content|tee)(\s+-(File)?Path)?)\s*[''"]?(?<file>[^\s''";|]+)[''"]?'
function Get-SpeckitCommandCategory([string] $command) {
    if ($command -notmatch $ReadingCommand -or -not (Test-ReadingOnly $command)) { return $null }
    $folder = Get-CommandFolder $command
    # Counted, never tested for truth: a wildcard of the .speckit alone names it by an empty category, which is false.
    $named = @(Get-PathWords $command | ForEach-Object { Get-WordCategory $_ $folder } | Where-Object { $null -ne $_ })
    if ($named.Count -eq 0 -or 'outside' -in $named) { return $null }
    $kinds = @($named | Where-Object { $_ } | Sort-Object -Unique)
    if ($kinds.Count -eq 1) { return $kinds[0] }
    'Lectures groupées du .speckit'
}

# Whether each step of a command only reads, lists or walks files (cat, Get-Content, ls, cd, a loop, echo…): the output
# of any other program (a build, tests) is no reading of the .speckit, whatever files the command also reads. A step
# that assigns a variable is judged by what it runs; a step that is only a text or a variable prints nothing else.
$ReadingPrograms = 'cat', 'head', 'tail', 'sed', 'less', 'more', 'type', 'gc', 'get-content', 'cd', 'set-location',
    'push-location', 'pop-location', 'sl', 'ls', 'dir', 'gci', 'get-childitem', 'for', 'do', 'done', 'echo', 'printf',
    'write-output', 'write-host', 'foreach', 'foreach-object', '%', 'where-object', '?', 'select-object', 'sort-object'
function Test-ReadingOnly([string] $command) {
    # The redirections a reading may end with (> file, | Set-Content file…) are copies, which Update-Copies keeps:
    # removed first, as Get-PathWords does, so that one description of them holds for both.
    foreach ($step in [regex]::Split([regex]::Replace($command, $Redirection, ' '), '&&|\|\||[;|\r\n]')) {
        $step = $step.Trim() -replace '^[{}()\s]+', '' -replace '^\$[\w:]+\s*=\s*', ''
        $program = ($step -split '\s+', 2)[0]
        if (-not $program -or $program -match '^["''$@]') { continue }
        if ($program.ToLowerInvariant() -notin $ReadingPrograms) { return $false }
    }
    $true
}

# The folder a command places itself in before reading (cd, Set-Location…), the repository by default.
function Get-CommandFolder([string] $command) {
    if ($command -notmatch $ChangeDirectory) { return $rootPath }
    [IO.Path]::IsPathRooted($Matches['dir']) ? $Matches['dir'] : (Join-Path $rootPath $Matches['dir'])
}

# The words of a command that may name a file: its redirections and its change of folder are no reading, and options
# and variables say nothing of the files.
function Get-PathWords([string] $command) {
    $words = [regex]::Replace([regex]::Replace($command, $Redirection, ' '), $ChangeDirectory, ' ')
    [regex]::Matches($words, '[^\s''"|;&(),<>{}]+') | ForEach-Object Value |
        Where-Object { -not $_.StartsWith('-') -and -not $_.Contains('$') }
}

# The file a word of a command names, looked for from the folder of the command, the repository, then the .speckit: its
# path and its path in the repository ($null outside of it), or nothing. Each candidate is brought back to the
# repository first, a worktree removed since included, then looked for in the working copy: what the command read
# there is what the repository holds.
function Find-WordFile([string] $word, [string] $folder, [bool] $wildcard) {
    $candidates = if ([IO.Path]::IsPathRooted($word)) { @($word) }
    else { @((Join-Path $folder $word), (Join-Path $rootPath $word), (Join-Path $rootPath ".speckit/$word")) }
    foreach ($candidate in $candidates) {
        $inRepository = Get-RelativePath ($candidate -replace '[*?]', 'x')
        $located = if ($inRepository) { Join-Path $rootPath $inRepository } else { $candidate }
        if ($wildcard -or (Test-Path -LiteralPath $located)) { return $located, $inRepository }
    }
    return $null, $null
}

# What a word of a command names, from the folder of the command, the repository or the .speckit: 'outside' for a file
# found outside of the .speckit, whatever its name (a Dockerfile has no extension), or for a path that is not found and
# is no .speckit one; the category of a .speckit file, '' for a folder of it or a wildcard other than the map; $null
# for a word that names nothing found and is no path (a program, a line range of sed, a pattern), or for a .speckit
# file that is not found.
function Get-WordCategory([string] $word, [string] $folder) {
    $wildcard = $word.IndexOfAny([char[]] '*?') -ge 0
    $path, $relative = Find-WordFile $word $folder $wildcard
    if ($null -eq $relative -or $relative -notmatch '^\.speckit(/|$)') {
        if ($path -or ($word -match '[/\\]|\.\w+$' -and $word -notmatch '\.speckit')) { return 'outside' }
        return $null
    }
    if ($relative -match '(^|/)index\.md$') { return 'Carte du .speckit' }
    if ($wildcard -or (Test-Path -LiteralPath $path -PathType Container)) { return '' }
    (Test-Socle $relative) ? 'Socle du .speckit' : 'Concepts du chantier (.speckit)'
}

# The category of a command, by the program it runs.
function Get-CommandCategory([string] $command) {
    $speckit = Get-SpeckitCommandCategory $command
    if ($speckit) { return 'Imposé', $speckit }
    $program = ($command -split '\s+', 2)[0]
    $category = @{ 'gh' = 'Commandes gh'; 'git' = 'Commandes git'; 'dotnet' = 'Commandes dotnet' }[$program]
    'Découvert', ($category ?? 'Autres commandes')
}

# Files a command that reads the .speckit copied it to (a copy in the scratchpad, read afterwards), with the category of
# what they hold at this point of the session: reading the copy is reading the .speckit, until the file is written
# with anything else. The session is walked in order, so that each read finds what the file held then.
$copies = @{}
function Get-CopyKey([string] $file) {
    if ($file -and [IO.Path]::IsPathRooted($file)) { [IO.Path]::GetFullPath($file).ToLowerInvariant() }
}

# The files a command writes to: copies of what it read of the .speckit, for $category; otherwise no copy any more.
function Update-Copies([string] $command, [string] $category) {
    foreach ($match in [regex]::Matches($command, $Redirection)) {
        if (-not ($key = Get-CopyKey $match.Groups['file'].Value)) { continue }
        if ($category) { $copies[$key] = $category } else { $copies.Remove($key) }
    }
}

function Get-CopyCategory([string] $target) {
    if ($key = Get-CopyKey $target) { $copies[$key] }
}

function Get-Category($record) {
    $tool = [string] (Get-Field $record 'tool')
    $target = [string] (Get-Field $record 'target')
    if (Get-Field $record 'agentId') { return 'Sous-agents', "Appels d'outils des sous-agents" }
    if (@(Get-Images $record).Count) { return 'Découvert', 'Images' }
    switch -Regex ($tool) {
        '^(Read|NotebookRead)$' {
            $copy = Get-CopyCategory $target
            if ($copy) { return 'Imposé', $copy }
            return Get-ReadCategory $target
        }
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
    $project = $mainPath -replace '[^A-Za-z0-9]', '-'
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
$parsed = @{}
foreach ($file in $files) { $parsed[$file.Name] = Get-Content $file.FullName -Raw | ConvertFrom-Json }
$records = @($files | Where-Object { -not $reported.Contains($_.Name) -and (-not $restricted -or $_.Name -in $RecordFiles) } |
        ForEach-Object { $parsed[$_.Name] } | Sort-Object { $_.at })
# The whole history of the session, whichever report covered each record: what belongs to the session and not to a
# report, its model and where its copies of the .speckit come from, is read there; what the report counts is not.
$history = @($parsed.Values | Sort-Object { $_.at })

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
        if ($result -and $result.id) { $received[$result.id] = $result; $batchAt[$result.id] = $batch.at }
    }
}
# The hooks run in the background, side by side: a record is not written in the order of the events. A call belongs
# just before the batch it is part of, whatever the time its record was written at, so that the request after the
# batch reads its result; any other record keeps its own time.
$records = @($records | Sort-Object {
        $id = Get-Field $_ 'toolUseId'
        if ($id -and $batchAt.ContainsKey($id)) { $batchAt[$id] + '0' } else { $_.at + '1' }
    })
# What the model received of a call: the texts, in bytes, and the images, by their dimensions.
foreach ($record in $records | Where-Object { Get-Field $_ 'toolUseId' }) {
    if ($result = $received[$record.toolUseId]) {
        $record | Add-Member -Force bytes ([long] $result.bytes)
        $record | Add-Member -Force images @(Get-Field $result 'images')
    }
}
# Each call of the session classified in the order of the session, a previous report included: a read of a copy finds
# what the copy held when read, after the commands and the writes that came before it. A command that reads the
# .speckit makes copies of it; any other write to a file makes it no copy.
foreach ($record in $history | Where-Object { $_.event -in 'PostToolUse', 'PostToolUseFailure' }) {
    $group, $category = Get-Category $record
    $record | Add-Member -Force group $group
    $record | Add-Member -Force category $category
    if (Get-Field $record 'agentId') { continue }
    $target = [string] (Get-Field $record 'target')
    switch -Regex ([string] (Get-Field $record 'tool')) {
        '^(Bash|PowerShell)$' { Update-Copies $target (Get-SpeckitCommandCategory $target) }
        '^(Write|Edit|NotebookEdit)$' { if ($key = Get-CopyKey $target) { $copies.Remove($key) } }
    }
}

# The model of the session, which the start of the session gives, and the limits of an image it reads: an image larger
# than the long edge or the visual tokens of its tier is resized, its aspect kept (documentation of Claude, Vision and
# Vision coordinates). Claude 4.7 and later models are in the high resolution tier, all others in the standard one.
$model = $history | Where-Object { $_.event -eq 'SessionStart' -and (Get-Field $_ 'model') } | ForEach-Object model |
    Select-Object -Last 1
$standard = $model -match '^claude-(?:[a-z]+-)?(?<major>\d+)(?:-(?<minor>\d)(?!\d))?' -and
    ([int] $Matches['major'] -lt 4 -or ([int] $Matches['major'] -eq 4 -and [int] ($Matches['minor'] ?? 0) -lt 7))
$MaxEdge, $MaxImageTokens = if ($standard) { 1568, 1568 } else { 2576, 4784 }

function Get-ImageTokens($image) {
    $width = [int] (Get-Field $image 'width'); $height = [int] (Get-Field $image 'height')
    # Dimensions the hook could not read: the largest cost of an image.
    if ($width -le 0 -or $height -le 0) { return $MaxImageTokens }
    $long = [Math]::Max($width, $height); $ratio = [Math]::Min($width, $height) / $long
    function Measure-Patches([int] $edge) {
        $other = [Math]::Max(1, [Math]::Round($edge * $ratio, [MidpointRounding]::ToEven))
        [Math]::Ceiling($edge / 28) * [Math]::Ceiling($other / 28)
    }
    function Test-Fits([int] $edge) { [Math]::Ceiling($edge / 28) * 28 -le $MaxEdge -and (Measure-Patches $edge) -le $MaxImageTokens }
    # The largest long edge that fits both limits, found by bisection as the reference implementation does.
    if (-not (Test-Fits $long)) {
        $low = 1; $high = $long - 1
        while ($low -lt $high) {
            $middle = [int] [Math]::Ceiling(($low + $high) / 2)
            if (Test-Fits $middle) { $low = $middle } else { $high = $middle - 1 }
        }
        $long = $low
    }
    [long] (Measure-Patches $long)
}

function Get-CallTokens($record) {
    $images = [long] ((Get-Images $record | ForEach-Object { Get-ImageTokens $_ } | Measure-Object -Sum).Sum)
    (Get-Tokens ([long] (Get-Field $record 'bytes'))) + $images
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
            $group, $category = $record.group, $record.category
            $tokens = [long] (Get-CallTokens $record)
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
$french = [Globalization.CultureInfo]::GetCultureInfo('fr-FR')
"Modèle : $(if ($model) { "$model." } else { 'inconnu (palier haute résolution supposé pour les images).' })"
if ($records.Count) {
    $times = @($records | ForEach-Object at | Sort-Object)
    $span = [datetime]::ParseExact($times[-1], 'yyyyMMddTHHmmssfffffff', $null) -
        [datetime]::ParseExact($times[0], 'yyyyMMddTHHmmssfffffff', $null)
    "Durée couverte par les enregistrements : $([int][Math]::Floor($span.TotalHours)):$($span.ToString('mm\:ss'))."
}
"Tokens estimés à $($BytesPerToken.ToString($french)) octets par token pour un texte, et pour une image d'après ses pixels, par carrés de 28 pixels, après le redimensionnement qu'en fait le modèle ; « tokens × requêtes » : ce que la session a relu de chaque résultat, à chaque requête au modèle qui l'a suivi tant qu'il est resté dans son contexte."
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
'| Cible | Outil | Catégorie | Tokens estimés | Requêtes qui l''ont relu |'
'| --- | --- | --- | ---: | ---: |'
$calls | Where-Object Group -NE 'Sous-agents' | Sort-Object { - $_.Tokens } | Select-Object -First 15 | ForEach-Object {
    "| $(Format-Target $_.Record) | $(Get-Field $_.Record 'tool') | $($_.Category) | $($_.Tokens) | $($_.Requests) |"
}

# The calls that kept the session waiting the longest, its own: a subagent waits in its own context.
''
'### Appels les plus longs'
''
$longest = @($calls | Where-Object { $_.Group -ne 'Sous-agents' -and [long] (Get-Field $_.Record 'durationMs') -gt 0 } |
        Sort-Object { - [long] $_.Record.durationMs } | Select-Object -First 10)
if ($longest) {
    '| Cible | Outil | Durée (s) |'
    '| --- | --- | ---: |'
    foreach ($call in $longest) {
        "| $(Format-Target $call.Record) | $(Get-Field $call.Record 'tool') | $(([long] $call.Record.durationMs / 1000).ToString('0.#', $french)) |"
    }
}
else { 'Aucune durée relevée.' }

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
    foreach ($call in $failed) { "| $(Format-Target $call.Record) | $($call.Category) | $($call.Tokens) |" }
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
        "| $(((Hide-Home ([string] (Get-Field $call.Record 'target'))) -replace '\s+', ' ').Replace('|', '\|')) | $(Get-Field $call.Record 'subagentTokens') | $(Get-Field $call.Record 'subagentToolUses') |"
    }
    ''
    "Les tokens d'un sous-agent ne sont que ceux de sa dernière requête au modèle : Claude Code ne donne à aucun hook le total de son déroulé, réservé à sa télémétrie OpenTelemetry. Ses appels d'outils, eux, portent sur tout son déroulé."
}
