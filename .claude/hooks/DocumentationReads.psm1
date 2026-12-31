#Requires -Version 7.3
<#
.SYNOPSIS
    The state of the readings of an agent: which documents of the .speckit and of docs/tech it holds in its context, in
    full, in their version on the disk.

.DESCRIPTION
    Kept in the documentation-reads folder of the scratchpad of the session:
    - agents/<agent>: the lines each agent read of each version of a document, with the tool call that brought them, the
      documents already announced to it, and the compactions of its context, each with the calls it kept. A subagent does
      not have the context of the session, nor the session that of a subagent;
    - controlled: the content of each file whose change the lock let through, whichever agent made it. It says that a
      control took place, not what a context holds: a compaction leaves it.

    A version is the hash of the content, never a date: a pull, a merge or another session that changes a document is
    seen at the next control, whatever made the change, and a copy in a worktree is the same document as long as its
    content is.
#>
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'HookRecords.psm1')
Import-Module (Join-Path $PSScriptRoot '../../scripts/DocumentationMap.psm1')

# The root of the working copy, worktrees included, that holds a path, $null outside of any.
function Get-WorkingCopy([string] $Path) {
    for ($folder = [IO.Path]::GetFullPath($Path); $folder; $folder = [IO.Path]::GetDirectoryName($folder)) {
        if (Test-Path (Join-Path $folder '.git')) { return $folder }
    }
}

