#Requires -Version 7.3
<#
.SYNOPSIS
    Sums up what the session consumed, from the records of the hook of the repository.

.DESCRIPTION
    The hook .claude/hooks/Write-ConsumptionRecord.ps1 records each tool call, batch of tool calls, turn and compaction
    of the session in the
    consumption folder of its scratchpad. This script sums those records up, as the measured part of the consumption
    report of the session (gestion-projet/gouvernance/releve-de-consommation.md):

    - each call, in the group of what the session was made to read (Imposé: the .speckit, in any worktree, the
      instructions, the technical documentation), of the commands that run a reading program and name the .speckit,
      which AGENTS.md forbids when they read it (À vérifier), or of what it had to find out by itself (Découvert), with
      the tokens
      its result is estimated at, 2.5 bytes each for a text (the ratio measured on the .speckit,
      gestion-projet/gouvernance/controle-documentaire-hebdomadaire.md) and by its pixels for an image, and those
      tokens times the requests to the model that followed it while it stayed in the context, every one of which reads
      it again;
    - the model, the time the records cover, the heaviest results and the longest calls, the files read again without
      having been changed in between, the tokens of the subagents;
    - each subagent in its own context, with the same detail as the session: a subtask a subagent runs is measured with
      its task (gestion-projet/gouvernance/releve-de-consommation.md, qui et quand);
    - for the first report of the session, the instructions loaded at its start that a file holds;
    - the cost in dollars of the requests to the model, its subagents included, estimated from the usage the transcript
      of the session records (scripts/ConsumptionCost.psm1), and its share between the files of the repository the
      session changed, by an editing tool or by a command, whose commits the hook records, or, having changed none,
      read: what the weekly treatment relates to the parts of the application
      (gestion-projet/gouvernance/traitement-des-releves-de-consommation.md);
    - the part of that cost the report itself took, from the request that ran its first summary on, set against that of
      the work of the session: its first run writes the time it started at in report-start.txt, which the submission
      removes once the report is dispatched.

    A report covers the records that no previous report of the session covered (reported.txt, the names of the record
    files each submission of scripts/Submit-SessionConsumption.ps1 included), and the requests to the model no previous
    report priced (priced.txt, their identifiers). The report is published: the home folder of the user, and the name it
    holds, is replaced by '~' wherever it appears.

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
    [string[]] $RecordFiles,
    # The transcript of the session; by default, the last one its records give.
    [string] $Transcript,
    # A file the identifiers of the requests the report prices are written to, which the submission adds to priced.txt
    # once the report is dispatched.
    [string] $PricedList
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'ConsumptionCost.psm1') -Force
Import-Module (Join-Path $PSScriptRoot '../.claude/hooks/TranscriptCompactions.psm1') -Force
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

