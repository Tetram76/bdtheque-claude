#Requires -Version 7.3
<#
.SYNOPSIS
    The state of the readings of an agent: which documents of the .speckit and of docs/tech it holds in its context, in
    full, in their version on the disk.

.DESCRIPTION
    Kept in the documentation-reads folder of the scratchpad of the session:
    - agents/<agent>: the lines each agent read of each version of a document, and the documents already announced to it.
      A subagent does not have the context of the session, nor the session that of a subagent. A compaction of its
      context removes the folder;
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

function Add-Reading($Payload, [string] $Document, [string] $Hash, [int] $First, [int] $Last) {
    Write-Record (Join-Path (Get-AgentFolder $Payload) 'readings') @{ document = $Document; hash = $Hash; first = $First; last = $Last } (Get-RecordTime)
}

function Get-Reading($Payload) {
    $folder = Join-Path (Get-AgentFolder $Payload) 'readings'
    if ([IO.Directory]::Exists($folder)) {
        foreach ($file in [IO.Directory]::EnumerateFiles($folder, '*.json')) { [IO.File]::ReadAllText($file) | ConvertFrom-Json }
    }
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
    $known = if ($null -ne $written) { (ConvertTo-ReadText $written) -ceq $text }
    else {
        $original = Get-Field (Get-Field $Payload 'tool_response') 'originalFile'
        if ($null -ne $original) {
            $original = ConvertTo-ReadText $original
            -not @(Get-MissingRange @(Get-Reading $Payload) $Document (Get-TextHash $original) $original.Split("`n").Count)
        }
    }
    if ($known) { Add-Reading $Payload $Document (Get-TextHash $text) 1 $text.Split("`n").Count }
}

# Whether a document is announced to the agent for the first time.
function Set-Announced($Payload, [string] $Document) {
    New-Mark (Join-Path (Get-AgentFolder $Payload) 'announced' (Get-TextHash $Document))
}

function Clear-AgentReading($Payload) {
    $folder = Get-AgentFolder $Payload
    if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder, $true) }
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
    Add-DocumentChange, Set-Announced, Clear-AgentReading, Set-Controlled, Test-Controlled
