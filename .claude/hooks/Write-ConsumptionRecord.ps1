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

    A file per record: tool calls made together run their hooks at the same time, which would contend for a single file.
    A record that cannot be made is replaced by a record of its failure, so that the report counts it.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [Text.UTF8Encoding]::new($false)

# The value of a property, $null when absent: the input of each hook has its own fields.
function Get-Field($object, [string] $name) {
    if ($object -is [Management.Automation.PSCustomObject] -and $object.PSObject.Properties[$name]) { $object.$name }
}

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

function Write-Record([string] $folder, [hashtable] $record) {
    New-Item -ItemType Directory -Force $folder | Out-Null
    $record.at = $startedAt
    $path = Join-Path $folder ('{0}-{1:N}.json' -f $record.at, [Guid]::NewGuid())
    # Written whole under another name, then renamed, atomically within a folder: a summary made meanwhile, which reads
    # the *.json files only, never reads a record half written.
    $partial = "$path.partial"
    [IO.File]::WriteAllText($partial, ($record | ConvertTo-Json -Compress -Depth 5))
    [IO.File]::Move($partial, $path)
}

# Taken before the payload is read and processed, the time of the event rather than that of the end of its hook.
# Compact, so that it sorts as text and that ConvertFrom-Json, which turns an ISO 8601 date into a local one, keeps it.
$startedAt = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffff')
$text = [Console]::In.ReadToEnd()
$folder = Join-Path ([IO.Path]::GetTempPath()) 'claude-consumption/unknown-session'
try {
    $payload = $text | ConvertFrom-Json
    $scratchpad = Get-Field $payload 'scratchpad_dir'
    $session = Get-Field $payload 'session_id'
    $folder = if ($scratchpad) { Join-Path $scratchpad 'consumption' }
    elseif ($session) { Join-Path ([IO.Path]::GetTempPath()) "claude-consumption/$session" }
    else { $folder }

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
    Write-Record $folder $record
}
catch {
    Write-Record $folder @{ event = 'error'; message = $_.Exception.Message }
}
