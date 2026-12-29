#Requires -Version 7.3
<#
.SYNOPSIS
    The cost in dollars of the requests a session made to the model, estimated from the usage its transcript records.

.DESCRIPTION
    Claude Code writes the transcript of a session as JSON lines, the path of which every hook receives
    (transcript_path), and that of each of its subagents in <transcript without .jsonl>/subagents/. Each message of the
    model carries the usage of the request that produced it (message.usage: input, cache writes for 5 minutes and for an
    hour, cache reads, output, web searches, speed, inference geography), on as many lines as the message has blocks:
    a message counts once, by its identifier, at the time of its last line, when the line gives one. The line also
    gives the effort level of the request.

    Only the usage and the effort level are read, never the content of the conversation. The format of the transcript
    is internal to Claude Code: a line it no longer writes as read here is ignored, and a transcript without any usage
    left readable gives no cost, which the report says, rather than a cost of nothing
    (gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md).

    The prices are those of the API (scripts/consumption-prices.json, from the pricing page of Anthropic): for a
    subscription, what the session consumed is worth as much at those prices. Each has the day it came into force: a
    request is priced at the price of its day.
#>
Set-StrictMode -Version Latest

# The mode and the effort level of a request the transcript gives none for
# (gestion-projet/gouvernance/releve-de-consommation-mesure-et-outillage.md).
$DefaultSpeed = 'standard'
$DefaultEffort = 'medium'

function Get-Value($object, [string] $name) {
    if ($object -is [Management.Automation.PSCustomObject] -and $object.PSObject.Properties[$name]) { $object.$name }
}

# The entries of a transcript that may be messages of the model, parsed; a line that does not parse is skipped.
function Read-ModelEntry([string] $file) {
    foreach ($line in [IO.File]::ReadLines($file)) {
        # Only the lines of the model are parsed: the others, the tool results among them, are the larger part.
        if (-not $line.Contains('"usage"') -or -not $line.Contains('"assistant"')) { continue }
        try { $line | ConvertFrom-Json -Depth 64 } catch { continue }
    }
}

# The usage of a message of the model an entry of the transcript holds, $null for any other entry.
function ConvertTo-UsageMessage($entry, [bool] $ofSubagent) {
    $message = Get-Value $entry 'message'
    $usage = Get-Value $message 'usage'
    $id = Get-Value $message 'id'
    if ((Get-Value $entry 'type') -ne 'assistant' -or -not $usage -or -not $id) { return $null }
    $creation = Get-Value $usage 'cache_creation'
    # Without the detail of the cache writes, they are taken as writes for 5 minutes, the default duration.
    $write5m = if ($creation) { [long] (Get-Value $creation 'ephemeral_5m_input_tokens') } else { [long] (Get-Value $usage 'cache_creation_input_tokens') }
    # The time the line was written, which sets a request apart as one of the consumption report itself; $null when
    # the line gives none, or none that reads as a time.
    # ConvertFrom-Json reads an ISO 8601 text as a time already, as UTC when it ends with 'Z'.
    $stamp = Get-Value $entry 'timestamp'
    $at = [DateTimeOffset]::MinValue
    $time = if ($stamp -is [datetime]) { [DateTimeOffset] $stamp.ToUniversalTime() }
    elseif ([DateTimeOffset]::TryParse([string] $stamp, [Globalization.CultureInfo]::InvariantCulture,
            [Globalization.DateTimeStyles]::AssumeUniversal, [ref] $at)) { $at }
    $speed = [string] (Get-Value $usage 'speed')
    $effort = [string] (Get-Value $entry 'effort')
    [pscustomobject]@{
        Id = $id; Model = [string] (Get-Value $message 'model'); Subagent = $ofSubagent; At = $time
        Input = [long] (Get-Value $usage 'input_tokens'); Write5m = $write5m
        Write1h = [long] (Get-Value $creation 'ephemeral_1h_input_tokens')
        Read = [long] (Get-Value $usage 'cache_read_input_tokens'); Output = [long] (Get-Value $usage 'output_tokens')
        WebSearches = [long] (Get-Value (Get-Value $usage 'server_tool_use') 'web_search_requests')
        Speed = $speed ? $speed : $DefaultSpeed; Effort = $effort ? $effort : $DefaultEffort
        Defaulted = -not $speed -or -not $effort; Geography = [string] (Get-Value $usage 'inference_geo')
    }
}