# The sum of a property of items, 0 for none, exact for amounts of money (Measure-Object sums as doubles).
function Get-Total($items, [string] $name) {
    $sum = [decimal] 0
    foreach ($item in $items) { $sum += [decimal] $item.$name }
    $sum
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

# A command that runs a reading program (cat, Get-Content…) and names the .speckit: AGENTS.md has the .speckit read by
# the file reading tool, never by a command. Such a command most often reads the .speckit, but may only name it (in a
# text, a path given to another program): it is set apart, with all its output, and listed for the treatment to check,
# rather than parsed into what it read, which no rule a summary can hold tells for sure.
$ReadingCommand = '(?i)(^|[\s;&|(])(cat|head|tail|sed|less|more|type|gc|Get-Content)(?=\s)'
function Test-SpeckitReading([string] $command) {
    $command -match $ReadingCommand -and $command -match '\.speckit([/\\\s''"]|$)'
}

# The category of a command, by the program it runs.
function Get-CommandCategory([string] $command) {
    if (Test-SpeckitReading $command) { return 'À vérifier', 'Commandes de lecture qui nomment le .speckit' }
    $program = ($command -split '\s+', 2)[0]
    $category = @{ 'gh' = 'Commandes gh'; 'git' = 'Commandes git'; 'dotnet' = 'Commandes dotnet' }[$program]
    'Découvert', ($category ?? 'Autres commandes')
}

# The tools that read a file, and those that change one: the latter are those whose writing the hook records.
$ReadingTool = '^(Read|NotebookRead)$'
$WritingTool = '^(Edit|MultiEdit|Write|NotebookEdit)$'

# A call that changed its file: one of a writing tool that succeeded, a failed one leaving the file as it was.
function Test-Change($record) {
    [string] (Get-Field $record 'tool') -match $WritingTool -and $record.event -eq 'PostToolUse'
}

function Get-Category($record) {
    if ($record.event -eq 'HookOutput') { return 'Imposé', 'Contexte ajouté par les hooks du dépôt' }
    $tool = [string] (Get-Field $record 'tool')
    $target = [string] (Get-Field $record 'target')
    if (@(Get-Images $record).Count) { return 'Découvert', 'Images' }
    switch -Regex ($tool) {
        $ReadingTool { return Get-ReadCategory $target }
        $WritingTool { return 'Écrit', 'Écritures' }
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

# The report starts with its first summary, run to publish it: what the session consumes from then on is the cost of
# the report, and no longer that of its work. The submission removes the mark once the report is dispatched.
$reportStart = Join-Path $folder 'report-start.txt'
if (-not (Test-Path $reportStart)) { [IO.File]::WriteAllText($reportStart, [DateTimeOffset]::UtcNow.ToString('o')) }
$startedAt = [DateTimeOffset]::Parse([IO.File]::ReadAllText($reportStart).Trim(), [Globalization.CultureInfo]::InvariantCulture)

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
# The starts of the session, whichever report covered them: the model belongs to the session, not to the report, and only
# the start of the session gives it.
$starts = @($parsed.Values | Where-Object { $_.event -eq 'SessionStart' } | Sort-Object { $_.at })

# Requests to the model that read a result again: every request sends the whole context. A request follows each batch
# of tool calls (PostToolBatch, "before the next model call") and starts each turn (UserPromptSubmit), according to the
# documentation of Claude Code (Hooks, hook lifecycle); a compaction replaces by its summary what it does not keep as it
# was, which is read no more. The turn still in progress when the report is made counts as far as it went.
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
foreach ($record in $records | Where-Object { $_.event -ne 'HookOutput' -and (Get-Field $_ 'toolUseId') }) {
    if ($result = $received[$record.toolUseId]) {
        $record | Add-Member -Force bytes ([long] $result.bytes)
        $record | Add-Member -Force images @(Get-Field $result 'images')
    }
}
# The requests to the model the transcript gives, in full: none without a transcript, or without any usage left readable
# in it.
$Transcript = if ($Transcript) { $Transcript } else {
    $parsed.Values | Where-Object { Get-Field $_ 'transcript' } | Sort-Object { $_.at } | ForEach-Object transcript | Select-Object -Last 1
}
$requests = @(if ($Transcript -and (Test-Path $Transcript -PathType Leaf)) { Get-TranscriptMessage $Transcript })
# The model of the session, which the start of the session gives, unless Claude Code leaves it out: the last request of
# the session itself gives it then. It sets the limits of an image it reads: an image larger than the long edge or the
# visual tokens of its tier is resized, its aspect kept (documentation of Claude, Vision and Vision coordinates). Claude
# 4.7 and later models are in the high resolution tier, all others in the standard one.
$model = ($starts | Where-Object { Get-Field $_ 'model' } | ForEach-Object model | Select-Object -Last 1) ??
    ($requests | Where-Object { -not $_.Subagent } | ForEach-Object Model | Select-Object -Last 1)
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
    # A refusal costs its text and the attempt it refuses, which the agent writes again.
    (Get-Tokens ([long] (Get-Field $record 'bytes') + [long] (Get-Field $record 'refused'))) + $images
}

# The calls whose result a compaction kept in the context, $null when the transcript does not tell: its format is
# internal to Claude Code, and the report does without rather than fail.
function Get-CompactionKept($record, [string] $context) {
    try {
        $file = Get-AgentTranscript $Transcript $context
        $at = [datetime]::ParseExact($record.at, 'yyyyMMddTHHmmssfffffff', [Globalization.CultureInfo]::InvariantCulture, 'AssumeUniversal, AdjustToUniversal')
        if ($boundary = Find-CompactionBoundary $file $at) { Get-KeptCall $file $boundary }
    }
    catch { $null }
}

# The requests that followed a call in its own context, by context: that of the session ('') and that of each subagent.
# The compactions of a context part its requests into spans, from the latest: a call counts those of its own span, then
# those of each span that follows, as long as the compaction between the two kept its result.
$spansOf = @{}
function Get-RequestsAfter($spans, $id) {
    $last = $spans.Count - 1
    $total = [long] $spans[$last].Requests
    for ($s = $last - 1; $s -ge 0 -and $id -and $id -in $spans[$s].Kept; $s--) { $total += $spans[$s].Requests }
    $total
}
$unknownKept = 0
$calls = [Collections.Generic.List[object]]::new()
for ($i = $records.Count - 1; $i -ge 0; $i--) {
    $record = $records[$i]
    # A request or a compaction of a subagent concerns its own context, never that of the session.
    # Interpolated, not cast: a field the record lacks gives no value, which [string] keeps as $null, no key.
    $context = "$(Get-Field $record 'agentId')"
    if (-not $spansOf.ContainsKey($context)) {
        $spansOf[$context] = [Collections.Generic.List[object]]::new()
        $spansOf[$context].Add([pscustomobject]@{ Requests = 0; Kept = @() })
    }
    $spans = $spansOf[$context]
    switch ($record.event) {
        { $_ -in 'PostToolBatch', 'UserPromptSubmit' } { $spans[-1].Requests++ }
        'SessionStart' {
            if ((Get-Field $record 'source') -eq 'compact') {
                # The span the compaction opens, already counted, is read by what it kept.
                $kept = Get-CompactionKept $record $context
                if ($kept) { $spans[-1].Kept = $kept.Calls } else { $unknownKept++ }
                $spans.Add([pscustomobject]@{ Requests = 0; Kept = @() })
            }
        }
        { $_ -in 'PostToolUse', 'PostToolUseFailure', 'HookOutput' } {
            $group, $category = Get-Category $record
            $tokens = [long] (Get-CallTokens $record)
            # Each context reads again only what it holds itself: a call counts the requests of its own context.
            $calls.Insert(0, [pscustomobject]@{
                    Record = $record; Context = $context; Group = $group; Category = $category; Tokens = $tokens
                    Requests = Get-RequestsAfter $spans (Get-Field $record 'toolUseId')
                })
        }
    }
}
$ofSessionRecords = @($records | Where-Object { -not (Get-Field $_ 'agentId') })
$turnCount = @($ofSessionRecords | Where-Object event -EQ 'UserPromptSubmit').Count
$batchCount = @($ofSessionRecords | Where-Object event -EQ 'PostToolBatch').Count
$compactions = @($ofSessionRecords | Where-Object { $_.event -eq 'SessionStart' -and (Get-Field $_ 'source') -eq 'compact' }).Count
$failures = @($records | Where-Object event -EQ 'error').Count

"$(@($calls | Where-Object { $_.Record.event -ne 'HookOutput' }).Count) appels d'outils, $turnCount tour(s), $($turnCount + $batchCount) requête(s) au modèle, $compactions compactage(s) depuis $(if ($first) { 'le début de la session' } else { 'le relevé précédent' })."
$french = [Globalization.CultureInfo]::GetCultureInfo('fr-FR')
"Modèle : $(if ($model) { "$model." } else { 'inconnu (palier haute résolution supposé pour les images).' })"
if ($records.Count) {
    $times = @($records | ForEach-Object at | Sort-Object)
    $span = [datetime]::ParseExact($times[-1], 'yyyyMMddTHHmmssfffffff', $null) -
        [datetime]::ParseExact($times[0], 'yyyyMMddTHHmmssfffffff', $null)
    "Durée couverte par les enregistrements : $([int][Math]::Floor($span.TotalHours)):$($span.ToString('mm\:ss'))."
}
"Tokens estimés à $($BytesPerToken.ToString($french)) octets par token pour un texte, et pour une image d'après ses pixels, par carrés de 28 pixels, après le redimensionnement qu'en fait le modèle ; « tokens × requêtes » : ce que la session a relu de chaque résultat, à chaque requête au modèle qui l'a suivi tant qu'il est resté dans son contexte."
$unread = @($calls | Where-Object { Get-Field $_.Record 'commitUnread' }).Count
if ($unread) { ''; "$unread commande(s) de commit dont les fichiers n'ont pas pu être relevés, faute d'avoir pu lire l'historique de leur copie de travail : il peut manquer des fichiers modifiés à la répartition du coût." }
if ($failures) { ''; "$failures enregistrement(s) du hook en échec : ce relevé est incomplet." }
if ($unknownKept) { ''; "$unknownKept compactage(s) dont la transcription ne donne pas les messages conservés : tout résultat antérieur y est compté comme sorti du contexte, et ses « tokens × requêtes » peuvent être sous-estimés." }
# Without a single batch recorded, the requests are unknown, not absent: the product would read as nothing read again.
if ($calls.Count -and -not $batchCount) { ''; "Aucune fin de lot d'appels relevée (évènement PostToolBatch) : les requêtes au modèle, et les « tokens × requêtes », ne sont pas mesurées." }

# The cost in dollars of the requests to the model the report covers: those of the transcript, and of its subagents,
# that no previous report priced. Without a transcript, or without any usage left readable in it, the cost is
# unavailable, which is said, rather than a cost of nothing.
''
'### Coût estimé'
''
$cost = $null
$pricedFile = Join-Path $folder 'priced.txt'
$alreadyPriced = [Collections.Generic.HashSet[string]]::new([string[]] @(if (Test-Path $pricedFile) { Get-Content $pricedFile }))
$invariant = [Globalization.CultureInfo]::InvariantCulture
$unavailable = if (-not $Transcript) { 'aucune transcription de la session relevée par le hook' }
elseif (-not (Test-Path $Transcript -PathType Leaf)) { "transcription introuvable, $(Format-Cell $Transcript)" }
elseif (-not $requests) { 'aucun usage lisible dans la transcription, dont Claude Code a pu changer le format' }
if ($unavailable) { "Coût estimé indisponible : $unavailable." }
else {
    $prices = Get-ModelPrice
    $messages = @($requests | Where-Object { -not $alreadyPriced.Contains($_.Id) })
    foreach ($message in $messages) { $message | Add-Member -Force Cost (Get-MessageCost $message $prices) }
    $cost = Get-Total @($messages | Where-Object { $null -ne $_.Cost }) Cost
    # A request without a known price stays to be priced: the report that follows the addition of its price counts it.
    if ($PricedList) { [IO.File]::WriteAllLines($PricedList, [string[]] @($messages | Where-Object { $null -ne $_.Cost } | ForEach-Object Id)) }
    "Coût estimé : $($cost.ToString('0.00', $invariant)) USD, au prix de l'API (l'équivalent, pour un abonnement, de ce que la session a consommé), pour $($messages.Count) requête(s) au modèle depuis $(if ($alreadyPriced.Count) { 'le relevé précédent' } else { 'le début de la session' }), sous-agents compris ; tarifs de ``scripts/consumption-prices.json``, relevés le $($prices.checked)."
    if ($messages) {
        ''
        '| Modèle | Mode | Niveau d''effort | Requêtes | Entrée | Écriture du cache (5 min) | Écriture du cache (1 h) | Lecture du cache | Sortie | Recherches web | Coût estimé (USD) |'
        '| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |'
        $messages | Group-Object Subagent, Model, Speed, Effort | Sort-Object { $_.Group[0].Subagent }, Name | ForEach-Object {
            $group = $_.Group
            function Get-Sum([string] $name) { [long] (Get-Total $group $name) }
            $priced = @($group | Where-Object { $null -ne $_.Cost })
            $amount = if ($priced.Count -eq $group.Count) { (Get-Total $priced Cost).ToString('0.00', $invariant) } else { '—' }
            "| ``$($group[0].Model)``$(if ($group[0].Subagent) { ' (sous-agents)' }) | $($group[0].Speed) | $($group[0].Effort) | $($group.Count) | $(Get-Sum Input) | $(Get-Sum Write5m) | $(Get-Sum Write1h) | $(Get-Sum Read) | $(Get-Sum Output) | $(Get-Sum WebSearches) | $amount |"
        }
        $defaulted = @($messages | Where-Object Defaulted).Count
        if ($defaulted) {
            ''
            "Mode ou niveau d'effort non indiqué par la transcription pour $defaulted requête(s), comptées en mode ``standard`` et au niveau ``medium`` pour ce qui manque."
        }
    }
    # The requests of the report itself: that which ran its first summary, the last of the session before its start,
    # and all those after, a subagent's included, whatever their price: a request without a known price is still the
    # one that started the report, and only the pricing leaves it out. A request that the transcript does not date
    # leaves the part unknown.
    ''
    if (-not $messages -or @($messages | Where-Object { $null -eq $_.At })) {
        'Coût du relevé indisponible : la transcription ne date pas chaque requête au modèle.'
    }
    else {
        $launching = $messages | Where-Object { -not $_.Subagent -and $_.At -lt $startedAt } | Sort-Object At | Select-Object -Last 1
        $ofReport = @($messages | Where-Object { $_.At -ge $startedAt -or $_ -eq $launching })
        $reportCost = Get-Total @($ofReport | Where-Object { $null -ne $_.Cost }) Cost
        $workCost = $cost - $reportCost
        $overhead = if ($workCost -gt 0) { "surcoût du relevé : $(($reportCost / $workCost * 100).ToString('0', $invariant)) % du coût du travail" }
        else { 'surcoût du relevé non calculable, le travail n''ayant rien coûté' }
        "Coût du relevé : $($reportCost.ToString('0.00', $invariant)) USD, pour $($ofReport.Count) requête(s) au modèle depuis celle qui a lancé sa première synthèse ; coût du travail : $($workCost.ToString('0.00', $invariant)) USD ; $overhead."
    }
    $unpriced = @($messages | Where-Object { $null -eq $_.Cost })
    if ($unpriced) {
        ''
        $names = ($unpriced | ForEach-Object { '`' + $_.Model + '`' + $(if ($_.Speed -eq 'fast') { ' en mode rapide' }) } | Sort-Object -Unique) -join ', '
        "Coût partiel : $($unpriced.Count) requête(s) sans tarif connu ($names) n'y sont pas comptées ; leur tarif est à ajouter à ``scripts/consumption-prices.json``, et le relevé suivant les comptera."
    }
}

# The share of the cost of each file of the repository the session changed, or, having changed none, read: what the
# treatment relates to the parts of the application. A file weighs what its calls kept in the context, the tokens each
# read or wrote, times the requests to the model that read them, its own included. A file a command changed is known by
# its commit: what the model wrote of it, inside its commands, weighs as the lines the commit added, unless an editing
# tool wrote the file, whose calls weigh already.
''
'### Répartition du coût entre fichiers'
''
$byFile = [ordered]@{}
foreach ($call in $calls) {
    $tool = [string] (Get-Field $call.Record 'tool')
    # A failed writing call weighs in the context all the same: what the model wrote of it entered it.
    if ($tool -notmatch $WritingTool -and $tool -notmatch $ReadingTool) { continue }
    $relative = Get-RelativePath ([string] (Get-Field $call.Record 'target'))
    if (-not $relative) { continue }
    if (-not $byFile.Contains($relative)) { $byFile[$relative] = [pscustomobject]@{ Path = $relative; Changed = $false; Weight = [long] 0 } }
    $entry = $byFile[$relative]
    if (Test-Change $call.Record) { $entry.Changed = $true }
    $entry.Weight += ($call.Tokens + (Get-Tokens ([long] (Get-Field $call.Record 'written')))) * ($call.Requests + 1)
}
# Those whose writing calls weigh in this report: what an earlier report weighed is no weight here.
$edited = @($byFile.Values | Where-Object Changed | ForEach-Object Path)
# A commit two commands saw counts once, a command that follows a report seeing again those the report counted.
$counted = [Collections.Generic.HashSet[string]]::new()
foreach ($name in $reported) {
    foreach ($file in @(Get-Field $parsed[$name] 'committed') | Where-Object { $_ }) { $counted.Add("$($file.commit) $(Get-RelativePath $file.path)") | Out-Null }
}
foreach ($call in $calls) {
    foreach ($file in @(Get-Field $call.Record 'committed') | Where-Object { $_ }) {
        $relative = Get-RelativePath $file.path
        if (-not $relative -or -not $counted.Add("$($file.commit) $relative")) { continue }
        if (-not $byFile.Contains($relative)) { $byFile[$relative] = [pscustomobject]@{ Path = $relative; Changed = $false; Weight = [long] 0 } }
        $byFile[$relative].Changed = $true
        if ($relative -notin $edited) { $byFile[$relative].Weight += (Get-Tokens ([long] $file.added)) * ($call.Requests + 1) }
    }
}
$shared = @($byFile.Values | Where-Object Changed)
$weightless = @($shared | Where-Object Weight -EQ 0 | Sort-Object Path)
$basis = 'modifiés'
if (-not $shared) { $shared = @($byFile.Values); $basis = 'lus, aucun n''ayant été modifié' }
$total = Get-Total $shared Weight
if ($null -eq $cost) { 'Coût non réparti : le coût estimé est indisponible.' }
elseif ($weightless -and -not $total) { 'Coût non réparti : aucun des fichiers modifiés n''a de poids mesuré.' }
elseif (-not $shared -or -not $total) { 'Coût non réparti : aucun fichier du dépôt lu ni modifié.' }
else {
    "Le coût estimé, réparti entre les fichiers du dépôt $basis, au prorata de leur poids dans le contexte : les tokens lus et écrits de chacun de leurs appels, fois les requêtes au modèle qui les ont lus, la sienne comprise ; pour un fichier modifié par une commande, les lignes ajoutées par ses commits."
    ''
    '| Fichier | Poids | Coût estimé (USD) |'
    '| --- | ---: | ---: |'
    foreach ($entry in $shared | Where-Object Weight -GT 0 | Sort-Object { - $_.Weight }, Path) {
        "| $(Format-Cell $entry.Path) | $($entry.Weight) | $(($cost * $entry.Weight / $total).ToString('0.00', $invariant)) |"
    }
}
if ($weightless) {
    ''
    "Modifiés aussi, sans poids mesuré (fichier binaire, ou dont la session n'a ni lu ni ajouté de texte) : $(($weightless | ForEach-Object { Format-Cell $_.Path }) -join ', ')."
}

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
    "Non mesuré : l'invite système, les définitions des outils, la liste des skills et le contexte qu'ajoutent les hooks autres que ceux du dépôt, que Claude Code ne donne à aucun script."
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

# The sections of the detail of one context (Write-ContextDetail), each under a heading of the given level.

function Write-CategorySection([object[]] $contextCalls, [string] $level) {
    ''
    "$level Par catégorie"
    ''
    '| Groupe | Catégorie | Appels | Tokens estimés | Tokens × requêtes |'
    '| --- | --- | ---: | ---: | ---: |'
    $order = @{ 'Imposé' = 0; 'À vérifier' = 1; 'Découvert' = 2; 'Écrit' = 3 }
    $contextCalls | Group-Object Group, Category | ForEach-Object {
        [pscustomobject]@{
            Group = $_.Group[0].Group; Category = $_.Group[0].Category; Count = $_.Count
            Tokens = ($_.Group | Measure-Object Tokens -Sum).Sum
            Weight = ($_.Group | ForEach-Object { $_.Tokens * $_.Requests } | Measure-Object -Sum).Sum
        }
    } | Sort-Object { $order[$_.Group] }, { - $_.Tokens } | ForEach-Object {
        "| $($_.Group) | $($_.Category) | $($_.Count) | $($_.Tokens) | $($_.Weight) |"
    }
}

function Write-HeaviestSection([object[]] $contextCalls, [string] $level) {
    ''
    "$level Résultats les plus lourds"
    ''
    '| Cible | Outil | Catégorie | Tokens estimés | Requêtes qui l''ont relu |'
    '| --- | --- | --- | ---: | ---: |'
    $contextCalls | Sort-Object { - $_.Tokens } | Select-Object -First 15 | ForEach-Object {
        "| $(Format-Target $_.Record) | $(Get-Field $_.Record 'tool') | $($_.Category) | $($_.Tokens) | $($_.Requests) |"
    }
}

# The commands to check, each shown: whether it read the .speckit or only named it is for the treatment to tell.
function Write-ToCheckSection([object[]] $contextCalls, [string] $level) {
    ''
    "$level Commandes à vérifier"
    ''
    $toCheck = @($contextCalls | Where-Object Group -EQ 'À vérifier' | Sort-Object { - $_.Tokens } | Select-Object -First 15)
    if (-not $toCheck) { return 'Aucune.' }
    'Commandes qui emploient un programme de lecture et nomment le `.speckit/`, à lire pour dire si elles l''ont lu (écart à `AGENTS.md`) ou seulement nommé.'
    ''
    '| Cible | Outil | Tokens estimés |'
    '| --- | --- | ---: |'
    foreach ($call in $toCheck) { "| $(Format-Target $call.Record) | $(Get-Field $call.Record 'tool') | $($call.Tokens) |" }
}

# The calls that kept the context waiting the longest.
function Write-LongestSection([object[]] $contextCalls, [string] $level) {
    ''
    "$level Appels les plus longs"
    ''
    $longest = @($contextCalls | Where-Object { [long] (Get-Field $_.Record 'durationMs') -gt 0 } |
            Sort-Object { - [long] $_.Record.durationMs } | Select-Object -First 10)
    if (-not $longest) { return 'Aucune durée relevée.' }
    '| Cible | Outil | Durée (s) |'
    '| --- | --- | ---: |'
    foreach ($call in $longest) {
        "| $(Format-Target $call.Record) | $(Get-Field $call.Record 'tool') | $(([long] $call.Record.durationMs / 1000).ToString('0.#', $french)) |"
    }
}

# The readings of each file since it last changed, by an edit of the context or by anything else, which the version each
# reading records tells, one item per file and per change, with the tokens of the lines read again: they were already in
# the context. Only the overlap counts, in proportion of the lines read: the rest of a file whose output was cut was
# never read.
function Get-FileReading([object[]] $contextCalls) {
    $current = @{}
    foreach ($call in $contextCalls) {
        $target = [string] (Get-Field $call.Record 'target')
        $key = ([IO.Path]::IsPathRooted($target) ? [IO.Path]::GetFullPath($target) : $target).ToLowerInvariant()
        if (Test-Change $call.Record) { $current.Remove($key) }
        if ([string] (Get-Field $call.Record 'tool') -ne 'Read') { continue }
        $version = Get-Field $call.Record 'version'
        if ($version -and $current.ContainsKey($key) -and $current[$key].Version -ne $version) { $current.Remove($key) }
        if (-not $current.ContainsKey($key)) {
            $current[$key] = [pscustomobject]@{ Target = $target; Version = $version; Count = 0; Tokens = 0; Ranges = [Collections.Generic.List[object]]::new() }
            $current[$key]
        }
        $entry = $current[$key]
        $range = Get-ReadRange $call.Record
        $overlap = Measure-Overlap $range $entry.Ranges
        $entry.Count++
        $entry.Tokens += [long] [Math]::Round($call.Tokens * $overlap / ($range[1] - $range[0]), [MidpointRounding]::AwayFromZero)
        $entry.Ranges.Add($range)
    }
}

function Write-RereadingSection([object[]] $contextCalls, [string] $level) {
    ''
    "$level Relectures"
    ''
    # Every reading is gathered before any is filtered: the calls that follow complete an item already returned.
    $readings = @(Get-FileReading $contextCalls)
    $reread = @($readings | Where-Object { $_.Count -gt 1 -and $_.Tokens -gt 0 })
    if (-not $reread) { return 'Aucune.' }
    '| Cible | Lectures | Tokens estimés des relectures |'
    '| --- | ---: | ---: |'
    foreach ($entry in $reread | Sort-Object { - $_.Tokens }) {
        "| $(Format-Cell ((Get-RelativePath $entry.Target) ?? $entry.Target)) | $($entry.Count) | $($entry.Tokens) |"
    }
}

# A failed call is a detour: its error entered the context like any result.
function Write-FailureSection([object[]] $contextCalls, [string] $level) {
    ''
    "$level Appels en échec"
    ''
    $failed = @($contextCalls | Where-Object { $_.Record.event -eq 'PostToolUseFailure' })
    if (-not $failed) { return 'Aucun.' }
    '| Cible | Catégorie | Tokens estimés |'
    '| --- | --- | ---: |'
    foreach ($call in $failed) { "| $(Format-Target $call.Record) | $($call.Category) | $($call.Tokens) |" }
}

# The detail of the calls of one context, the session's or a subagent's, under headings of the given level: a subtask a
# subagent runs is measured with its task, in as much detail as the session (releve-de-consommation.md, qui et quand).
function Write-ContextDetail([object[]] $contextCalls, [string] $level) {
    Write-CategorySection $contextCalls $level
    Write-HeaviestSection $contextCalls $level
    Write-ToCheckSection $contextCalls $level
    Write-LongestSection $contextCalls $level
    Write-RereadingSection $contextCalls $level
    Write-FailureSection $contextCalls $level
}

Write-ContextDetail @($calls | Where-Object Context -EQ '') '###'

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

# Each subagent in its own context, in the order of its first call, with the same detail as the session.
foreach ($context in @($calls | Where-Object Context -NE '' | ForEach-Object Context | Select-Object -Unique)) {
    ''
    "### Sous-agent ``$context``"
    Write-ContextDetail @($calls | Where-Object Context -EQ $context) '####'
}
