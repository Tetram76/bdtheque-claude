#Requires -Version 7.4
<#
.SYNOPSIS
    Computes again the path of validation of a theme, from the screens of a commit, and writes it to the guide.

.DESCRIPTION
    The path of validation of a theme (gestion-projet/revue-tickets/validation-fonctionnelle.md, thème ajouté) is the
    smallest set of states of the screens that, together, show every style rule of the sheets every theme shares, the
    screens of the identity of a theme first (choix-implementation/deploiement/environnement-de-validation-fonctionnelle.md).
    It is computed from the real screens, in the validation environment, and kept in
    src/Bdtheque.ValidationGuide/Path/theme-path.json, which the tests compare to the stylesheets and the states as they are.

    This script starts the validation environment on the commit (its committed sources, as every validation), measures with
    Chromium the rules each state of src/Bdtheque.ValidationGuide/Path/states.json uses, in every offered theme, at the two
    widths of the reference captures, with the validation data then with an empty collection; chooses the path; writes it;
    and stops the environment. Its output is all there is to read: the steps, the rules no state shows (to give a state to,
    or whose sheet is left out with its reason), and, for each theme, the rules of its own sheet that no step shows in it
    (a note or a step of its extension, src/Bdtheque.ValidationGuide/Themes/<theme>.json, when they draw something).

    Requires git, a running Docker service, and the .NET SDK. About twenty minutes.

.EXAMPLE
    ./scripts/Update-ThemeValidationPath.ps1
    The path of the commit checked out (HEAD), its changes committed.

.EXAMPLE
    ./scripts/Update-ThemeValidationPath.ps1 -PullRequest 832
#>
[CmdletBinding(DefaultParameterSetName = 'Ref')]
param(
    # The pull request whose head commit is measured.
    [Parameter(Mandatory, ParameterSetName = 'PullRequest')]
    [int] $PullRequest,

    # Or any commit of the repository: the current one by default.
    [Parameter(ParameterSetName = 'Ref')]
    [string] $Ref = 'HEAD',

    # Leaves the environment running at the end, without its data, rather than stopping it.
    [switch] $KeepRunning
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repository = Split-Path $PSScriptRoot -Parent
$tool = Join-Path $repository 'src/Bdtheque.ValidationPath/Bdtheque.ValidationPath.csproj'
$work = Join-Path ([IO.Path]::GetTempPath()) "bdtheque-theme-path-$PID"
New-Item -ItemType Directory $work -Force | Out-Null
$target = if ($PullRequest) { @{ PullRequest = $PullRequest } } else { @{ Ref = (git -C $repository rev-parse --verify "$Ref^{commit}") } }

if (-not $PullRequest -and (git -C $repository status --porcelain)) {
    Write-Warning 'The working copy has uncommitted changes: the validation environment measures the committed sources alone.'
}

$settings = Get-Content (Join-Path $repository 'docker/validation/validation.env') | Where-Object { $_ -match '^\w+=' } | ConvertFrom-StringData
$env:Measure__Frontend = "http://localhost:$($settings.FRONTEND_PORT)"
$env:Measure__Guide = "http://localhost:$($settings.GUIDE_PORT)"
$env:Measure__Login = $settings.ADMIN_LOGIN
$env:Measure__Password = $settings.ADMIN_PASSWORD

try {
    Write-Host 'Building the computation of the path and installing its browser.'
    dotnet build $tool --nologo --verbosity quiet
    dotnet run --project $tool --no-build -- install

    Write-Host 'Measuring the states with the validation data.'
    & (Join-Path $PSScriptRoot 'Start-Validation.ps1') @target
    if ($LASTEXITCODE) { throw 'The validation environment did not start.' }
    dotnet run --project $tool --no-build -- measure data (Join-Path $work 'data.json')

    Write-Host 'Measuring the states of an empty collection.'
    & (Join-Path $PSScriptRoot 'Start-Validation.ps1') @target -Empty
    if ($LASTEXITCODE) { throw 'The validation environment did not start.' }
    dotnet run --project $tool --no-build -- measure empty (Join-Path $work 'empty.json')

    Write-Host 'Choosing the path.'
    dotnet run --project $tool --no-build -- select (Join-Path $work 'data.json') (Join-Path $work 'empty.json')
}
finally {
    if (-not $KeepRunning) {
        & (Join-Path $PSScriptRoot 'Stop-Validation.ps1')
    }
    Remove-Item $work -Recurse -Force -ErrorAction Ignore
}
