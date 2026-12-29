#Requires -Version 7.3
<#
.SYNOPSIS
    The mapping from a file of the repository to the documents that govern it, in the one place every script and hook
    reads it from.

.DESCRIPTION
    A concept of the .speckit gives the files it governs in the applies_to of its header
    (gestion-projet/gouvernance/maintenance-du-speckit.md), a page of docs/tech those it describes in the code of its own
    (docs/tech/documentation/consulter-et-maintenir.md). Used by scripts/Get-SpeckitConcepts.ps1,
    scripts/Get-TechnicalDocumentationImpact.ps1, which adds the links of the pages, and the hooks of .claude/hooks.
#>
Set-StrictMode -Version Latest

# '**' crosses folders, none included when a '/' follows it; '*' does not.
function ConvertTo-GlobRegex([string] $Pattern) {
    $escaped = [regex]::Escape($Pattern).Replace('\*\*/', "`u{2}").Replace('\*\*', "`u{1}").Replace('\*', '[^/]*')
    $escaped = $escaped.Replace("`u{2}", '(.*/)?').Replace("`u{1}", '.*')
    [regex] "^$escaped$"
}

# The patterns a document lists under a key of its header.
function Get-HeaderPattern([string] $Path, [string] $Key) {
    $inHeader = $false; $inList = $false
    foreach ($line in [IO.File]::ReadLines($Path)) {
        if ($line -eq '---') { if ($inHeader) { return } else { $inHeader = $true; continue } }
        if (-not $inHeader) { return }
        if ($line.StartsWith("${Key}:")) { $inList = $true; continue }
        if ($inList -and $line -match "^\s+-\s+'?(?<glob>[^']+)'?\s*$") { $Matches['glob']; continue }
        $inList = $false
    }
}

# The files at least one of the patterns covers.
function Select-CoveredFile([string[]] $File, [regex[]] $Pattern) {
    foreach ($candidate in $File) {
        foreach ($regex in $Pattern) { if ($regex.IsMatch($candidate)) { $candidate; break } }
    }
}

# The documents that govern at least one of the files, given relative to the root of the repository ('/' separated), each
# with those it governs: the concepts of the .speckit, then the pages of docs/tech, by path.
function Get-GoverningDocument([string] $Root, [string[]] $File) {
    foreach ($source in @{ Folder = '.speckit'; Key = 'applies_to' }, @{ Folder = 'docs/tech'; Key = 'code' }) {
        $folder = Join-Path $Root $source.Folder
        if (-not [IO.Directory]::Exists($folder)) { continue }
        foreach ($document in [IO.Directory]::EnumerateFiles($folder, '*.md', 'AllDirectories') | Sort-Object) {
            $patterns = @(Get-HeaderPattern $document $source.Key | ForEach-Object { ConvertTo-GlobRegex $_ })
            $governed = @(Select-CoveredFile $File $patterns)
            if ($governed) {
                [pscustomobject]@{ Path = [IO.Path]::GetRelativePath($Root, $document).Replace('\', '/'); Files = $governed }
            }
        }
    }
}

Export-ModuleMember -Function ConvertTo-GlobRegex, Get-HeaderPattern, Get-GoverningDocument
