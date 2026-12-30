#Requires -Version 7.3
<#
.SYNOPSIS
    Records what a tool call, a turn or a compaction of the session adds to its context.

.DESCRIPTION
    Hook of the repository (.claude/settings.json) on PostToolUse, PostToolUseFailure (a call that failed), PostToolBatch,
    UserPromptSubmit and SessionStart, run
    in the background (async): it never slows down nor blocks the session. A batch of tool calls and a turn each precede
    a request to the model, which reads the whole context again. Each call leaves a record, a file of its own in the
    consumption folder
    of the session's scratchpad, which scripts/Get-SessionConsumption.ps1 sums up at the end of the session
    (gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md).

    Only what the documentation of Claude Code describes is read: the input of the hooks (tool_name, tool_input,
    tool_response, duration_ms, scratchpad_dir, the model at SessionStart…), never the transcript, whose format is
    internal to Claude Code and changes between versions (documentation of Claude Code, Sessions): its path only is
    recorded (transcript_path), for the summary to estimate the cost of the session from the usage of its requests
    (scripts/ConsumptionCost.psm1). An image a response holds is recorded by its dimensions, not by the bytes of its data:
    the model reads it as patches of its pixels.

    A command that commits is recorded with the files of its commits: no editing tool shows what a command changed, and
    no reading of a command line tells it for sure, when git says it exactly at the commit.

    A record that cannot be made is replaced by a record of its failure, so that the report counts it.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

Import-Module (Join-Path $PSScriptRoot 'HookRecords.psm1')

# The width and height of an image whose data a text holds in base64, $null for any other text. The model reads an
# image as patches of its pixels, whatever the size of its file (documentation of Claude, Vision): its dimensions are
# what its tokens depend on, and the header of each format the model accepts (PNG, JPEG, GIF, WebP) gives them.
# Dimensions it cannot read are 0, which the summary counts as the largest cost of an image.
function Get-ImageSize([string] $text) {
    if ($text.Length -lt 16 -or $text -notmatch '^(iVBORw0KGgo|/9j/|R0lGOD|UklGR)') { return $null }
    $unknown = @{ width = 0; height = 0 }
    try { $b = [Convert]::FromBase64String($text) } catch { return $unknown }
    function Read-Big([int] $at, [int] $length) { $v = 0; for ($i = 0; $i -lt $length; $i++) { $v = ($v -shl 8) -bor $b[$at + $i] }; $v }
    function Read-Little([int] $at, [int] $length) { $v = 0; for ($i = $length - 1; $i -ge 0; $i--) { $v = ($v -shl 8) -bor $b[$at + $i] }; $v }
    try {
        switch -Regex ($text) {
            '^iVBORw0KGgo' { return @{ width = Read-Big 16 4; height = Read-Big 20 4 } }
            '^R0lGOD' { return @{ width = Read-Little 6 2; height = Read-Little 8 2 } }
            '^UklGR' {
                switch ([Text.Encoding]::ASCII.GetString($b, 12, 4)) {
                    'VP8X' { return @{ width = (Read-Little 24 3) + 1; height = (Read-Little 27 3) + 1 } }
                    'VP8L' { $bits = Read-Little 21 4; return @{ width = ($bits -band 0x3FFF) + 1; height = (($bits -shr 14) -band 0x3FFF) + 1 } }
                    'VP8 ' { return @{ width = (Read-Little 26 2) -band 0x3FFF; height = (Read-Little 28 2) -band 0x3FFF } }
                }
                return $unknown
            }
            '^/9j/' {
                # The segments that precede the frame are skipped by their length, up to the first start of frame.
                $at = 2
                while ($at + 9 -lt $b.Length -and $b[$at] -eq 0xFF) {
                    $marker = $b[$at + 1]
                    if ($marker -ge 0xC0 -and $marker -le 0xCF -and $marker -notin 0xC4, 0xC8, 0xCC) {
                        return @{ width = Read-Big ($at + 7) 2; height = Read-Big ($at + 5) 2 }
                    }
                    $at += 2 + (Read-Big ($at + 2) 2)
                }
                return $unknown
            }
        }
    }
    catch { return $unknown }
}

