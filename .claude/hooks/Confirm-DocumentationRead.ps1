#Requires -Version 7.3
<#
.SYNOPSIS
    Refuses the change of a file until the agent that makes it has read the documents that govern it.

.DESCRIPTION
    Hook of the repository (.claude/settings.json, choix-implementation/outillage/lecture-imposee.md):
    - PostToolUse of Read: records what was read of a document of the .speckit or of docs/tech; for any other file,
      announces, once each, the documents to read before changing it. Reading is never refused;
    - PreToolUse of the editing tools: refuses the change while a document that governs the file is not read in full, in
      its version on the disk, by this agent;
    - PostToolUse of the editing tools: records the change as controlled, and a document changed as known to its author;
    - PreToolUse of a git commit and of the GitHub MCP tools that write files: the same control, on the files the lock
      did not see change, which a command changed;
    - PostCompact: forgets the readings, whose text left the context.

    It writes nothing when nothing is missing, and paths only otherwise: what it adds to the context is a cost of its own.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Import-Module (Join-Path $PSScriptRoot 'HookRecords.psm1')
Import-Module (Join-Path $PSScriptRoot 'DocumentationReads.psm1')
Import-Module (Join-Path $PSScriptRoot '../../scripts/DocumentationMap.psm1')

$hook = 'Confirm-DocumentationRead.ps1'
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
$hookEvent = Get-Field $payload 'hook_event_name'
$tool = [string] (Get-Field $payload 'tool_name')
$toolInput = Get-Field $payload 'tool_input'

function Write-Refusal([string] $reason) {
    $attempt = @('content', 'new_string', 'new_source' | ForEach-Object { Get-Field $toolInput $_ }) +
        @(Get-Field $toolInput 'edits' | ForEach-Object { Get-Field $_ 'new_string' })
    Write-HookOutput $payload $hook @{ permissionDecision = 'deny'; permissionDecisionReason = $reason } $reason $attempt
}

function Get-Unread([string] $root, [string[]] $files) {
    Get-UnreadDocument $payload $root @(Get-GoverningDocument $root $files | ForEach-Object Path)
}

# The working copy a git commit of the command line writes to, and whether the command stages files itself: they are not
# in the index yet when the hook runs. $null without any commit.
function Get-Commit([string] $command) {
    $directory = [string] (Get-Field $payload 'cwd'); $stages = $false
    foreach ($part in Get-CommandPart $command) {
        if ($part -match '^(cd|Set-Location)\s+["'']?(?<path>[^"'']+?)["'']?$') { $directory = [IO.Path]::Combine($directory, $Matches['path']); continue }
        if ($part -notmatch '^git(?<options>(\s+(-C\s+("[^"]+"|''[^'']+''|\S+)|-c\s+\S+|--\S+))*)\s+(?<verb>[a-z-]+)(?<arguments>.*)$') { continue }
        $verb = $Matches['verb']; $arguments = $Matches['arguments']
        $target = if ($Matches['options'] -cmatch '\s-C\s+["'']?(?<path>[^"'']+?)["'']?(\s+-|$)') { [IO.Path]::Combine($directory, $Matches['path']) } else { $directory }
        if ($verb -in 'add', 'rm', 'mv', 'stage') { $stages = $true }
        if ($verb -eq 'commit') {
            # -a, alone or among short options, -i, -o and their long forms, or paths after '--'.
            $stages = $stages -or $arguments -cmatch '\s(-[a-zA-Z]*[aio][a-zA-Z]*|--(all|include|only))(\s|$)|\s--\s'
            return [pscustomobject]@{ Directory = $target; Stages = $stages }
        }
    }
}

# The files a commit about to be made changes. One that stages files itself may take any change of the working copy.
function Get-CommittedFile([string] $root, [bool] $stages) {
    $git = { git -c core.quotePath=false -C $root @args; if ($LASTEXITCODE) { throw "git $args" } }
    [string[]] $scope = if (-not $stages) { '--cached' }
    $files = @(& $git diff --name-only --no-renames @scope HEAD)
    # What a merge brings was controlled on its own branch: only what its resolution changed is this agent's.
    git -C $root rev-parse --quiet --verify MERGE_HEAD *> $null
    if (-not $LASTEXITCODE) {
        $fromMerged = @(& $git diff --name-only --no-renames @scope MERGE_HEAD)
        $files = @($files | Where-Object { $_ -in $fromMerged })
    }
    if ($stages) { $files += @(& $git ls-files --others --exclude-standard) }
    $files
}

function Confirm-Reading([string] $root, [string[]] $files, [string] $act) {
    $unread = if ($root -and $files) { Get-Unread $root $files }
    if ($unread) { Write-Refusal "À lire avant $act : $(@($unread.Label) -join ', ')" }
}

function Confirm-GitHubWrite {
    if ($tool -notmatch '__(create_or_update_file|push_files|delete_file)$') { return }
    $files = @(Get-Field $toolInput 'path') + @(Get-Field $toolInput 'files' | ForEach-Object { Get-Field $_ 'path' }) | Where-Object { $_ }
    Confirm-Reading (Get-WorkingCopy (Get-Field $payload 'cwd')) $files 'ce commit'
}

function Confirm-Commit {
    $commit = Get-Commit (Get-Field $toolInput 'command')
    $root = if ($commit) { Get-WorkingCopy $commit.Directory }
    if (-not $root -or -not (Test-Path (Join-Path $root '.speckit'))) { return }
    $files = @(Get-CommittedFile $root $commit.Stages | Where-Object { -not (Test-Controlled $payload $root $_) })
    Confirm-Reading $root $files 'ce commit'
}

function Invoke-PreToolUse {
    $path = (Get-Field $toolInput 'file_path') ?? (Get-Field $toolInput 'notebook_path')
    if ($path) {
        $root = Get-WorkingCopy $path
        if ($root) { Confirm-Reading $root (Get-RelativePath $root $path) 'cette modification' }
    }
    elseif ($tool -like 'mcp__*') { Confirm-GitHubWrite }
    else { Confirm-Commit }
}

function Invoke-PostToolUse {
    $path = (Get-Field $toolInput 'file_path') ?? (Get-Field $toolInput 'notebook_path')
    $root = Get-WorkingCopy $path
    if (-not $root) { return }
    $relative = Get-RelativePath $root $path
    $isDocument = Test-Document $relative
    if ($tool -ne 'Read') {
        Set-Controlled $payload $root $relative
        if ($isDocument) { Add-DocumentChange $payload $root $relative }
    }
    elseif ($isDocument) { Add-DocumentReading $payload $root $relative }
    else {
        $announced = @(Get-Unread $root $relative | Where-Object { Set-Announced $payload $_.Path })
        if ($announced) {
            $text = "À lire avant de modifier $relative : $($announced.Label -join ', ')"
            Write-HookOutput $payload $hook @{ additionalContext = $text } $text
        }
    }
}

try {
    switch ($hookEvent) {
        'PreToolUse' { Invoke-PreToolUse }
        'PostToolUse' { Invoke-PostToolUse }
        'PostCompact' { Clear-AgentReading $payload }
    }
}
catch {
    # A lock that fails open is silently absent. The shell stays available to repair it.
    if ($hookEvent -eq 'PreToolUse') { Write-Refusal "Contrôle de la lecture de la documentation en échec : $($_.Exception.Message)" }
    else { Write-Record (Get-SessionFolder $payload 'consumption') @{ event = 'error'; message = "$hook : $($_.Exception.Message)" } (Get-RecordTime) }
}
