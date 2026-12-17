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

    The validation environment is started only when it is needed (validation-fonctionnelle.md): the script first compares the
    path kept in the guide with the stylesheets and the states of the working copy, as the tests do, and starts nothing when
    it is current, unless -Force asks to compute it all the same.

    Otherwise it starts the validation environment on the commit checked out (its committed sources, as every validation), measures with
    Chromium the rules each state of src/Bdtheque.ValidationGuide/Path/states.json uses, in every offered theme, at the two
    widths of the reference captures, with the validation data then with an empty collection; chooses the path; writes it;
    and stops the environment. Its output is all there is to read: the steps, the rules no state shows (to give a state to,
    or whose sheet is left out with its reason), and, for each theme, the rules of its own sheet that no step shows in it
    (a note or a step of its extension, src/Bdtheque.ValidationGuide/Themes/<theme>.json, when they draw something).

    Requires git, a running Docker service, and the .NET SDK. About twenty minutes.

    Measured on the commit checked out (HEAD): the branch that changes the screens, its changes committed, whose working copy
    is also the one the path is compared with and written to.

.EXAMPLE
    ./scripts/Update-ThemeValidationPath.ps1
#>
[CmdletBinding()]
param(
    # Computes the path again even when it is current.
    [switch] $Force,

    # Leaves the environment running at the end, without its data, rather than stopping it.
    [switch] $KeepRunning
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repository = Split-Path $PSScriptRoot -Parent
$tool = Join-Path $repository 'src/Bdtheque.ValidationPath/Bdtheque.ValidationPath.csproj'
$work = Join-Path ([IO.Path]::GetTempPath()) "bdtheque-theme-path-$PID"
New-Item -ItemType Directory $work -Force | Out-Null
$target = @{ Ref = (git -C $repository rev-parse --verify 'HEAD^{commit}') }

Write-Host 'Building the computation of the path.'
dotnet build $tool --nologo --verbosity quiet
# The exit code says whether the path is current: not a failure.
$current = & { $PSNativeCommandUseErrorActionPreference = $false; dotnet run --project $tool --no-build -- check; $LASTEXITCODE -eq 0 }
if ($current -and -not $Force) {
    Write-Host 'The path of validation of a theme is current: nothing to compute, the validation environment is not started.'
    Remove-Item $work -Recurse -Force -ErrorAction Ignore
    return
}

if (git -C $repository status --porcelain) {
    Write-Warning 'The working copy has uncommitted changes: the validation environment measures the committed sources alone.'
}

$settings = Get-Content (Join-Path $repository 'docker/validation/validation.env') | Where-Object { $_ -match '^\w+=' } | ConvertFrom-StringData
$env:Measure__Frontend = "http://localhost:$($settings.FRONTEND_PORT)"
$env:Measure__Guide = "http://localhost:$($settings.GUIDE_PORT)"
$env:Measure__Login = $settings.ADMIN_LOGIN
$env:Measure__Password = $settings.ADMIN_PASSWORD

# The environment of validation is shared: the computation never touches one it did not start, which may be a validation
# in progress (another pull request, or this commit validated by the user), and stops only the one it started.
Import-Module (Join-Path $PSScriptRoot 'ValidationEnvironment.psm1') -Force
Assert-ValidationDocker
$running = Get-ValidationVersion | Select-Object -First 1
if ($null -ne $running) {
    Remove-Item $work -Recurse -Force -ErrorAction Ignore
    throw "The validation environment runs $(Format-ValidationVersion $running): the path is computed in it alone. Stop it with ./scripts/Stop-Validation.ps1 once its validation is over, then run this command again."
}

$started = $false
try {
    Write-Host 'Installing the browser of the measurement.'
    dotnet run --project $tool --no-build -- install

    Write-Host 'Measuring the states with the validation data.'
    # The guide gives the measurement the landmarks of the records of the data; nobody validates a theme with it here.
    & (Join-Path $PSScriptRoot 'Start-Validation.ps1') @target -Theme
    if ($LASTEXITCODE) { throw 'The validation environment did not start.' }
    $started = $true
    dotnet run --project $tool --no-build -- measure data (Join-Path $work 'data.json')

    Write-Host 'Measuring the states of an empty collection.'
    & (Join-Path $PSScriptRoot 'Start-Validation.ps1') @target -Empty
    if ($LASTEXITCODE) { throw 'The validation environment did not start.' }
    dotnet run --project $tool --no-build -- measure empty (Join-Path $work 'empty.json')

    Write-Host 'Choosing the path.'
    dotnet run --project $tool --no-build -- select (Join-Path $work 'data.json') (Join-Path $work 'empty.json')
}
finally {
    if ($started -and -not $KeepRunning) {
        & (Join-Path $PSScriptRoot 'Stop-Validation.ps1')
    }
    Remove-Item $work -Recurse -Force -ErrorAction Ignore
}
