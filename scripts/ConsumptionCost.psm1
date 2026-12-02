#Requires -Version 7.3
<#
.SYNOPSIS
    The cost in dollars of the requests a session made to the model, estimated from the usage its transcript records.

.DESCRIPTION
    Claude Code writes the transcript of a session as JSON lines, the path of which every hook receives
    (transcript_path), and that of each of its subagents in <transcript without .jsonl>/subagents/. Each message of the
    model carries the usage of the request that produced it (message.usage: input, cache writes for 5 minutes and for an
    hour, cache reads, output, web searches, speed, inference geography), on as many lines as the message has blocks:
    a message counts once, by its identifier.

    Only the usage is read, never the content of the conversation. The format of the transcript is internal to Claude
    Code: a line it no longer writes as read here is ignored, and a transcript without any usage left readable gives no
    cost, which the report says, rather than a cost of nothing (gestion-projet/gouvernance/releve-de-consommation.md).

    The prices are those of the API (scripts/consumption-prices.json, from the pricing page of Anthropic): for a
    subscription, what the session consumed is worth as much at those prices.
#>
Set-StrictMode -Version Latest

function Get-Value($object, [string] $name) {
    if ($object -is [Management.Automation.PSCustomObject] -and $object.PSObject.Properties[$name]) { $object.$name }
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
        $ofSubagent = $file -ne $Transcript
        foreach ($line in [IO.File]::ReadLines($file)) {
            # Only the lines of the model are parsed: the others, the tool results among them, are the larger part.
            if (-not $line.Contains('"usage"') -or -not $line.Contains('"assistant"')) { continue }
            try { $entry = $line | ConvertFrom-Json -Depth 64 } catch { continue }
            $message = Get-Value $entry 'message'
            $usage = Get-Value $message 'usage'
            $id = Get-Value $message 'id'
            if ((Get-Value $entry 'type') -ne 'assistant' -or -not $usage -or -not $id) { continue }
            $creation = Get-Value $usage 'cache_creation'
            $written = [long] (Get-Value $usage 'cache_creation_input_tokens')
            # Without the detail of the cache writes, they are taken as writes for 5 minutes, the default duration.
            $write1h = if ($creation) { [long] (Get-Value $creation 'ephemeral_1h_input_tokens') } else { 0 }
            $write5m = if ($creation) { [long] (Get-Value $creation 'ephemeral_5m_input_tokens') } else { $written }
            # The last line of a message holds its usage once complete.
            $messages[$id] = [pscustomobject]@{
                Id = $id; Model = [string] (Get-Value $message 'model'); Subagent = $ofSubagent
                Input = [long] (Get-Value $usage 'input_tokens'); Write5m = $write5m; Write1h = $write1h
                Read = [long] (Get-Value $usage 'cache_read_input_tokens'); Output = [long] (Get-Value $usage 'output_tokens')
                WebSearches = [long] (Get-Value (Get-Value $usage 'server_tool_use') 'web_search_requests')
                Speed = [string] (Get-Value $usage 'speed'); Geography = [string] (Get-Value $usage 'inference_geo')
            }
        }
    }
    # A message Claude Code makes up itself, without any request to the model, has no usage worth a cost.
    @($messages.Values | Where-Object { $_.Input + $_.Write5m + $_.Write1h + $_.Read + $_.Output + $_.WebSearches -gt 0 })
}

<#
.SYNOPSIS
    The prices of the API, by model.
#>
function Get-ModelPrice {
    [CmdletBinding()]
    param([string] $Path = (Join-Path $PSScriptRoot 'consumption-prices.json'))
    Get-Content $Path -Raw | ConvertFrom-Json -AsHashtable
}

<#
.SYNOPSIS
    The cost in dollars of a message, $null for a model without a price.
#>
function Get-MessageCost {
    [CmdletBinding()]
    [OutputType([decimal])]
    param([Parameter(Mandatory)] $Message, [Parameter(Mandatory)] [hashtable] $Prices)

    # The model of the message, or a version of it with a suffix (a date, a context window): the longest name that
    # begins it.
    $key = $Prices.models.Keys | Where-Object { $Message.Model -eq $_ -or $Message.Model -match "^$([regex]::Escape($_))[-\[@]" } |
        Sort-Object Length -Descending | Select-Object -First 1
    if (-not $key) { return $null }
    $rates = $Prices.models[$key]
    $prompt = $Message.Input + $Message.Write5m + $Message.Write1h + $Message.Read
    if ($Message.Speed -eq 'fast' -and $rates.ContainsKey('fast')) { $rates = $rates.fast }
    elseif ($rates.ContainsKey('longContext') -and $prompt -gt $rates.longContext.threshold) { $rates = $rates.longContext }
    $tokens = ($Message.Input * [decimal] $rates.input + $Message.Write5m * [decimal] $rates.cacheWrite5m +
        $Message.Write1h * [decimal] $rates.cacheWrite1h + $Message.Read * [decimal] $rates.cacheRead +
        $Message.Output * [decimal] $rates.output) / 1000000
    if ($Message.Geography -eq 'us') { $tokens *= [decimal] $Prices.usInferenceMultiplier }
    $tokens + $Message.WebSearches * [decimal] $Prices.webSearchPerThousand / 1000
}

Export-ModuleMember -Function Get-TranscriptMessage, Get-ModelPrice, Get-MessageCost
