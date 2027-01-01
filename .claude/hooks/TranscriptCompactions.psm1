#Requires -Version 7.3
<#
.SYNOPSIS
    What a compaction kept of the context of an agent, as the transcript of Claude Code tells it.

.DESCRIPTION
    A compaction keeps the last messages as they are when its summary, prepared ahead, does not cover them. Only the
    transcript names them, in the boundary Claude Code writes for each compaction (compact_boundary): no hook receives
    them. Shared by the lock of the readings (DocumentationReads.psm1) and the consumption report
    (scripts/Get-SessionConsumption.ps1), which each decide what to do when the transcript does not tell: its format is
    internal to Claude Code, and may change with any version.
#>
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'HookRecords.psm1')

# The transcript of an agent: that of the session, next to which are those of its subagents.
function Get-AgentTranscript([string] $Transcript, [string] $Agent) {
    if ($Transcript -and $Agent) { Join-Path ($Transcript -replace '\.jsonl$', '') 'subagents' "agent-$Agent.jsonl" } else { $Transcript }
}

# The lines of a transcript that hold a text, whose quotes only the structure of an entry has: those of its own texts are
# escaped. The file is shared with its writer: on Windows, reading it otherwise would make Claude Code fail to write it.
function Select-TranscriptLine([string] $Transcript, [string] $Text) {
    $stream = [IO.FileStream]::new($Transcript, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]'ReadWrite, Delete')
    $reader = [IO.StreamReader]::new($stream)
    try { while ($null -ne ($line = $reader.ReadLine())) { if ($line.Contains($Text)) { $line } } }
    finally { $reader.Dispose() }
}

# The boundaries of a transcript, a line each, from the oldest.
function Get-CompactionBoundary([string] $Transcript) { Select-TranscriptLine $Transcript '"subtype":"compact_boundary"' }

# The boundary of the compaction a hook saw at a time (UTC), $null without any. Claude Code dates it within a few seconds
# of the hook, before or after; two compactions of a context are further apart than a minute. Its rank would not do: a
# transcript also holds compactions no hook recorded.
function Find-CompactionBoundary([string] $Transcript, [datetime] $At) {
    $closest = $null; $gap = [timespan]::FromMinutes(1)
    foreach ($line in Get-CompactionBoundary $Transcript) {
        try { $stamp = Get-Field ($line | ConvertFrom-Json) 'timestamp' } catch { continue }
        if ($stamp -isnot [datetime]) { continue }
        $distance = ($stamp.ToUniversalTime() - $At).Duration()
        if ($distance -lt $gap) { $closest = $line; $gap = $distance }
    }
    $closest
}

# Whether a line of a transcript has one of the identifiers. Searched as text: a transcript weighs tens of megabytes, which
# a regular expression takes ten times as long to go through, for each compaction.
function Test-LineUuid([string] $Line, [Collections.Generic.HashSet[string]] $Uuids) {
    $key = '"uuid":"'
    for ($at = $Line.IndexOf($key, [StringComparison]::Ordinal); $at -ge 0; $at = $Line.IndexOf($key, $start, [StringComparison]::Ordinal)) {
        $start = $at + $key.Length
        $end = $Line.IndexOf('"', $start)
        if ($end -lt 0) { break }
        if ($Uuids.Contains($Line.Substring($start, $end - $start))) { return $true }
    }
    $false
}

# The tool calls whose result a compaction kept, in Calls; $null for a boundary that does not name the messages kept.
function Get-KeptCall([string] $Transcript, [string] $Boundary) {
    $uuids = Get-Field (Get-Field (Get-Field ($Boundary | ConvertFrom-Json) 'compactMetadata') 'preservedMessages') 'uuids'
    if ($null -eq $uuids) { return }
    $messages = [Collections.Generic.HashSet[string]]::new([string[]] @($uuids))
    $calls = Select-TranscriptLine $Transcript '"tool_result"' |
        Where-Object { Test-LineUuid $_ $messages } |
        ForEach-Object { Get-Field (Get-Field ($_ | ConvertFrom-Json) 'message') 'content' } |
        Where-Object { (Get-Field $_ 'type') -eq 'tool_result' } | ForEach-Object { Get-Field $_ 'tool_use_id' }
    [pscustomobject]@{ Calls = @($calls) }
}

Export-ModuleMember -Function Get-AgentTranscript, Get-CompactionBoundary, Find-CompactionBoundary, Get-KeptCall
