#Requires -Version 7.4
<#
.SYNOPSIS
    The validation environment of this machine, as Start-Validation.ps1 and Stop-Validation.ps1 share it.

.DESCRIPTION
    Validation environment of choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md. Every
    clone and worktree of the repository starts the same environment: one Compose project, fixed ports, fixed image
    names, one folder of extracted sources. Two starts, or a start and a stop, that ran at the same time would mix
    their steps: one would extract its sources, or remove the containers, while the other builds. Each of them
    therefore holds the lock of the environment from its first step to its last, and the containers carry the version
    they run, so that a start never takes over an environment that runs another version.

    Neither of them is ever silent (#690): each says at once what it starts doing, then each of its steps, and, when it
    does not start or stop anything, why and what to do.
#>

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# The Compose project of the environment, whose containers, networks and volumes carry its name.
$ProjectName = 'bdtheque-validation'

# The label that names, on each container, the version it runs (New-ValidationVersionOverride).
$VersionLabel = 'bdtheque.validation.version'

# The lock and the description of its holder, beside the extracted sources: in the temporary folder of the user,
# which every clone and worktree of the repository shares.
$lockPath = Join-Path ([IO.Path]::GetTempPath()) "$ProjectName.lock"
$holderPath = Join-Path ([IO.Path]::GetTempPath()) "$ProjectName.holder"

# The commit the environment started last, with its version and the commit it was compared to: kept when it stops, for the
# guide of the validation of a theme to tell, at the next start of the same version, the steps to review after a correction.
$commitPath = Join-Path ([IO.Path]::GetTempPath()) "$ProjectName.commit"

# The error of a refusal, whose message already says why and what to do, unlike the failure of a step.
$RefusalId = 'ValidationEnvironmentRefused'

# The longest legitimate answer of the Docker service, plus half: 10 seconds to leave the Resource Saver mode of Docker
# Desktop (docs.docker.com/desktop/use-desktop/resource-saver).
$dockerTimeout = [TimeSpan]::FromSeconds(15)

function New-ValidationRefusal {
    <# The error that refuses an operation, its message saying why and what to do. #>
    param([Parameter(Mandatory)] [string] $Message)

    [Management.Automation.ErrorRecord]::new([InvalidOperationException]::new($Message), $RefusalId, 'ResourceUnavailable', $null)
}

function Show-ValidationStep {
    <# Says the step that an operation starts, so that nothing it does goes unsaid. #>
    param([Parameter(Mandatory)] [string] $Step)

    Write-Host "- $Step"
}

function Assert-ValidationDocker {
    <#
    .SYNOPSIS
        Refuses the operation, saying why and what to do, when the Docker service does not answer within its bound.
    .DESCRIPTION
        Asked by a process of its own rather than a call of the script, so that a Docker service that hangs is given up
        on, and killed, at its bound.
    #>
    $start = [Diagnostics.ProcessStartInfo]::new('docker')
    'version', '--format', '{{.Server.Version}}' | ForEach-Object { $start.ArgumentList.Add($_) }
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    try {
        $process = [Diagnostics.Process]::Start($start)
    }
    catch [ComponentModel.Win32Exception] {
        throw (New-ValidationRefusal "Docker is not found on this machine (no 'docker' command on the path).`nInstall and start Docker Desktop or Rancher Desktop, then run this command again.")
    }
    try {
        # Both read while the process runs, so that neither of its outputs fills up and blocks it.
        $output = $process.StandardOutput.ReadToEndAsync()
        $errors = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($dockerTimeout)) {
            $process.Kill($true)
            throw (New-ValidationRefusal "the Docker service did not answer within $($dockerTimeout.TotalSeconds) seconds.`nCheck that Docker Desktop or Rancher Desktop is running, then run this command again.")
        }
        if ($process.ExitCode -ne 0) {
            $reason = "$($errors.Result)$($output.Result)".Trim()
            throw (New-ValidationRefusal "the Docker service does not answer: $reason`nStart Docker Desktop or Rancher Desktop, then run this command again.")
        }
    }
    finally {
        $process.Dispose()
    }
}