<#
.SYNOPSIS
    The messages of the model a transcript and those of its subagents record, each once, with their usage.
#>
function Get-TranscriptMessage {
    [CmdletBinding()]
    param([Parameter(Mandatory)] [string] $Transcript)

    $subagents = Join-Path ([IO.Path]::ChangeExtension($Transcript, $null).TrimEnd('.')) 'subagents'
    $files = @($Transcript) + @(if (Test-Path $subagents) { Get-ChildItem $subagents -Filter *.jsonl | ForEach-Object FullName })
    $messages = [ordered]@{}
    foreach ($file in $files) {
        foreach ($entry in Read-ModelEntry $file) {
            $message = ConvertTo-UsageMessage $entry ($file -ne $Transcript)
            # The last line of a message holds its usage once complete.
            if ($message) { $messages[$message.Id] = $message }
        }
    }
    # A message Claude Code makes up itself, without any request to the model, has no usage worth a cost.
    @($messages.Values | Where-Object { $_.Input + $_.Write5m + $_.Write1h + $_.Read + $_.Output + $_.WebSearches -gt 0 })
}

<#
.SYNOPSIS
    The prices of the API, by model, each with those that came into force one after the other, from the oldest.
#>
function Get-ModelPrice {
    [CmdletBinding()]
    param([string] $Path = (Join-Path $PSScriptRoot 'consumption-prices.json'))
    Get-Content $Path -Raw | ConvertFrom-Json -AsHashtable
}

<#
.SYNOPSIS
    The name the prices give the model of a request, $null for a model without a price.

.DESCRIPTION
    A request may name its model with the date of its snapshot or its context window. Any other suffix is that of
    another version, which has its own price: it is never taken for this one.
#>
function Get-PricedModel {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Model, [Parameter(Mandatory)] [hashtable] $Prices)
    $name = $Model -replace '\[[^\]]*\]$' -replace '(-\d{8}|@.+)$'
    if ($Prices.models.ContainsKey($name)) { $name }
}

<#
.SYNOPSIS
    The cost in dollars of a message, $null when no price is known for its model, on its day and in its mode.
#>
function Get-MessageCost {
    [CmdletBinding()]
    [OutputType([decimal])]
    param([Parameter(Mandatory)] $Message, [Parameter(Mandatory)] [hashtable] $Prices)

    $name = Get-PricedModel $Message.Model $Prices
    if (-not $name) { return $null }
    # A request the transcript does not date is one of the session under way: the latest price is the closest to its own.
    $day = if ($Message.At) { $Message.At.UtcDateTime.ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture) } else { '9999-12-31' }
    $rates = $Prices.models[$name] | Where-Object { [string]::CompareOrdinal($_.from, $day) -le 0 } | Select-Object -Last 1
    if (-not $rates) { return $null }
    $prompt = $Message.Input + $Message.Write5m + $Message.Write1h + $Message.Read
    if ($Message.Speed -eq 'fast') {
        # Priced at the standard rate, a fast request would be undervalued without a word.
        if (-not $rates.ContainsKey('fast')) { return $null }
        $rates = $rates.fast
    }
    elseif ($rates.ContainsKey('longContext') -and $prompt -gt $rates.longContext.threshold) { $rates = $rates.longContext }
    $tokens = ($Message.Input * [decimal] $rates.input + $Message.Write5m * [decimal] $rates.cacheWrite5m +
        $Message.Write1h * [decimal] $rates.cacheWrite1h + $Message.Read * [decimal] $rates.cacheRead +
        $Message.Output * [decimal] $rates.output) / 1000000
    if ($Message.Geography -eq 'us') { $tokens *= [decimal] $Prices.usInferenceMultiplier }
    $tokens + $Message.WebSearches * [decimal] $Prices.webSearchPerThousand / 1000
}

Export-ModuleMember -Function Get-TranscriptMessage, Get-ModelPrice, Get-PricedModel, Get-MessageCost
