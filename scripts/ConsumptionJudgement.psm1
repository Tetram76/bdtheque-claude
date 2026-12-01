#Requires -Version 7.3
<#
.SYNOPSIS
    The form of the judgement of a consumption report, read the same way by its submission and by its treatment.

.DESCRIPTION
    scripts/Submit-SessionConsumption.ps1 accepts a judgement only if each error carries its fields, and
    scripts/Get-ConsumptionReports.ps1 gathers the reports by those fields
    (gestion-projet/gouvernance/releve-de-consommation.md): both read them here, so that a field the submission accepts
    is one the treatment counts.
#>
Set-StrictMode -Version Latest

# The items of a section of a judgement or of a report, titled '## <title>': each line that starts with '- ', with the
# indented lines that follow it; none for a section that says « Rien. ».
function Get-JudgementItems([string] $Text, [string] $Title) {
    $pattern = '(?ms)^' + [regex]::Escape($Title) + '\s*$(?<body>.*?)(?=^## |\z)'
    $body = [regex]::Match($Text.ReplaceLineEndings("`n"), $pattern).Groups['body'].Value
    if ($body.Trim() -match '^(- )?Rien\.$') { return }
    [regex]::Matches($body, '(?ms)^- .*?(?=^- |\z)') | ForEach-Object { $_.Value.Trim() }
}

# The value of a field of an item, '<field> : <value>' on a line of its own, as a nested item or not; $null without it,
# or empty. Only horizontal blanks surround it: an empty field never takes the next line for its value.
function Get-ItemField([string] $Item, [string] $Field) {
    $match = [regex]::Match($Item, "(?m)^[ \t]*(-[ \t]+)?$([regex]::Escape($Field))[ \t]*:[ \t]*(?<value>[^\r\n]*?)[ \t]*\r?$")
    if ($match.Success -and $match.Groups['value'].Value) { $match.Groups['value'].Value }
}

Export-ModuleMember -Function Get-JudgementItems, Get-ItemField
