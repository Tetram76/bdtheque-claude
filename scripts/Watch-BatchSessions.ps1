#Requires -Version 7.3
<#
.SYNOPSIS
    Watches the activity of the sessions of a batch of chantiers on the machine, and ends only when one of them becomes
    inactive, or at its bound.

.DESCRIPTION
    The orchestrator of a batch runs it in the background after examining its sessions: its end wakes the orchestrator,
    which then judges each session reported, from its last message (gestion-projet/gouvernance/chantiers-en-parallele.md).
    The script judges nothing: an inactive session may well be waiting for the user, a run, the CI or a review.

    Claude Code writes the transcript of each session as JSON lines in ~/.claude/projects/<project>/<session>.jsonl,
    <project> being the working folder of the session, each character other than a letter or a digit replaced by '-',
    and that of each of its subagents in <session>/subagents/. The last write of those files is the last activity of the
    session; the latest transcript of the folder is the session's, the app reusing the folders of its worktrees.

    A session is inactive:
    - once its turn has ended (its last message ends the turn) and it has written nothing for GraceSeconds;
    - in the middle of a turn, once it has written nothing for StallSeconds, longer than any tool call of the agent
      lasts (a tool call that never ends, a question that waits for an answer).
    It is reported only if it became inactive after Since, the moment the orchestrator started its last examination of
    the sessions, even before the start of the script: one already inactive then was judged, and stays out until it
    writes again.

    The format of the transcript is internal to Claude Code: when the end of the turn can no longer be read, the session
    is taken as in the middle of a turn, and still reported once silent for StallSeconds.

.PARAMETER Worktree
    The working folders of the sessions to watch, those list_sessions gives as their cwd.

.PARAMETER Since
    The moment the orchestrator started its last examination of the sessions, read before it: a session that became
    inactive during that examination, or between it and the start of the script, was not judged, and is reported. It
    has no default: the start of the script would take such a session as judged.

.PARAMETER TimeoutSeconds
    The bound of the watch: at its end, the script ends without any session reported, and the orchestrator examines
    every session, as at a periodic wake-up.

.EXAMPLE
    ./scripts/Watch-BatchSessions.ps1 -Worktree 'D:\GIT\bdtheque-claude\.claude\worktrees\a', 'D:\GIT\bdtheque-claude\.claude\worktrees\b' -Since '2026-12-05T19:40:00Z'
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string[]] $Worktree,
    [string] $ProjectsRoot = (Join-Path ([Environment]::GetFolderPath('UserProfile')) '.claude' 'projects'),
    [Parameter(Mandatory)] [DateTimeOffset] $Since,
    [ValidateRange(1, 300)] [int] $PollSeconds = 30,
    [ValidateRange(0, 3600)] [int] $GraceSeconds = 60,
    # A tool call of the agent lasts 10 minutes at most: half as much again, and no turn is silent that long.
    [ValidateRange(1, 7200)] [int] $StallSeconds = 900,
    [ValidateRange(1, 14400)] [int] $TimeoutSeconds = 1800
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The stop reasons of a message of the model that end the turn; tool_use and pause_turn let it go on.
$endingStops = 'end_turn', 'stop_sequence', 'max_tokens', 'refusal'

