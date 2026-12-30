#Requires -Version 7.3
<#
.SYNOPSIS
    What the hooks of the repository share: the input Claude Code gives them, the folder of the session and the records
    the consumption report sums up (scripts/Get-SessionConsumption.ps1).
#>
Set-StrictMode -Version Latest

# The value of a property, $null when absent: the input of each hook has its own fields.
function Get-Field($Object, [string] $Name) {
    if ($Object -is [Management.Automation.PSCustomObject] -and $Object.PSObject.Properties[$Name]) { $Object.$Name }
}

# A folder of the session: in its scratchpad, or, for a session without one, in the temporary folder.
function Get-SessionFolder($Payload, [string] $Name) {
    $scratchpad = Get-Field $Payload 'scratchpad_dir'
    if ($scratchpad) { return Join-Path $scratchpad $Name }
    Join-Path ([IO.Path]::GetTempPath()) "claude-$Name" ((Get-Field $Payload 'session_id') ?? 'unknown-session')
}

# Compact, so that it sorts as text and that ConvertFrom-Json, which turns an ISO 8601 date into a local one, keeps it.
function Get-RecordTime { [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffffff') }

# A file per record: tool calls made together run their hooks at the same time, which would contend for a single file.
function Write-Record([string] $Folder, [hashtable] $Record, [string] $At) {
    [IO.Directory]::CreateDirectory($Folder) | Out-Null
    $Record.at = $At
    $path = Join-Path $Folder ('{0}-{1:N}.json' -f $At, [Guid]::NewGuid())
    # Written whole under another name, then renamed, atomically within a folder: a reader meanwhile, which reads the
    # *.json files only, never reads a record half written.
    $partial = "$path.partial"
    [IO.File]::WriteAllText($partial, ($Record | ConvertTo-Json -Compress -Depth 5))
    [IO.File]::Move($partial, $path)
}

# Creates a mark, and says whether it did: of the hooks that run at the same time, a single one does, the creation being
# atomic.
function New-Mark([string] $Path) {
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path)) | Out-Null
    try { [IO.File]::Open($Path, [IO.FileMode]::CreateNew).Dispose(); $true }
    catch [IO.IOException] { if ([IO.File]::Exists($Path)) { $false } else { throw } }
}

# The commands a command line chains. The text it gives one of them, a here-document or a PowerShell here-string, holds
# none, whatever it names.
function Get-CommandPart([string] $CommandLine) {
    $text = [regex]::Replace($CommandLine, '(?ms)(?<open><<-?\s*(["'']?)(?<end>\w+)\1[^\n]*\n).*?^\t*\k<end>\r?$', '${open}')
    $text = [regex]::Replace($text, '(?ms)@(?<quote>["''])\r?\n.*?^\k<quote>@', '')
    $text -split '&&|\|\||;|\r?\n' | ForEach-Object { $_.Trim() }
}

# The folder a git commit of the command line runs in, from the one the command starts in; $null without any commit.
function Get-CommitDirectory([string] $Directory, [string] $CommandLine) {
    foreach ($part in Get-CommandPart $CommandLine) {
        if ($part -match '^(cd|Set-Location)\s+["'']?(?<path>[^"'']+?)["'']?$') { $Directory = [IO.Path]::Combine($Directory, $Matches['path']); continue }
        if ($part -notmatch '^git(?<options>(\s+(-C\s+("[^"]+"|''[^'']+''|\S+)|-c\s+\S+|--\S+))*)\s+commit(\s|$)') { continue }
        if ($Matches['options'] -cmatch '\s-C\s+["'']?(?<path>[^"'']+?)["'']?(\s+-|$)') { return [IO.Path]::Combine($Directory, $Matches['path']) }
        return $Directory
    }
}

# Gives Claude Code the output of a hook, once per call: Claude Code runs a hook as many times as the call meets of its
# conditions (.claude/settings.json), a long command often meeting all of them. Records what it adds to the context: its
# text, and, for a refusal, the text of the attempt, which the agent will have to write again.
function Write-HookOutput($Payload, [string] $Hook, [hashtable] $Output, [string] $Text, [string[]] $Refused = @()) {
    $call = Get-Field $Payload 'tool_use_id'
    if ($call -and -not (New-Mark (Join-Path (Get-SessionFolder $Payload 'hook-outputs') "$call-$(Get-Field $Payload 'hook_event_name')-$Hook"))) { return }
    $count = { param($value) [Text.Encoding]::UTF8.GetByteCount([string] $value) }
    Write-Record (Get-SessionFolder $Payload 'consumption') @{
        event = 'HookOutput'; target = $Hook; bytes = & $count $Text
        refused = [long] ($Refused | ForEach-Object { & $count $_ } | Measure-Object -Sum).Sum
        agentId = Get-Field $Payload 'agent_id'; toolUseId = $call
    } (Get-RecordTime)
    @{ hookSpecificOutput = @{ hookEventName = Get-Field $Payload 'hook_event_name' } + $Output } | ConvertTo-Json -Depth 3 -Compress
}

Export-ModuleMember -Function Get-Field, Get-SessionFolder, Get-RecordTime, Write-Record, New-Mark, Get-CommandPart, Get-CommitDirectory, Write-HookOutput