function Get-RelativePath([string] $Root, [string] $Path) { [IO.Path]::GetRelativePath($Root, $Path).Replace('\', '/') }

function Test-Document([string] $Relative) { $Relative -match '^(\.speckit|docs/tech)/.+\.md$' }

# A text as the Read tool gives it: neither byte order mark nor carriage return.
function ConvertTo-ReadText([string] $Text) { $Text.TrimStart([char] 0xFEFF).Replace("`r`n", "`n") }

function Get-Hash([byte[]] $Bytes) { [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($Bytes)) }

function Get-TextHash([string] $Text) { Get-Hash ([Text.Encoding]::UTF8.GetBytes($Text)) }

function Get-StateFolder($Payload) { Get-SessionFolder $Payload 'documentation-reads' }

function Get-AgentFolder($Payload) { Join-Path (Get-StateFolder $Payload) 'agents' ((Get-Field $Payload 'agent_id') ?? 'session') }

# A change gives its document only with the version it changed: Changed, its hash and its number of lines.
function Add-Reading($Payload, [string] $Document, [string] $Hash, [int] $First, [int] $Last, [hashtable] $Changed) {
    $reading = @{ document = $Document; hash = $Hash; first = $First; last = $Last; call = Get-Field $Payload 'tool_use_id'; changed = $Changed }
    Write-Record (Join-Path (Get-AgentFolder $Payload) 'readings') $reading (Get-RecordTime)
}

function Get-AgentRecord($Payload, [string] $Name) {
    $folder = Join-Path (Get-AgentFolder $Payload) $Name
    if ([IO.Directory]::Exists($folder)) {
        foreach ($file in [IO.Directory]::EnumerateFiles($folder, '*.json')) { [IO.File]::ReadAllText($file) | ConvertFrom-Json }
    }
}

function Test-KeptReading($Reading, $Compaction) {
    $call = Get-Field $Reading 'call'
    $call -and $call -in $Compaction.Kept
}

# The readings whose text is still in the context: those every later compaction kept. A change also needs the version it
# changed, whichever of the earlier readings still in the context give it.
function Get-Reading($Payload) {
    $compactions = @(Get-Compaction $Payload)
    $held = [Collections.Generic.List[object]]::new()
    foreach ($reading in Get-AgentRecord $Payload 'readings' | Sort-Object at) {
        if ($compactions | Where-Object { $_.At -gt $reading.at -and -not (Test-KeptReading $reading $_) }) { continue }
        $changed = Get-Field $reading 'changed'
        if ($changed -and (Get-MissingRange $held $reading.document $changed.hash $changed.lines)) { continue }
        $held.Add($reading)
    }
    $held
}

# The lines of a version of a document the readings leave out, as 'first-last' ranges.
function Get-MissingRange($Readings, [string] $Document, [string] $Hash, [int] $LineCount) {
    $next = 1
    foreach ($reading in $Readings | Where-Object { $_.document -eq $Document -and $_.hash -eq $Hash } | Sort-Object first) {
        if ($reading.first -gt $next) { "$next-$($reading.first - 1)" }
        $next = [Math]::Max($next, $reading.last + 1)
    }
    if ($next -le $LineCount) { "$next-$LineCount" }
}

# Those of the documents the agent has not read in full in their version on the disk, each with the lines left to read
# when it read the others.
function Get-UnreadDocument($Payload, [string] $Root, [string[]] $Document) {
    if (-not $Document) { return }
    $readings = @(Get-Reading $Payload)
    foreach ($path in $Document) {
        $file = Join-Path $Root $path
        if (-not [IO.File]::Exists($file)) { continue }
        $text = ConvertTo-ReadText ([IO.File]::ReadAllText($file))
        $lineCount = $text.Split("`n").Count
        $missing = @(Get-MissingRange $readings $path (Get-TextHash $text) $lineCount)
        if (-not $missing) { continue }
        $whole = $missing.Count -eq 1 -and $missing[0] -eq "1-$lineCount"
        [pscustomobject]@{ Path = $path; Label = $whole ? $path : "$path (lignes $($missing -join ', '))" }
    }
}

# Whether the lines a Read gave are those of a text. Compared rather than trusted: a file changed between the reading and
# its hook was not read in its version on the disk.
function Test-ReadFrom($Read, [string] $Text) {
    $lines = $Text.Split("`n")
    $first = [int] (Get-Field $Read 'startLine'); $last = $first + [int] (Get-Field $Read 'numLines') - 1
    $first -ge 1 -and $last -le $lines.Count -and ($lines[($first - 1)..($last - 1)] -join "`n") -ceq (ConvertTo-ReadText $Read.content)
}

# Records the lines a Read gave of a document.
function Add-DocumentReading($Payload, [string] $Root, [string] $Document) {
    $read = Get-Field (Get-Field $Payload 'tool_response') 'file'
    if ($null -eq (Get-Field $read 'content')) { return }
    $text = ConvertTo-ReadText ([IO.File]::ReadAllText((Join-Path $Root $Document)))
    if (-not (Test-ReadFrom $read $text)) { return }
    Add-Reading $Payload $Document (Get-TextHash $text) $read.startLine ($read.startLine + $read.numLines - 1)
}

# The version of a file a Read gave: that of the disk, the same for every part of the file, or, when the disk no longer
# holds what was read, that of the lines read. A reading without text (image, PDF) has that of the disk.
function Get-ReadVersion($Response, [string] $Path) {
    $read = Get-Field $Response 'file'
    if ($null -eq (Get-Field $read 'content')) { return Get-FileHashOrNone $Path }
    $text = if ([IO.File]::Exists($Path)) { ConvertTo-ReadText ([IO.File]::ReadAllText($Path)) }
    if ($null -ne $text -and (Test-ReadFrom $read $text)) { Get-TextHash $text } else { Get-TextHash (ConvertTo-ReadText $read.content) }
}

# A document the agent changed itself is known to it in its new version when it knew the version it changed: that
# version, and its change, are in its context. A document it wrote in full always is.
function Add-DocumentChange($Payload, [string] $Root, [string] $Document) {
    $text = ConvertTo-ReadText ([IO.File]::ReadAllText((Join-Path $Root $Document)))
    $written = Get-Field (Get-Field $Payload 'tool_input') 'content'
    $changed = $null
    $known = if ($null -ne $written) { (ConvertTo-ReadText $written) -ceq $text }
    else {
        $original = Get-Field (Get-Field $Payload 'tool_response') 'originalFile'
        if ($null -ne $original) {
            $original = ConvertTo-ReadText $original
            $changed = @{ hash = Get-TextHash $original; lines = $original.Split("`n").Count }
            -not @(Get-MissingRange @(Get-Reading $Payload) $Document $changed.hash $changed.lines)
        }
    }
    if ($known) { Add-Reading $Payload $Document (Get-TextHash $text) 1 $text.Split("`n").Count $changed }
}

# Whether a document is announced to the agent for the first time.
function Set-Announced($Payload, [string] $Document) {
    New-Mark (Join-Path (Get-AgentFolder $Payload) 'announced' (Get-TextHash $Document))
}

# The transcript of the agent a hook fires in: transcript_path is always that of the session, next to which are those of
# its subagents.
function Get-AgentTranscript($Payload) {
    $transcript = Get-Field $Payload 'transcript_path'
    $agent = Get-Field $Payload 'agent_id'
    if ($transcript -and $agent) { Join-Path ($transcript -replace '\.jsonl$', '') 'subagents' "agent-$agent.jsonl" } else { $transcript }
}

# The lines of a transcript that hold a text, whose quotes only the structure of an entry has: those of its own texts are
# escaped. The file is shared with its writer: on Windows, reading it otherwise would make Claude Code fail to write it.
function Select-TranscriptLine([string] $Transcript, [string] $Text) {
    $stream = [IO.FileStream]::new($Transcript, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]'ReadWrite, Delete')
    $reader = [IO.StreamReader]::new($stream)
    try { while ($null -ne ($line = $reader.ReadLine())) { if ($line.Contains($Text)) { $line } } }
    finally { $reader.Dispose() }
}

$BoundaryText = '"subtype":"compact_boundary"'

function Write-TranscriptError($Payload, $Failure) {
    Write-Record (Get-SessionFolder $Payload 'consumption') @{ event = 'error'; message = "Compaction in the transcript: $($Failure.Exception.Message)" } (Get-RecordTime)
}

# A compaction keeps the last messages as they are when its summary, prepared ahead, does not cover them. Only the
# transcript names them, in the boundary Claude Code writes once the PostCompact hooks are done: what the compaction kept
# is looked for at the next control, in the first boundary that follows those already there.
function Add-Compaction($Payload) {
    $announced = Join-Path (Get-AgentFolder $Payload) 'announced'
    if ([IO.Directory]::Exists($announced)) { [IO.Directory]::Delete($announced, $true) }
    $compaction = @{ transcript = $null; boundaries = 0 }
    $transcript = Get-AgentTranscript $Payload
    try {
        if ($transcript -and [IO.File]::Exists($transcript)) {
            $compaction.boundaries = @(Select-TranscriptLine $transcript $BoundaryText).Count
            $compaction.transcript = $transcript
        }
    }
    catch { Write-TranscriptError $Payload $_ }
    Write-Record (Join-Path (Get-AgentFolder $Payload) 'compactions') $compaction (Get-RecordTime)
}

# The tool calls whose result a compaction kept, in Calls; $null as long as the transcript does not hold its boundary.
function Get-KeptCall([string] $Transcript, [int] $Boundaries) {
    $boundary = Select-TranscriptLine $Transcript $BoundaryText | Select-Object -Skip $Boundaries -First 1
    if (-not $boundary) { return }
    $preserved = Get-Field (Get-Field ($boundary | ConvertFrom-Json) 'compactMetadata') 'preservedMessages'
    $messages = [Collections.Generic.HashSet[string]]::new([string[]] @(Get-Field $preserved 'uuids'))
    $calls = Select-TranscriptLine $Transcript '"tool_result"' |
        Where-Object { [regex]::Matches($_, '"uuid":"([^"]+)"').Where({ $messages.Contains($_.Groups[1].Value) }, 'First') } |
        ForEach-Object { Get-Field (Get-Field ($_ | ConvertFrom-Json) 'message') 'content' } |
        Where-Object { (Get-Field $_ 'type') -eq 'tool_result' } | ForEach-Object { Get-Field $_ 'tool_use_id' }
    [pscustomobject]@{ Calls = @($calls) }
}

# The compactions of the context of the agent, each with the calls it kept: none in doubt, a reading made again for
# nothing being better than a text gone held for read. The format of the transcript is internal to Claude Code: a change
# of it, or a transcript that cannot be read, only leads there.
function Get-Compaction($Payload) {
    $settled = @(Get-AgentRecord $Payload 'settled')
    foreach ($compaction in Get-AgentRecord $Payload 'compactions') {
        $kept = $settled | Where-Object compaction -EQ $compaction.at | Select-Object -First 1
        if (-not $kept -and $compaction.transcript) {
            try { $kept = Get-KeptCall $compaction.transcript $compaction.boundaries }
            catch { $kept = [pscustomobject]@{ Calls = @() }; Write-TranscriptError $Payload $_ }
            # A record of its own, never a rewriting: the hooks of calls made together settle it at the same time.
            if ($kept) { Write-Record (Join-Path (Get-AgentFolder $Payload) 'settled') @{ compaction = $compaction.at; calls = $kept.Calls } (Get-RecordTime) }
        }
        [pscustomobject]@{ At = $compaction.at; Kept = @(if ($kept) { $kept.calls }) }
    }
}

function Get-ControlledMark($Payload, [string] $Relative) { Join-Path (Get-StateFolder $Payload) 'controlled' (Get-TextHash $Relative) }

function Get-FileHashOrNone([string] $Path) { if ([IO.File]::Exists($Path)) { Get-Hash ([IO.File]::ReadAllBytes($Path)) } }

function Set-Controlled($Payload, [string] $Root, [string] $Relative) {
    $mark = Get-ControlledMark $Payload $Relative
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($mark)) | Out-Null
    [IO.File]::WriteAllText($mark, (Get-FileHashOrNone (Join-Path $Root $Relative)))
}

# Whether the content of a file is the one a change the lock let through left.
function Test-Controlled($Payload, [string] $Root, [string] $Relative) {
    $mark = Get-ControlledMark $Payload $Relative
    [IO.File]::Exists($mark) -and [IO.File]::ReadAllText($mark) -eq (Get-FileHashOrNone (Join-Path $Root $Relative))
}

Export-ModuleMember -Function Get-WorkingCopy, Get-RelativePath, Test-Document, Get-UnreadDocument, Add-DocumentReading, Get-ReadVersion,
    Add-DocumentChange, Set-Announced, Add-Compaction, Set-Controlled, Test-Controlled