function Get-TranscriptFolder([string] $path) {
    $folder = Join-Path $ProjectsRoot ($path.TrimEnd('\', '/') -replace '[^A-Za-z0-9]', '-')
    if (-not (Test-Path $folder -PathType Container) -or -not (Get-ChildItem $folder -Filter *.jsonl -File)) {
        throw "No transcript for the session of worktree '$path': none in '$folder'."
    }
    $folder
}

# The last write of the session: its latest transcript, or the files of its subagents, written while it waits for them.
function Get-SessionActivity([string] $folder) {
    $transcript = Get-ChildItem $folder -Filter *.jsonl -File | Sort-Object LastWriteTimeUtc | Select-Object -Last 1
    $subagents = Join-Path $folder $transcript.BaseName 'subagents'
    $lastWrite = @($transcript) + @(if (Test-Path $subagents) { Get-ChildItem $subagents -File -Recurse }) |
        ForEach-Object LastWriteTimeUtc | Sort-Object | Select-Object -Last 1
    [pscustomobject]@{ Transcript = $transcript.FullName; LastWrite = [DateTimeOffset] [DateTime]::SpecifyKind($lastWrite, 'Utc') }
}

# The complete lines of the last $window bytes of the transcript, the last first; the first line of a window that does
# not start the file is cut, and left out.
function Read-LastLine([IO.FileStream] $stream, [long] $window) {
    $start = [Math]::Max(0, $stream.Length - $window)
    $buffer = [byte[]]::new($stream.Length - $start)
    $stream.Position = $start
    $stream.ReadExactly($buffer, 0, $buffer.Length)
    $lines = [Text.Encoding]::UTF8.GetString($buffer) -split '\r?\n'
    $first = if ($start -gt 0) { 1 } else { 0 }
    for ($i = $lines.Count - 1; $i -ge $first; $i--) { $lines[$i] }
}

function Get-Field($object, [string] $name) {
    if ($object -is [Management.Automation.PSCustomObject]) { $object.PSObject.Properties[$name]?.Value }
}

# Whether an entry of the transcript ends the turn ($true) or lets it go on ($false); $null for an entry that tells
# nothing of it.
function Get-TurnEnd([string] $line) {
    if ($line -notmatch '"type"\s*:\s*"(assistant|user|system)"') { return $null }
    try { $entry = $line | ConvertFrom-Json -Depth 64 } catch { return $null }
    switch (Get-Field $entry 'type') {
        # The Stop hooks run once the turn has ended; the other entries of the system tell nothing of it.
        'system' { if ((Get-Field $entry 'subtype') -eq 'stop_hook_summary') { $true } else { $null } }
        'user' { $false }
        'assistant' { (Get-Field (Get-Field $entry 'message') 'stop_reason') -in $endingStops }
        default { $null }
    }
}

# Whether the last message of the conversation ends the turn: read from the end of the transcript, a window that grows
# as long as no message is found in it, the last lines being possibly large (a request kept by Claude Code).
function Test-TurnEnded([string] $transcript) {
    $stream = [IO.File]::Open($transcript, 'Open', 'Read', 'ReadWrite')
    try {
        for ($window = 64KB; $window -le 16MB; $window *= 4) {
            foreach ($line in Read-LastLine $stream $window) {
                $end = Get-TurnEnd $line
                if ($null -ne $end) { return $end }
            }
            if ($window -ge $stream.Length) { break }
        }
        $false
    }
    finally {
        $stream.Dispose()
    }
}

$folders = [ordered]@{}
foreach ($path in $Worktree) { $folders[$path] = Get-TranscriptFolder $path }
$deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
Write-Output "Watching $($folders.Count) session(s) until $($deadline.ToString('u')), since $($Since.ToUniversalTime().ToString('u'))."

while ($true) {
    $now = [DateTimeOffset]::UtcNow
    $inactive = foreach ($path in $folders.Keys) {
        $activity = Get-SessionActivity $folders[$path]
        $ended = Test-TurnEnded $activity.Transcript
        $inactiveFrom = $activity.LastWrite.AddSeconds($(if ($ended) { $GraceSeconds } else { $StallSeconds }))
        if ($inactiveFrom -le $now -and $inactiveFrom -ge $Since) {
            $state = if ($ended) { 'turn ended' } else { 'silent in the middle of a turn' }
            $minutes = [int] ($now - $activity.LastWrite).TotalMinutes
            "Inactive session: $path ($state, last activity $($activity.LastWrite.ToString('u')), $minutes min ago; transcript $($activity.Transcript))."
        }
    }
    if ($inactive) {
        $inactive
        Write-Output 'Judge each session reported from its last message, then run the watch again.'
        return
    }
    if ($now -ge $deadline) {
        Write-Output "No session became inactive within $([TimeSpan]::FromSeconds($TimeoutSeconds)): examine every session of the batch, then run the watch again."
        return
    }
    Start-Sleep -Seconds $PollSeconds
}
