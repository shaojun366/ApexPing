param([switch]$Tray)
$ErrorActionPreference = 'Stop'
$executable = Join-Path $PSScriptRoot 'dist\ApexPing-0.9.0\ApexPing.exe'
if (-not (Test-Path -LiteralPath $executable)) { & (Join-Path $PSScriptRoot 'build.ps1') }
$launch = @{ FilePath = $executable; WorkingDirectory = (Split-Path $executable); WindowStyle = 'Hidden' }
if ($Tray) { $launch.ArgumentList = '--tray' }
Start-Process @launch