function Write-ValidationFailure {
    <#
    .SYNOPSIS
        Says why an operation ended without doing what it was asked, and what to do: a refusal as it is, any other error
        with the step that failed.
    .DESCRIPTION
        Written on the error output as plain lines, rather than thrown: PowerShell would frame the message with its
        category and the line of the script, which says nothing to the user.
    #>
    param(
        # What the operation did not do, as the user reads it: 'started' or 'stopped'.
        [Parameter(Mandatory)] [string] $Outcome,
        [Parameter(Mandatory)] [string] $Step,
        [Parameter(Mandatory)] [Management.Automation.ErrorRecord] $ErrorRecord
    )

    $lines = if ($ErrorRecord.FullyQualifiedErrorId -eq $RefusalId) {
        "The validation environment was not ${Outcome}: $($ErrorRecord.Exception.Message)"
    }
    else {
        "The validation environment was not ${Outcome}: the step `"$Step`" failed."
        $ErrorRecord.Exception.Message
        'Once the cause above is fixed, run this command again.'
    }
    $lines | ForEach-Object { $Host.UI.WriteErrorLine($_) }
}

function Get-ValidationSources {
    <# The folder of the sources extracted for the environment. #>
    Join-Path ([IO.Path]::GetTempPath()) $ProjectName
}

function Lock-ValidationEnvironment {
    <#
    .SYNOPSIS
        Takes the lock of the environment for an operation, or refuses at once when another one holds it.
    .OUTPUTS
        The lock, to release with Unlock-ValidationEnvironment once the operation has ended.
    #>
    param(
        # What the operation is, as a second operation refused tells it.
        [Parameter(Mandatory)] [string] $Operation
    )

    try {
        # FileShare.None: a sharing violation on Windows, an exclusive flock on Linux and macOS. The system releases it
        # when the process ends, however it ends: a start interrupted or killed never leaves the environment locked.
        $lock = [IO.File]::Open($lockPath, [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    }
    catch [IO.IOException] {
        # Refused rather than waited for: the operation in progress may be a start of another version, which the
        # one refused would then replace while it is being validated.
        $holder = Get-Content $holderPath -Raw -ErrorAction Ignore
        $holder = if ($holder) { $holder.Trim() } else { 'another start or stop of it' }
        throw (New-ValidationRefusal "$holder is in progress.`nRun this command again once it has ended.")
    }

    Set-Content $holderPath "$Operation, started at $(Get-Date -Format 'HH:mm:ss') from $(Split-Path $PSScriptRoot -Parent) (process $PID)"
    $lock
}

function Unlock-ValidationEnvironment {
    <# Releases the lock that Lock-ValidationEnvironment took. #>
    param([Parameter(Mandatory)] [IO.FileStream] $Lock)

    Remove-Item $holderPath -ErrorAction Ignore
    $Lock.Dispose()
}

function Get-ValidationVersion {
    <#
    .SYNOPSIS
        The versions that the containers of the environment run: none when it is stopped.
    .OUTPUTS
        Each distinct version, empty for a container started before the environment named its version.
    #>
    # The containers that Compose created for the project: those carry com.docker.compose.oneoff, unlike a container
    # created by hand from one of its images, which inherits only the project label that Compose gives the images it builds.
    docker ps --all --filter "label=com.docker.compose.project=$ProjectName" --filter 'label=com.docker.compose.oneoff' --format '{{.Labels}}' |
        ForEach-Object {
            $label = $_ -split ',' | Where-Object { $_.StartsWith("$VersionLabel=") }
            if ($label) { $label.Substring($VersionLabel.Length + 1) } else { '' }
        } |
        Sort-Object -Unique
}

function New-ValidationVersionOverride {
    <#
    .SYNOPSIS
        Writes the Compose file that labels every service of the environment with the version it runs.
    .DESCRIPTION
        Written by the scripts rather than read from the sources of the commit validated: a commit older than the
        lock, or a pull request that has not merged it, has no such label in its own Compose files, and its
        environment would then never be recognised as its own. Only the services that those files declare are
        labelled, the older ones lacking some (e.g. the technical documentation).
    .OUTPUTS
        The path of the file, to add to the Compose files of the environment.
    #>
    param(
        # The arguments of docker that name the project and its Compose files.
        [Parameter(Mandatory)] [string[]] $Compose,
        [Parameter(Mandatory)] [string] $Version,
        [Parameter(Mandatory)] [string] $Path
    )

    # The services of every profile, the data loader among them.
    # In one word: on Linux, PowerShell replaces a lone '*' by the files of the current folder.
    $services = docker @Compose '--profile=*' config --services
    $lines = @('services:') + @($services | ForEach-Object { "  ${_}:", '    labels:', "      ${VersionLabel}: '$Version'" })
    Set-Content $Path $lines
    $Path
}

function Format-ValidationVersion {
    <# A version of the environment, as the user reads it. #>
    param([AllowEmptyString()] [string] $Version)

    switch -Regex ($Version) {
        '^pull-request:(\d+)$' { "pull request #$($Matches[1])" }
        '^commit:(\w+)$' { "commit $($Matches[1])" }
        default { 'a version started before the environment named its version' }
    }
}

function Get-ValidationBase {
    <#
    .SYNOPSIS
        The commit a start of this version compares its own to, for the steps to review after a correction: the commit it
        ran before, or, starting the same commit again (with or without the data), the one that commit was compared to.
    .OUTPUTS
        The commit, none for a first start of the version.
    #>
    param([Parameter(Mandatory)] [string] $Version, [Parameter(Mandatory)] [string] $Commit)

    $last = @(Get-Content $commitPath -ErrorAction Ignore)
    if ($last.Count -ge 2 -and $last[0] -eq $Version) {
        if ($last[1] -ne $Commit) { $last[1] } elseif ($last.Count -ge 3 -and $last[2]) { $last[2] }
    }
}

function Set-ValidationBase {
    <# Notes the commit a version started, and the one it was compared to (Get-ValidationBase). #>
    param([Parameter(Mandatory)] [string] $Version, [Parameter(Mandatory)] [string] $Commit, [string] $Base)

    Set-Content $commitPath @($Version, $Commit, $Base)
}

Export-ModuleMember -Function * -Variable ProjectName
