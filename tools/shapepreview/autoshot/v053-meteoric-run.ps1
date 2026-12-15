<#
.SYNOPSIS
  Dev only (v053-meteoric): runs the in-game check of the meteoric iron look (v053-meteoric-shots.js) in the real client through
  AutoShot, on a scratch data path. Takes BOTH client locks first (%LOCALAPPDATA%\vs-client.lock with an owner file, and
  %TEMP%\ma-autoshot.lock), waits while either is held (never removes a lock it did not take), releases both at the end, also on failure.
.EXAMPLE
  powershell -File tools/shapepreview/autoshot/v053-meteoric-run.ps1
  powershell -File tools/shapepreview/autoshot/v053-meteoric-run.ps1 -Guns win21 -SkipBuild
#>
param(
    [string]$Work = (Join-Path $env:TEMP "ma-v053-meteoric"),
    [string]$Guns = "",
    [switch]$SkipBuild
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..\..\..")
$data = Join-Path $Work "vsclient"; $shots = Join-Path $Work "shots"; $list = Join-Path $Work "list.json"
New-Item -ItemType Directory -Force $Work | Out-Null
Remove-Item $shots -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $data "Logs") -Recurse -Force -ErrorAction SilentlyContinue
$shotArgs = @($list, $shots); if ($Guns) { $shotArgs += $Guns }
node (Join-Path $PSScriptRoot "v053-meteoric-shots.js") @shotArgs

# the client locks (Real World lane 1, vs-client, ma-autoshot) are taken by run.ps1 for the run (tools/clientlaunch)
try {
    $a = @{ DataPath = $data; ShotList = $list; BuildTag = "v053-meteoric"; TimeoutMinutes = 15 }
    if ($SkipBuild) { $a.SkipBuild = $true }
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") @a
}
finally {
    & (Join-Path $root "tools\shapepreview\autoshot\run.ps1") -DataPath $data -Cleanup
}
$log = Join-Path $shots "autoshot.log"
if (Test-Path $log) { Select-String -Path $log -Pattern "WARNING|ERROR|grid filled" | ForEach-Object { $_.Line } }
Get-ChildItem (Join-Path $data "Logs") -Filter "*-main.log" -ErrorAction SilentlyContinue | ForEach-Object { Select-String -Path $_.FullName -Pattern "\[Error\]|Exception|ModernArsenal.*(Warning|failed)" | Select-Object -First 30 | ForEach-Object { $_.Line } }
