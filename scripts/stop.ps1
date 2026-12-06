# Stops the app and its PostgreSQL (port 5434). Other programs are not touched.
# -KeepDatabase leaves PostgreSQL running.
param([switch]$KeepDatabase)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$pgBin = Join-Path $env:USERPROFILE 'ge-deal-tools\postgres\pgsql\bin'
$pgData = Join-Path $env:USERPROFILE 'ertad-tools\pgdata'   # never the one of ge-deal-tracker
$appDll = Join-Path $root 'src\Ertad.Api\bin\Release\net10.0\Ertad.Api.dll'

# Only a process that was started with this project's own file. Every change is one transaction, so a hard stop is safe.
$running = @(Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($appDll) })
foreach ($process in $running) { Stop-Process -Id $process.ProcessId -Force }
Write-Host $(if ($running.Count -gt 0) { 'The app is stopped.' } else { 'The app was not running.' })

if (-not $KeepDatabase) {
    & (Join-Path $pgBin 'pg_ctl.exe') -D $pgData status | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'PostgreSQL was not running.'
    }
    else {
        & (Join-Path $pgBin 'pg_ctl.exe') -D $pgData -m fast -w stop | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL did not stop.' }
        Write-Host 'PostgreSQL is stopped.'
    }
}
exit 0
