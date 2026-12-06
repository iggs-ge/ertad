# Puts the demo back to its first day. All data of the demo is replaced. It refuses when the demo is off.
# Stops the app if it runs, and starts it again afterwards.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $env:USERPROFILE 'ge-deal-tools'
$dotnet = Join-Path $tools 'dotnet\dotnet.exe'
$appFolder = Join-Path $root 'src\Ertad.Api\bin\Release\net10.0'
$appDll = Join-Path $appFolder 'Ertad.Api.dll'
if (-not (Test-Path $appDll)) { throw 'The app is not built yet. Run scripts\start.ps1 first.' }
$env:DOTNET_ROOT = Join-Path $tools 'dotnet'
$env:DOTNET_MULTILEVEL_LOOKUP = '0'

$wasRunning = [bool](Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($appDll) })
if ($wasRunning) { & (Join-Path $PSScriptRoot 'stop.ps1') -KeepDatabase }

Push-Location $appFolder
try {
    $ErrorActionPreference = 'Continue' # only the exit code counts
    & $dotnet $appDll reset-demo
    $result = $LASTEXITCODE
}
finally {
    $ErrorActionPreference = 'Stop'
    Pop-Location
}

if ($wasRunning) { & (Join-Path $PSScriptRoot 'start.ps1') -NoBuild }
exit $result
