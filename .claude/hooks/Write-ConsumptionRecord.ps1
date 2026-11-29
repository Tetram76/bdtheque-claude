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
    (gestion-projet/gouvernance/releve-de-consommation.md).

    Only what the documentation of Claude Code describes is read: the input of the hooks (tool_name, tool_input,
    tool_response, duration_ms, scratchpad_dir…), never the transcript, whose format is internal to Claude Code and
    changes between versions (documentation of Claude Code, Sessions).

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

# The bytes of every text a response holds, whatever its schema, which depends on the tool.
function Measure-Text($value) {
    if ($null -eq $value) { return 0 }
    if ($value -is [string]) { return [Text.Encoding]::UTF8.GetByteCount($value) }
    $total = 0
    if ($value -is [Management.Automation.PSCustomObject]) {
        foreach ($property in $value.PSObject.Properties) { $total += Measure-Text $property.Value }
    }
    elseif ($value -is [Collections.IEnumerable]) {
        foreach ($item in $value) { $total += Measure-Text $item }
    }
    $total
}

# What the call read, ran or searched, the first of these fields the tool has.
function Get-Target($toolInput) {
    foreach ($name in 'file_path', 'notebook_path', 'command', 'pattern', 'url', 'query', 'skill', 'description', 'path') {
        $value = Get-Field $toolInput $name
        if ($value) { return ([string] $value -replace '\s+', ' ').Trim() }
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
            $record.bytes = (Measure-Text $response) + (Measure-Text (Get-Field $payload 'error'))
            $record.durationMs = Get-Field $payload 'duration_ms'
            # The lines a Read asked for: reading the rest of a file whose output was cut is no rereading.
            $record.offset = Get-Field (Get-Field $payload 'tool_input') 'offset'
            $record.limit = Get-Field (Get-Field $payload 'tool_input') 'limit'
            # The tokens of the final request of a subagent, "not a total across the whole run", and the tool calls of
            # its whole run (documentation of Claude Code, Hooks, Agent): no field of the hook gives its total tokens.
            $record.subagentTokens = Get-Field $response 'totalTokens'
            $record.subagentToolUses = Get-Field $response 'totalToolUseCount'
        }
        # What the model receives of each call of the batch, the content of its tool_result (documentation of Claude
        # Code, Hooks, PostToolBatch), unlike the structured output of PostToolUse (e.g. the whole file a Write wrote).
        'PostToolBatch' {
            $record.results = @(foreach ($call in @(Get-Field $payload 'tool_calls')) {
                    @{ id = Get-Field $call 'tool_use_id'; bytes = Measure-Text (Get-Field $call 'tool_response') }
                })
        }
        'SessionStart' { $record.source = Get-Field $payload 'source' }
    }
    Write-Record $folder $record
}
catch {
    Write-Record $folder @{ event = 'error'; message = $_.Exception.Message }
}
