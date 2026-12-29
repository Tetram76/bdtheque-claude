#Requires -Version 7.3
<#
.SYNOPSIS
    Before a command that starts a moment of the work, reminds the agent of the .speckit concepts to read.

.DESCRIPTION
    PreToolUse hook of the repository (.claude/settings.json). Some rules only apply at a given moment of the work
    (creating a pull request, pushing, merging…): they are not read at the start of every conversation, and the table
    of moments of AGENTS.md says which concepts each moment requires. This hook reads that table, the only source of
    the mapping, and, when the command about to run is one of a moment, adds to the agent's context those of its concepts
    the agent has not read in full in their version on the disk (DocumentationReads.psm1), each with the condition the
    table gives it in parentheses, if any. It says nothing when none is left, and never blocks the command.
#>
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# Claude Code exchanges UTF-8; the Windows console encoding would mangle the accents of the table.
[Console]::InputEncoding = [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

Import-Module (Join-Path $PSScriptRoot 'HookRecords.psm1')
Import-Module (Join-Path $PSScriptRoot 'DocumentationReads.psm1')

$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
# A tool of a GitHub MCP server is named mcp__<server>__<tool>: its last part stands for the command.
$command = if ($payload.tool_name -like 'mcp__*') { ($payload.tool_name -split '__')[-1] } else { $payload.tool_input.command }
if (-not $command) { exit 0 }

# The working copy the command runs in, possibly a worktree, whose concepts may have changed.
$root = (Get-Field $payload 'cwd') ? (Get-WorkingCopy $payload.cwd) : $null
if (-not $root -or -not (Test-Path (Join-Path $root 'AGENTS.md'))) { $root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..')) }
$agents = Join-Path $root 'AGENTS.md'
$moments = foreach ($line in [IO.File]::ReadLines($agents)) {
    $cells = $line -split '\|'
    if ($cells.Count -lt 5) { continue }
    $commands = @([regex]::Matches($cells[2], '`([^`]+)`') | ForEach-Object { $_.Groups[1].Value })
    if (-not $commands) { continue }
    [pscustomobject]@{
        Moment = $cells[1].Trim()
        Commands = $commands
        Concepts = @([regex]::Matches($cells[3], '\]\((?<path>[^)]+)\)(?<condition> \([^)]+\))?') |
            ForEach-Object { [pscustomobject]@{ Path = $_.Groups['path'].Value; Condition = $_.Groups['condition'].Value } })
    }
}

# A command line may chain several commands; each is compared with the commands of the moments.
$parts = Get-CommandPart $command
$started = @($moments | Where-Object { $m = $_; $parts | Where-Object { $p = $_; $m.Commands | Where-Object { $p.StartsWith($_) } } })
if (-not $started) { exit 0 }

$lines = foreach ($m in $started) {
    $unread = @{}
    foreach ($document in Get-UnreadDocument $payload $root $m.Concepts.Path) { $unread[$document.Path] = $document.Label }
    $left = @($m.Concepts | Where-Object { $unread.ContainsKey($_.Path) } | ForEach-Object { $unread[$_.Path] + $_.Condition })
    if ($left) { "- $($m.Moment) : $($left -join ', ')" }
}
if (-not $lines) { exit 0 }
$context = "À lire avant cette commande :`n" + ($lines -join "`n")
Write-HookOutput $payload 'Show-SpeckitMoment.ps1' @{ additionalContext = $context } $context