# The bytes of every text a response holds, whatever its schema, which depends on the tool; the dimensions of each image
# it holds are added to $Images instead of the bytes of its data.
function Measure-Text($value, [Collections.Generic.List[object]] $Images) {
    if ($null -eq $value) { return 0 }
    if ($value -is [string]) {
        $image = Get-ImageSize $value
        if ($image) { $Images.Add($image); return 0 }
        return [Text.Encoding]::UTF8.GetByteCount($value)
    }
    $total = 0
    if ($value -is [Management.Automation.PSCustomObject]) {
        foreach ($property in $value.PSObject.Properties) { $total += Measure-Text $property.Value $Images }
    }
    elseif ($value -is [Collections.IEnumerable]) {
        foreach ($item in $value) { $total += Measure-Text $item $Images }
    }
    $total
}

# The bytes of the texts of a response and the dimensions of its images.
function Measure-Response($value) {
    $images = [Collections.Generic.List[object]]::new()
    $bytes = Measure-Text $value $images
    @{ bytes = $bytes; images = @($images) }
}

# What the call read, ran or searched, the first of these fields the tool has, as it is: the lines of a command are
# its steps, which the summary tells apart; only its display puts it on one line.
function Get-Target($toolInput) {
    foreach ($name in 'file_path', 'notebook_path', 'command', 'pattern', 'url', 'query', 'skill', 'description', 'path') {
        $value = Get-Field $toolInput $name
        if ($value) { return ([string] $value).Trim() }
    }
}

# The commits made in a working copy since a time, each with the state it started from. The reflog tells them from what a
# merge, a rebase or a switch of branch brought, and gives what an amended commit held before: only what the amendment
# changed is counted.
function Get-RecentCommit($git, [DateTimeOffset] $since) {
    $entries = @(& $git log -g -n 50 --date=unix '--format=%H%x09%gd%x09%gs' | ForEach-Object {
            $commit, $selector, $action = $_ -split "`t", 3
            [pscustomobject]@{ Commit = $commit; At = [long] ($selector -replace '^.*@\{(\d+)\}$', '$1'); Action = $action }
        })
    for ($i = 0; $i -lt $entries.Count -and $entries[$i].At -ge $since.ToUnixTimeSeconds(); $i++) {
        if ($entries[$i].Action -notmatch '^commit( \((initial|amend)\))?:') { continue }
        $from = if ($Matches[2] -eq 'initial') { '' | & $git mktree }
        elseif ($i + 1 -lt $entries.Count) { $entries[$i + 1].Commit }
        else { "$($entries[$i].Commit)^" }
        [pscustomobject]@{ Commit = $entries[$i].Commit; From = $from }
    }
}

# The bytes of the lines a commit added to a file.
function Get-AddedByte($git, $change, [string] $path) {
    $total = 0
    # The header of the patch, whose '+++' names the file, ends at the first hunk.
    $inHunk = $false
    foreach ($text in & $git diff-tree -r --no-renames -p -U0 $change.From $change.Commit -- ":(top,literal)$path") {
        if ($text.StartsWith('@@')) { $inHunk = $true }
        elseif ($inHunk -and $text.StartsWith('+')) { $total += [Text.Encoding]::UTF8.GetByteCount($text) }
    }
    $total
}

# The files of the commits made in a folder since a time, each with the bytes of the lines its commit added, $null for a
# binary file; nothing, not even an empty list, when git finds no working copy there.
function Get-CommittedFile([string] $directory, [DateTimeOffset] $since) {
    $root = git -C $directory rev-parse --show-toplevel 2>$null
    if ($LASTEXITCODE) { return }
    $git = { git -c core.quotePath=false -C $root @args; if ($LASTEXITCODE) { throw "git $args" } }.GetNewClosure()
    $files = foreach ($change in Get-RecentCommit $git $since) {
        foreach ($line in & $git diff-tree -r --no-renames --numstat $change.From $change.Commit) {
            $added, $null, $path = $line -split "`t", 3
            $bytes = if ($added -ne '-') { Get-AddedByte $git $change $path }
            @{ commit = $change.Commit; path = Join-Path $root $path; added = $bytes }
        }
    }
    , @($files)
}

# Taken before the payload is read and processed, the time of the event rather than that of the end of its hook.
$startedAt = Get-RecordTime
$text = [Console]::In.ReadToEnd()
$folder = Get-SessionFolder $null 'consumption'
try {
    $payload = $text | ConvertFrom-Json
    $folder = Get-SessionFolder $payload 'consumption'

    $hookEvent = Get-Field $payload 'hook_event_name'
    # The subagent the hook fires in, a field common to every hook: what happens in its context, tool calls as
    # requests to the model, is not in that of the session.
    $record = @{ event = $hookEvent; agentId = Get-Field $payload 'agent_id' }
    switch ($hookEvent) {
        { $_ -in 'PostToolUse', 'PostToolUseFailure' } {
            # A failed call fires PostToolUseFailure, its output in error instead of tool_response.
            $response = Get-Field $payload 'tool_response'
            $record.tool = Get-Field $payload 'tool_name'
            # Joins the call to what its batch says the model received; its own size stands for a call outside one.
            $record.toolUseId = Get-Field $payload 'tool_use_id'
            $record.target = Get-Target (Get-Field $payload 'tool_input')
            $measure = Measure-Response @($response, (Get-Field $payload 'error'))
            $record.bytes = $measure.bytes
            if ($measure.images) { $record.images = $measure.images }
            $record.durationMs = Get-Field $payload 'duration_ms'
            # The lines a Read asked for: reading the rest of a file whose output was cut is no rereading.
            $record.offset = Get-Field (Get-Field $payload 'tool_input') 'offset'
            $record.limit = Get-Field (Get-Field $payload 'tool_input') 'limit'
            # The tokens of the final request of a subagent, "not a total across the whole run", and the tool calls of
            # its whole run (documentation of Claude Code, Hooks, Agent): no field of the hook gives its total tokens.
            $record.subagentTokens = Get-Field $response 'totalTokens'
            $record.subagentToolUses = Get-Field $response 'totalToolUseCount'
            # The content the call read: a file changed since, whatever changed it, is not read again but anew.
            if ($record.tool -eq 'Read' -and $hookEvent -eq 'PostToolUse' -and (Test-Path -LiteralPath $record.target -PathType Leaf)) {
                $record.version = (Get-FileHash -LiteralPath $record.target -Algorithm SHA256).Hash
            }
            if ($record.tool -in 'Bash', 'PowerShell' -and
                ($directory = Get-CommitDirectory (Get-Field $payload 'cwd') $record.target)) {
                # The hook starts after the call it records, late on a loaded machine: a minute covers the delay. A commit
                # seen by two calls is counted once by the summary.
                $since = [DateTimeOffset]::UtcNow.AddMilliseconds(- [long] $record.durationMs).AddMinutes(-1)
                # A history git cannot give leaves the files unknown, which the report says, never the call unrecorded.
                try { $record.committed = Get-CommittedFile $directory $since } catch { $record.committed = $null }
                if ($null -eq $record.committed) { $record.commitUnread = $true }
            }
            # What a call writes is in its input, which stays in the context like its result: the share of the cost of
            # the session a file it changed bears counts it.
            if ($record.tool -in 'Edit', 'MultiEdit', 'Write', 'NotebookEdit') {
                $toolInput = Get-Field $payload 'tool_input'
                $record.written = Measure-Text @((Get-Field $toolInput 'content'), (Get-Field $toolInput 'new_string'),
                    (Get-Field $toolInput 'new_source'), @(Get-Field $toolInput 'edits' | ForEach-Object { Get-Field $_ 'new_string' })) ([Collections.Generic.List[object]]::new())
            }
        }
        # The transcript of the session, where the usage of each request to the model is: recorded at each start and
        # each turn, a session that began before the hook recorded it still gives it.
        'UserPromptSubmit' { $record.transcript = Get-Field $payload 'transcript_path' }
        # What the model receives of each call of the batch, the content of its tool_result (documentation of Claude
        # Code, Hooks, PostToolBatch), unlike the structured output of PostToolUse (e.g. the whole file a Write wrote).
        'PostToolBatch' {
            $record.results = @(foreach ($call in @(Get-Field $payload 'tool_calls')) {
                    $measure = Measure-Response (Get-Field $call 'tool_response')
                    $result = @{ id = Get-Field $call 'tool_use_id'; bytes = $measure.bytes }
                    if ($measure.images) { $result.images = $measure.images }
                    $result
                })
        }
        # Only SessionStart receives the model (documentation of Claude Code, Hooks): the size of an image in tokens
        # depends on it, and comparing sessions too.
        'SessionStart' {
            $record.source = Get-Field $payload 'source'
            $record.transcript = Get-Field $payload 'transcript_path'
            $model = Get-Field $payload 'model'
            $record.model = if ($model -is [Management.Automation.PSCustomObject]) { Get-Field $model 'id' } else { $model }
        }
    }
    Write-Record $folder $record $startedAt
}
catch {
    Write-Record $folder @{ event = 'error'; message = $_.Exception.Message } $startedAt
}
